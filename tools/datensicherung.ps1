# Backup of the repository, the Obsidian vault, the GitHub data and the personal Claude setup to another drive
# (issues #1155 and #1167). Each run creates a new folder <Ziel>\<date> (or <date>-<time> if that exists) with
#   silver-and-ash.bundle   git bundle of all refs (branches, tags, remote refs): a single file a clone can be made from
#   Obsidian-Gamedev\       copy of the vault (robocopy, links never followed), log in robocopy-vault.log; the notes as they are, but in every folder with obsidian in its
#                           name (.obsidian, .obsidian.bak, obsidian, ...) no *.json* file raw: below plugins\ all left out, elsewhere a name ending exactly in .json is
#                           cleaned like settings.json, other .json names left out; every other file there passes the name filter and the key patterns too
#   GitHub\                 issues, pull requests, comments, reviews, labels, milestones, board (project), rulesets as JSON
#                           (read only via gh, paged; each JSON file is a list of pages; zaehlung.txt compares with GitHub's counts,
#                           taken before and after the download: what is created during the run is no error, but every number that was
#                           there before the download must be in the backup, issue #1769)
#   Werkzeug-Versionen.txt  .NET SDK, Git, GitHub CLI, Blender, Python, local dotnet tools
#   Claude-persoenlich\     skills, agents, commands, settings.json, keybindings.json, CLAUDE.md from the Claude folder of the user
#                           (never: conversations, caches, plugins, anything with credential/token/secret/key/auth/password/.env/.ssh/... in the name;
#                           links are not followed but named; values of env blocks in settings are replaced by <entfernt>; a file with a
#                           key-like pattern (sk-, ghp_, github_pat_, xox, AKIA, BEGIN) is left out and named, the line then says MIT AUSLASSUNGEN)
#   Skills-agents\          the folder the skill links of the Claude folder point to (default %USERPROFILE%\.agents\skills), with the same filters;
#                           *.json files go through the same env replacement as settings.json; links inside are not followed
#   Repository-lokal\       .claude\settings.local.json of the repository (not checked in), if present
# The target must not be a source or lie inside one (vault, repository, Claude folder, skills folder; links are resolved): robocopy would copy into itself
# without end. That is checked before the first thing is written; exit code 2 (issue #1184).
# Nothing is uploaded and nothing existing is overwritten; the only thing the script removes is the partial copy of its own part when that
# part fails halfway. Not included: uncommitted and untracked files of the repository.
# The line "Sicherung ok: ..." and every failure message carry numbers only, no file names and no paths from the Claude folder. The names
# (what the name filter, the links and the key patterns left out) are printed on separate lines before it, for the window; with
# -NurZahlen (tools/qc-runde.ps1 passes it, because it copies the output into a protocol that is checked in) those lines are not printed.
# Called by tools/qc-runde.ps1 as its own step. Restore: see docs/qualitaet/README.md.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/datensicherung.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/datensicherung.ps1 -Ziel E:\Sicherung -Vault D:\Obsidian\Gamedev -Datum 2026-12-14
#
# -Ziel   target folder (default G:\Backup-SilverAndAsh, chosen by the human on 2026-12-14); its drive must exist and must have a drive letter (no UNC or device path: exit 2)
# -Repo   repository to bundle (default: the repository of this script)
# -Vault  vault folder to copy (default D:\Obsidian\Gamedev)
# -OhneVault  bundle only, no vault copy
# -Datum  name of the folder (default: today)
# -OhneGitHub      skip the GitHub part (issues, pull requests, board, rulesets)
# -OhnePersoenlich skip the personal Claude setup and the local repository settings
# -ClaudeOrdner    Claude folder of the user (default %USERPROFILE%\.claude)
# -SkillsOrdner    folder the skill links point to (default %USERPROFILE%\.agents\skills); skipped with -OhnePersoenlich
# -NurZahlen       no file names or paths in the output, only counts (for the QC protocol)
# -GitHubRepo      owner/name on GitHub (default flubby2222/silver-and-ash); -BoardBesitzer / -BoardNummer: the board (default flubby2222, 1)
# -Gh              the GitHub CLI (default gh; tests pass a stand-in)
# Exit code 0 = backup written and verified, 1 = a step failed (the line names the part; parts already written stay, a missing
#           Claude folder fails only its part), 2 = bad parameters (target drive, repository or vault missing, target in a source).
# Restore: see docs/qualitaet/README.md.
# Keep this file ASCII-only.
param(
    [string]$Ziel = 'G:\Backup-SilverAndAsh',
    [string]$Repo = '',
    [string]$Vault = 'D:\Obsidian\Gamedev',
    [string]$Datum = (Get-Date -Format 'yyyy-MM-dd'),
    [switch]$OhneVault,
    [switch]$OhneGitHub,
    [switch]$OhnePersoenlich,
    [string]$ClaudeOrdner = (Join-Path $env:USERPROFILE '.claude'),
    [string]$SkillsOrdner = (Join-Path $env:USERPROFILE '.agents\skills'),
    [switch]$NurZahlen,
    [string]$GitHubRepo = 'flubby2222/silver-and-ash',
    [string]$BoardBesitzer = 'flubby2222',
    [int]$BoardNummer = 1,
    [string]$Gh = 'gh'
)
$ErrorActionPreference = 'Stop'
# A relative path is made absolute against the current folder (robocopy /XD, prefixes and git -C all need the full path).
function Get-Voll([string]$pfad) {
    if ([string]::IsNullOrEmpty($pfad)) { return $pfad }
    try {
        if (-not [IO.Path]::IsPathRooted($pfad)) { $pfad = Join-Path (Get-Location).ProviderPath $pfad }
        $v = [IO.Path]::GetFullPath($pfad)
        if ($v.Length -gt 3) { $v = $v.TrimEnd('\', '/') }
        return $v
    } catch { return $pfad }   # a path with illegal characters stays as given: the part that uses it fails with its own text
}
$zielRoh = $Ziel
$Ziel = Get-Voll $Ziel; $Vault = Get-Voll $Vault; $ClaudeOrdner = Get-Voll $ClaudeOrdner; $SkillsOrdner = Get-Voll $SkillsOrdner
if ($Repo -eq '') { $Repo = Split-Path -Parent $PSScriptRoot }
if (Test-Path -LiteralPath $Repo) { $Repo = (Resolve-Path -LiteralPath $Repo).Path }

if ($Datum -notmatch '^\d{4}-\d{2}-\d{2}$') { "Parameter -Datum muss JJJJ-MM-TT sein, war: $Datum"; exit 2 }
if (@($zielRoh -split '[\\/]' | Where-Object { $_ -match '[ .]$' -and $_ -notmatch '^\.\.?$' }).Count -gt 0) { "Ziel hat einen Pfadteil mit Leerzeichen oder Punkt am Ende: Sicherung abgebrochen, nichts geschrieben"; exit 2 }
if ($Ziel -notmatch '^[A-Za-z]:[\\/]') { "Ziel muss auf einem Laufwerk mit Buchstaben liegen (kein UNC- und kein Geraetepfad): Sicherung abgebrochen, nichts geschrieben"; exit 2 }
$laufwerk = [IO.Path]::GetPathRoot($Ziel)
if (-not $laufwerk -or -not (Test-Path -LiteralPath $laufwerk)) { "Ziel-Laufwerk fehlt: $Ziel"; exit 2 }
$ErrorActionPreference = 'Continue'
& git -C $Repo rev-parse --git-dir 2>&1 | Out-Null
$istRepo = ($LASTEXITCODE -eq 0)
$ErrorActionPreference = 'Stop'
if (-not $istRepo) { "Kein Git-Repository: $Repo"; exit 2 }
if (-not $OhneVault -and -not (Test-Path -LiteralPath $Vault)) { "Vault-Ordner fehlt: $Vault"; exit 2 }
if ($GitHubRepo -notmatch '^[\w.-]+/[\w.-]+$') { "Parameter -GitHubRepo muss Besitzer/Name sein, war: $GitHubRepo"; exit 2 }

# Runs a program with a time limit; returns Code, Out, Err (UTF-8). Code -1 = program not found, -2 = time limit (the process is killed).
function Start-Cli([string]$exe, [string[]]$cliArgs, [string]$cwd, [int]$sek) {
    $cmd = @(Get-Command $exe -CommandType Application, ExternalScript -ErrorAction SilentlyContinue)[0]
    if (-not $cmd) { return @{ Code = -1; Out = ''; Err = "nicht gefunden: $exe" } }
    $quoted = @($cliArgs | ForEach-Object { '"' + ($_ -replace '"', '\"') + '"' }) -join ' '
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    if ($cmd.Source -match '\.(cmd|bat)$') { $psi.FileName = $env:ComSpec; $psi.Arguments = '/s /c ""' + $cmd.Source + '" ' + $quoted + '"' }
    else { $psi.FileName = $cmd.Source; $psi.Arguments = $quoted }
    $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true
    $psi.RedirectStandardOutput = $true; $psi.RedirectStandardError = $true
    $psi.StandardOutputEncoding = [Text.Encoding]::UTF8; $psi.StandardErrorEncoding = [Text.Encoding]::UTF8
    if ($cwd) { $psi.WorkingDirectory = $cwd }
    $p = [System.Diagnostics.Process]::Start($psi)
    $o = $p.StandardOutput.ReadToEndAsync(); $e = $p.StandardError.ReadToEndAsync()
    if (-not $p.WaitForExit($sek * 1000)) {
        try { $p.Kill() } catch { }
        return @{ Code = -2; Out = ''; Err = "Zeitgrenze von $sek s ueberschritten: $exe" }
    }
    $p.WaitForExit()
    return @{ Code = $p.ExitCode; Out = $o.Result; Err = $e.Result }
}
function Write-Utf8([string]$pfad, [string]$text) { [IO.File]::WriteAllText($pfad, $text, (New-Object System.Text.UTF8Encoding $false)) }
# Names for the window (never in the line that goes into the QC protocol). With -NurZahlen nothing is collected.
$script:fenster = New-Object System.Collections.Generic.List[string]
function Add-Fenster([string]$zeile) { if (-not $NurZahlen) { $script:fenster.Add($zeile) } }
function Write-Fenster { foreach ($z in $script:fenster) { $z }; $script:fenster.Clear() }
# With -NurZahlen the folders of the user are replaced in messages (an exception text names the path it failed on).
function Hide-Pfad([string]$text) {
    if (-not $NurZahlen) { return $text }
    foreach ($p in @($ClaudeOrdner, $SkillsOrdner, $env:USERPROFILE)) {
        if ($p) { $text = [regex]::Replace($text, [regex]::Escape($p), '<Benutzerordner>', 'IgnoreCase') }
    }
    # Exception texts name the file in quotes (and with it the name of a skill): no names in this mode.
    $text = [regex]::Replace($text, '"[^"]*[\\/][^"]*"', '"<Pfad>"')
    return $text
}
# For failure messages: also paths without quotes or in single quotes (English system messages); the rest of the line goes with them.
function Hide-Fehler([string]$text) {
    if (-not $NurZahlen) { return $text }
    $text = Hide-Pfad $text
    # Paths in single quotes, also UNC and relative ones (they have a separator in them), then paths with a drive letter.
    $text = [regex]::Replace($text, "'[^']*[\\/][^']*'", "'<Pfad>'")
    $text = [regex]::Replace($text, '[A-Za-z]:[\\/][^"''<>|*?\r\n]*', '<Pfad>')
    $text = [regex]::Replace($text, '<Benutzerordner>[\\/][^"''<>|*?\r\n]*', '<Benutzerordner>')
    return $text
}
function First-Line([string]$text) { $z = @(($text -split "`r?`n") | Where-Object { $_.Trim() -ne '' })[0]; if ($z) { $z.Trim() } else { '' } }

# Names that are never copied (case-insensitive). Over-matching is fine: skipped entries are counted.
$script:verboten = '(?i)credential|token|secret|\.env|key|password|passwd|auth|\.netrc|^\.ssh$|^id_|\.pem$|\.pfx$|\.p12$|^\.git$|^node_modules$'
# A name with .json in it followed by anything (case-insensitive). Only a name that ends exactly in .json is cleaned, all others are left out.
$script:jsonName = '(?i)\.json'
# Names of JSON fields whose value is a secret (apiKey, token, password, ...): the value is replaced like an env value, at any depth.
# Not a bare "key" (Obsidian's hotkeys.json has fields named key with the pressed key in them), but a name that ends in Key (openaiKey).
# Only text values (and lists or objects) are replaced: numbers and true/false stay (maxTokens, tokenLimit).
$script:geheimName = '(?i)api[ _-]?key|access[ _-]?key|private[ _-]?key|secret|token|passw|pwd|credential|authoriz|^auth(?!or)|bearer|cookie|passphrase|.key$|^pat$|(?-i:.Pat$)'
# Key-like patterns in the text of a file: such a file is not backed up.
$script:schluessel = '(?<![A-Za-z0-9])sk-[A-Za-z0-9_-]{6,}|ghp_|gho_|github_pat_|(?<![A-Za-z0-9])xox[abprs]-|AKIA[0-9A-Z]{8,}|-----BEGIN|Bearer\s+[A-Za-z0-9._-]{12,}'
$script:bekannt = 'sk-ant-|ghp_|github_pat_'
function Test-Schluessel([string]$pfad) {
    $len = (Get-Item -LiteralPath $pfad -Force).Length
    if ($len -gt 20MB) { return $true }   # too big to read: leave it out rather than risk it
    $text = [IO.File]::ReadAllText($pfad)
    if ($text.Substring(0, [math]::Min(8000, $text.Length)).Contains([string][char]0)) {
        # Binary or UTF-16 without BOM: the text patterns cannot see it, so the known prefixes are searched in the raw bytes (ASCII and UTF-16LE, both offsets).
        $b = [IO.File]::ReadAllBytes($pfad)
        $roh = [Text.Encoding]::GetEncoding(28591).GetString($b)
        $u0 = [Text.Encoding]::Unicode.GetString($b)
        $u1 = if ($b.Length -gt 1) { [Text.Encoding]::Unicode.GetString($b, 1, $b.Length - 1) } else { '' }
        return (($roh -cmatch $script:bekannt) -or ($u0 -cmatch $script:bekannt) -or ($u1 -cmatch $script:bekannt))
    }
    return ($text -cmatch $script:schluessel)
}
# Copies a folder tree. Links (junction, symlink, any reparse point) are NOT followed: they are counted and named in $script:links.
# Reaching the depth limit is an error of the part, not a silent cut.
$script:links = New-Object System.Collections.Generic.List[string]
$script:namen = New-Object System.Collections.Generic.List[string]   # entries dropped by the name filter (paths only, never contents)
$script:bereinigt = New-Object System.Collections.Generic.List[string]   # files in which env values were replaced
$script:unlesbar = New-Object System.Collections.Generic.List[string]   # *.json that could not be cleaned and were left out
function Copy-Gefiltert([string]$von, [string]$nach, [string]$rel, [int]$tiefe = 0) {
    $res = @{ Kopiert = 0; Uebersprungen = 0 }
    if ($tiefe -gt 12) { $wo = ''; if (-not $NurZahlen) { $wo = " bei $rel" }; throw "Tiefengrenze erreicht$wo" }
    New-Item -ItemType Directory -Path $nach -Force | Out-Null
    foreach ($k in @(Get-ChildItem -LiteralPath $von -Force)) {
        $r = Join-Path $rel $k.Name
        if ($k.Attributes -band [IO.FileAttributes]::ReparsePoint) { $script:links.Add($r); $res.Uebersprungen++; continue }
        if ($k.Name -match $script:verboten) { $script:namen.Add($r); $res.Uebersprungen++; continue }
        if ($k.PSIsContainer) {
            $x = Copy-Gefiltert $k.FullName (Join-Path $nach $k.Name) $r ($tiefe + 1)
            $res.Kopiert += $x.Kopiert; $res.Uebersprungen += $x.Uebersprungen
        } else {
            # *.json: env values are replaced as in settings.json.
            if ($k.Name -match '(?i)\.json$') {
                # A *.json that cannot be cleaned (not strict JSON, e.g. a comma at the end) is never copied as it is: its env values could come along.
                $c = Convert-Settings ([IO.File]::ReadAllText($k.FullName))
                if (-not $c) { $script:unlesbar.Add($r); $res.Uebersprungen++; continue }
                Write-Utf8 (Join-Path $nach $k.Name) $c.Text; if ($c.N -gt 0) { $script:bereinigt.Add($r) }
            } elseif ($k.Name -match $script:jsonName) {
                # Every other name with .json in it (jsonc, json5, jsonl, settings.json.bak, x.json~, x.json-alt, x.json_bak, any case) can hold the same
                # env blocks but is not cleaned: left out, counted like unreadable JSON.
                $script:unlesbar.Add($r); $res.Uebersprungen++; continue
            } else { Copy-Item -LiteralPath $k.FullName -Destination (Join-Path $nach $k.Name) }
            $res.Kopiert++
        }
    }
    return $res
}
# Settings files: the values of every env block become <entfernt> (names stay); a file that cannot be read as JSON or still has a
# key-like pattern is left out. Returns 'kopiert', 'bereinigt' or 'ausgelassen'.
function Clear-Env($knoten) {
    $n = 0
    if ($knoten -is [System.Collections.IDictionary]) {
        foreach ($k in @($knoten.Keys)) {
            $v = $knoten[$k]
            if ($k -ieq 'env' -and $knoten[$k] -is [System.Collections.IDictionary]) {
                foreach ($e in @($knoten[$k].Keys)) { if ($knoten[$k][$e] -cne '<entfernt>') { $knoten[$k][$e] = '<entfernt>'; $n++ } }
            } elseif ($k -ieq 'env' -and $null -ne $knoten[$k]) {
                $knoten.Remove($k) | Out-Null; $knoten.Add($k, (New-Object System.Collections.Hashtable))   # a list or text as env: emptied, nothing of it stays
                $n++
            } elseif ($k -match $script:geheimName -and (($v -is [string] -and $v -cne '<entfernt>') -or $v -is [System.Collections.IDictionary] -or $v -is [object[]])) {
                $knoten[$k] = '<entfernt>'; $n++   # a field named like a secret (issue #1184): its text, list or object goes
            } else { $n += (Clear-Env $knoten[$k]) }
        }
    } elseif ($knoten -is [object[]]) { foreach ($i in $knoten) { $n += (Clear-Env $i) } }
    return $n
}
# Parses a JSON text, replaces the env values and serializes the cleaned object: what is written is never the original text, so a second
# env block that hid the first one from the parser cannot bring a value along. $null if the text is not JSON.
function Convert-Settings([string]$text) {
    try { $obj = Get-Json $text } catch { return $null }
    $n = Clear-Env $obj
    try {
        $ser = New-Object System.Web.Script.Serialization.JavaScriptSerializer
        $ser.MaxJsonLength = [int]::MaxValue; $ser.RecursionLimit = 200
        $neu = $ser.Serialize($obj)
    } catch { return $null }
    # keep the marker readable; only an escape that is not itself escaped (even number of backslashes before it) becomes a character
    $neu = [regex]::Replace($neu, '(?<!\\)((?:\\\\)*)\\u003[cC]', '$1<')
    $neu = [regex]::Replace($neu, '(?<!\\)((?:\\\\)*)\\u003[eE]', '$1>')
    return @{ Text = $neu; N = $n }
}
function Save-Settings([string]$quelle, [string]$ziel) {
    $c = Convert-Settings ([IO.File]::ReadAllText($quelle))
    if (-not $c) { return 'ausgelassen' }
    if ($c.Text -cmatch $script:schluessel) { return 'ausgelassen' }
    Write-Utf8 $ziel $c.Text
    if ($c.N -gt 0) { return 'bereinigt' } else { return 'kopiert' }
}

# GitHub (read only). Every JSON file is the list of pages that gh --paginate --slurp returns.
function Get-Json([string]$text) {
    Add-Type -AssemblyName System.Web.Extensions
    $ser = New-Object System.Web.Script.Serialization.JavaScriptSerializer
    $ser.MaxJsonLength = [int]::MaxValue; $ser.RecursionLimit = 200
    return ,$ser.DeserializeObject($text)   # the comma keeps an array from being unrolled into the pipeline
}
function Save-Gh([string]$datei, [string[]]$ghArgs, [switch]$KeinFehler) {
    $r = Start-Cli $Gh $ghArgs $null 900
    if ($r.Code -ne 0) {
        if ($KeinFehler -and $r.Err -match 'HTTP 404') { Write-Utf8 $datei ('{"nicht_lesbar":"' + ((First-Line $r.Err) -replace '[\\"]', '') + '"}'); return $null }
        throw "gh $($ghArgs[0]) $($ghArgs[1]) (Exitcode $($r.Code)): $(First-Line $r.Err)"
    }
    Write-Utf8 $datei $r.Out
    return ,(Get-Json $r.Out)
}
function Save-GitHub([string]$dir) {
    New-Item -ItemType Directory -Path $dir | Out-Null
    $owner, $name = $GitHubRepo -split '/'
    # The counts are taken before the first list and again after the last one: an issue or pull request created while
    # the backup runs lies between the two numbers (issue #1769). The lists are sorted oldest first, so a new entry
    # comes at the end and does not shift the pages already read.
    # With the newest number of each: what has a number up to it was there before the download.
    $qCount = 'query($owner:String!,$name:String!){repository(owner:$owner,name:$name){issues(first:1,orderBy:{field:CREATED_AT,direction:DESC}){totalCount nodes{number}} pullRequests(first:1,orderBy:{field:CREATED_AT,direction:DESC}){totalCount nodes{number}}}}'
    $vorher = Save-Gh (Join-Path $dir 'zaehlung-github-vorher.json') @('api', 'graphql', '-f', "query=$qCount", '-f', "owner=$owner", '-f', "name=$name")
    $rest = { param([string]$datei, [string]$pfad) Save-Gh (Join-Path $dir $datei) @('api', '--paginate', '--slurp', $pfad) }
    $issues = & $rest 'issues-und-prs.json' "repos/$GitHubRepo/issues?state=all&sort=created&direction=asc&per_page=100"
    $null = & $rest 'kommentare-issues-und-prs.json' "repos/$GitHubRepo/issues/comments?per_page=100"
    $pulls = & $rest 'pull-requests.json' "repos/$GitHubRepo/pulls?state=all&sort=created&direction=asc&per_page=100"
    $null = & $rest 'kommentare-code.json' "repos/$GitHubRepo/pulls/comments?per_page=100"
    $null = & $rest 'labels.json' "repos/$GitHubRepo/labels?per_page=100"
    $null = & $rest 'meilensteine.json' "repos/$GitHubRepo/milestones?state=all&per_page=100"
    $null = Save-Gh (Join-Path $dir 'schutz-main.json') @('api', "repos/$GitHubRepo/branches/main/protection") -KeinFehler
    $null = Save-Gh (Join-Path $dir 'rulesets.json') @('api', "repos/$GitHubRepo/rulesets") -KeinFehler
    # The list only names the rulesets; the rules themselves are in the single ruleset.
    $liste = Get-Json (Get-Content -LiteralPath (Join-Path $dir 'rulesets.json') -Raw -Encoding UTF8)
    if ($liste -is [object[]]) {
        foreach ($rs in $liste) { $null = Save-Gh (Join-Path $dir "ruleset-$([int]$rs['id']).json") @('api', "repos/$GitHubRepo/rulesets/$([int]$rs['id'])") -KeinFehler }
    }

    $qRev = 'query($owner:String!,$name:String!,$endCursor:String){repository(owner:$owner,name:$name){pullRequests(first:50,after:$endCursor){nodes{number reviews(first:100){totalCount nodes{author{login} state body submittedAt url commit{oid}}}} pageInfo{hasNextPage endCursor}}}}'
    $rev = Save-Gh (Join-Path $dir 'reviews.json') @('api', 'graphql', '--paginate', '--slurp', '-f', "query=$qRev", '-f', "owner=$owner", '-f', "name=$name")
    $fieldsQ = 'query($login:String!,$nr:Int!){user(login:$login){projectV2(number:$nr){title fields(first:50){nodes{... on ProjectV2FieldCommon{name dataType} ... on ProjectV2SingleSelectField{options{name}}}}}}}'
    $null = Save-Gh (Join-Path $dir 'board-felder.json') @('api', 'graphql', '-f', "query=$fieldsQ", '-f', "login=$BoardBesitzer", '-F', "nr=$BoardNummer")
    $fv = '... on ProjectV2ItemFieldSingleSelectValue{name field{... on ProjectV2FieldCommon{name}}} ... on ProjectV2ItemFieldDateValue{date field{... on ProjectV2FieldCommon{name}}} ... on ProjectV2ItemFieldTextValue{text field{... on ProjectV2FieldCommon{name}}} ... on ProjectV2ItemFieldNumberValue{number field{... on ProjectV2FieldCommon{name}}}'
    $boardQ = 'query($login:String!,$nr:Int!,$endCursor:String){user(login:$login){projectV2(number:$nr){items(first:50,after:$endCursor){totalCount nodes{id type fieldValues(first:20){totalCount nodes{' + $fv + '}} content{... on Issue{number title} ... on PullRequest{number title} ... on DraftIssue{title body}}} pageInfo{hasNextPage endCursor}}}}}'
    $board = Save-Gh (Join-Path $dir 'board-karten.json') @('api', 'graphql', '--paginate', '--slurp', '-f', "query=$boardQ", '-f', "login=$BoardBesitzer", '-F', "nr=$BoardNummer")

    # Counts: what was saved against what GitHub reports. Every number counts once.
    $c = Save-Gh (Join-Path $dir 'zaehlung-github.json') @('api', 'graphql', '-f', "query=$qCount", '-f', "owner=$owner", '-f', "name=$name")
    $vonIssues = [int]$vorher['data']['repository']['issues']['totalCount']
    $vonPrs = [int]$vorher['data']['repository']['pullRequests']['totalCount']
    $bisIssues = [int]$c['data']['repository']['issues']['totalCount']
    $bisPrs = [int]$c['data']['repository']['pullRequests']['totalCount']
    $nrIssues = @{}; $nrPrsInIssues = @{}
    foreach ($seite in $issues) { foreach ($i in $seite) { if ($i.ContainsKey('pull_request')) { $nrPrsInIssues[[int]$i['number']] = $true } else { $nrIssues[[int]$i['number']] = $true } } }
    $nrPrs = @{}; foreach ($seite in $pulls) { foreach ($pr in $seite) { $nrPrs[[int]$pr['number']] = $true } }
    $istIssues = $nrIssues.Count; $istPrsInIssues = $nrPrsInIssues.Count; $istPrs = $nrPrs.Count
    $nrRev = @{}; $abgeschnitten = 0
    foreach ($seite in $rev) {
        foreach ($pr in @($seite['data']['repository']['pullRequests']['nodes'])) {
            $nrRev[[int]$pr['number']] = $true
            if ([int]$pr['reviews']['totalCount'] -gt @($pr['reviews']['nodes']).Count) { $abgeschnitten++ }
        }
    }
    $istRev = $nrRev.Count
    function Get-Neueste($knoten) { $n = 0; foreach ($k in @($knoten)) { if ([int]$k['number'] -gt $n) { $n = [int]$k['number'] } }; return $n }
    function Measure-Alte($nummern, [int]$neueste) { return @($nummern | Where-Object { $_ -le $neueste }).Count }
    $maxIssue = Get-Neueste $vorher['data']['repository']['issues']['nodes']
    $maxPr = Get-Neueste $vorher['data']['repository']['pullRequests']['nodes']
    $altIssues = Measure-Alte $nrIssues.Keys $maxIssue
    $altPrs = Measure-Alte $nrPrs.Keys $maxPr
    $altPrsInIssues = Measure-Alte $nrPrsInIssues.Keys $maxPr
    $altRev = Measure-Alte $nrRev.Keys $maxPr
    # The board is read page by page; every page reports the number of cards at its own moment.
    $istBoard = 0; $staende = @()
    foreach ($seite in $board) {
        $it = $seite['data']['user']['projectV2']['items']; $istBoard += @($it['nodes']).Count; $staende += [int]$it['totalCount']
        foreach ($karte in @($it['nodes'])) { if ([int]$karte['fieldValues']['totalCount'] -gt @($karte['fieldValues']['nodes']).Count) { $abgeschnitten++ } }
    }
    $stand = @($staende | Measure-Object -Minimum -Maximum)[0]
    $vonBoard = [int]$stand.Minimum; $bisBoard = [int]$stand.Maximum
    function Format-Soll([int]$von, [int]$bis) { if ($von -eq $bis) { "$von" } else { "$von zu Beginn, $bis am Ende" } }
    # $alt = what was there before the download (all of it must be saved), $ist = all that was saved.
    function Test-Zahl([int]$alt, [int]$ist, [int]$von, [int]$bis) { return ($alt -ge $von -and $ist -le $bis) }
    $zeilen = @(
        "Issues:        gesichert $istIssues, GitHub $(Format-Soll $vonIssues $bisIssues)",
        "Pull Requests: gesichert $istPrs (in der Issue-Liste $istPrsInIssues, mit Reviews $istRev), GitHub $(Format-Soll $vonPrs $bisPrs)",
        "Board-Karten:  gesichert $istBoard, GitHub $(Format-Soll $vonBoard $bisBoard)",
        "Davon vor dem Herunterladen schon da (bis Issue #$maxIssue, PR #$maxPr): Issues $altIssues von $vonIssues, Pull Requests $altPrs, in der Issue-Liste $altPrsInIssues, mit Reviews $altRev von $vonPrs",
        "Abgeschnitten (Reviews oder Kartenfelder ueber der Abfragegrenze): $abgeschnitten")
    Write-Utf8 (Join-Path $dir 'zaehlung.txt') (($zeilen -join "`r`n") + "`r`n")
    if ($abgeschnitten -gt 0) { throw "Abfrage abgeschnitten: $abgeschnitten Eintraege haben mehr Reviews oder Kartenfelder, als die Abfrage liefert" }
    $passt = (Test-Zahl $altIssues $istIssues $vonIssues $bisIssues) -and (Test-Zahl $altPrs $istPrs $vonPrs $bisPrs) -and
        (Test-Zahl $altPrsInIssues $istPrsInIssues $vonPrs $bisPrs) -and (Test-Zahl $altRev $istRev $vonPrs $bisPrs) -and
        (Test-Zahl $istBoard $istBoard $vonBoard $bisBoard)
    if (-not $passt) {
        throw "Zaehlung stimmt nicht: $($zeilen -join '; ')"
    }
    return "GitHub $istIssues Issues, $istPrs PRs, $istBoard Board-Karten"
}

# Tool versions as a text file; a tool that is not installed is noted, not an error.
function Save-Werkzeuge([string]$datei) {
    $blender = 'blender'
    if (-not (Get-Command blender -ErrorAction SilentlyContinue)) {
        # Looks only in Program Files of the system drive and of the drive of the repository, never on the backup drive.
        $wurzeln = @($env:ProgramFiles, (Join-Path ([IO.Path]::GetPathRoot($Repo)) 'Program Files')) | Select-Object -Unique
        $b = @($wurzeln | ForEach-Object { Get-ChildItem -Path (Join-Path $_ 'Blender Foundation\*\blender.exe') -ErrorAction SilentlyContinue })[0]
        if ($b) { $blender = $b.FullName }
    }
    $liste = @(
        @('.NET SDK', 'dotnet', @('--version'), $Repo),
        @('.NET SDKs', 'dotnet', @('--list-sdks'), $Repo),
        @('dotnet tool list (lokal)', 'dotnet', @('tool', 'list'), $Repo),
        @('Git', 'git', @('--version'), $null),
        @('GitHub CLI', $Gh, @('--version'), $null),
        @('Blender', $blender, @('--version'), $null),
        @('Python', 'python', @('--version'), $null),
        @('PowerShell', 'powershell', @('-NoProfile', '-Command', '$PSVersionTable.PSVersion.ToString()'), $null))
    $text = New-Object System.Text.StringBuilder
    [void]$text.AppendLine("Werkzeug-Versionen, gesichert $(Get-Date -Format 'yyyy-MM-dd HH:mm')")
    foreach ($w in $liste) {
        $r = Start-Cli $w[1] $w[2] $w[3] 60
        $antwort = if ($r.Code -eq -1) { 'nicht gefunden' } elseif ($r.Code -eq -2) { $r.Err } else { ($r.Out + $r.Err).Trim() }
        [void]$text.AppendLine(''); [void]$text.AppendLine("== $($w[0]) ($($w[1]))"); [void]$text.AppendLine($antwort)
    }
    Write-Utf8 $datei $text.ToString()
    return 'Werkzeug-Versionen'
}

# A part that fails halfway must not leave files that were never checked for keys: the whole copy of this part is removed.
function Remove-Teilkopie([string]$dir, [string]$meldung) {
    $m = Hide-Fehler $meldung
    try { Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction Stop; return $m + ' (Teilkopie entfernt, nichts ungeprueftes im Ziel)' }
    catch { return $m + ' (Teilkopie konnte NICHT entfernt werden: ' + (Hide-Fehler $dir) + ')' }
}
# Check of a copy: names, then key-like patterns in the text of every file (a hit removes the file), then the file count.
# $st: Kopiert (int, counted by the copy) and Raus (list of the names of removed files); both are updated.
function Test-Kopie([string]$dir, [string[]]$benannt, $st) {
    $wurzel = (Get-Item -LiteralPath $dir).FullName
    $falsch = @(Get-ChildItem -LiteralPath $dir -Recurse -Force | Where-Object { $_.Name -match $script:verboten -and -not ($_.PSIsContainer -eq $false -and $_.DirectoryName -eq $wurzel -and $benannt -contains $_.Name) })
    if ($falsch.Count -gt 0) { $bsp = ''; if (-not $NurZahlen) { $bsp = " (z. B. $($falsch[0].Name))" }; throw "Kopie enthaelt $($falsch.Count) verbotene Namen$bsp" }
    foreach ($f in @(Get-ChildItem -LiteralPath $dir -Recurse -File -Force)) {
        if (Test-Schluessel $f.FullName) { $st.Raus.Add($f.Name); $st.Kopiert--; Remove-Item -LiteralPath $f.FullName -Force }
    }
    $ist = @(Get-ChildItem -LiteralPath $dir -Recurse -File -Force).Count
    if ($ist -ne $st.Kopiert) { throw "Kopie hat $ist Dateien, erwartet $($st.Kopiert)" }
}
# The count text of a part (numbers only) and, for the window, the names. $skip = links + name filter.
function Format-Auslassungen([string]$teil, [int]$skip, $st) {
    $ausg = $skip + $st.Raus.Count
    $t = "($ausg ausgelassen: $($script:namen.Count) Namensfilter, $($script:links.Count) Links, $($st.Raus.Count + $script:unlesbar.Count) Schluessel-Muster oder nicht lesbar)"
    if ($script:bereinigt.Count -gt 0) { $t += ", env-Werte entfernt in $($script:bereinigt.Count) Dateien" }
    if ($st.Raus.Count -gt 0) { $t += ", MIT AUSLASSUNGEN: $($st.Raus.Count) Dateien mit Schluessel-Muster" }
    if ($script:unlesbar.Count -gt 0) { $t += ", MIT AUSLASSUNGEN: $($script:unlesbar.Count) JSON-Dateien nicht lesbar" }
    $d = @()
    if ($script:bereinigt.Count -gt 0) { $d += "env-Werte entfernt in $($script:bereinigt -join ' ')" }
    if ($script:links.Count -gt 0) { $d += "Links nicht gefolgt: $($script:links -join ' ')" }
    if ($script:namen.Count -gt 0) { $d += "vom Namensfilter ausgelassen: $((@($script:namen | Select-Object -First 20) -join ' ')) $(if ($script:namen.Count -gt 20) { '(und ' + ($script:namen.Count - 20) + ' weitere)' })".TrimEnd() }
    if ($st.Raus.Count -gt 0) { $d += "MIT AUSLASSUNGEN (Schluessel-Muster): $($st.Raus -join ' ')" }
    if ($script:unlesbar.Count -gt 0) { $d += "JSON nicht lesbar, ausgelassen: $($script:unlesbar -join ' ')" }
    if ($d.Count -gt 0) { Add-Fenster "$teil im Einzelnen (nur Namen, nie Inhalte): $($d -join ', ')" }
    return $t
}
function Reset-Auslassungen { $script:links.Clear(); $script:namen.Clear(); $script:bereinigt.Clear(); $script:unlesbar.Clear() }

# Personal Claude setup: only the named parts, never conversations or credentials; the copy is checked afterwards.
# Returns the text for the ok line (numbers only); the names of what was left out go to the window.
function Save-Persoenlich([string]$dir) {
    if (-not (Test-Path -LiteralPath $ClaudeOrdner -PathType Container)) { throw "Claude-Ordner fehlt: $ClaudeOrdner" }
    New-Item -ItemType Directory -Path $dir | Out-Null
    Reset-Auslassungen
    try {
        $st = @{ Kopiert = 0; Raus = (New-Object System.Collections.Generic.List[string]) }; $skip = 0
        $benannt = @('skills', 'agents', 'commands', 'settings.json', 'keybindings.json', 'CLAUDE.md')
        foreach ($n in $benannt) {
            $q = Join-Path $ClaudeOrdner $n
            $it = Get-Item -LiteralPath $q -Force -ErrorAction SilentlyContinue
            if (-not $it) { continue }
            if ($it.Attributes -band [IO.FileAttributes]::ReparsePoint) { $script:links.Add($n); $skip++; continue }
            if ($it.PSIsContainer) {
                $r = Copy-Gefiltert $q (Join-Path $dir $n) $n
                $st.Kopiert += $r.Kopiert; $skip += $r.Uebersprungen
            } elseif ($n -match '\.json$') {   # settings.json and keybindings.json: the same cleaning, never the original
                $x = Save-Settings $q (Join-Path $dir $n)
                if ($x -eq 'ausgelassen') { $st.Raus.Add($n) } else { $st.Kopiert++; if ($x -eq 'bereinigt') { $script:bereinigt.Add($n) } }
            } else { Copy-Item -LiteralPath $q -Destination (Join-Path $dir $n); $st.Kopiert++ }
        }
        Test-Kopie $dir $benannt $st
    } catch { throw (Remove-Teilkopie $dir $_.Exception.Message) }
    return "Claude-Einrichtung $($st.Kopiert) Dateien " + (Format-Auslassungen 'Claude-persoenlich' $skip $st)
}
# The folder the skill links of the Claude folder point to: copied as its own part with the same filters, links inside are not followed.
function Save-Skills([string]$dir) {
    $it = $null
    try { $it = Get-Item -LiteralPath $SkillsOrdner -Force -ErrorAction Stop }
    catch [System.Management.Automation.ItemNotFoundException] { return 'ohne Skills-Ordner (nicht vorhanden)' }
    catch { throw 'Skills-Ordner nicht lesbar (kein Zugriff)' }
    if (-not $it.PSIsContainer) { return 'ohne Skills-Ordner (nicht vorhanden)' }
    if ($it.Attributes -band [IO.FileAttributes]::ReparsePoint) { return 'Skills-Ordner ist selbst ein Link (nicht gefolgt, 0 Skills gesichert)' }
    New-Item -ItemType Directory -Path $dir | Out-Null
    Reset-Auslassungen
    try {
        $st = @{ Kopiert = 0; Raus = (New-Object System.Collections.Generic.List[string]) }
        $r = Copy-Gefiltert $SkillsOrdner $dir 'skills'
        $st.Kopiert = $r.Kopiert
        Test-Kopie $dir @() $st
        $anzahl = @(Get-ChildItem -LiteralPath $dir -Directory -Force | Where-Object { @(Get-ChildItem -LiteralPath $_.FullName -Recurse -File -Force).Count -gt 0 }).Count
    } catch { throw (Remove-Teilkopie $dir $_.Exception.Message) }
    return "Skills $anzahl gesichert, $($st.Kopiert) Dateien " + (Format-Auslassungen 'Skills-agents' $r.Uebersprungen $st)
}
# Walks the vault without following links (junctions, symlinks: counted, never entered). Returns the files, the number of links and
# the outermost folders with obsidian in their name (.obsidian, .obsidian.bak, .obsidian-alt, obsidian, ...) at any depth (a nested vault has its own).
function Get-VaultListe([string]$wurzel) {
    $res = @{ Dateien = New-Object System.Collections.Generic.List[IO.FileInfo]; Links = 0; LinkNamen = New-Object System.Collections.Generic.List[string]; Obs = New-Object System.Collections.Generic.List[string] }
    $stapel = New-Object System.Collections.Generic.Stack[object]
    $stapel.Push(@($wurzel, $false))
    while ($stapel.Count -gt 0) {
        $e = $stapel.Pop(); $dir = $e[0]; $inObs = $e[1]
        foreach ($k in @(Get-ChildItem -LiteralPath $dir -Force)) {
            if ($k.Attributes -band [IO.FileAttributes]::ReparsePoint) { $res.Links++; $res.LinkNamen.Add($k.FullName.Substring($wurzel.Length).TrimStart('\', '/')); continue }
            if ($k.PSIsContainer) {
                $drin = $inObs
                if (-not $inObs -and $k.Name -match '(?i)obsidian') { $res.Obs.Add($k.FullName); $drin = $true }
                $stapel.Push(@($k.FullName, $drin))
            } else { $res.Dateien.Add($k) }
        }
    }
    return $res
}
# True if a part of a path below .obsidian (a folder or the file name) is one the name filter leaves out. Obsidian's own hotkeys.json is the one
# known name with "key" in it that holds no secret.
function Test-Namen([string]$rel) {
    foreach ($s in @($rel -split '[\\/]')) {
        $t = $s; if ($s -ieq 'hotkeys.json') { $t = 'x' }
        if ($t -match $script:verboten) { return $true }
    }
    return $false
}
# A folder of the vault with obsidian in its name: robocopy leaves out every *.json* file there (see the main part). Here the JSON files come back one
# by one: below plugins\ none (plugins keep keys in data.json, and the plugins are installed again from community-plugins.json); elsewhere only a name
# that ends exactly in .json, through the same cleaning as settings.json (env values and secret-named fields replaced, unreadable or key-like: left
# out); all other names with .json in them are left out. The other files robocopy copied as they are pass the name filter and the key patterns
# here (a hit removes the copy). $dateien: the files of the walk. Returns the counts; the names go to the window.
function Save-ObsidianJson([string]$quelle, [string]$ziel, $dateien) {
    $res = @{ Weg = 0; Pruefung = 0; Bereinigt = 0; Namen = 0; Raus = 0 }
    $weg = New-Object System.Collections.Generic.List[string]; $pruef = New-Object System.Collections.Generic.List[string]; $ber = New-Object System.Collections.Generic.List[string]
    $nam = New-Object System.Collections.Generic.List[string]; $raus = New-Object System.Collections.Generic.List[string]
    $vorn = $quelle + '\'
    foreach ($f in @($dateien | Where-Object { $_.FullName.StartsWith($vorn, [StringComparison]::OrdinalIgnoreCase) })) {
        $rel = $f.FullName.Substring($vorn.Length)
        $zielDatei = Join-Path $ziel $rel
        if ($f.Name -match $script:jsonName) {
            if ($rel -match '(^|[\\/])plugins[\\/]' -or $f.Name -notmatch '(?i)\.json$') { $res.Weg++; $weg.Add($rel); continue }
            if (Test-Namen $rel) { $res.Namen++; $nam.Add($rel); continue }
            New-Item -ItemType Directory -Path (Split-Path -Parent $zielDatei) -Force | Out-Null
            $x = Save-Settings $f.FullName $zielDatei
            if ($x -eq 'ausgelassen') { $res.Pruefung++; $pruef.Add($rel) } elseif ($x -eq 'bereinigt') { $res.Bereinigt++; $ber.Add($rel) }
        } elseif (Test-Namen $rel) {
            $res.Namen++; $nam.Add($rel)
            if (Test-Path -LiteralPath $zielDatei) { Remove-Item -LiteralPath $zielDatei -Force }
        } elseif ((Test-Path -LiteralPath $zielDatei) -and (Test-Schluessel $zielDatei)) {
            $res.Raus++; $raus.Add($rel); Remove-Item -LiteralPath $zielDatei -Force
        }
    }
    $pre = ".obsidian im Einzelnen (nur Namen, nie Inhalte): "
    if ($weg.Count -gt 0) { Add-Fenster "${pre}JSON ausgelassen: $($weg -join ' ')" }
    if ($pruef.Count -gt 0) { Add-Fenster "${pre}MIT AUSLASSUNGEN (JSON nicht lesbar oder Schluessel-Muster): $($pruef -join ' ')" }
    if ($ber.Count -gt 0) { Add-Fenster "${pre}env-Werte und Geheimnis-Felder entfernt in $($ber -join ' ')" }
    if ($nam.Count -gt 0) { Add-Fenster "${pre}vom Namensfilter ausgelassen: $($nam -join ' ')" }
    if ($raus.Count -gt 0) { Add-Fenster "${pre}MIT AUSLASSUNGEN (Schluessel-Muster): $($raus -join ' ')" }
    return $res
}
function Save-Lokal([string]$dir) {
    $q = Join-Path $Repo '.claude\settings.local.json'
    if (-not (Test-Path -LiteralPath $q)) { return 'ohne lokale Repository-Einstellung' }
    New-Item -ItemType Directory -Path $dir | Out-Null
    $st = Save-Settings $q (Join-Path $dir 'settings.local.json')
    if ($st -eq 'ausgelassen') { return 'lokale Repository-Einstellung MIT AUSLASSUNGEN (settings.local.json: nicht lesbar oder Schluessel-Muster)' }
    if ($st -eq 'bereinigt') { return 'lokale Repository-Einstellung (env-Werte entfernt)' }
    return 'lokale Repository-Einstellung'
}

# The target in a source or a source itself: robocopy would copy the target into itself without end, and a backup inside the thing it saves is
# no backup. Checked before the first thing is written (issue #1184). Links are resolved first, so a target that reaches a source through a
# junction is found too. The message names the part, never a path.
# 8.3 short names (REPOSI~1) are turned into the long name by the system: for the deepest part that exists, the rest is appended as given.
if (-not ('DsLang' -as [type])) {
    Add-Type -TypeDefinition 'using System; using System.Text; using System.Runtime.InteropServices; public static class DsLang { [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern uint GetLongPathNameW(string kurz, StringBuilder lang, uint n); public static string Lang(string p) { var sb = new StringBuilder(2048); uint r = GetLongPathNameW(p, sb, 2048); return (r > 0 && r < 2048) ? sb.ToString() : p; } }'
}
# Identity of a folder (volume serial number + file id of the opened folder): the same folder has the same identity under every spelling
# (subst or mapped drive, mount folder, junction, short name). A link is followed by CreateFile, so a link and its goal are the same.
if (-not ('DsId' -as [type])) {
    Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class DsId { [StructLayout(LayoutKind.Sequential)] struct FT { public uint L; public uint H; } [StructLayout(LayoutKind.Sequential)] struct BHFI { public uint Attr; public FT C; public FT A; public FT W; public uint Vol; public uint SizeH; public uint SizeL; public uint Links; public uint IdH; public uint IdL; } [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateFileW(string n, uint acc, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl); [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetFileInformationByHandle(IntPtr h, out BHFI i); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); public static string Id(string p) { IntPtr h = CreateFileW(p, 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero); if (h == new IntPtr(-1)) return null; try { BHFI i; if (!GetFileInformationByHandle(h, out i)) return null; return i.Vol.ToString("x") + ":" + i.IdH.ToString("x") + ":" + i.IdL.ToString("x"); } finally { CloseHandle(h); } } }'
}
function Get-Lang([string]$pfad) {
    try {
        $rest = New-Object System.Collections.ArrayList; $p = $pfad
        while ($p -and -not (Test-Path -LiteralPath $p)) {
            $up = Split-Path -Parent $p
            if (-not $up -or $up -eq $p) { return $pfad }
            [void]$rest.Insert(0, (Split-Path -Leaf $p)); $p = $up
        }
        $l = [DsLang]::Lang($p)
        foreach ($t in $rest) { $l = Join-Path $l $t }
        return $l
    } catch { return $pfad }
}
function Get-Echt([string]$pfad) { return (Get-Lang (Get-EchtRoh (Get-Lang $pfad))) }
function Get-EchtRoh([string]$pfad) {
    try {
        $p = $pfad
        for ($runde = 0; $runde -lt 16; $runde++) {
            $wurzel = [IO.Path]::GetPathRoot($p)
            if (-not $wurzel) { return $p }
            $teile = @($p.Substring($wurzel.Length) -split '[\\/]' | Where-Object { $_ -ne '' })
            $akt = $wurzel; $neuerLink = $false
            foreach ($teil in $teile) {
                $next = Join-Path $akt $teil
                $it = Get-Item -LiteralPath $next -Force -ErrorAction SilentlyContinue
                if ($it -and ($it.Attributes -band [IO.FileAttributes]::ReparsePoint) -and $it.Target) {
                    $z = [string]@($it.Target)[0]
                    if (-not [IO.Path]::IsPathRooted($z)) { $z = Join-Path $akt $z }
                    $akt = [IO.Path]::GetFullPath($z).TrimEnd('\', '/'); $neuerLink = $true
                } else { $akt = $next }
            }
            if (-not $neuerLink) { return $akt }
            $p = $akt
        }
        return $p
    } catch { return $pfad }
}
function Test-Innerhalb([string]$unten, [string]$oben) {
    return (($unten.TrimEnd('\', '/') + '\').StartsWith(($oben.TrimEnd('\', '/') + '\'), [StringComparison]::OrdinalIgnoreCase))
}
$quellen = @(, @('Repository', $Repo))
if (-not $OhneVault) { $quellen += , @('Vault', $Vault) }
if (-not $OhnePersoenlich) { $quellen += , @('Claude-Ordner', $ClaudeOrdner); $quellen += , @('Skills-Ordner', $SkillsOrdner) }
$zielWege = @($Ziel, (Get-Echt $Ziel))
foreach ($q in $quellen) {
    foreach ($qw in @($q[1], (Get-Echt $q[1]))) {
        foreach ($zw in $zielWege) {
            if (Test-Innerhalb $zw $qw) { "Ziel liegt in der Quelle $($q[0]) oder ist sie: Sicherung abgebrochen, nichts geschrieben"; exit 2 }
        }
    }
}

# Second barrier, by identity: every existing folder on the way from the target up to the root is compared with every source. This closes the
# classes of spelling (subst drive, mapped drive, mount folder) that the text comparison above cannot know. If the identity of an existing
# folder cannot be found out, the run is aborted instead of going on.
$quellenId = @()
function Test-Da([string]$p) { try { return [bool](Test-Path -LiteralPath $p -ErrorAction Stop) } catch { return $false } }
foreach ($q in $quellen) {
    if (Test-Da $q[1]) {
        $i = [DsId]::Id($q[1])
        if (-not $i) { "Identitaet der Quelle $($q[0]) nicht bestimmbar: Sicherung abgebrochen, nichts geschrieben"; exit 2 }
        $quellenId += , @($q[0], $i)
    }
}
$stufe = $Ziel
while ($stufe) {
    if (Test-Da $stufe) {
        $i = [DsId]::Id($stufe)
        if (-not $i) { "Identitaet eines Ordners im Ziel-Pfad nicht bestimmbar: Sicherung abgebrochen, nichts geschrieben"; exit 2 }
        foreach ($qi in $quellenId) {
            if ($qi[1] -eq $i) { "Ziel liegt in der Quelle $($qi[0]) oder ist sie: Sicherung abgebrochen, nichts geschrieben"; exit 2 }
        }
    }
    $hoch = Split-Path -Parent $stufe
    if (-not $hoch -or $hoch -eq $stufe) { break }
    $stufe = $hoch
}

try {
    $ordner = Join-Path $Ziel $Datum
    if (Test-Path -LiteralPath $ordner) { $ordner = Join-Path $Ziel ($Datum + '-' + (Get-Date -Format 'HHmmss')) }
    # No -Force: if even the fallback folder exists, the run fails instead of writing into an older backup.
    New-Item -ItemType Directory -Path $ordner | Out-Null

    $bundle = Join-Path $ordner 'silver-and-ash.bundle'
    $old = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    & git -C $Repo bundle create $bundle --all 2>&1 | Out-Null
    $code = $LASTEXITCODE
    if ($code -eq 0) { & git -C $Repo bundle verify $bundle 2>&1 | Out-Null; $code = $LASTEXITCODE }
    $refs = @(& git -C $Repo bundle list-heads $bundle 2>$null).Count
    $ErrorActionPreference = $old
    if ($code -ne 0 -or $refs -eq 0) { "Sicherung GESCHEITERT: git bundle (Exitcode $code, $refs Refs) in $(Hide-Fehler $ordner)"; exit 1 }
    $mb = [math]::Round((Get-Item -LiteralPath $bundle).Length / 1MB, 1)

    $vaultText = 'ohne Vault'
    if (-not $OhneVault) {
        $vaultZiel = Join-Path $ordner 'Obsidian-Gamedev'
        $vaultLog = Join-Path $ordner 'robocopy-vault.log'
        try {
            $liste = Get-VaultListe $Vault
            # The notes go as they are. Every folder with obsidian in its name (any depth) is left out here and copied on its own without any
            # *.json* file (plugins keep keys in plugins\*\data.json). /XJ: links (junctions, symlinks) are never followed.
            $xd = @(); if ($liste.Obs.Count -gt 0) { $xd = @('/XD') + @($liste.Obs) }
            & robocopy.exe $Vault $vaultZiel /E /XJ /R:1 /W:1 /NFL /NDL /NP @xd "/LOG:$vaultLog" | Out-Null
            # robocopy: 0 to 7 = copied (with or without extras), 8 and above = at least one file failed
            if ($LASTEXITCODE -ge 8) { throw "robocopy des Vaults (Exitcode $LASTEXITCODE), Log in $ordner" }
            $obs = @{ Weg = 0; Pruefung = 0; Bereinigt = 0; Namen = 0; Raus = 0 }
            foreach ($o in $liste.Obs) {
                $relO = $o.Substring($Vault.Length).TrimStart('\', '/')
                $obsZiel = Join-Path $vaultZiel $relO
                & robocopy.exe $o $obsZiel /E /XJ /R:1 /W:1 /NFL /NDL /NP /XF '*.json*' "/LOG+:$vaultLog" | Out-Null
                if ($LASTEXITCODE -ge 8) { throw "robocopy von .obsidian (Exitcode $LASTEXITCODE), Log in $ordner" }
                $x = Save-ObsidianJson $o $obsZiel $liste.Dateien
                $obs.Weg += $x.Weg; $obs.Pruefung += $x.Pruefung; $obs.Bereinigt += $x.Bereinigt; $obs.Namen += $x.Namen; $obs.Raus += $x.Raus
            }
            if ($liste.LinkNamen.Count -gt 0) { Add-Fenster "Vault im Einzelnen (nur Namen, nie Inhalte): Links nicht gefolgt: $($liste.LinkNamen -join ' ')" }
            $quelle = $liste.Dateien.Count - $obs.Weg - $obs.Pruefung - $obs.Namen - $obs.Raus
            $kopie = @(Get-ChildItem -LiteralPath $vaultZiel -Recurse -File -Force).Count
            if ($kopie -ne $quelle) { throw "Vault hat $quelle Dateien, die Kopie $kopie ($ordner)" }
        } catch {
            # No raw files stay behind in the target after a failure of the vault part.
            if (Test-Path -LiteralPath $vaultZiel) { "Sicherung GESCHEITERT: " + (Remove-Teilkopie $vaultZiel $_.Exception.Message) } else { "Sicherung GESCHEITERT: " + (Hide-Fehler $_.Exception.Message) }
            exit 1
        }
        $vaultText = "Vault $kopie Dateien"
        $obsTeile = @()
        if ($obs.Weg -gt 0) { $obsTeile += "$($obs.Weg) JSON ausgelassen (plugins und andere Namen)" }
        if ($obs.Pruefung -gt 0) { $obsTeile += "MIT AUSLASSUNGEN: $($obs.Pruefung) JSON nicht lesbar oder mit Schluessel-Muster" }
        if ($obs.Bereinigt -gt 0) { $obsTeile += "env-Werte entfernt in $($obs.Bereinigt) JSON" }
        if ($obs.Namen -gt 0) { $obsTeile += "$($obs.Namen) Namensfilter" }
        if ($obs.Raus -gt 0) { $obsTeile += "MIT AUSLASSUNGEN: $($obs.Raus) Dateien mit Schluessel-Muster" }
        if ($obsTeile.Count -gt 0) { $vaultText += " (.obsidian: $($obsTeile -join ', '))" }
        if ($liste.Links -gt 0) { $vaultText += ", $($liste.Links) Links nicht gesichert" }
    }

    $fehler = New-Object System.Collections.Generic.List[string]
    $zusatz = New-Object System.Collections.Generic.List[string]
    function Run-Teil([string]$name, [scriptblock]$block) {
        try { $t = & $block | Select-Object -Last 1; if ($t) { $zusatz.Add([string]$t) } }
        catch { $fehler.Add($name); "Teil $name GESCHEITERT: $(Hide-Fehler $_.Exception.Message)" }
    }

    if (-not $OhneGitHub) { Run-Teil 'GitHub' { Save-GitHub (Join-Path $ordner 'GitHub') } }
    Run-Teil 'Werkzeug-Versionen' { Save-Werkzeuge (Join-Path $ordner 'Werkzeug-Versionen.txt') }
    if (-not $OhnePersoenlich) {
        Run-Teil 'Claude-persoenlich' { Save-Persoenlich (Join-Path $ordner 'Claude-persoenlich') }
        Run-Teil 'Skills' { Save-Skills (Join-Path $ordner 'Skills-agents') }
        Run-Teil 'Repository-lokal' { Save-Lokal (Join-Path $ordner 'Repository-lokal') }
    }

    $staende = @(Get-ChildItem -LiteralPath $Ziel -Directory).Count
    $frei = [math]::Round((New-Object IO.DriveInfo $laufwerk).AvailableFreeSpace / 1GB, 0)
    $teile = if ($zusatz.Count -gt 0) { ', ' + ($zusatz -join ', ') } else { '' }
    Write-Fenster
    if ($fehler.Count -gt 0) {
        "Sicherung GESCHEITERT: Teil $($fehler -join ', ') ($(Hide-Fehler $ordner)); geschrieben: Bundle $mb MB, $vaultText$teile"
        exit 1
    }
    "Sicherung ok: $(Hide-Pfad $ordner), Bundle $mb MB mit $refs Refs, $vaultText, $staende Staende im Ziel, $frei GB frei$teile"
    exit 0
} catch {
    "Sicherung GESCHEITERT: $(Hide-Fehler $_.Exception.Message)"
    exit 1
}
