param([string]$SourceRoot = (Join-Path $PSScriptRoot '..\..'), [switch]$TestLauncher)
$ErrorActionPreference = 'Stop'
$SourceRoot = [System.IO.Path]::GetFullPath($SourceRoot)
$installer = Join-Path $SourceRoot 'scripts\install-mmd.ps1'
if (-not (Test-Path -LiteralPath $installer)) { throw 'FAIL: drag installer CLI has not been implemented' }
$shell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
$root = Join-Path ([System.IO.Path]::GetTempPath()) ('mmd-install-tests-' + [Guid]::NewGuid().ToString('N'))
[void][System.IO.Directory]::CreateDirectory($root)
$utf8 = New-Object System.Text.UTF8Encoding($false)
$passed = 0
function Write-TestFile([string]$path, [string]$text) {
    [void][System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($path))
    [System.IO.File]::WriteAllText($path, $text, $utf8)
}
function Check($condition, [string]$message) { if (-not $condition) { throw "FAIL: $message; fixtures: $root" } }
function New-TestProject([string]$name, [switch]$Explicit, [switch]$Broken) {
    $dir = Join-Path $root $name
    [void][System.IO.Directory]::CreateDirectory($dir)
    $compile = if ($Explicit) { '<EnableDefaultCompileItems>false</EnableDefaultCompileItems>' } else { '' }
    $items = if ($Explicit) { '<ItemGroup><Compile Include="Host.cs" /></ItemGroup>' } else { '' }
    Write-TestFile (Join-Path $dir 'Game.csproj') ('<Project Sdk="Godot.NET.Sdk/4.7.1"><PropertyGroup><TargetFramework>net8.0</TargetFramework><EnableDynamicLoading>true</EnableDynamicLoading><Nullable>enable</Nullable><NuGetAudit>false</NuGetAudit>' + $compile + '</PropertyGroup>' + $items + '</Project>')
    Write-TestFile (Join-Path $dir 'Host.cs') $(if ($Broken) { 'not valid C# source !' } else { 'public class Host { public int Value => 7; }' })
    Write-TestFile (Join-Path $dir 'project.godot') "config_version=5`n[application]`nconfig/name=`"Host Game`"`nrun/main_scene=`"res://my_game.tscn`"`nconfig/features=PackedStringArray(`"4.7`", `"C#`")`n[editor_plugins]`nenabled=PackedStringArray(`"res://addons/other/plugin.cfg`")`n[rendering]`nrenderer/rendering_method=`"gl_compatibility`"`n"
    Write-TestFile (Join-Path $dir 'my_game.tscn') "[gd_scene format=3]`n[node name=`"Host`" type=`"Node3D`"]`n"
    Write-TestFile (Join-Path $dir 'LICENSE') 'Existing host project license - do not overwrite'
    Write-TestFile (Join-Path $dir 'addons\other\plugin.cfg') "[plugin]`nname=`"Other`"`ndescription=`"Host plugin`"`nauthor=`"Test`"`nversion=`"1`"`nscript=`"plugin.gd`"`n"
    Write-TestFile (Join-Path $dir 'addons\other\plugin.gd') "@tool`nextends EditorPlugin`n"
    Copy-Item -LiteralPath (Join-Path $SourceRoot 'NuGet.Config') -Destination $dir
    return $dir
}
function Invoke-Install([string[]]$Targets, [switch]$NoSdk, [switch]$Launcher) {
    $info = New-Object System.Diagnostics.ProcessStartInfo
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.RedirectStandardInput = $true
    if ($Launcher) {
        $wrapper = @(Get-ChildItem -LiteralPath $SourceRoot -Filter '*MMD.cmd' -File)
        Check ($wrapper.Count -eq 1) 'CMD entry missing or ambiguous'
        $info.FileName = Join-Path $env:SystemRoot 'System32\cmd.exe'
        $info.Arguments = '/d /s /c ""' + $wrapper[0].FullName + '" "' + $Targets[0] + '""'
    } else {
        $info.FileName = $shell
        $info.Arguments = '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' + $installer + '" ' + (($Targets | ForEach-Object { '"' + $_ + '"' }) -join ' ')
    }
    if ($NoSdk) { $info.EnvironmentVariables['PATH'] = Join-Path $env:SystemRoot 'System32' }
    $process = New-Object System.Diagnostics.Process
    $process.StartInfo = $info
    [void]$process.Start()
    $outTask = $process.StandardOutput.ReadToEndAsync()
    $errTask = $process.StandardError.ReadToEndAsync()
    $process.StandardInput.WriteLine(' ')
    $process.StandardInput.Close()
    if (-not $process.WaitForExit(180000)) { $process.Kill(); throw 'Installer test timed out' }
    $result = @{ Code=$process.ExitCode; Output=$outTask.Result + $errTask.Result }
    $process.Dispose()
    return $result
}
function FileHash([string]$path) { return (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash }
function Assert-Rejected([string]$target, [switch]$NoSdk) {
    $project = Join-Path $target 'project.godot'
    $before = if (Test-Path -LiteralPath $project) { FileHash $project } else { '' }
    $result = Invoke-Install @($target) -NoSdk:$NoSdk
    Check ($result.Code -ne 0 -and $result.Output -notmatch 'MMD_INSTALL_OK') "invalid target accepted: $($result.Output)"
    if ($before) { Check ((FileHash $project) -eq $before) 'rejection changed project.godot' }
    Check (-not (Test-Path -LiteralPath (Join-Path $target '.godot_mmd_install'))) 'preflight failure created backup/mutated target'
}

$name = 'Game space & [test] ! ' + [char]0x4e2d + [char]0x6587
$hostProject = New-TestProject $name
$originalHost = FileHash (Join-Path $hostProject 'Host.cs')
$originalScene = FileHash (Join-Path $hostProject 'my_game.tscn')
$originalLicense = FileHash (Join-Path $hostProject 'LICENSE')
$first = Invoke-Install @($hostProject)
Check ($first.Code -eq 0 -and $first.Output -match 'MMD_INSTALL_OK') "folder installation failed: $($first.Output)"
Check ((FileHash (Join-Path $hostProject 'Host.cs')) -eq $originalHost) 'host source changed'
Check ((FileHash (Join-Path $hostProject 'my_game.tscn')) -eq $originalScene) 'main scene changed'
Check ((FileHash (Join-Path $hostProject 'LICENSE')) -eq $originalLicense) 'host project license overwritten'
foreach ($relativeLicense in @('addons\godot_mmd\LICENSE', 'src\GodotMmd.Core\LICENSE')) {
    $installedLicense = Join-Path $hostProject $relativeLicense
    Check (Test-Path -LiteralPath $installedLicense -PathType Leaf) 'installed component lost its MIT license'
    Check ((FileHash $installedLicense) -eq (FileHash (Join-Path $SourceRoot 'LICENSE'))) 'installed license changed/truncated'
}
$projectText = [System.IO.File]::ReadAllText((Join-Path $hostProject 'project.godot'))
Check ($projectText.Contains('res://addons/other/plugin.cfg') -and $projectText.Contains('res://addons/godot_mmd/plugin.cfg')) 'other plugin lost or MMD not enabled'
Check (Test-Path -LiteralPath (Join-Path $hostProject '.godot\mono\temp\bin\Debug\libbulletc.dll')) 'compiled native DLL is missing'
Check (-not (Test-Path -LiteralPath (Join-Path $hostProject 'demo'))) 'demo assets copied into host'
$firstXml = FileHash (Join-Path $hostProject 'Game.csproj')
$firstGodot = FileHash (Join-Path $hostProject 'project.godot')
$managedPlugin = Join-Path $hostProject 'addons\godot_mmd\plugin.cfg'
[System.IO.File]::AppendAllText($managedPlugin, "`n; user local modification to preserve in backup`n", $utf8)
$editedPluginHash = FileHash $managedPlugin
$again = Invoke-Install @((Join-Path $hostProject 'project.godot'))
Check ($again.Code -eq 0) "repeat file-entry installation failed: $($again.Output)"
Check ((FileHash (Join-Path $hostProject 'Game.csproj')) -eq $firstXml) 'repeat install duplicates project settings'
Check ((FileHash (Join-Path $hostProject 'project.godot')) -eq $firstGodot) 'repeat install duplicates enabled plugins'
Check ((FileHash $managedPlugin) -ne $editedPluginHash) 'upgrade did not refresh managed plugin file'
Check (@(Get-ChildItem -LiteralPath (Join-Path $hostProject '.godot_mmd_install') -Recurse -Filter '*.bak' -File | Where-Object { (FileHash $_.FullName) -eq $editedPluginHash }).Count -ge 1) 'upgrade lost edited previous plugin'
Check (@(Get-ChildItem -LiteralPath (Join-Path $hostProject '.godot_mmd_install') -Recurse -Filter '*.cs' -File).Count -eq 0) 'backup contains compilable old C# source'
Write-Output 'PASS folder/file install, paths, preservation, native DLL, repeat install'
$passed++

$explicit = New-TestProject 'Explicit compilation' -Explicit
$result = Invoke-Install @($explicit)
Check ($result.Code -eq 0) "explicit compilation failed: $($result.Output)"
Write-Output 'PASS explicit compilation mode'
$passed++

$broken = New-TestProject 'Compiler failure rollback' -Broken
$oldPlugin = Join-Path $broken 'addons\godot_mmd\plugin.cfg'
Write-TestFile $oldPlugin '[plugin] old user version'
Write-TestFile (Join-Path $broken 'addons\godot_mmd\user-notes.txt') 'keep user notes'
$beforeXml = FileHash (Join-Path $broken 'Game.csproj')
$beforeGodot = FileHash (Join-Path $broken 'project.godot')
$beforePlugin = FileHash $oldPlugin
$result = Invoke-Install @($broken)
Check ($result.Code -ne 0 -and $result.Output -match 'MMD_INSTALL_ROLLED_BACK') "compiler failure not rolled back: $($result.Output)"
Check ((FileHash (Join-Path $broken 'Game.csproj')) -eq $beforeXml) 'rollback did not restore exact csproj bytes'
Check ((FileHash (Join-Path $broken 'project.godot')) -eq $beforeGodot) 'failed build activated plugin'
Check ((FileHash $oldPlugin) -eq $beforePlugin) 'rollback lost previous plugin file'
Check ([System.IO.File]::ReadAllText((Join-Path $broken 'addons\godot_mmd\user-notes.txt')) -eq 'keep user notes') 'rollback removed unrelated user file'
Check (-not (Test-Path -LiteralPath (Join-Path $broken 'addons\godot_mmd\MmdEditorPlugin.cs'))) 'rollback left newly installed source'
$backupCopies = @(Get-ChildItem -LiteralPath (Join-Path $broken '.godot_mmd_install') -Filter '*.bak' -Recurse -File)
Check ($backupCopies.Count -ge 3) 'rollback backup is missing'
Write-Output 'PASS real compiler-error rollback, old plugin and exact configuration restored'
$passed++

$missing = Join-Path $root 'Not a project'
[void][System.IO.Directory]::CreateDirectory($missing)
Assert-Rejected $missing
$noCs = Join-Path $root 'No CSharp'
Write-TestFile (Join-Path $noCs 'project.godot') 'config_version=5'
Assert-Rejected $noCs
$noSdk = New-TestProject 'No SDK'
Assert-Rejected $noSdk -NoSdk
$conflict = New-TestProject 'Package conflict'
$path = Join-Path $conflict 'Game.csproj'
Write-TestFile $path ([System.IO.File]::ReadAllText($path).Replace('</Project>', '<ItemGroup><PackageReference Include="RhuBulletSharp" Version="9.0.0" /></ItemGroup></Project>'))
Assert-Rejected $conflict
$multiple = New-TestProject 'Multiple csproj'
Copy-Item -LiteralPath (Join-Path $multiple 'Game.csproj') -Destination (Join-Path $multiple 'Other.csproj')
Assert-Rejected $multiple
$result = Invoke-Install @($hostProject, $explicit)
Check ($result.Code -ne 0) 'multiple drag targets accepted'
$result = Invoke-Install @()
Check ($result.Code -ne 0) 'empty drag target accepted'
$result = Invoke-Install @($SourceRoot)
Check ($result.Code -ne 0 -and $result.Output -match 'overlap') 'installer overwrote its source project'
Write-Output 'PASS invalid/missing/SDK/conflict/multiple/overlap preflight rejection'
$passed++

$linked = New-TestProject 'Junction target'
$victim = Join-Path $root 'Unrelated data'
Write-TestFile (Join-Path $victim 'keep.txt') 'do not touch'
[void](New-Item -ItemType Junction -Path (Join-Path $linked 'addons\godot_mmd') -Target $victim)
Assert-Rejected $linked
Check ([System.IO.File]::ReadAllText((Join-Path $victim 'keep.txt')) -eq 'do not touch') 'junction destination was changed'
Write-Output 'PASS junction redirection rejected without touching destination'
$passed++

$metadataLink = New-TestProject 'Backup junction rejection'
$metadataRoot = Join-Path $metadataLink '.godot_mmd_install'
[void][System.IO.Directory]::CreateDirectory($metadataRoot)
[void](New-Item -ItemType Junction -Path (Join-Path $metadataRoot 'linked-backup') -Target $victim)
$metadataBefore = FileHash (Join-Path $metadataLink 'Game.csproj')
$result = Invoke-Install @($metadataLink)
Check ($result.Code -ne 0 -and (FileHash (Join-Path $metadataLink 'Game.csproj')) -eq $metadataBefore) 'backup area links accepted/mutated project'
Write-Output 'PASS backup directory reparse points rejected'
$passed++

$busy = New-TestProject 'Concurrent installation'
$busyRoot = Join-Path $busy '.godot_mmd_install'
[void][System.IO.Directory]::CreateDirectory($busyRoot)
$busyXml = FileHash (Join-Path $busy 'Game.csproj')
$busyLock = [System.IO.File]::Open((Join-Path $busyRoot 'install.lock'), [System.IO.FileMode]::OpenOrCreate, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
try { $result = Invoke-Install @($busy) } finally { $busyLock.Dispose() }
Check ($result.Code -ne 0 -and (FileHash (Join-Path $busy 'Game.csproj')) -eq $busyXml) 'concurrent install ignored target lock'
Write-Output 'PASS concurrent installation cannot modify target'
$passed++

if ($TestLauncher) {
    $result = Invoke-Install @($hostProject) -Launcher
    Check ($result.Code -eq 0 -and $result.Output -match 'MMD_INSTALL_OK') "CMD drag entry failed: $($result.Output)"
    Write-Output 'PASS real CMD entry with metacharacter path'
    $passed++
}
Write-Output "INSTALLER_INTEGRATION_OK groups=$passed fixtures=$root host=$hostProject"
