param([Parameter(Position=0, ValueFromRemainingArguments=$true)][string[]]$TargetPaths)
$ErrorActionPreference = 'Stop'
Write-Host ('godot-mmd-autouse | paper' + [char]0x6731 + ' | Bilibili: https://space.bilibili.com/475323100')
try {
    if (@($TargetPaths).Count -ne 1 -or [string]::IsNullOrWhiteSpace($TargetPaths[0])) {
        throw 'Usage: drag ONE existing Godot .NET project folder or project.godot onto the CMD installer.'
    }
    Import-Module (Join-Path $PSScriptRoot 'installer\InstallEngine.psm1') -Force
    Invoke-GodotMmdInstall -TargetPath $TargetPaths[0] -SourceRoot ([System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..')))
    exit 0
} catch {
    Write-Host ('MMD_INSTALL_FAILED: ' + $_.Exception.Message) -ForegroundColor Red
    exit 1
}
