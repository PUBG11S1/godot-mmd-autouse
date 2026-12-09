$ErrorActionPreference = 'Stop'
$module = Join-Path $PSScriptRoot '..\..\scripts\installer\ProjectConfig.psm1'
if (-not (Test-Path -LiteralPath $module)) { throw 'FAIL: installer configuration transforms have not been implemented' }
Import-Module $module -Force
$passed = 0
$failures = New-Object 'System.Collections.Generic.List[string]'
function Check($condition, [string]$message) {
    if (-not $condition) { $failures.Add($message); Write-Host "FAIL: $message" }
}
function Reject([scriptblock]$action, [string]$message) {
    $caught = $false
    try { & $action | Out-Null } catch { $caught = $true }
    Check $caught $message
}
$plain = '<Project Sdk="Godot.NET.Sdk/4.7.1"><PropertyGroup><TargetFramework>net8.0</TargetFramework><RootNamespace>MyGame</RootNamespace></PropertyGroup><ItemGroup><PackageReference Include="Host.Package" Version="2.0.0" /></ItemGroup></Project>'
$updated = Get-MmdProjectConfiguration $plain
[xml]$doc = $updated
Check ($doc.Project.PropertyGroup.RootNamespace -eq 'MyGame') 'host namespace changed'
Check ($doc.SelectNodes('//PackageReference[@Include="Host.Package"]').Count -eq 1) 'host package lost'
Check ($doc.SelectNodes('//ProjectReference[@Include="src\GodotMmd.Core\GodotMmd.Core.csproj"]').Count -eq 1) 'missing core project reference'
Check ($doc.SelectNodes('//PackageReference[@Include="RhuBulletSharp" and @Version="1.2.5"]').Count -eq 1) 'wrong Bullet package'
Check ($doc.SelectNodes('//None[@Link="libbulletc.dll" and @CopyToOutputDirectory="PreserveNewest"]').Count -eq 1) 'native DLL not copied'
Check ($doc.SelectNodes('//Compile[@Remove="addons\godot_mmd\**\*.cs;src\GodotMmd.Core\**\*.cs"]').Count -eq 1) 'managed compilation is not deduplicated'
Check ((Get-MmdProjectConfiguration $updated) -eq $updated) 'repeat configuration is not idempotent'
$passed++

$explicit = $plain.Replace('<RootNamespace>', '<EnableDefaultCompileItems>false</EnableDefaultCompileItems><RootNamespace>')
[xml]$explicitDoc = Get-MmdProjectConfiguration $explicit
Check ($explicitDoc.SelectNodes('//Compile[@Include="addons\godot_mmd\**\*.cs"]').Count -eq 1) 'explicit compilation misses plugin source'
Check ($explicitDoc.Project.PropertyGroup.EnableDefaultCompileItems -eq 'false') 'host compile mode changed'
$existing = $plain.Replace('</ItemGroup>', '<PackageReference Include="RhuBulletSharp" Version="1.2.5" /><ProjectReference Include="src/GodotMmd.Core/GodotMmd.Core.csproj" /></ItemGroup>')
[xml]$existingDoc = Get-MmdProjectConfiguration $existing
Check ($existingDoc.SelectNodes('//PackageReference[@Include="RhuBulletSharp"]').Count -eq 1) 'existing dependency duplicated'
Check ($existingDoc.SelectNodes('//ProjectReference').Count -eq 1) 'existing project reference duplicated'
$passed++

Reject { Get-MmdProjectConfiguration $existing.Replace('Version="1.2.5"', 'Version="9.0.0"') } 'conflicting dependency accepted'
Reject { Get-MmdProjectConfiguration $existing.Replace('Version="1.2.5"', 'Version="1.2.5" VersionOverride="9.0.0"') } 'version override bypasses dependency validation'
Reject { Get-MmdProjectConfiguration $existing.Replace('Version="1.2.5"', 'Version="1.2.5" ExcludeAssets="runtime"') } 'runtime-excluded dependency accepted'
Reject { Get-MmdProjectConfiguration $existing.Replace('Include="src/GodotMmd.Core/GodotMmd.Core.csproj"', 'Include="src/GodotMmd.Core/GodotMmd.Core.csproj" Private="false"') } 'runtime-excluded core reference accepted'
Reject { Get-MmdProjectConfiguration $plain.Replace('<RootNamespace>', '<PlatformTarget>x86</PlatformTarget><RootNamespace>') } 'x86 target accepted for x64 native plugin'
Reject { Get-MmdProjectConfiguration $plain.Replace('net8.0', 'net6.0') } 'incompatible framework accepted'
Reject { Get-MmdProjectConfiguration $plain.Replace('Godot.NET.Sdk/4.7.1', 'Microsoft.NET.Sdk') } 'non-Godot project accepted'
Reject { Get-MmdProjectConfiguration $plain.Replace('<RootNamespace>', '<ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally><RootNamespace>') } 'central version management silently changed'
Reject { Get-MmdProjectConfiguration ('<!DOCTYPE Project [<!ENTITY x SYSTEM "file:///C:/Windows/win.ini">]>' + $plain) } 'DTD accepted'
Reject { Get-MmdProjectConfiguration $plain.Replace('<TargetFramework>', '<TargetFrameworks>net8.0;net9.0</TargetFrameworks><TargetFramework>') } 'ambiguous framework accepted'
$passed++

$project = "; keep this comment`r`nconfig_version=5`r`n[application]`r`nrun/main_scene=`"res://my_game.tscn`"`r`n[editor_plugins]`r`nenabled=PackedStringArray(`"res://addons/other/plugin.cfg`")`r`n[rendering]`r`nrenderer/rendering_method=`"gl_compatibility`"`r`n"
$enabled = Get-MmdEnabledProject $project
Check ($enabled.Contains('enabled=PackedStringArray("res://addons/other/plugin.cfg", "res://addons/godot_mmd/plugin.cfg")')) 'activation lost another plugin'
Check ($enabled.Contains('run/main_scene="res://my_game.tscn"')) 'activation changed main scene'
Check ($enabled.Contains('; keep this comment')) 'activation lost comments'
Check ($enabled.Contains('[rendering]')) 'activation lost another section'
Check ((Get-MmdEnabledProject $enabled) -eq $enabled) 'repeat activation is not idempotent'
$indented = $project.Replace('[editor_plugins]', '  [editor_plugins]').Replace('enabled=', '  enabled=')
$indentedResult = Get-MmdEnabledProject $indented
Check ([regex]::Matches($indentedResult, '\[editor_plugins\]').Count -eq 1 -and $indentedResult.Contains('res://addons/other/plugin.cfg')) 'indented plugin section duplicated/lost'
Check ((Get-MmdEnabledProject "config_version=5`n[application]`nconfig/name=`"Game`"`n").Contains('res://addons/godot_mmd/plugin.cfg')) 'absent plugin section not supported'
Check ((Get-MmdEnabledProject "config_version=5`n[editor_plugins]`n").Contains('res://addons/godot_mmd/plugin.cfg')) 'absent enabled key not supported'
$multi = "config_version=5`n[editor_plugins]`nenabled=PackedStringArray(`n`"res://addons/a/plugin.cfg`",`n`"res://addons/b/plugin.cfg`"`n)`n[application]`nconfig/name=`"Host`"`n"
$multiResult = Get-MmdEnabledProject $multi
Check ($multiResult.Contains('res://addons/a/plugin.cfg') -and $multiResult.Contains('res://addons/b/plugin.cfg') -and $multiResult.Contains('res://addons/godot_mmd/plugin.cfg')) 'multiline plugin list lost entries'
Reject { Get-MmdEnabledProject "[editor_plugins]`nenabled=42`n" } 'unrecognized plugin list silently replaced'
Reject { Get-MmdEnabledProject "[editor_plugins]`nenabled=PackedStringArray()`n[editor_plugins]`n" } 'duplicate plugin sections accepted'
$passed++
 
$assemblyProject = Get-MmdEnabledProject $project -AssemblyName 'Game'
Check ($assemblyProject.Contains('[dotnet]') -and $assemblyProject.Contains('project/assembly_name="Game"')) 'missing assembly name prevents Godot loading installed plugin'
Check ((Get-MmdEnabledProject $assemblyProject -AssemblyName 'Game') -eq $assemblyProject) 'assembly setup not idempotent'
Reject { Get-MmdEnabledProject ($project + "[dotnet]`nproject/assembly_name=`"DifferentAssembly`"`n") -AssemblyName 'Game' } 'mismatched Godot assembly accepted'
$passed++
if ($failures.Count) { throw "Configuration tests failed: $($failures -join ' | ')" }
Write-Output "INSTALLER_CONFIG_OK groups=$passed"
