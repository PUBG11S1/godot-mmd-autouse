param([Parameter(Mandatory=$true)][string]$ArchivePath, [Parameter(Mandatory=$true)][string]$GodotPath)
$ErrorActionPreference = 'Stop'
$ArchivePath = [System.IO.Path]::GetFullPath($ArchivePath)
$GodotPath = [System.IO.Path]::GetFullPath($GodotPath)
$unpack = Join-Path ([System.IO.Path]::GetTempPath()) ('mmd-fresh-package-' + [Guid]::NewGuid().ToString('N'))
[void][System.IO.Directory]::CreateDirectory($unpack)
Expand-Archive -LiteralPath $ArchivePath -DestinationPath $unpack
$roots = @(Get-ChildItem -LiteralPath $unpack -Directory)
if ($roots.Count -ne 1) { throw 'Expected one top-level installer package directory' }
$package = $roots[0].FullName
$output = @(& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $package 'tests\installer\install.tests.ps1') -SourceRoot $package -TestLauncher)
$code = $LASTEXITCODE
$output | ForEach-Object { Write-Output $_ }
if ($code -ne 0) { throw 'Fresh archive installation integration failed' }
$summary = @($output | Where-Object { $_ -match '^INSTALLER_INTEGRATION_OK ' }) | Select-Object -Last 1
if (-not $summary -or $summary -notmatch ' host=(.+)$') { throw 'Installed temporary host project not reported' }
$hostProject = $Matches[1]
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $package 'tests\installer\godot.tests.ps1') -GodotPath $GodotPath -ProjectPath $hostProject
if ($LASTEXITCODE -ne 0) { throw 'Fresh archive plugin did not activate in Godot' }
Write-Output "FRESH_INSTALLER_PACKAGE_OK extracted=$package host=$hostProject"
