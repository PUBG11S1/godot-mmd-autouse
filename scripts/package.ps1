$ErrorActionPreference = "Stop"
$ProjectRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
if (-not (Test-Path -LiteralPath (Join-Path $ProjectRoot 'addons\godot_mmd\native\win-x64\libbulletc.dll') -PathType Leaf)) {
    throw 'Source-only preview: prepare a legally redistributable, ABI-compatible Windows x64 libbulletc.dll before building an installer package. See README.md.'
}
$Dist = Join-Path $ProjectRoot "dist"
$StagingRoot = Join-Path $Dist (".stage-" + [Guid]::NewGuid().ToString("N"))
$Stage = Join-Path $StagingRoot "godot-mmd-0.1.4"
$Zip = Join-Path $Dist "godot-mmd-0.1.4-windows.zip"
New-Item -ItemType Directory -Force -Path $Stage | Out-Null
# Copy only distributable code and synthetic fixtures. Never collect private
# demo assets/evidence, downloaded engines, or existing build/cache directories.
foreach ($Folder in @("addons", "src", "demo", "docs", "scripts", "tests")) {
    foreach ($Item in Get-ChildItem -LiteralPath (Join-Path $ProjectRoot $Folder) -File -Recurse -Force) {
        $Relative = [System.IO.Path]::GetRelativePath($ProjectRoot, $Item.FullName)
        if ($Relative -match '(^|[\\/])(bin|obj)([\\/]|$)' -or
            $Relative -match '^docs[\\/]superpowers([\\/]|$)' -or
            $Relative -match '^demo[\\/](assets|evidence)([\\/]|$)' -or
            $Relative -match '^scripts[\\/](launch-xin.ps1|normalize-source-images.gd)$') { continue }
        $Target = Join-Path $Stage $Relative
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Target) | Out-Null
        Copy-Item -LiteralPath $Item.FullName -Destination $Target
    }
}
foreach ($File in @("README.md", "LICENSE", "GodotMmd.csproj", "NuGet.Config", ".gitignore")) {
    Copy-Item -LiteralPath (Join-Path $ProjectRoot $File) -Destination $Stage
}
$InstallerEntry = @(Get-ChildItem -LiteralPath $ProjectRoot -Filter '*MMD.cmd' -File)
if ($InstallerEntry.Count -ne 1) { throw 'Installer CMD entry is missing or ambiguous.' }
Copy-Item -LiteralPath $InstallerEntry[0].FullName -Destination $Stage
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "package-project.godot") -Destination (Join-Path $Stage "project.godot")
Compress-Archive -LiteralPath $Stage -DestinationPath $Zip -Force
Write-Host "GODOT_MMD_PACKAGE_OK $Zip"
Write-Host "Private Xin/IRIS assets excluded. Fresh staging copy retained at $Stage"

