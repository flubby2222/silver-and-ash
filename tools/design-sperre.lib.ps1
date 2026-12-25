# Shared by tools/design-sperre.ps1 (the gate), .claude/hooks/design-abnahme.ps1 (writes the approvals) and
# tools/pr-nachziehen.ps1 (carries the status 'design' over). Issue #1658.
# What counts as design, the fingerprint of a pull request's own design changes, and the approvals of the human.
# Order of the human, 2026-12-25: everything that is design comes to him before it reaches main.
# Test: tools/design-sperre.tests.ps1. Keep this file ASCII-only.
. (Join-Path $PSScriptRoot 'pr-nachziehen.lib.ps1')

# Seen or heard in the game, whatever the change: everything under assets/ except these files.
$DesignAssetExceptions = @('assets/HERKUNFT.md', 'assets/models/models.sha256', 'assets/balance.json')
# Code that draws or sounds. Alone it may pass with a review status that starts with 'unsichtbar:'.
$DesignCode = '^(src/SilverAndAsh\.Game/(Rendering/|Audio/|ScreenPainter\.cs$|WorldPainter\.cs$)|src/SilverAndAsh\.Core/Presentation/)'

# 'asset', 'code' or '' (no design). Another spelling of a design path (Assets/) is design, of an exception it is not.
function Get-DesignKind([string]$path) {
    if ($path -match '^assets/') { if ($DesignAssetExceptions -ccontains $path) { return '' }; return 'asset' }
    if ($path -match $DesignCode) { return 'code' }
    return ''
}

function Get-DesignChanges {
    <#
    The design files a pull request itself changes: the diff from the merge base of $Base and $Head to $Head.
    Returns Files (Path, Kind) and Fingerprint, or $null if anything cannot be read. The fingerprint has one entry per
    file: for a binary file the blob id, for a text file its added and removed lines without the lines around them.
    So merging main in leaves it as it is, and every own change to a design file alters it. Needs both commits locally.
    #>
    param([string]$Base, [string]$Head, [string]$Repository = '.')
    $root = Get-RepositoryRoot $Repository
    if (-not $root) { return $null }
    Push-Location -LiteralPath $root
    $raw = [IO.Path]::GetTempFileName()
    $stat = [IO.Path]::GetTempFileName()
    try {
        $mergeBase = ([string](Invoke-CleanGit @('merge-base', "$Base^{commit}", "$Head^{commit}"))).Trim()
        if ($LASTEXITCODE -ne 0 -or $mergeBase -notmatch '^[0-9a-f]{40}$') { return $null }
        $options = @('--no-renames', '--no-relative', '--no-ext-diff', '--no-textconv', '--ignore-submodules=none')
        Invoke-CleanGit (@('diff', '--raw', '-z', '--no-abbrev') + $options + @("--output=$raw", $mergeBase, $Head)) | Out-Null
        if ($LASTEXITCODE -ne 0) { return $null }
        Invoke-CleanGit (@('diff', '--numstat', '-z') + $options + @("--output=$stat", $mergeBase, $Head)) | Out-Null
        if ($LASTEXITCODE -ne 0) { return $null }

        $binary = New-Object 'System.Collections.Generic.HashSet[string]'
        foreach ($entry in ([Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($stat)) -split "`0")) {
            if ($entry -match '^-\t-\t(?s)(.+)$') { [void]$binary.Add($Matches[1]) }
        }
        $files = @(); $texts = @()
        $lines = New-Object 'System.Collections.Generic.List[string]'
        $parts = [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($raw)) -split "`0"
        for ($i = 0; $i + 1 -lt $parts.Count; $i += 2) {
            if ($parts[$i] -notmatch '^:(\d{6}) (\d{6}) [0-9a-f]{40} ([0-9a-f]{40}) ') { return $null }
            $modes = "$($Matches[1]) $($Matches[2])"; $blob = $Matches[3]
            $path = $parts[$i + 1]
            $kind = Get-DesignKind $path
            if (-not $kind) { continue }
            $files += [pscustomobject]@{ Path = $path; Kind = $kind }
            if ($binary.Contains($path)) { $lines.Add("binary $modes $blob $path") }
            else { $lines.Add("text $modes $path"); $texts += $path }
        }
        if ($files.Count -eq 0) { return [pscustomobject]@{ Files = @(); Fingerprint = '' } }
        # In portions: a command line must not get too long.
        for ($i = 0; $i -lt $texts.Count; $i += 100) {
            $some = @($texts | Select-Object -Skip $i -First 100)
            $patch = Get-GitDiffText (@('-U0', $mergeBase, $Head, '--') + @($some | ForEach-Object { ConvertTo-LiteralPathspec $_ }))
            if ($null -eq $patch) { return $null }
            $headers = 0; $inHeader = $false
            foreach ($line in $patch -split "`n") {
                if ($line.StartsWith('diff --git ')) { $headers++; $inHeader = $true; $lines.Add($line); continue }
                if ($line.StartsWith('@@')) { $inHeader = $false; continue }
                if (-not $inHeader -and $line -match '^[-+\\]') { $lines.Add($line) }
            }
            if ($headers -ne $some.Count) { return $null }
        }
        $sha = [Security.Cryptography.SHA256]::Create()
        $hash = $sha.ComputeHash([Text.Encoding]::UTF8.GetBytes(($lines -join "`n")))
        return [pscustomobject]@{ Files = $files; Fingerprint = ([BitConverter]::ToString($hash) -replace '-', '').ToLower() }
    } finally {
        Remove-Item -LiteralPath $raw, $stat -Force -ErrorAction SilentlyContinue
        Pop-Location
    }
}

# For tools/pr-nachziehen.ps1: are the design changes of a pull request the same before and after main was merged in?
function Test-SameDesign([string]$OldHead, [string]$NewHead, [string]$Repository = '.') {
    $old = Get-DesignChanges -Base $MainRef -Head $OldHead -Repository $Repository
    $new = Get-DesignChanges -Base $MainRef -Head $NewHead -Repository $Repository
    return ($null -ne $old -and $null -ne $new -and $old.Fingerprint -ceq $new.Fingerprint)
}

function Get-CarriedDescription([string]$Context, [string]$Old, [string]$From) {
    $text = "Uebernommen von $($From.Substring(0,7)): Aenderungen unveraendert"
    if ($Context -eq 'review' -and $Old -cmatch '^unsichtbar:') { return "unsichtbar: $text" }
    return $text
}

function Get-PullRequestDesign {
    <#
    Asks GitHub for a pull request and compares it: Number, State, Head, Files, Fingerprint - or Error with the reason.
    A merged pull request is compared with main as it was before that merge (for looking back).
    #>
    param([int]$Number, [string]$Repo, [string]$Repository)
    function Fail([string]$reason) { return [pscustomobject]@{ Error = $reason } }
    if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { return Fail 'gh fehlt' }
    $json = (gh pr view $Number -R $Repo --json 'number,state,baseRefName,headRefOid,mergeCommit') -join "`n"
    if ($LASTEXITCODE -ne 0) { return Fail "PR #$Number nicht lesbar" }
    try { $pr = $json | ConvertFrom-Json } catch { return Fail 'Antwort nicht lesbar' }
    if ([string]$pr.number -ne "$Number" -or [string]$pr.headRefOid -notmatch '^[0-9a-f]{40}$') { return Fail 'unerwartete Antwort' }
    if ($pr.baseRefName -ne 'main') { return Fail "PR #$Number geht nicht gegen main" }

    Push-Location -LiteralPath $Repository
    try {
        # Fetched by name without touching any local ref, so that parallel sessions do not get in each other's way.
        $remote = @(Invoke-CleanGit @('ls-remote', 'origin', 'refs/heads/main', "refs/pull/$Number/head"))
        if ($LASTEXITCODE -ne 0) { return Fail 'git ls-remote' }
        $main = ''; $head = ''
        foreach ($line in $remote) {
            if ($line -match '^([0-9a-f]{40})\trefs/heads/main$') { $main = $Matches[1] }
            if ($line -match "^([0-9a-f]{40})\trefs/pull/$Number/head$") { $head = $Matches[1] }
        }
        if (-not $main -or -not $head) { return Fail 'main oder Kopf des PRs nicht gefunden' }
        if ($head -ne $pr.headRefOid) { return Fail 'der Kopf des PRs hat sich gerade geaendert, noch einmal versuchen' }
        Invoke-CleanGit @('fetch', '--quiet', '--no-tags', '--no-write-fetch-head', '--refmap=', 'origin', 'refs/heads/main', "refs/pull/$Number/head") | Out-Null
        if ($LASTEXITCODE -ne 0) { return Fail 'git fetch' }
        $base = $main
        if ($pr.state -eq 'MERGED') { $base = "$($pr.mergeCommit.oid)^1" }
    } finally { Pop-Location }

    $changes = Get-DesignChanges -Base $base -Head $head -Repository $Repository
    if ($null -eq $changes) { return Fail 'Aenderungen nicht vergleichbar' }
    return [pscustomobject]@{ Error = ''; Number = $Number; State = [string]$pr.state; Head = $head
                              Files = @($changes.Files); Fingerprint = $changes.Fingerprint }
}

# --- The approvals of the human ---------------------------------------------------------------------------------

# The one file for all worktrees: it lies in the main folder, not in version control. '' if there is no main folder.
function Get-ApprovalFile([string]$Repository) {
    Push-Location -LiteralPath $Repository
    try { $common = ([string](Invoke-CleanGit @('rev-parse', '--path-format=absolute', '--git-common-dir'))).Trim() } finally { Pop-Location }
    if (-not $common -or (Split-Path -Leaf $common) -ne '.git') { return '' }
    return [IO.Path]::Combine((Split-Path -Parent $common), '.claude', 'design-abnahmen.jsonl')
}

# The numbers of a message that is an approval and nothing else ("Abnahme 12", "Abnahme #12, 13 und 14"), else nothing.
# The app may put its own <system-reminder> blocks in front of a message of the human.
function Get-ApprovalNumbers([string]$prompt) {
    $text = [regex]::Replace($prompt, '\A(\s*<system-reminder>(?:(?!</?system-reminder>)[\s\S])*</system-reminder>)+', '').Trim()
    if ($text -notmatch '\A(?i:abnahme)[ \t]+#?\d{1,6}(([ \t]*,[ \t]*|[ \t]+und[ \t]+|[ \t]+)#?\d{1,6})*[.!]?\z') { return }
    foreach ($m in [regex]::Matches($text, '\d+')) { [int]$m.Value }
}

# The transcript of a session. The path is built here and never read from an approval, so an invented approval cannot
# bring its own transcript.
function Get-Transcript([string]$session) {
    if ($session -notmatch '^[0-9a-fA-F-]{8,64}$') { return }
    $projects = [IO.Path]::Combine($env:USERPROFILE, '.claude', 'projects')
    return Get-ChildItem -Path (Join-Path $projects "*\$session.jsonl") -File -ErrorAction SilentlyContinue | Select-Object -First 1
}

function Test-HumanMessage {
    <#
    Did the human really send this approval? The hook gets only the text of a message, not who sent it. The transcript
    of the session does say it: 'origin.kind' is 'human' for typed messages and clicks on an answer button, and
    something else or missing for agents, other sessions, task notifications, schedules and 'claude -p'. So the entry
    nearest in time with this number decides. No transcript or no such entry means no.
    Transcripts grow to gigabytes, so only the part around $Position is read, its length when the hook ran.
    #>
    param([string]$Session, [int]$Number, [datetime]$Time, [long]$Position)
    $file = Get-Transcript $Session
    if (-not $file) { return $false }
    $best = [double]::MaxValue; $human = $false
    # The session is still writing: share the file.
    $stream = New-Object IO.FileStream($file.FullName, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]'ReadWrite, Delete')
    $reader = New-Object IO.StreamReader($stream, (New-Object Text.UTF8Encoding $false))
    try {
        $start = [Math]::Max(0, [Math]::Min($Position, $stream.Length) - 8MB)
        $left = 40MB
        [void]$stream.Seek($start, [IO.SeekOrigin]::Begin)
        if ($start -gt 0) { [void]$reader.ReadLine() }   # the rest of a line
        while ($left -gt 0 -and $null -ne ($line = $reader.ReadLine())) {
            $left -= $line.Length + 1
            if ($line.IndexOf('abnahme', [StringComparison]::OrdinalIgnoreCase) -lt 0 -or $line.Contains('"tool_result"')) { continue }
            try { $entry = $line | ConvertFrom-Json } catch { continue }
            if ($entry.isSidechain) { continue }
            # A message at the start of a turn, or one that arrived while the session was working.
            if ($entry.type -eq 'user') { $source = $entry; $content = $entry.message.content }
            elseif ($entry.type -eq 'attachment' -and $entry.attachment.type -eq 'queued_command') { $source = $entry.attachment; $content = $source.prompt }
            else { continue }
            $text = if ($content -is [string]) { $content } else { (@($content) | ForEach-Object { [string]$_.text }) -join "`n" }
            if (@(Get-ApprovalNumbers $text) -notcontains $Number) { continue }
            try { $sent = ([datetime]$entry.timestamp).ToUniversalTime() } catch { continue }
            $distance = [Math]::Abs(($Time.ToUniversalTime() - $sent).TotalSeconds)
            if ($distance -gt 3600 -or $distance -gt $best) { continue }
            $best = $distance
            $human = ($source.origin.kind -ceq 'human') -and -not $source.isMeta -and -not $entry.isMeta
        }
    } finally { $reader.Dispose() }
    return $human
}

# '' if the human approved exactly this state, else the reason why not.
function Get-ApprovalProblem([string]$File, [int]$Number, [string]$Fingerprint) {
    if (-not $File -or -not (Test-Path -LiteralPath $File)) { return 'Es gibt keine Abnahme.' }
    $mine = @(foreach ($line in [IO.File]::ReadAllLines($File)) {
        if (-not $line.Trim()) { continue }
        try { $entry = $line | ConvertFrom-Json } catch { continue }
        if ([string]$entry.pr -eq "$Number") { $entry }
    })
    if ($mine.Count -eq 0) { return 'Es gibt keine Abnahme.' }
    $same = @($mine | Where-Object { [string]$_.fingerprint -ceq $Fingerprint })
    if ($same.Count -eq 0) { return "Das Design hat sich nach der Abnahme vom $($mine[-1].time) geaendert." }
    [array]::Reverse($same)
    foreach ($entry in $same) {
        try { $time = [datetime]$entry.time } catch { continue }
        if (Test-HumanMessage -Session ([string]$entry.session) -Number $Number -Time $time -Position ([long]$entry.position)) { return '' }
    }
    return 'Eine Abnahme ist eingetragen, aber im Gespraechsprotokoll steht dazu keine Nachricht des Menschen.'
}
