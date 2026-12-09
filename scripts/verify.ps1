param(
    [Parameter(Mandatory = $true)]
    [string]$GodotPath,
    [switch]$IncludePrivateDemo
)

$ErrorActionPreference = "Stop"
$ProjectRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
if (-not (Test-Path -LiteralPath (Join-Path $ProjectRoot 'addons\godot_mmd\native\win-x64\libbulletc.dll') -PathType Leaf)) {
    throw 'Source-only preview: full runtime/installer verification requires a compatible native DLL. Core and installer configuration tests can run separately; see README.md.'
}
$DotnetHome = Join-Path $ProjectRoot ".dotnet"
$NugetPackages = Join-Path $ProjectRoot ".nuget\packages"
$TestAppData = Join-Path $ProjectRoot ".appdata"
$GodotAppData = Join-Path $ProjectRoot ".godot_user\appdata"
$GodotLocalAppData = Join-Path $ProjectRoot ".godot_user\localappdata"

if (-not (Test-Path -LiteralPath $GodotPath -PathType Leaf)) {
    throw "Godot executable not found: $GodotPath"
}

$env:DOTNET_CLI_HOME = $DotnetHome
$env:NUGET_PACKAGES = $NugetPackages
$env:APPDATA = $TestAppData

foreach ($InstallerTest in @('config.tests.ps1', 'install.tests.ps1')) {
    $InstallerArgs = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $ProjectRoot "tests\installer\$InstallerTest"))
    if ($InstallerTest -eq 'install.tests.ps1') { $InstallerArgs += '-TestLauncher' }
    & powershell.exe @InstallerArgs
    if ($LASTEXITCODE -ne 0) { throw "Installer tests failed: $InstallerTest" }
}

dotnet run --project (Join-Path $ProjectRoot "tests\GodotMmd.Core.Tests\GodotMmd.Core.Tests.csproj") --no-restore
if ($LASTEXITCODE -ne 0) { throw "Core tests failed." }
dotnet build (Join-Path $ProjectRoot "GodotMmd.csproj") --no-restore
if ($LASTEXITCODE -ne 0) { throw "Godot C# build failed." }
dotnet run --project (Join-Path $ProjectRoot "tests\GodotMmd.Core.Tests\GodotMmd.Core.Tests.csproj") --no-restore -- --write-smoke-fixtures (Join-Path $ProjectRoot "tests\fixtures")
if ($LASTEXITCODE -ne 0) { throw "Fixture generation failed." }

$env:APPDATA = $GodotAppData
$env:LOCALAPPDATA = $GodotLocalAppData
& $GodotPath --headless --path $ProjectRoot --import --quit-after 10
if ($LASTEXITCODE -ne 0) { throw "Godot import failed." }
foreach ($Smoke in @("core_nodes_smoke.gd", "import_smoke.gd", "runtime_smoke.gd", "demo_smoke.gd", "physics_spring.gd", "physics_damping.gd", "physics_collision.gd", "physics_rotation.gd", "physics_mode2.gd", "bullet_collision_filter.gd", "bullet_bone_order.gd", "bullet_render_readonly.gd", "bullet_reset_snapshot.gd", "bullet_transport_timeline.gd")) {
    & $GodotPath --headless --path $ProjectRoot --script "res://tests/smoke/$Smoke"
    if ($LASTEXITCODE -ne 0) { throw "Godot smoke test failed: $Smoke" }
}
& $GodotPath --headless --path $ProjectRoot --script "res://tests/smoke/physics_collision.gd" -- --allow
if ($LASTEXITCODE -ne 0) { throw "Collision positive control failed." }
& $GodotPath --headless --path $ProjectRoot --script "res://tests/smoke/bullet_collision_filter.gd" -- --exclude
if ($LASTEXITCODE -ne 0) { throw "Bullet collision exclusion control failed." }
if ($IncludePrivateDemo) {
    & $GodotPath --headless --path $ProjectRoot --script "res://tests/smoke/xin_profile.gd"
    if ($LASTEXITCODE -ne 0) { throw "Private model profile failed." }
    & $GodotPath --headless --path $ProjectRoot --script "res://tests/smoke/xin_seek_cache.gd"
    if ($LASTEXITCODE -ne 0) { throw "Private seek cache failed." }
    & $GodotPath --headless --path $ProjectRoot --max-fps 60 --script "res://tests/smoke/xin_static_physics.gd" -- --resample --profile --assert-quality
    if ($LASTEXITCODE -ne 0) { throw "Private stationary physics quality failed." }
    foreach ($Smoke in @("xin_playback.gd", "xin_lifecycle.gd")) {
        & $GodotPath --headless --path $ProjectRoot --max-fps 60 --script "res://tests/smoke/$Smoke"
        if ($LASTEXITCODE -ne 0) { throw "Private Xin demo failed: $Smoke" }
    }
}

Write-Host "GODOT_MMD_VERIFY_OK"

