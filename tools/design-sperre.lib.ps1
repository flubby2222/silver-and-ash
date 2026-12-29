# Shared by tools/design-sperre.ps1 (the gate), .claude/hooks/design-abnahme.ps1 (writes the approvals) and
# tools/pr-nachziehen.ps1 (carries the status 'design' over). Issue #1658.
# The release of a removal list (tools/loesch-sperre.lib.ps1, issue #1703) shares the look into the transcript.
# What counts as design, whether it is still the same after main was merged in, and the approvals of the human.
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

# The design files that differ between two commits or trees (Path, Kind), or $null on a git error. Run at the root.
function Get-DesignDifference([string]$From, [string]$To) {
    $changed = Get-ChangedPaths $From $To
    if ($null -eq $changed) { return $null }
    $files = @(foreach ($c in $changed) { $kind = Get-DesignKind $c.Path; if ($kind) { [pscustomobject]@{ Path = $c.Path; Kind = $kind } } })
    return , $files
}

function Get-CommonBase([string]$Main, [string]$Head) {
    $base = ([string](Invoke-CleanGit @('merge-base', "$Main^{commit}", "$Head^{commit}"))).Trim()
    if ($LASTEXITCODE -ne 0 -or $base -notmatch '^[0-9a-f]{40}$') { return '' }
    return $base
}

function Test-SameDesign {
    <#
    Is the design in $NewHead what it was in $OldHead, apart from what came in from $Main? Merges into $OldHead (only
    in memory) the state of main that $NewHead contains; then every design file must be the same, byte for byte. So
    nothing has to be boiled down to a fingerprint that could overlook something, such as a line that moved to another
    place. Conflicts in other files do not matter; a design file with a conflict is never the same.
    $false also if anything cannot be read, for example an old commit that is gone.
    #>
    param([string]$OldHead, [string]$NewHead, [string]$Main = $MainRef, [string]$Repository = '.')
    if ($OldHead -notmatch '^[0-9a-f]{40}$') { return $false }
    $root = Get-RepositoryRoot $Repository
    if (-not $root) { return $false }
    Push-Location -LiteralPath $root
    try {
        $base = Get-CommonBase $Main $NewHead
        if (-not $base) { return $false }
        # merge.renames as on GitHub; $PinnedGitConfig switches it off otherwise. Exit code 1: merged, with conflicts.
        # Prints the tree and then the files with conflicts, each closed by a zero byte (-z), so that no name is quoted.
        # Only text gets conflict marks in the tree, a picture, a model or a deleted file does not: hence the list.
        $result = @((@(Invoke-CleanGit @('-c', 'merge.renames=true', 'merge-tree', '--write-tree', '--no-messages', '--name-only', '-z', $OldHead, $base)) -join "`n") -split "`0")
        $code = $LASTEXITCODE
        if ($code -gt 1 -or $code -lt 0 -or $result[0] -notmatch '^[0-9a-f]{40}$') { return $false }
        $conflicts = @($result | Select-Object -Skip 1 | Where-Object { $_ })
        if ($code -eq 1 -and $conflicts.Count -eq 0) { return $false }
        if (@($conflicts | Where-Object { Get-DesignKind $_ }).Count -gt 0) { return $false }
        $differences = Get-DesignDifference $result[0] $NewHead
        return ($null -ne $differences -and $differences.Count -eq 0)
    } finally { Pop-Location }
}

function Get-CarriedDescription([string]$Context, [string]$Old, [string]$From) {
    $text = "Uebernommen von $($From.Substring(0,7)): Aenderungen unveraendert"
    if ($Context -eq 'review' -and $Old -cmatch '^unsichtbar:') { return "unsichtbar: $text" }
    return $text
}

function Get-PullRequestDesign {
    <#
    Asks GitHub for a pull request and compares it: Number, State, Main (what it is compared with),
    Head, Files (the design files it changes) - or Error with the reason.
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
        if ($pr.state -eq 'MERGED') { $main = "$($pr.mergeCommit.oid)^1" }
        $base = Get-CommonBase $main $head
        if (-not $base) { return Fail 'gemeinsamer Stand mit main nicht gefunden' }
        $files = Get-DesignDifference $base $head
        if ($null -eq $files) { return Fail 'Aenderungen nicht lesbar' }
    } finally { Pop-Location }
    return [pscustomobject]@{ Error = ''; Number = $Number; State = [string]$pr.state; Main = $main; Head = $head; Files = $files }
}

# --- The approvals of the human ---------------------------------------------------------------------------------

# The main folder of the repository, shared by all worktrees; '' if there is none.
function Get-MainFolder([string]$Repository) {
    Push-Location -LiteralPath $Repository
    try { $common = ([string](Invoke-CleanGit @('rev-parse', '--path-format=absolute', '--git-common-dir'))).Trim() } finally { Pop-Location }
    if (-not $common -or (Split-Path -Leaf $common) -ne '.git') { return '' }
    return [IO.Path]::GetFullPath((Split-Path -Parent $common))
}

# The one file for all worktrees: it lies in the main folder, not in version control. '' if there is no main folder.
function Get-ApprovalFile([string]$Repository) {
    $main = Get-MainFolder $Repository
    if (-not $main) { return '' }
    return [IO.Path]::Combine($main, '.claude', 'design-abnahmen.jsonl')
}

# A message of the human without the <system-reminder> blocks the app may put in front of it.
function Remove-LeadingReminders([string]$prompt) {
    return [regex]::Replace($prompt, '\A(\s*<system-reminder>(?:(?!</?system-reminder>)[\s\S])*</system-reminder>)+', '').Trim()
}

# The numbers of a message that consists of approvals and nothing else, else nothing: "Abnahme 12",
# "Abnahme #12, 13 und 14", "Abnahme 12, Abnahme 13". The word stands in front of the first number and may stand in
# front of every other one; comma, "und", space and line break separate (#1695).
function Get-ApprovalNumbers([string]$prompt) {
    $text = Remove-LeadingReminders $prompt
    $between = '([ \t\r\n]*,[ \t\r\n]*|[ \t\r\n]+und[ \t\r\n]+|[ \t\r\n]+)'
    if ($text -notmatch "\A(?i:abnahme)[ \t]+#?\d{1,6}($between((?i:abnahme)[ \t]+)?#?\d{1,6})*[.!]?\z") { return }
    foreach ($m in [regex]::Matches($text, '\d+')) { [int]$m.Value }
}

# The user folder as Windows knows it, not $env:USERPROFILE: a command can point that variable anywhere, for instance at
# invented transcripts. The tests replace this function in their copy of this file; no call of a gate or hook can.
function Get-UserFolder { return [Environment]::GetFolderPath('UserProfile') }

# The transcript of a session. The path is built here and never read from an approval, so an invented approval cannot
# bring its own transcript.
function Get-Transcript([string]$session) {
    if ($session -notmatch '^[0-9a-fA-F-]{8,64}$') { return }
    $projects = [IO.Path]::Combine((Get-UserFolder), '.claude', 'projects')
    return Get-ChildItem -Path (Join-Path $projects "*\$session.jsonl") -File -ErrorAction SilentlyContinue | Select-Object -First 1
}

function Find-HumanMessage {
    <#
    When did the human send a message that $Test accepts (called with its text)? The time (UTC), or $null. A hook gets
    only the text of a message, not who sent it. The transcript of the session does say it: 'origin.kind' is 'human' for
    typed messages and clicks on an answer button, and something else or missing for agents, other sessions, task
    notifications, schedules and 'claude -p'. So the accepted entry nearest in time to $Time (at most one hour away)
    decides. No transcript or no such entry means $null. $Word occurs in every accepted line; others are skipped.
    Transcripts grow to gigabytes, so only the part around $Position is read, its length when the hook ran.
    #>
    param([string]$Session, [datetime]$Time, [long]$Position, [string]$Word, [scriptblock]$Test)
    $file = Get-Transcript $Session
    if (-not $file) { return $null }
    $best = [double]::MaxValue; $found = $null
    # The session is still writing: share the file.
    $stream = New-Object IO.FileStream($file.FullName, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]'ReadWrite, Delete')
    $reader = New-Object IO.StreamReader($stream, (New-Object Text.UTF8Encoding $false))
    try {
        # [long]0: with a plain 0 PowerShell picks the Max for Int32, which fails for a transcript above 2 GB (#1673).
        $start = [Math]::Max([long]0, [Math]::Min($Position, $stream.Length) - 8MB)
        $left = 40MB
        [void]$stream.Seek($start, [IO.SeekOrigin]::Begin)
        if ($start -gt 0) { [void]$reader.ReadLine() }   # the rest of a line
        while ($left -gt 0 -and $null -ne ($line = $reader.ReadLine())) {
            $left -= $line.Length + 1
            if ($line.IndexOf($Word, [StringComparison]::OrdinalIgnoreCase) -lt 0 -or $line.Contains('"tool_result"')) { continue }
            try { $entry = $line | ConvertFrom-Json } catch { continue }
            if ($entry.isSidechain) { continue }
            # A message at the start of a turn, or one that arrived while the session was working.
            if ($entry.type -eq 'user') { $source = $entry; $content = $entry.message.content }
            elseif ($entry.type -eq 'attachment' -and $entry.attachment.type -eq 'queued_command') { $source = $entry.attachment; $content = $source.prompt }
            else { continue }
            $text = if ($content -is [string]) { $content } else { (@($content) | ForEach-Object { [string]$_.text }) -join "`n" }
            if (-not (& $Test $text)) { continue }
            try { $sent = ([datetime]$entry.timestamp).ToUniversalTime() } catch { continue }
            $distance = [Math]::Abs(($Time.ToUniversalTime() - $sent).TotalSeconds)
            if ($distance -gt 3600 -or $distance -gt $best) { continue }
            $best = $distance
            $found = if (($source.origin.kind -ceq 'human') -and -not $source.isMeta -and -not $entry.isMeta) { $sent } else { $null }
        }
    } finally { $reader.Dispose() }
    return $found
}

# Did the human really send this approval? See Find-HumanMessage.
function Test-HumanMessage {
    param([string]$Session, [int]$Number, [datetime]$Time, [long]$Position)
    $sent = Find-HumanMessage -Session $Session -Time $Time -Position $Position -Word 'abnahme' -Test { param($text) @(Get-ApprovalNumbers $text) -contains $Number }
    return $null -ne $sent
}

# '' if the human approved exactly this state of a pull request (from Get-PullRequestDesign), else the reason why not.
function Get-ApprovalProblem([string]$File, $Pr, [string]$Repository) {
    $Number = $Pr.Number
    if (-not $File -or -not (Test-Path -LiteralPath $File)) { return 'Es gibt keine Abnahme.' }
    $mine = @(foreach ($line in [IO.File]::ReadAllLines($File)) {
        if (-not $line.Trim()) { continue }
        try { $entry = $line | ConvertFrom-Json } catch { continue }
        if ([string]$entry.pr -eq "$Number") { $entry }
    })
    if ($mine.Count -eq 0) { return 'Es gibt keine Abnahme.' }
    $same = @($mine | Where-Object { Test-SameDesign -OldHead ([string]$_.head) -NewHead $Pr.Head -Main $Pr.Main -Repository $Repository })
    if ($same.Count -eq 0) { return "Das Design hat sich nach der Abnahme vom $($mine[-1].time) geaendert." }
    [array]::Reverse($same)
    foreach ($entry in $same) {
        try { $time = [datetime]$entry.time } catch { continue }
        if (Test-HumanMessage -Session ([string]$entry.session) -Number $Number -Time $time -Position ([long]$entry.position)) { return '' }
    }
    return 'Eine Abnahme ist eingetragen, aber im Gespraechsprotokoll steht dazu keine Nachricht des Menschen.'
}

# For the hooks that guard a message of the human (design-abnahme.ps1, loesch-freigabe.ps1).

# Every text in a tool input, however deep it lies.
function Get-Texts($value) {
    if ($value -is [string]) { return $value }
    if ($value -is [array]) { foreach ($v in $value) { Get-Texts $v }; return }
    if ($value -is [Management.Automation.PSCustomObject]) { foreach ($p in $value.PSObject.Properties) { Get-Texts $p.Value } }
}

# True if a tool call would send such a message. A terminal gets a command line, where it can stand anywhere ($Anywhere);
# everywhere else a mere mention is fine and only a line of its own, or the text as a whole, counts ($Test).
function Test-ToolSends($data, [string]$Anywhere, [scriptblock]$Test) {
    $terminal = [string]$data.tool_name -match '^mcp__terminal__'
    foreach ($text in @(Get-Texts $data.tool_input)) {
        if ($terminal -and $text -match $Anywhere) { return $true }
        # Line by line, and the text as a whole: a list may be spread over several lines.
        $lines = @($text -split '\r?\n|\\n')
        foreach ($part in $lines + ($lines -join "`n")) { if (& $Test $part.Trim(" `t`r`n`"'``")) { return $true } }
    }
    return $false
}
