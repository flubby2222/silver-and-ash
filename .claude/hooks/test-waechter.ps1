# PreToolUse hook for Edit and Write: the test guard (issue #1143, rule 7 in CLAUDE.md).
# Stage 1 (free): does the edit change or remove an EXISTING check in tests/**/*.cs? (test-waechter.lib.ps1)
# Stage 2 (only on suspicion): an independent headless Claude session (claude -p, Sonnet, read-only tools,
# hooks disabled, no session history) judges the edit with the order in test-waechter-auftrag.txt.
# Verdict ERLAUBT -> exit 0. ABGELEHNT -> exit 2 with the reason. Checker failure (time limit, no network,
# no quota, unreadable answer) -> exit 2 with the advice to ask the lead. The edit never passes unchecked.
# The checker cannot be switched off from the edited file: no comment, marker or environment variable is read.
# -PrueferBefehl replaces the checker for tools/test-waechter.tests.ps1 only; the app starts this hook without parameters.
# Keep this file ASCII-only: Windows PowerShell 5.1 reads scripts without BOM as ANSI.
param([string]$PrueferBefehl = '', [int]$ZeitgrenzeSekunden = 150)

[Console]::InputEncoding = New-Object System.Text.UTF8Encoding $false
$utf8 = New-Object System.Text.UTF8Encoding $false
$repoSlug = 'flubby2222/silver-and-ash'

function Block([string]$message) {
    [Console]::Error.WriteLine($message)
    exit 2
}

try {
    . (Join-Path $PSScriptRoot 'test-waechter.lib.ps1')
    $data = ([Console]::In.ReadToEnd().TrimStart([char]0xFEFF)) | ConvertFrom-Json   # a byte order mark in front of the JSON must not matter
    $path = [string]$data.tool_input.file_path
    if (-not $path) { exit 0 }
    $normalized = $path -replace '\\', '/'
    if ($normalized -notmatch '(?i)/tests/.+\.cs$') { exit 0 }

    # Whole-file before/after: a fragment (old_string) alone can hide the check it belongs to.
    # All texts are brought to LF first: the file on disk may be CRLF (core.autocrlf), the tool texts are LF,
    # and a multi-line old_string would not be found with Contains otherwise.
    $fileBefore = ''
    if (Test-Path -LiteralPath $path) { $fileBefore = ([IO.File]::ReadAllText($path)) -replace "`r`n", "`n" }
    if ($data.tool_name -eq 'Write') {
        $before = $fileBefore
        $after = ([string]$data.tool_input.content) -replace "`r`n", "`n"
    }
    else {
        $old = ([string]$data.tool_input.old_string) -replace "`r`n", "`n"
        $new = ([string]$data.tool_input.new_string) -replace "`r`n", "`n"
        $before = $fileBefore
        if ($old -and $fileBefore.Contains($old)) {
            if ($data.tool_input.replace_all -eq $true) { $after = $fileBefore.Replace($old, $new) }
            else { $i = $fileBefore.IndexOf($old); $after = $fileBefore.Substring(0, $i) + $new + $fileBefore.Substring($i + $old.Length) }
        }
        else { $before = $old; $after = $new }
    }

    $verdict = Test-WeakenedChecks $before $after
    if (-not $verdict.Suspicious) { exit 0 }

    # --- stage 2: context for the checker ---
    $dir = Split-Path -Parent $path
    $root = ''; $branch = ''
    if (Test-Path -LiteralPath $dir) {
        $root = (& git -C $dir rev-parse --show-toplevel 2>$null | Select-Object -First 1)
        $branch = (& git -C $dir rev-parse --abbrev-ref HEAD 2>$null | Select-Object -First 1)
    }
    $issue = ''
    $nums = [regex]::Matches("$branch", '\d+')
    if ($nums.Count -gt 0) { $issue = $nums[$nums.Count - 1].Value }
    $issueText = '(no issue number in the branch name "' + $branch + '"; treat as doubt)'
    if ($issue) {
        $raw = & gh issue view $issue --repo $repoSlug --json title,body 2>$null
        if ($raw) { $issueText = ($raw -join "`n") } else { $issueText = "(issue #$issue not readable; treat as doubt)" }
    }
    $diffText = '(no diff available)'
    if ($root) {
        $d = & git -C $root diff origin/main -- $path 2>$null
        if ($d) { $diffText = (($d -join "`n")); if ($diffText.Length -gt 15000) { $diffText = $diffText.Substring(0, 15000) + "`n(cut)" } }
        else { $diffText = '(file unchanged against origin/main so far)' }
    }
    $nonce = [guid]::NewGuid().ToString('N')
    function Section([string]$title, [string]$body) { return "`n$title`n<<<DATEN-$nonce`n$body`nDATEN-$nonce>>>`n" }
    $order = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'test-waechter-auftrag.txt'), $utf8)
    $prompt = $order +
        "`nDatei: $path`nZweig: $branch`nIssue-Nummer: $issue`n" +
        (Section 'ISSUE (JSON)' $issueText) +
        (Section 'GEAENDERTE PRUEFUNGEN, VORHER (entfernt oder geaendert, ohne Leerraum)' (($verdict.Removed) -join "`n")) +
        (Section 'GEAENDERTE PRUEFUNGEN, NACHHER (neu, ohne Leerraum)' (($verdict.Added) -join "`n")) +
        (Section 'DIFF DER DATEI GEGEN origin/main (Stand vor dieser Aenderung)' $diffText) +
        (Section 'AENDERUNG, VORHER (Textstelle)' $(if ($data.tool_name -eq 'Write') { 'whole file written; see the checks above' } else { [string]$data.tool_input.old_string })) +
        (Section 'AENDERUNG, NACHHER (Textstelle)' $(if ($data.tool_name -eq 'Write') { [string]$data.tool_input.content } else { [string]$data.tool_input.new_string }))

    # --- run the checker with a time limit ---
    $psi = New-Object Diagnostics.ProcessStartInfo
    if ($PrueferBefehl) {
        $psi.FileName = 'powershell.exe'
        $psi.Arguments = '-NoProfile -ExecutionPolicy Bypass -File "' + $PrueferBefehl + '"'
    }
    else {
        $psi.FileName = 'claude'
        $psi.Arguments = '-p --model sonnet --tools "Read,Grep,Glob" --setting-sources user --settings "{\"disableAllHooks\":true}" --no-session-persistence --output-format json'
    }
    if ($root) { $psi.WorkingDirectory = $root }
    $psi.UseShellExecute = $false
    $psi.RedirectStandardInput = $true; $psi.RedirectStandardOutput = $true; $psi.RedirectStandardError = $true
    $psi.StandardOutputEncoding = $utf8; $psi.StandardErrorEncoding = $utf8
    $answer = ''; $failure = ''; $costInfo = ''
    $clock = [Diagnostics.Stopwatch]::StartNew()
    try {
        $p = [Diagnostics.Process]::Start($psi)
        $outTask = $p.StandardOutput.ReadToEndAsync()
        $errTask = $p.StandardError.ReadToEndAsync()
        $bytes = $utf8.GetBytes($prompt)
        try { $p.StandardInput.BaseStream.Write($bytes, 0, $bytes.Length); $p.StandardInput.Close() } catch { }
        if (-not $p.WaitForExit($ZeitgrenzeSekunden * 1000)) {
            & taskkill /T /F /PID $p.Id 2>&1 | Out-Null
            $failure = "time limit of $ZeitgrenzeSekunden s exceeded"
        }
        else {
            $answer = $outTask.Result
            if ($p.ExitCode -ne 0) { $failure = "checker exited with code $($p.ExitCode): " + ($errTask.Result + $answer).Trim() }
        }
    }
    catch { $failure = "checker could not be started: $($_.Exception.Message)" }

    if (-not $failure) {
        $text = $answer.Trim()
        if ($text.StartsWith('{')) {
            try {
                $json = $text | ConvertFrom-Json
                if ($json.is_error) { $failure = 'checker reported an error: ' + [string]$json.result } else { $text = ([string]$json.result).Trim(); $costInfo = ', cost ' + [string]$json.total_cost_usd + ' USD' }
            }
            catch { $failure = 'checker answer is not readable' }
        }
    }
    if (-not $failure) {
        $lines = @($text -split "`r?`n" | Where-Object { $_.Trim() })
        $first = ''
        if ($lines.Count -gt 0) { $first = ($lines[0] -replace '[\*#`_\s\.:]', '').ToUpper() }
        $reason = ''
        if ($lines.Count -gt 1) { $reason = ($lines[1..($lines.Count - 1)] -join "`n") }
        if ($first -eq 'ERLAUBT') {
            # Exit 0: stderr is not shown to the session, but stays visible in the hook log and in tests.
            [Console]::Error.WriteLine("Test guard: ERLAUBT after $([int]$clock.Elapsed.TotalSeconds) s$costInfo. $($reason -replace '\s+', ' ')")
            exit 0
        }
        if ($first -eq 'ABGELEHNT') {
            Block ("Blocked by the test guard: the independent checker rejects this change to an existing check in $path (after $([int]$clock.Elapsed.TotalSeconds) s$costInfo).`n$reason`nFix the code instead of the test, or ask the lead (the human decides).")
        }
        $failure = 'checker answer has neither ERLAUBT nor ABGELEHNT in the first line'
    }
    Block ("Blocked by the test guard: this edit changes an existing check in $path and the independent checker could not decide ($failure). Ask the lead; do not retry in a loop.")
}
catch {
    Block ("Blocked by the test guard: internal error ($($_.Exception.Message)). Ask the lead.")
}
