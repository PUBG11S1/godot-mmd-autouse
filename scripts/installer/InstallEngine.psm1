Set-StrictMode -Version Latest
Import-Module (Join-Path $PSScriptRoot 'ProjectConfig.psm1') -Force
$script:LogFile = $null
$script:Utf8 = New-Object System.Text.UTF8Encoding($false)

function Assert-MmdPlainPath([string]$Path) {
    $current = [System.IO.Path]::GetFullPath($Path)
    while ($current) {
        if (Test-Path -LiteralPath $current) {
            $item = Get-Item -LiteralPath $current -Force
            if (($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
                throw "Symbolic links/junctions are not supported for installation: $current"
            }
        }
        $parent = [System.IO.Path]::GetDirectoryName($current.TrimEnd('\'))
        if (-not $parent -or $parent -eq $current) { break }
        $current = $parent
    }
}

function Get-MmdTreeFiles([string]$Directory, [switch]$Payload) {
    Assert-MmdPlainPath $Directory
    foreach ($item in Get-ChildItem -LiteralPath $Directory -Force) {
        if (($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Link in managed directory: $($item.FullName)" }
        if ($item.PSIsContainer) {
            if ($Payload -and $item.Name -in @('bin','obj','.godot','.git')) { continue }
            Get-MmdTreeFiles $item.FullName -Payload:$Payload
        } elseif (-not $Payload -or $item.Extension -ne '.import') { $item.FullName }
    }
}

function Write-MmdLog([string]$Message) {
    if ($script:LogFile) { [System.IO.File]::AppendAllText($script:LogFile, $Message + [Environment]::NewLine, $script:Utf8) }
    Write-Host $Message
}

function Invoke-MmdDotnet([string]$Executable, [string[]]$Arguments) {
    Write-MmdLog ('dotnet ' + ($Arguments -join ' '))
    & $Executable @Arguments 2>&1 | ForEach-Object { Write-MmdLog ([string]$_) }
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($Arguments[0]) failed (exit $LASTEXITCODE). See install.log." }
}

function Invoke-GodotMmdInstall {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true)][string]$TargetPath, [Parameter(Mandatory=$true)][string]$SourceRoot)
    $script:LogFile = $null
    if (-not [Environment]::Is64BitProcess) { throw 'Run the installer with Windows x64 PowerShell.' }
    $source = [System.IO.Path]::GetFullPath($SourceRoot).TrimEnd('\')
    $inputItem = Get-Item -LiteralPath $TargetPath -Force -ErrorAction Stop
    if ($inputItem.PSIsContainer) { $target = $inputItem.FullName.TrimEnd('\') }
    elseif ($inputItem.Name -ieq 'project.godot') { $target = $inputItem.DirectoryName.TrimEnd('\') }
    else { throw 'Drop one Godot project folder or its project.godot file, not a ZIP or scene.' }
    $compare = [StringComparison]::OrdinalIgnoreCase
    if ($target.Equals($source, $compare) -or $target.StartsWith($source + '\', $compare) -or $source.StartsWith($target + '\', $compare)) {
        throw 'Source/target overlap: unpack the installer separately from the destination project.'
    }
    Assert-MmdPlainPath $target
    Assert-MmdPlainPath $source
    $projectFile = Join-Path $target 'project.godot'
    if (-not (Test-Path -LiteralPath $projectFile -PathType Leaf)) { throw 'project.godot was not found in the dropped directory.' }
    $projects = @(Get-ChildItem -LiteralPath $target -Filter '*.csproj' -File -Force)
    if ($projects.Count -ne 1) { throw 'Requires exactly one existing Godot C# .csproj in the project root. No automatic C# conversion.' }
    $csproj = $projects[0].FullName
    foreach ($path in @($projectFile, $csproj, (Join-Path $target '.godot_mmd_install'))) { Assert-MmdPlainPath $path }
    $ancestor = $target
    while ($ancestor) {
        if (Test-Path -LiteralPath (Join-Path $ancestor 'Directory.Packages.props')) { throw 'Central package files found. Use manual installation to review dependency versions.' }
        $ancestor = [System.IO.Path]::GetDirectoryName($ancestor)
    }
    $configuredXml = Get-MmdProjectConfiguration ([System.IO.File]::ReadAllText($csproj))
    [xml]$projectXml = $configuredXml
    $assemblyNodes = @($projectXml.SelectNodes('/Project/PropertyGroup/AssemblyName'))
    $assemblyName = [System.IO.Path]::GetFileNameWithoutExtension($csproj)
    if ($assemblyNodes.Count -gt 1 -or ($assemblyNodes.Count -eq 1 -and
        ($assemblyNodes[0].HasAttribute('Condition') -or $assemblyNodes[0].ParentNode.HasAttribute('Condition')))) {
        throw 'Conditional assembly name requires manual installation.'
    }
    if ($assemblyNodes.Count -eq 1) { $assemblyName = $assemblyNodes[0].InnerText }
    $enabledProject = Get-MmdEnabledProject ([System.IO.File]::ReadAllText($projectFile)) -AssemblyName $assemblyName
    $command = Get-Command dotnet.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $command) { throw '.NET SDK not found. Install the Windows x64 .NET 8+ SDK, then retry.' }
    $dotnet = $command.Source
    $sdks = @(& $dotnet --list-sdks 2>&1)
    if ($LASTEXITCODE -ne 0 -or @($sdks | Where-Object { [string]$_ -match '^(8|9|[1-9][0-9])\.' }).Count -eq 0) {
        throw 'A .NET runtime alone is not enough: install the Windows x64 .NET 8+ SDK.'
    }
    $payload = New-Object 'System.Collections.Generic.List[object]'
    foreach ($relativeDirectory in @('addons\godot_mmd', 'src\GodotMmd.Core')) {
        $sourceDirectory = Join-Path $source $relativeDirectory
        if (-not (Test-Path -LiteralPath $sourceDirectory -PathType Container)) { throw "Incomplete installer package: $relativeDirectory" }
        $destination = Join-Path $target $relativeDirectory
        Assert-MmdPlainPath $destination
        if (Test-Path -LiteralPath $destination -PathType Container) { Get-MmdTreeFiles $destination | Out-Null }
        foreach ($file in @(Get-MmdTreeFiles $sourceDirectory -Payload)) {
            $relative = $file.Substring($source.Length + 1)
            $payload.Add(@{ Source=$file; Relative=$relative })
        }
    }
    foreach ($required in @('addons\godot_mmd\plugin.cfg', 'addons\godot_mmd\MmdEditorPlugin.cs',
        'addons\godot_mmd\native\win-x64\libbulletc.dll', 'addons\godot_mmd\native\THIRD_PARTY_NOTICES.md',
        'src\GodotMmd.Core\GodotMmd.Core.csproj')) {
        if (-not ($payload | Where-Object { $_.Relative -eq $required })) { throw "Incomplete installer package: $required" }
    }
    $backupRoot = Join-Path $target '.godot_mmd_install'
    if (Test-Path -LiteralPath $backupRoot -PathType Container) { Get-MmdTreeFiles $backupRoot | Out-Null }
    $planned = @($payload | ForEach-Object { $_.Relative }) + @($projects[0].Name, 'project.godot', 'packages.lock.json')
    foreach ($relative in $planned) {
        $path = Join-Path $target $relative
        Assert-MmdPlainPath $path
        if (Test-Path -LiteralPath $path) {
            $item = Get-Item -LiteralPath $path -Force
            if ($item.PSIsContainer -or ($item.Attributes -band [System.IO.FileAttributes]::ReadOnly) -ne 0) { throw "Managed file is a directory or read-only: $path" }
        }
    }
    # All mutation begins below. Only this process can install into this target.
    [void][System.IO.Directory]::CreateDirectory($backupRoot)
    [System.IO.File]::WriteAllText((Join-Path $backupRoot '.gdignore'), '', $script:Utf8)
    $lock = $null
    $journal = New-Object 'System.Collections.Generic.List[object]'
    $createdDirectories = New-Object 'System.Collections.Generic.List[string]'
    $transactionStarted = $false
    $backupDirectory = $null
    try {
        $lock = [System.IO.File]::Open((Join-Path $backupRoot 'install.lock'), [System.IO.FileMode]::OpenOrCreate, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
        $id = (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0, 8)
        $backupDirectory = Join-Path $backupRoot $id
        [void][System.IO.Directory]::CreateDirectory((Join-Path $backupDirectory 'files'))
        $script:LogFile = Join-Path $backupDirectory 'install.log'
        Write-MmdLog "MMD installer - close Godot before installing. Target: $target"
        Write-MmdLog 'Only install into trusted projects. dotnet restore/build can execute project build tasks.'
        Write-MmdLog "Backup and log: $backupDirectory"
        foreach ($relative in $planned) {
            $path = Join-Path $target $relative
            $exists = Test-Path -LiteralPath $path -PathType Leaf
            $backup = Join-Path $backupDirectory ('files\{0:D5}.bak' -f $journal.Count)
            if ($exists) { Copy-Item -LiteralPath $path -Destination $backup }
            $journal.Add(@{ Relative=$relative; Existed=[bool]$exists; Backup=$backup; Touched=$false; WrittenHash=$null })
        }
        [System.IO.File]::WriteAllText((Join-Path $backupDirectory 'manifest.json'), ($journal | ConvertTo-Json -Depth 4), $script:Utf8)
        $transactionStarted = $true
        foreach ($entry in $journal) {
            if ($entry.Relative -in @('project.godot', 'packages.lock.json')) { continue }
            $path = Join-Path $target $entry.Relative
            Assert-MmdPlainPath $path
            $parent = [System.IO.Path]::GetDirectoryName($path)
            $missing = New-Object 'System.Collections.Generic.List[string]'
            while (-not (Test-Path -LiteralPath $parent)) {
                if (-not $parent.StartsWith($target + '\', $compare)) { throw 'Unsafe destination parent.' }
                $missing.Add($parent)
                $parent = [System.IO.Path]::GetDirectoryName($parent)
            }
            for ($index = $missing.Count - 1; $index -ge 0; $index--) {
                [void][System.IO.Directory]::CreateDirectory($missing[$index])
                $createdDirectories.Add($missing[$index])
            }
            $entry.Touched = $true
            if ($entry.Relative -eq $projects[0].Name) { [System.IO.File]::WriteAllText($path, $configuredXml, $script:Utf8) }
            else {
                $sourceEntry = $payload | Where-Object { $_.Relative -eq $entry.Relative } | Select-Object -First 1
                Copy-Item -LiteralPath $sourceEntry.Source -Destination $path -Force
            }
            $entry.WrittenHash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
        }
        # Restore may update a root lock file; include it in rollback as well.
        ($journal | Where-Object { $_.Relative -eq 'packages.lock.json' }).Touched = $true
        Push-Location -LiteralPath $target
        try {
            Invoke-MmdDotnet $dotnet @('restore', $csproj, '--nologo')
            Invoke-MmdDotnet $dotnet @('build', $csproj, '--no-restore', '--nologo')
        } finally { Pop-Location }
        $activation = $journal | Where-Object { $_.Relative -eq 'project.godot' }
        $activation.Touched = $true
        Assert-MmdPlainPath $projectFile
        [System.IO.File]::WriteAllText($projectFile, $enabledProject, $script:Utf8)
        $activation.WrittenHash = (Get-FileHash -LiteralPath $projectFile -Algorithm SHA256).Hash
        [System.IO.File]::WriteAllText((Join-Path $backupDirectory 'status.txt'), 'Installed', $script:Utf8)
        Write-MmdLog "MMD_INSTALL_OK - reopen this project in Godot 4.7.1 .NET. Backup: $backupDirectory"
    }
    catch {
        $failure = $_.Exception.Message
        $rollbackErrors = New-Object 'System.Collections.Generic.List[string]'
        if ($transactionStarted) {
            for ($index = $journal.Count - 1; $index -ge 0; $index--) {
                $entry = $journal[$index]
                if (-not $entry.Touched) { continue }
                try {
                    $path = Join-Path $target $entry.Relative
                    Assert-MmdPlainPath $path
                    if ($entry.WrittenHash -and (Test-Path -LiteralPath $path -PathType Leaf) -and
                        (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $entry.WrittenHash) {
                        throw "File changed after installation; restore manually from backup: $($entry.Relative)"
                    }
                    if ($entry.Existed) { Copy-Item -LiteralPath $entry.Backup -Destination $path -Force }
                    elseif (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path -Force }
                } catch { $rollbackErrors.Add($_.Exception.Message) }
            }
            for ($index = $createdDirectories.Count - 1; $index -ge 0; $index--) {
                $directory = $createdDirectories[$index]
                try {
                    Assert-MmdPlainPath $directory
                    if ((Test-Path -LiteralPath $directory -PathType Container) -and @(Get-ChildItem -LiteralPath $directory -Force).Count -eq 0) {
                        Remove-Item -LiteralPath $directory -Force
                    }
                } catch { $rollbackErrors.Add($_.Exception.Message) }
            }
            if ($rollbackErrors.Count -eq 0) { Write-MmdLog 'MMD_INSTALL_ROLLED_BACK - original managed files restored; build caches may remain.' }
            else { Write-MmdLog ('MMD_INSTALL_ROLLBACK_INCOMPLETE - ' + ($rollbackErrors -join ' | ')) }
        }
        if ($backupDirectory) {
            [System.IO.File]::WriteAllText((Join-Path $backupDirectory 'status.txt'), $(if ($rollbackErrors.Count) { 'RollbackIncomplete' } else { 'Failed' }), $script:Utf8)
        }
        Write-MmdLog "MMD_INSTALL_FAILED - $failure"
        throw $failure
    }
    finally { if ($lock) { $lock.Dispose() }; $script:LogFile = $null }
}

Export-ModuleMember -Function Invoke-GodotMmdInstall
