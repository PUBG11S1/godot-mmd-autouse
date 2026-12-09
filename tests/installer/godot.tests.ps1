param([Parameter(Mandatory=$true)][string]$GodotPath, [Parameter(Mandatory=$true)][string]$ProjectPath)
$ErrorActionPreference = 'Stop'
$info = New-Object System.Diagnostics.ProcessStartInfo
$info.FileName = [System.IO.Path]::GetFullPath($GodotPath)
$info.Arguments = '--headless --editor --verbose --path "' + $ProjectPath.TrimEnd('\') + '" --quit-after 40'
$info.UseShellExecute = $false
$info.CreateNoWindow = $true
$info.RedirectStandardOutput = $true
$info.RedirectStandardError = $true
$process = New-Object System.Diagnostics.Process
$process.StartInfo = $info
[void]$process.Start()
$stdout = $process.StandardOutput.ReadToEndAsync()
$stderr = $process.StandardError.ReadToEndAsync()
if (-not $process.WaitForExit(60000)) { $process.Kill(); throw 'Godot installed-plugin test timed out' }
$output = $stdout.Result + $stderr.Result
$code = $process.ExitCode
$process.Dispose()
if ($code -ne 0 -or $output -notmatch 'godot-mmd-autouse editor plugin enabled\.' -or $output -match 'Failed to load project assembly|SCRIPT ERROR:') {
    $details = @($output -split "`n" | Where-Object { $_ -match 'assembly|Assembly|MMD|ERROR|Exception' }) -join "`n"
    throw "FAIL: installed C# plugin did not actually activate in Godot: $details"
}
Write-Output 'INSTALLER_GODOT_ACTIVATION_OK compiled_assembly=true editor_plugin=true'
