param([Parameter(Mandatory=$true)][string]$ArchivePath)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead([System.IO.Path]::GetFullPath($ArchivePath))
try {
    $names = @($archive.Entries | ForEach-Object { $_.FullName.Replace('\','/') })
    $prefix = $names[0].Split('/')[0]
    foreach ($licensePath in @('LICENSE', 'addons/godot_mmd/LICENSE', 'src/GodotMmd.Core/LICENSE')) {
        $entry = @($archive.Entries | Where-Object { $_.FullName.Replace('\','/') -eq "$prefix/$licensePath" })
        if ($entry.Count -ne 1) { throw "FAIL: distributed project or component is missing its license: $licensePath" }
        $reader = New-Object System.IO.StreamReader($entry[0].Open())
        try { $license = $reader.ReadToEnd().Replace("`r`n", "`n").Trim() } finally { $reader.Dispose() }
        $canonical = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\..\LICENSE')).Replace("`r`n", "`n").Trim()
        if ($license -ne $canonical -or -not $license.Contains(('Copyright (c) 2026 paper' + [char]0x6731))) {
            throw "FAIL: distributed license/attribution changed or truncated: $licensePath"
        }
    }
    foreach ($required in @('/scripts/install-mmd.ps1', '/scripts/installer/InstallEngine.psm1',
        '/scripts/installer/ProjectConfig.psm1', '/addons/godot_mmd/native/win-x64/libbulletc.dll',
        '/addons/godot_mmd/native/THIRD_PARTY_NOTICES.md', '/src/GodotMmd.Core/GodotMmd.Core.csproj', '/docs/windows-installer.md')) {
        if (-not @($names | Where-Object { $_.EndsWith($required) }).Count) { throw "FAIL: installer archive missing $required" }
    }
    if (@($names | Where-Object { $_ -match '^[^/]+/[^/]*MMD\.cmd$' }).Count -ne 1) { throw 'FAIL: drag-and-drop CMD entry missing or ambiguous in archive' }
    if (@($names | Where-Object { $_ -match '/demo/(assets|evidence)/|/(bin|obj|tools|\.nuget|\.godot|\.godot_mmd_install)/' }).Count) { throw 'FAIL: archive contains private assets or caches' }
    Write-Output "INSTALLER_PACKAGE_OK entries=$($names.Count) private_assets=0"
} finally { $archive.Dispose() }
