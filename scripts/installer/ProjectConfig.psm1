Set-StrictMode -Version Latest

function Get-MmdProjectConfiguration {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true)][string]$Xml)
    $settings = New-Object System.Xml.XmlReaderSettings
    $settings.DtdProcessing = [System.Xml.DtdProcessing]::Prohibit
    $settings.XmlResolver = $null
    $reader = [System.Xml.XmlReader]::Create([System.IO.StringReader]::new($Xml), $settings)
    $doc = New-Object System.Xml.XmlDocument
    $doc.PreserveWhitespace = $true
    $doc.XmlResolver = $null
    try { $doc.Load($reader) } finally { $reader.Dispose() }
    if ($doc.DocumentElement.Name -ne 'Project' -or $doc.DocumentElement.NamespaceURI) { throw 'Unsupported C# project XML.' }
    if ($doc.DocumentElement.GetAttribute('Sdk') -ne 'Godot.NET.Sdk/4.7.1') {
        throw 'This installer requires an existing Godot.NET.Sdk/4.7.1 project. It will not upgrade your SDK.'
    }
    $frameworks = @($doc.SelectNodes('/Project/PropertyGroup/TargetFramework'))
    if ($frameworks.Count -ne 1 -or $doc.SelectNodes('//TargetFrameworks').Count -gt 0 -or
        $frameworks[0].InnerText -notmatch '^net(8|9|[1-9][0-9])\.0$' -or
        $frameworks[0].HasAttribute('Condition') -or $frameworks[0].ParentNode.HasAttribute('Condition')) {
        throw 'Requires one unconditional net8.0 or newer TargetFramework (not multi-targeted).'
    }
    if ($doc.SelectNodes('//ManagePackageVersionsCentrally[text()="true"]').Count -gt 0) { throw 'Central package version management requires manual installation.' }
    foreach ($node in @($doc.SelectNodes('//PlatformTarget | //RuntimeIdentifier | //RuntimeIdentifiers'))) {
        if (($node.Name -eq 'PlatformTarget' -and $node.InnerText -notin @('AnyCPU', 'x64')) -or
            ($node.Name -ne 'PlatformTarget' -and $node.InnerText -ne 'win-x64') -or
            $node.HasAttribute('Condition') -or $node.ParentNode.HasAttribute('Condition')) {
            throw 'This plugin requires a Windows x64-compatible target. Platform settings were not changed.'
        }
    }
    # Rebuild only our own group. All other host elements stay in place.
    foreach ($node in @($doc.SelectNodes('/Project/ItemGroup[@Label="GodotMmdInstaller"]'))) { [void]$node.ParentNode.RemoveChild($node) }
    $bullet = @($doc.SelectNodes('//PackageReference[translate(@Include,"ABCDEFGHIJKLMNOPQRSTUVWXYZ","abcdefghijklmnopqrstuvwxyz")="rhubulletsharp"]'))
    if ($bullet.Count -gt 1) { throw 'Multiple RhuBulletSharp package references require manual review.' }
    foreach ($node in $bullet) {
        if (@($node.Attributes | Where-Object { $_.Name -notin @('Include','Version') }).Count -gt 0 -or
            @($node.ChildNodes | Where-Object { $_ -is [System.Xml.XmlElement] -and $_.Name -ne 'Version' }).Count -gt 0) {
            throw 'RhuBulletSharp metadata/overrides require manual review to preserve compile and runtime assets.'
        }
        $version = $node.GetAttribute('Version')
        if (-not $version -and $node.SelectSingleNode('Version')) { $version = $node.SelectSingleNode('Version').InnerText }
        if ($version -ne '1.2.5' -or $node.HasAttribute('Condition') -or $node.ParentNode.HasAttribute('Condition')) {
            throw 'Conflicting or conditional RhuBulletSharp reference. Required version: 1.2.5.'
        }
    }
    if ($doc.SelectNodes('//PackageReference[@Update="RhuBulletSharp"] | //PackageVersion[@Include="RhuBulletSharp"]').Count -gt 0) {
        throw 'Package overrides require manual installation.'
    }
    $core = @($doc.SelectNodes('//ProjectReference') | Where-Object {
        $_.GetAttribute('Include').Replace('/', '\').TrimStart('.', '\') -ieq 'src\GodotMmd.Core\GodotMmd.Core.csproj'
    })
    if ($core.Count -gt 1) { throw 'Multiple core project references require manual review.' }
    foreach ($node in $core) {
        if (@($node.Attributes | Where-Object { $_.Name -ne 'Include' }).Count -gt 0 -or
            @($node.ChildNodes | Where-Object { $_ -is [System.Xml.XmlElement] }).Count -gt 0) {
            throw 'Core project reference metadata requires manual review to preserve runtime output.'
        }
        if ($node.HasAttribute('Condition') -or $node.ParentNode.HasAttribute('Condition') -or
            $node.GetAttribute('ReferenceOutputAssembly') -eq 'false' -or $node.SelectSingleNode('ReferenceOutputAssembly[text()="false"]')) {
            throw 'Conditional or disabled core reference requires manual installation.'
        }
    }
    $implicit = @($doc.SelectNodes('/Project/PropertyGroup/ImplicitUsings'))
    if ($implicit.Count -gt 1 -or ($implicit.Count -eq 1 -and
        ($implicit[0].InnerText -notin @('true','enable') -or $implicit[0].HasAttribute('Condition') -or $implicit[0].ParentNode.HasAttribute('Condition')))) {
        throw 'Plugin requires ImplicitUsings enabled. Explicitly disabled/conditional settings are not changed.'
    }
    if ($implicit.Count -eq 0) {
        $properties = $doc.CreateElement('PropertyGroup')
        $properties.SetAttribute('Label', 'GodotMmdRequirements')
        $property = $doc.CreateElement('ImplicitUsings')
        $property.InnerText = 'enable'
        [void]$properties.AppendChild($property)
        [void]$doc.DocumentElement.AppendChild($properties)
    }
    $group = $doc.CreateElement('ItemGroup')
    $group.SetAttribute('Label', 'GodotMmdInstaller')
    foreach ($spec in @(
        @{ Name='Compile'; Attributes=@{ Remove='addons\godot_mmd\**\*.cs;src\GodotMmd.Core\**\*.cs' } },
        @{ Name='Compile'; Attributes=@{ Include='addons\godot_mmd\**\*.cs' } },
        @{ Name='None'; Attributes=@{ Remove='addons\godot_mmd\native\win-x64\libbulletc.dll' } },
        @{ Name='None'; Attributes=@{ Include='addons\godot_mmd\native\win-x64\libbulletc.dll'; CopyToOutputDirectory='PreserveNewest'; Link='libbulletc.dll' } }
    )) {
        $element = $doc.CreateElement($spec.Name)
        foreach ($key in @($spec.Attributes.Keys | Sort-Object)) { $element.SetAttribute($key, $spec.Attributes[$key]) }
        [void]$group.AppendChild($element)
    }
    if ($core.Count -eq 0) {
        $element = $doc.CreateElement('ProjectReference')
        $element.SetAttribute('Include', 'src\GodotMmd.Core\GodotMmd.Core.csproj')
        [void]$group.AppendChild($element)
    }
    if ($bullet.Count -eq 0) {
        $element = $doc.CreateElement('PackageReference')
        $element.SetAttribute('Include', 'RhuBulletSharp')
        $element.SetAttribute('Version', '1.2.5')
        [void]$group.AppendChild($element)
    }
    [void]$doc.DocumentElement.AppendChild($group)
    $stream = New-Object System.IO.MemoryStream
    $writerSettings = New-Object System.Xml.XmlWriterSettings
    $writerSettings.Encoding = New-Object System.Text.UTF8Encoding($false)
    $writerSettings.NewLineHandling = [System.Xml.NewLineHandling]::None
    $writerSettings.OmitXmlDeclaration = -not ($doc.FirstChild -is [System.Xml.XmlDeclaration])
    $writer = [System.Xml.XmlWriter]::Create($stream, $writerSettings)
    try { $doc.Save($writer); $writer.Flush(); return [System.Text.Encoding]::UTF8.GetString($stream.ToArray()) }
    finally { $writer.Dispose(); $stream.Dispose() }
}

function Get-MmdEnabledProject {
    [CmdletBinding()]
    param([Parameter(Mandatory=$true)][string]$Text, [string]$AssemblyName)
    $newline = if ($Text.Contains("`r`n")) { "`r`n" } else { "`n" }
    if ($AssemblyName) {
        if ($AssemblyName -notmatch '^[\p{L}\p{N}_][\p{L}\p{N}_. -]*$') { throw 'Unsupported assembly name; manual installation required.' }
        $dotnetSections = [regex]::Matches($Text, '(?m)^[ \t]*\[dotnet\][ \t]*(?:;[^\r\n]*)?\r?$')
        if ($dotnetSections.Count -gt 1) { throw 'Duplicate dotnet sections require manual review.' }
        if ($dotnetSections.Count -eq 0) {
            $Text = $Text.TrimEnd("`r", "`n") + $newline + $newline + '[dotnet]' + $newline + 'project/assembly_name="' + $AssemblyName + '"' + $newline
        } else {
            $dotnetStart = $dotnetSections[0].Index + $dotnetSections[0].Length
            $nextSection = [regex]::Match($Text.Substring($dotnetStart), '(?m)^[ \t]*\[[^\r\n]+\]')
            $dotnetEnd = if ($nextSection.Success) { $dotnetStart + $nextSection.Index } else { $Text.Length }
            $dotnetBody = $Text.Substring($dotnetStart, $dotnetEnd - $dotnetStart)
            $assemblyKeys = [regex]::Matches($dotnetBody, '(?m)^[ \t]*project/assembly_name[ \t]*=[ \t]*"(?<name>[^"\r\n]*)"[ \t]*(?:;[^\r\n]*)?\r?$')
            if ($assemblyKeys.Count -gt 1 -or ($assemblyKeys.Count -eq 1 -and $assemblyKeys[0].Groups['name'].Value -cne $AssemblyName)) {
                throw 'Godot assembly name conflicts with the C# project. No existing setting was changed.'
            }
            if ($assemblyKeys.Count -eq 0) {
                if ($dotnetBody -match '(?m)^[ \t]*project/assembly_name[ \t]*=') { throw 'Unrecognized Godot assembly name requires manual review.' }
                $Text = $Text.Substring(0, $dotnetEnd).TrimEnd("`r", "`n") + $newline + 'project/assembly_name="' + $AssemblyName + '"' + $newline + $newline + $Text.Substring($dotnetEnd)
            }
        }
    }
    $sectionPattern = '(?m)^[ \t]*\[editor_plugins\][ \t]*(?:;[^\r\n]*)?\r?$'
    $sections = [regex]::Matches($Text, $sectionPattern)
    if ($sections.Count -gt 1) { throw 'Duplicate editor_plugins sections require manual review.' }
    $plugin = '"res://addons/godot_mmd/plugin.cfg"'
    if ($sections.Count -eq 0) { return $Text.TrimEnd("`r", "`n") + $newline + $newline + '[editor_plugins]' + $newline + "enabled=PackedStringArray($plugin)" + $newline }
    $start = $sections[0].Index + $sections[0].Length
    $next = [regex]::Match($Text.Substring($start), '(?m)^[ \t]*\[[^\r\n]+\]')
    $end = if ($next.Success) { $start + $next.Index } else { $Text.Length }
    $body = $Text.Substring($start, $end - $start)
    if ([regex]::Matches($body, '(?m)^[ \t]*enabled[ \t]*=').Count -gt 1) { throw 'Duplicate enabled keys require manual review.' }
    $entry = [regex]::Match($body, '(?ms)^[ \t]*enabled[ \t]*=[ \t]*PackedStringArray\((?<args>.*?)\)[ \t]*(?:;[^\r\n]*)?\r?$')
    if (-not $entry.Success) {
        if ($body -match '(?m)^[ \t]*enabled[ \t]*=') { throw 'Unrecognized enabled plugin array; original settings retained.' }
        return $Text.Substring(0, $end).TrimEnd("`r", "`n") + $newline + "enabled=PackedStringArray($plugin)" + $newline + $newline + $Text.Substring($end)
    }
    $argsText = $entry.Groups['args'].Value
    if ($argsText -notmatch '^\s*(?:"(?:\\.|[^"\\])*"\s*(?:,\s*"(?:\\.|[^"\\])*"\s*)*)?$') { throw 'Malformed plugin array requires manual review.' }
    $tokens = @([regex]::Matches($argsText, '"(?:\\.|[^"\\])*"') | ForEach-Object { $_.Value })
    if ($tokens -contains $plugin) { return $Text }
    $tokens += $plugin
    $replacement = 'enabled=PackedStringArray(' + ($tokens -join ', ') + ')'
    $absolute = $start + $entry.Index
    return $Text.Substring(0, $absolute) + $replacement + $Text.Substring($absolute + $entry.Length)
}

Export-ModuleMember -Function Get-MmdProjectConfiguration, Get-MmdEnabledProject
