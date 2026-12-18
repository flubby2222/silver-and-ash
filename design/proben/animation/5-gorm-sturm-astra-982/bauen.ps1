$ErrorActionPreference = 'Stop'
$work = [IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot '_arbeit')).FullName
$info = [Diagnostics.ProcessStartInfo]::new('D:\Program Files\Blender Foundation\Blender 5.3\blender.exe')
$info.UseShellExecute = $false
$info.CreateNoWindow = $true
$info.WorkingDirectory = $work
$info.Environment['TEMP'] = $work
$info.Environment['TMP'] = $work
$info.Arguments = '-b --factory-startup -noaudio --python-exit-code 1 --python "' + $PSScriptRoot + '\sturm.py"'
$info.Arguments += " -- " + ($args -join " ")
$info.RedirectStandardOutput = $true
$info.RedirectStandardError = $true
$proc = [Diagnostics.Process]::Start($info)
$errlog = $proc.StandardError.ReadToEndAsync()
$proc.StandardOutput.ReadToEnd() | Set-Content "$work/blender.log"
$proc.WaitForExit()
$errlog.Result
if ($proc.ExitCode) { throw "Blender: $($proc.ExitCode)" }
if (!$args.Count) { & "$PSScriptRoot\ausgabe.ps1" }
