<#
.SYNOPSIS
  Misst, was das gebaute Spiel in ein Terminal schreibt und ob Strg+C dort das Spiel beendet (Issue #899, #886).

.DESCRIPTION
  Das Spiel ist eine Fensteranwendung ohne eigene Konsole. Es haengt sich nur dort an die Konsole des Aufrufers, wo es
  eine Zeile schreibt (Startfehler, --photo list, --clip list, Absturz); beim normalen Start bleibt das Terminal leer
  und Strg+C beendet das Spiel nicht. Ein Test kann keine echte Konsole oeffnen, deshalb prueft dieses Skript es am
  echten Spiel: Es startet eine eigene, versteckte PowerShell-Konsole (nichts umgeleitet), startet darin das Spiel
  mit UseShellExecute=false (es erbt diese Konsole) und liest danach den Konsolenpuffer aus.

  Faelle:
    normal       Start ohne Argumente, einige Sekunden warten, Zeilen im Puffer zaehlen, Strg+C an die Konsole
                 schicken, pruefen ob das Spiel weiterlebt, danach das Spiel (nur diesen Prozess) beenden.
                 Erwartet: 0 Zeilen, Spiel lebt. Ein Kontroll-ping in derselben Konsole zeigt, dass Strg+C ankam.
    startfehler  Start mit --give gibtesnicht (im Release ebenfalls ein Startfehler). Erwartet: Exit-Code 1, die
                 Meldung steht im Puffer.
    beide        beides nacheinander (Standard).

  Aufruf (Windows PowerShell 5.1, aus dem Repository-Ordner):
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\konsole-probe.ps1
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\konsole-probe.ps1 -Fall normal -Seconds 10

  Das Spiel muss gebaut sein (dotnet build -c Release); ohne -Exe nimmt das Skript Release, sonst Debug.
  Der Rueckgabewert des Skripts ist 0, wenn alle Erwartungen stimmen, sonst 1.
  Siehe docs/konsole-probe.md.
#>
[CmdletBinding()]
param(
    [ValidateSet('normal', 'startfehler', 'beide')]
    [string]$Fall = 'beide',

    # How long the normal start runs before Ctrl+C.
    [int]$Seconds = 8,

    # The game to measure; default: the build in this repository.
    [string]$Exe
)
. (Join-Path $PSScriptRoot 'temp-umlenken.ps1')   # temp files go to tmp\t of this worktree (#1563)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

if (-not $Exe) {
    foreach ($config in 'Release', 'Debug') {
        $candidate = Join-Path $root "src\SilverAndAsh.Game\bin\$config\net10.0\SilverAndAsh.Game.exe"
        if (Test-Path $candidate) { $Exe = $candidate; break }
    }
}
if (-not $Exe -or -not (Test-Path $Exe)) {
    Write-Error 'Das Spiel ist nicht gebaut: dotnet build -c Release (oder -Exe angeben).'
}
$Exe = (Resolve-Path $Exe).Path

# The part that runs inside the hidden console (single quotes: nothing is expanded here). ASCII only, so that
# Windows PowerShell 5.1 reads it correctly.
$inner = @'
$ErrorActionPreference = 'Stop'
Add-Type -Namespace Probe -Name Native -MemberDefinition @"
[System.Runtime.InteropServices.DllImport("kernel32.dll")]
public static extern bool GenerateConsoleCtrlEvent(uint ctrlEvent, uint processGroupId);
[System.Runtime.InteropServices.DllImport("kernel32.dll")]
public static extern bool SetConsoleCtrlHandler(System.IntPtr handler, bool add);
"@

function Get-BufferLines {
    $raw = $Host.UI.RawUI
    $size = $raw.BufferSize
    $rect = New-Object System.Management.Automation.Host.Rectangle 0, 0, ($size.Width - 1), ($size.Height - 1)
    $cells = $raw.GetBufferContents($rect)
    $lines = @()
    for ($y = 0; $y -lt $size.Height; $y++) {
        $chars = New-Object char[] $size.Width
        for ($x = 0; $x -lt $size.Width; $x++) { $chars[$x] = $cells.GetValue($y, $x).Character }
        $text = (New-Object string (, $chars)).TrimEnd()
        if ($text.Length -gt 0) { $lines += $text }
    }
    return , $lines
}

function Start-Plain([string]$file, [string]$arguments) {
    # UseShellExecute=false and nothing redirected: the child inherits this console, as from a terminal.
    $info = New-Object System.Diagnostics.ProcessStartInfo
    $info.FileName = $file
    $info.Arguments = $arguments
    $info.UseShellExecute = $false
    $info.WorkingDirectory = Split-Path -Parent $file
    return [System.Diagnostics.Process]::Start($info)
}

$out = @()
$exe = '__EXE__'
$mode = '__MODE__'
$seconds = __SECONDS__

if ($mode -eq 'normal') {
    $game = Start-Plain $exe ''
    Start-Sleep -Seconds $seconds
    $lines = Get-BufferLines
    # Control: a ping in the same console shows that the Ctrl+C below really arrives (started after the count, so it is not in it).
    $ping = Start-Plain 'ping.exe' '-n 60 127.0.0.1'
    Start-Sleep -Seconds 1
    # Ctrl+C to every process on this console; this script ignores it (set after the children exist, so they keep the default).
    [Probe.Native]::SetConsoleCtrlHandler([System.IntPtr]::Zero, $true) | Out-Null
    [Probe.Native]::GenerateConsoleCtrlEvent(0, 0) | Out-Null
    Start-Sleep -Seconds 3
    $out += 'ZEILEN=' + $lines.Count
    $out += 'KONTROLLE_PING_BEENDET=' + $ping.HasExited
    $out += 'SPIEL_LEBT=' + (-not $game.HasExited)
    if (-not $game.HasExited) { Stop-Process -Id $game.Id -Force; $game.WaitForExit() }
    if (-not $ping.HasExited) { Stop-Process -Id $ping.Id -Force }
}
else {
    $game = Start-Plain $exe '--give gibtesnicht'
    $ended = $game.WaitForExit(30000)
    Start-Sleep -Milliseconds 500
    $lines = Get-BufferLines
    $out += 'ZEILEN=' + $lines.Count
    $out += 'BEENDET=' + $ended
    if ($ended) { $out += 'EXIT=' + $game.ExitCode } else { Stop-Process -Id $game.Id -Force; $game.WaitForExit() }
    foreach ($line in $lines) { $out += 'ZEILE: ' + $line }
}

Set-Content -Path '__RESULT__' -Value $out -Encoding UTF8
'@

function Invoke-Probe([string]$mode, [string]$resultFile) {
    $script = $inner.Replace('__EXE__', $Exe.Replace("'", "''")).Replace('__MODE__', $mode).Replace('__SECONDS__', "$Seconds").Replace('__RESULT__', $resultFile)
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($script))

    # A console of its own: ShellExecute opens a new, hidden one for a console program; nothing is redirected.
    $start = New-Object System.Diagnostics.ProcessStartInfo
    $start.FileName = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $start.Arguments = "-NoProfile -NonInteractive -EncodedCommand $encoded"
    $start.UseShellExecute = $true
    $start.WindowStyle = 'Hidden'
    $host1 = [System.Diagnostics.Process]::Start($start)
    if (-not $host1.WaitForExit(120000)) {
        Stop-Process -Id $host1.Id -Force
        Write-Error "Die Messung ($mode) hat nicht rechtzeitig geendet."
    }
    if (-not (Test-Path $resultFile)) { Write-Error "Die Messung ($mode) hat kein Ergebnis geschrieben." }
    return @(Get-Content -Path $resultFile -Encoding UTF8)
}

function Get-Value([string[]]$result, [string]$key) {
    $hit = $result | Where-Object { $_ -like "$key=*" } | Select-Object -First 1
    if ($null -eq $hit) { return $null }
    return $hit.Substring($key.Length + 1)
}

$work = Join-Path ([IO.Path]::GetTempPath()) ('konsole-probe-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
$failed = $false
try {
    Write-Host "Spiel: $Exe"
    if ($Fall -in 'normal', 'beide') {
        $r = Invoke-Probe 'normal' (Join-Path $work 'normal.txt')
        $lines = Get-Value $r 'ZEILEN'; $alive = Get-Value $r 'SPIEL_LEBT'; $ping = Get-Value $r 'KONTROLLE_PING_BEENDET'
        Write-Host "Normaler Start ($Seconds s): $lines Zeilen im Puffer, Strg+C kam an: $ping, Spiel lebt danach: $alive"
        if ($lines -ne '0' -or $alive -ne 'True' -or $ping -ne 'True') { $failed = $true; Write-Host '  ABWEICHUNG: erwartet 0 Zeilen, Strg+C kam an, Spiel lebt.' }
    }
    if ($Fall -in 'startfehler', 'beide') {
        $r = Invoke-Probe 'startfehler' (Join-Path $work 'startfehler.txt')
        $exit = Get-Value $r 'EXIT'
        Write-Host "Startfehler (--give gibtesnicht): Exit $exit, $(Get-Value $r 'ZEILEN') Zeilen im Puffer"
        $r | Where-Object { $_ -like 'ZEILE: *' } | ForEach-Object { Write-Host "  $_" }
        if ($exit -ne '1' -or [int](Get-Value $r 'ZEILEN') -lt 1) { $failed = $true; Write-Host '  ABWEICHUNG: erwartet Exit 1 und die Meldung im Puffer.' }
    }
}
finally {
    Remove-Item -Recurse -Force -LiteralPath $work -ErrorAction SilentlyContinue
}
if ($failed) { exit 1 }
exit 0
