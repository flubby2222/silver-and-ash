# Test for tools/platte-pruefen.ps1, the hook .claude/hooks/platte-check.ps1 (issue #1596) and the redirection of
# TEMP, tools/temp-umlenken.* (issue #1563). The free space is pretended (-FreiGB), no drive is filled; the temp folder
# that gets measured is an invented one below <worktree>\tmp\t.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\platte-pruefen.tests.ps1
# Exit 0 = all cases pass. Keep this file ASCII-only.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'temp-umlenken.ps1')
$repo = Split-Path -Parent $PSScriptRoot
$tool = Join-Path $PSScriptRoot 'platte-pruefen.ps1'
$hook = Join-Path $repo '.claude\hooks\platte-check.ps1'
$work = Join-Path $env:TEMP ('platte-test-' + [guid]::NewGuid().ToString('N'))
$fakeTemp = Join-Path $work 'temp'
$failed = 0

function Check([string]$name, [bool]$ok) {
    if ($ok) { "ok   $name" } else { "FAIL $name"; $script:failed++ }
}
function New-Bytes([string]$path, [int]$bytes) {
    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $path))
    [IO.File]::WriteAllBytes($path, (New-Object byte[] $bytes))
}

# A child process writes its error text to stderr; in PowerShell 5.1 that must not end this script.
function Invoke-Child([string[]]$arguments, [string]$stdin) {
    $info = New-Object Diagnostics.ProcessStartInfo 'powershell'
    $info.Arguments = ($arguments | ForEach-Object { '"' + $_ + '"' }) -join ' '
    $info.UseShellExecute = $false; $info.CreateNoWindow = $true
    $info.RedirectStandardInput = $true; $info.RedirectStandardOutput = $true; $info.RedirectStandardError = $true
    $info.StandardOutputEncoding = $info.StandardErrorEncoding = New-Object Text.UTF8Encoding $false
    $process = [Diagnostics.Process]::Start($info)
    if ($stdin) {
        $bytes = (New-Object Text.UTF8Encoding $false).GetBytes($stdin)
        $process.StandardInput.BaseStream.Write($bytes, 0, $bytes.Length)
    }
    $process.StandardInput.Close()
    $errorText = $process.StandardError.ReadToEndAsync()
    $out = $process.StandardOutput.ReadToEnd()
    if (-not $process.WaitForExit(120000)) { $process.Kill(); throw 'child process ran longer than 120 s' }
    return @{ Code = $process.ExitCode; Out = $out; Err = $errorText.Result }
}
function Invoke-Tool([string[]]$arguments) {
    Invoke-Child (@('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $tool, '-TempPfad', $fakeTemp) + $arguments) ''
}
function Invoke-Hook([string]$toolName, [string]$command, [string]$free, [string[]]$more = @()) {
    $json = @{ hook_event_name = 'PreToolUse'; tool_name = $toolName; tool_input = @{ command = $command } } |
        ConvertTo-Json -Depth 4 -Compress
    $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $hook, '-TempPfad', $fakeTemp)
    if ($free) { $arguments += @('-FreiGB', $free) }
    Invoke-Child ($arguments + $more) $json
}

try {
    New-Bytes "$fakeTemp\claude\a\b\output.txt" 3145728
    New-Bytes "$fakeTemp\tmp.Ab12Cd34Ef\original" 2097152
    New-Bytes "$fakeTemp\Microsoft.NET.Workload_1_20261201_000000_1.log" 1048576
    New-Bytes "$fakeTemp\foreign-program\big.bin" 4194304

    # --- the tool -----------------------------------------------------------------
    $r = Invoke-Tool @('-FreiGB', '50')
    Check 'tool: 50 GB free is enough (exit 0)' ($r.Code -eq 0 -and $r.Out -match 'genug')
    Check 'tool: names the sessions, mktemp folders and workload logs' `
        ($r.Out -match 'Temp\\claude' -and $r.Out -match 'mktemp' -and $r.Out -match 'Workload')
    Check 'tool: largest first' ($r.Out.IndexOf('Temp\claude') -lt $r.Out.IndexOf('mktemp') -and
        $r.Out.IndexOf('mktemp') -lt $r.Out.IndexOf('Workload'))
    Check 'tool: never names a foreign folder' ($r.Out -notmatch 'foreign')
    Check 'tool: -Anzahl 1 names only the largest' ((Invoke-Tool @('-FreiGB', '50', '-Anzahl', '1')).Out -notmatch 'mktemp')
    Check 'tool: 15 GB free is tight (exit 1)' ((Invoke-Tool @('-FreiGB', '15')).Code -eq 1)
    Check 'tool: exactly 20 GB is enough' ((Invoke-Tool @('-FreiGB', '20')).Code -eq 0)
    Check 'tool: exactly 10 GB is still only tight' ((Invoke-Tool @('-FreiGB', '10')).Code -eq 1)
    $r = Invoke-Tool @('-FreiGB', '9.9')
    Check 'tool: below 10 GB is too little (exit 2) and points to the page' `
        ($r.Code -eq 2 -and $r.Out -match 'docs/platte-c\.md')
    Check 'tool: own limits' ((Invoke-Tool @('-FreiGB', '50', '-WarnungGB', '100')).Code -eq 1 -and
        (Invoke-Tool @('-FreiGB', '50', '-WarnungGB', '100', '-SperreGB', '60')).Code -eq 2)
    Check 'tool: drive that cannot be measured (exit 3)' ((Invoke-Tool @('-Laufwerk', '?')).Code -eq 3)
    $r = Invoke-Tool @()
    Check 'tool: measures the real drive C:' ($r.Code -le 2 -and $r.Out -match 'Platte C: [\d.,]+ GB frei')
    $r = Invoke-Tool @('-FreiGB', '50', '-ZeitbudgetSekunden', '0')
    Check 'tool: says when the time limit cut the measuring' ($r.Out -match 'nicht zu Ende gemessen')

    # The folders of the sessions: size, newest write time deep inside, nothing removed.
    New-Bytes "$fakeTemp\claude\projekt\alt-sitzung\scratchpad\bild.png" 5242880
    New-Bytes "$fakeTemp\claude\projekt\neu-sitzung\tasks\b1.output" 1048576
    $old = (Get-Date).AddDays(-9)
    foreach ($path in 'alt-sitzung\scratchpad\bild.png', 'alt-sitzung\scratchpad', 'alt-sitzung') {
        (Get-Item -LiteralPath "$fakeTemp\claude\projekt\$path").LastWriteTime = $old
    }
    $r = Invoke-Tool @('-FreiGB', '50', '-Sitzungen')
    Check 'sessions: lists them, largest first' ($r.Code -eq 0 -and $r.Out -match 'alt-sitzung' -and
        $r.Out.IndexOf('alt-sitzung') -lt $r.Out.IndexOf('neu-sitzung'))
    Check 'sessions: size and newest write time' ($r.Out -match "5 MB  zuletzt $($old.ToString('yyyy-MM-dd'))[^\n]*alt-sitzung" -and
        $r.Out -match "1 MB  zuletzt $((Get-Date).ToString('yyyy-MM-dd'))[^\n]*neu-sitzung")
    Check 'sessions: -Anzahl limits the list' ((Invoke-Tool @('-FreiGB', '50', '-Sitzungen', '-Anzahl', '1')).Out -notmatch 'neu-sitzung')
    Check 'sessions: nothing removed' ((Test-Path "$fakeTemp\claude\projekt\alt-sitzung\scratchpad\bild.png") -and
        (Test-Path "$fakeTemp\claude\projekt\neu-sitzung\tasks\b1.output"))

    # The drive of the project (issue #1703). X: and Y: need not exist: the free space is pretended.
    $r = Invoke-Tool @('-FreiGB', '50', '-ProjektLaufwerk', 'X', '-ProjektFreiGB', '49.9')
    Check 'project drive: below 50 GB warns (exit 1) and names the list of working copies' ($r.Code -eq 1 -and
        $r.Out -match 'Platte X: \(Laufwerk des Projekts\): 49[.,]9 GB frei' -and $r.Out -match 'arbeitskopien\.py' -and
        $r.Out -notmatch 'docs/platte-c\.md')
    $r = Invoke-Tool @('-FreiGB', '50', '-ProjektLaufwerk', 'X', '-ProjektFreiGB', '50')
    Check 'project drive: exactly 50 GB is enough' ($r.Code -eq 0 -and $r.Out -match 'Platte X:' -and
        $r.Out -notmatch 'arbeitskopien')
    Check 'project drive: never locks on its own' ((Invoke-Tool @('-FreiGB', '50', '-ProjektLaufwerk', 'X',
                '-ProjektFreiGB', '1')).Code -eq 1)
    Check 'project drive: the lock of C: stays' ((Invoke-Tool @('-FreiGB', '5', '-ProjektLaufwerk', 'X',
                '-ProjektFreiGB', '1')).Code -eq 2)
    $r = Invoke-Tool @('-FreiGB', '50', '-ProjektLaufwerk', 'c', '-ProjektFreiGB', '1')
    Check 'project drive: no second line when the project lies on the checked drive' ($r.Code -eq 0 -and
        $r.Out -notmatch 'Laufwerk des Projekts')
    Check 'project drive: a pretended call looks at one drive only' ((Invoke-Tool @('-FreiGB', '50')).Out -notmatch
        'Laufwerk des Projekts')
    $projectDrive = $PSScriptRoot.Substring(0, 1).ToUpperInvariant()
    if ($projectDrive -ne 'C') {
        Check 'project drive: a plain call measures the drive of the project too' ((Invoke-Tool @()).Out -match
            "Platte ${projectDrive}: \(Laufwerk des Projekts\): [\d.,]+ GB frei")
    }

    # --- the hook: what counts as heavy ------------------------------------------
    $heavy = @(
        @('Bash', 'dotnet build'),
        @('Bash', 'UseSharedCompilation=false nice -n 10 dotnet test tests/X -m:2 -- xUnit.MaxParallelThreads=2'),
        @('Bash', 'cd /d/Game && export TEMP="D:\x"; timeout -s INT 600 dotnet run --project tools/SilverAndAsh.BotRun'),
        @('PowerShell', 'dotnet publish src/SilverAndAsh.Game -c Release'),
        @('PowerShell', '& "C:\Program Files\Blender Foundation\Blender 4.5\blender.exe" --background --python x.py'),
        @('PowerShell', '& $blender -b -P x.py'),
        @('Bash', 'nice -n 10 ffmpeg -i a.png b.mp4'),
        @('Bash', 'git worktree add ../x main'),
        @('Bash', 'git -C /d/Game worktree add --detach tmp/x'),
        @('PowerShell', 'git clone --depth 1 https://example.invalid/r.git tmp\r'),
        @('Bash', 'tools/gegenprobe.sh a.cs x y Z'),
        @('Bash', 'echo start && bash tools/gegenprobe.sh a.cs x y Z'),
        @('PowerShell', 'powershell -NoProfile -ExecutionPolicy Bypass -File tools\stryker.ps1 -Geaendert'),
        @('Bash', 'python tools/crap-report.py --keep'),
        @('Bash', 'bash -c "cd x && dotnet build"'),
        @('Bash', 'out=$(dotnet test 2>&1 | tail -5)'),
        @('PowerShell', '$o = dotnet build; $o'),
        @('PowerShell', 'Start-Process -FilePath blender -ArgumentList "-b" -Wait'),
        @('Bash', "for i in 1 2; do`n  dotnet build`ndone"),
        @('Bash', "bash <<'EOF'`ndotnet build`nEOF"),
        @('Monitor', 'dotnet test'),
        # command substitution, also inside double quotes; backticks; nested
        @('Bash', 'out="$(dotnet test 2>&1 | tail -5)"'),
        @('Bash', 'echo "result: $(cd "a b" && echo "$(dotnet build)")"'),
        @('Bash', 'x=`dotnet test`'),
        @('Bash', 'echo "built: `dotnet build`"'),
        @('PowerShell', 'Write-Host "done: $(dotnet test)"'),
        @('PowerShell', "Write-Host @`"`n`$(dotnet build)`n`"@"),
        # groups and blocks
        @('Bash', '(cd x && dotnet build)'),
        @('Bash', '{ dotnet build; } 2>&1 | tail -3'),
        @('Bash', 'case $1 in a) dotnet build ;; esac'),
        @('PowerShell', '& { dotnet build }'),
        @('PowerShell', 'if ($true) { dotnet test }'),
        @('PowerShell', 'Invoke-Command -ScriptBlock {ffmpeg -i a.png b.mp4}'),
        @('PowerShell', '$x = @(dotnet build)'),
        # the call operator and shells handed a command
        @('PowerShell', '& dotnet build'),
        @('PowerShell', '& "dotnet" test'),
        @('PowerShell', '& $env:ComSpec /c dotnet build'),
        @('PowerShell', 'powershell -NoProfile "dotnet build"'),
        @('PowerShell', 'cmd /c "cd x && dotnet build"'),
        @('Bash', 'bash -c ''out="$(dotnet test)"; echo "$out"'''),
        @('Bash', 'eval "dotnet build"'),
        # Start-Process
        @('PowerShell', 'Start-Process dotnet -ArgumentList ''build'',''-c'',''Release'''),
        @('PowerShell', 'Start-Process dotnet -ArgumentList ''test'', ''tests/X'' -Wait -NoNewWindow'),
        @('PowerShell', 'Start-Process dotnet -ArgumentList @(''build'', ''-c'', ''Release'')'),
        @('PowerShell', 'Start-Process -ArgumentList "build -c Release" -FilePath dotnet'),
        @('PowerShell', 'Start-Process git -ArgumentList ''worktree'',''add'',''x'''),
        @('PowerShell', 'Start-Process dotnet build'),
        # words in front of the program
        @('Bash', 'env -u X dotnet build'),
        @('Bash', '2>/dev/null dotnet build'),
        @('Bash', '> out.txt dotnet test'),
        @('Bash', 'find . -name "*.csproj" -exec dotnet build {} \;'),
        # our tools that start Blender
        @('PowerShell', 'powershell -NoProfile -File tools\models\figur_pruefen.ps1 -Modell a.glb'),
        @('Bash', 'tools/models/gegenstaende_bauen.sh tmp/x'),
        @('Bash', 'bash tools/steam/vorschau.sh tmp/x')
    )
    foreach ($case in $heavy) {
        $r = Invoke-Hook $case[0] $case[1] '5'
        Check "hook locked: blocks [$($case[0])] $($case[1] -replace "`n", ' ')" ($r.Code -eq 2 -and $r.Err -match 'Angehalten')
    }

    $free = @(
        @('Bash', 'git status'),
        @('Bash', 'git commit -m "fix: dotnet test laeuft wieder; ffmpeg auch"'),
        @('Bash', "git commit -F - <<'EOF'`ndotnet build`ngit clone`nEOF"),
        @('PowerShell', "git commit -m @'`ndotnet build`n'@"),
        @('Bash', 'git push origin HEAD'),
        @('Bash', 'git worktree remove tmp/x'),
        @('Bash', 'git worktree list'),
        @('Bash', 'grep -rn "dotnet build" docs | head'),
        @('Bash', 'cat tools/gegenprobe.sh'),
        @('Bash', 'ls tmp; rm -rf tmp/bau # dotnet build folders'),
        @('Bash', 'dotnet build-server shutdown'),
        @('Bash', 'dotnet --version'),
        @('Bash', 'tools/gegenprobe.sh --help'),
        @('PowerShell', 'powershell -NoProfile -File tools\leere-temp-ordner.ps1 -Loeschen'),
        @('PowerShell', 'powershell -NoProfile -File tools\platte-pruefen.ps1'),
        @('PowerShell', 'Remove-Item -Recurse -Force tmp\bau'),
        @('Bash', 'gh issue comment 1 --body "Bitte dotnet build ausfuehren"'),
        # asking about a program, help, reading a script
        @('Bash', 'command -v ffmpeg'),
        @('Bash', 'ffmpeg -h'),
        @('Bash', 'sh -n tools/gegenprobe.sh'),
        @('PowerShell', 'Get-Command ffmpeg'),
        # text that only mentions a command
        @('Bash', "bash tools/hook-proben.sh && git commit -F - <<'EOF'`ndotnet build geht wieder`nffmpeg auch`nEOF"),
        @('Bash', "git commit -m `"`$(cat <<'EOF'`ndotnet build (neu)`nEOF`n)`""),
        @('Bash', 'git commit -m "fix: \`dotnet build\` geht"'),
        @('Bash', 'git commit -m ''fix: $(dotnet build)'''),
        @('PowerShell', 'git commit -m "fix: `dotnet build`"'),
        @('PowerShell', "git commit -m @'`n`$(dotnet build)`n'@"),
        @('Bash', 'echo $(date) dotnet build'),
        @('Bash', 'echo "$(date)" ffmpeg'),
        @('Bash', 'echo ok > blender.txt'),
        @('Bash', 'git log --format="%h (%an)" | grep -i blender'),
        @('PowerShell', 'Start-Process notepad -ArgumentList ''docs/ffmpeg.md''')
    )
    foreach ($case in $free) {
        $r = Invoke-Hook $case[0] $case[1] '5'
        Check "hook locked: lets through [$($case[0])] $($case[1] -replace "`n", ' ')" `
            ($r.Code -eq 0 -and $r.Out -eq '' -and $r.Err -eq '')
    }

    # --- the hook: levels ---------------------------------------------------------
    $r = Invoke-Hook 'Bash' 'dotnet build' '5'
    Check 'hook locked: message names causes, clean-up and the page' ($r.Err -match 'Temp\\claude|mktemp' -and
        $r.Err -match 'leere-temp-ordner\.ps1' -and $r.Err -match 'docs/platte-c\.md' -and $r.Err -notmatch 'foreign')
    Check 'hook locked: message shows how to look at Temp\claude and suggests, not deletes' (
        $r.Err -match 'platte-pruefen\.ps1 -Sitzungen' -and $r.Err -match 'Menschen' -and $r.Err -notmatch 'rmdir|Remove-Item')
    foreach ($name in 'Agent', 'Task', 'Workflow') {
        Check "hook locked: blocks the start of an agent ($name)" ((Invoke-Hook $name '' '5').Code -eq 2)
    }
    $r = Invoke-Hook 'Read' 'dotnet build' '5'
    Check 'hook locked: other tools are not looked at' ($r.Code -eq 0 -and $r.Out -eq '')

    $r = Invoke-Hook 'Bash' 'dotnet build' '15'
    Check 'hook warning: lets through and reports it' ($r.Code -eq 0 -and $r.Out -match '"additionalContext"' -and
        $r.Out -match 'wird knapp' -and $r.Out -match 'Workload')
    $r = Invoke-Hook 'Agent' '' '15'
    Check 'hook warning: agent starts, with a report' ($r.Code -eq 0 -and $r.Out -match 'wird knapp')
    $r = Invoke-Hook 'Bash' 'git status' '15'
    Check 'hook warning: light command stays silent' ($r.Code -eq 0 -and $r.Out -eq '')
    $r = Invoke-Hook 'Bash' 'dotnet build' '50'
    Check 'hook enough: silent' ($r.Code -eq 0 -and $r.Out -eq '' -and $r.Err -eq '')
    $r = Invoke-Hook 'Bash' 'dotnet build' '' @('-Laufwerk', '?')
    Check 'hook not measurable: reports and lets through' ($r.Code -eq 0 -and $r.Out -match 'nicht messbar')
    $r = Invoke-Child @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $hook) 'not json'
    Check 'hook broken input: reports and lets through' ($r.Code -eq 0 -and $r.Out -match 'fehlgeschlagen')

    # --- the hook: the drive of the project (issue #1703) ------------------------
    $tight = @('-ProjektLaufwerk', 'X', '-ProjektFreiGB', '5')
    $r = Invoke-Hook 'Bash' 'dotnet build' '50' $tight
    Check 'hook project drive tight: lets through and reports it' ($r.Code -eq 0 -and
        $r.Out -match 'Laufwerk des Projekts' -and $r.Out -match 'arbeitskopien\.py')
    $r = Invoke-Hook 'Agent' '' '50' $tight
    Check 'hook project drive tight: reported at the start of an agent' ($r.Code -eq 0 -and
        $r.Out -match 'Laufwerk des Projekts')
    $r = Invoke-Hook 'Bash' 'git status' '50' $tight
    Check 'hook project drive tight: light command stays silent' ($r.Code -eq 0 -and $r.Out -eq '')
    $r = Invoke-Hook 'Bash' 'dotnet build' '50' @('-ProjektLaufwerk', 'X', '-ProjektFreiGB', '50')
    Check 'hook project drive enough: silent' ($r.Code -eq 0 -and $r.Out -eq '' -and $r.Err -eq '')
    $r = Invoke-Hook 'Bash' 'dotnet build' '15' $tight
    Check 'hook both tight: one note names both' ($r.Code -eq 0 -and $r.Out -match 'wird knapp' -and
        $r.Out -match 'Laufwerk des Projekts')
    $r = Invoke-Hook 'Bash' 'dotnet build' '5' $tight
    Check 'hook lock: the message names the drive of the project too' ($r.Code -eq 2 -and
        $r.Err -match 'Laufwerk des Projekts')

    # --- registered ---------------------------------------------------------------
    $settings = [IO.File]::ReadAllText((Join-Path $repo '.claude\settings.json')) | ConvertFrom-Json
    $entry = @($settings.hooks.PreToolUse | Where-Object { ($_.hooks.command -join ' ') -match 'platte-check\.ps1' })
    Check 'settings: the hook is registered for shells and agent starts' ($entry.Count -eq 1 -and
        'Bash' -match "^($($entry[0].matcher))$" -and 'PowerShell' -match "^($($entry[0].matcher))$" -and
        'Agent' -match "^($($entry[0].matcher))$")
    Check 'settings: the session start redirects TEMP' `
        (($settings.hooks.SessionStart.hooks.command -join ' ') -match 'temp-umlenken\.sh.*--sitzungsstart')

    # --- TEMP redirection (issue #1563) -------------------------------------------
    $want = Join-Path $repo 'tmp\t'
    Check 'ps1: TEMP, TMP and TMPDIR point to tmp\t of the worktree' `
        ($env:TEMP -eq $want -and $env:TMP -eq $want -and $env:TMPDIR -eq $want)
    Check 'ps1: no build server is left running' ($env:UseSharedCompilation -eq 'false' -and
        $env:MSBUILDDISABLENODEREUSE -eq '1' -and $env:DOTNET_CLI_USE_MSBUILD_SERVER -eq '0')
    [void][IO.Directory]::CreateDirectory((Join-Path $work 'plain'))
    Push-Location -LiteralPath (Join-Path $work 'plain')
    try { $inside = & git rev-parse --is-inside-work-tree 2>$null } catch { $inside = $null } finally { Pop-Location }
    Check 'ps1: a folder in tmp\t is not inside our repository' (-not $inside)
    Check 'ps1: tmp\t ignores itself' ([IO.File]::ReadAllText((Join-Path $want '.gitignore')).Trim() -eq '*')
    # Git Bash of the Git that is in use, not the bash of WSL that may come first in PATH.
    $gitRoot = [IO.Path]::GetFullPath((& git --exec-path))
    while ($gitRoot -and -not (Test-Path -LiteralPath (Join-Path $gitRoot 'bin\bash.exe'))) {
        $gitRoot = Split-Path -Parent $gitRoot
    }
    $bash = Join-Path $gitRoot 'bin\bash.exe'
    $envFile = (Join-Path $work 'envfile') -replace '\\', '/'
    $posix = $repo -replace '\\', '/'
    $outside = $work -replace '\\', '/'
    # A second worktree (only .git and the script) to see that each folder gets its own tmp/t.
    $other = Join-Path $work 'other'
    New-Bytes "$other\.git" 0
    [void][IO.Directory]::CreateDirectory("$other\tools")
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'temp-umlenken.sh') -Destination "$other\tools"
    $script = @"
export CLAUDE_ENV_FILE='$envFile'
bash '$posix/tools/temp-umlenken.sh' --sitzungsstart || echo setup-failed
cd '$posix/docs' && . "`$CLAUDE_ENV_FILE" && echo "here=`$TEMP|`$TMP"
cd '$($other -replace '\\', '/')' && . "`$CLAUDE_ENV_FILE" && echo "other=`$TEMP"
cd / && . "`$CLAUDE_ENV_FILE" && echo "outside=`$TEMP"
echo "made=`$(mktemp -d)"
"@
    [IO.File]::WriteAllText((Join-Path $work 'session.sh'), ($script -replace "`r", ''))
    $out = (& $bash "$outside/session.sh" | Out-String)
    Check 'sh: session line redirects to the worktree of the current folder' `
        ($out -match [regex]::Escape("here=$want|$want"))
    Check 'sh: another worktree gets its own tmp/t' ($out -match [regex]::Escape("other=$other\tmp\t"))
    Check 'sh: outside a worktree the project folder is used' ($out -match [regex]::Escape("outside=$want"))
    Check 'sh: mktemp follows' ($out -match 'made=\S*/tmp/t/tmp\.')
    if ($out -match 'made=(\S+)') { $made = $Matches[1]; & $bash -c "rmdir '$made'" }
} finally {
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
if ($failed -gt 0) { "$failed case(s) failed"; exit 1 }
'all cases pass'
exit 0
