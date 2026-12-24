# PreToolUse hook for Bash and PowerShell.
# 1. Blocks commands whose effect cannot be undone (also in the 'git -C <dir> ...' form,
#    which the prefix-based deny rules in settings.json do not catch).
#    1c. Blocks release tags while problems from a playtest are open (tools/release-sperre.ps1).
# 2. Checks a pull request before it is created (changelog, asset provenance).
# 3. Allows 'gh pr merge' only as auto-merge, only with review and tester status,
#    and never for guardrail pull requests.
# Exit code 2 blocks the command and shows the message to Claude.
# Keep this file ASCII-only.

[Console]::InputEncoding = New-Object System.Text.UTF8Encoding $false
$data = [Console]::In.ReadToEnd() | ConvertFrom-Json

function Block([string]$message) {
    [Console]::Error.WriteLine($message)
    exit 2
}

$command = [string]$data.tool_input.command
if (-not $command) { exit 0 }
if ($data.cwd -and (Test-Path -LiteralPath $data.cwd)) { Set-Location -LiteralPath $data.cwd }

# Text inside heredocs, here-strings and quotes (commit messages, PR bodies) is not a command:
# blank it out first, so a description that mentions a blocked command is not blocked itself.
$bare = $command
$bare = [regex]::Replace($bare, '(?s)<<-?\s*[''"]?(\w+)[''"]?.*?\r?\n\s*\1\b', '')
$bare = [regex]::Replace($bare, '(?s)@''.*?''@|@".*?"@', '')
$bare = $bare -replace '"[^"]*"', '""' -replace "'[^']*'", "''"
$git = '(?i)\bgit\b[^|;&\r\n]*'

# --- 1. Irreversible commands -------------------------------------------------

if ($bare -match ($git + '\bpush\b[^|;&\r\n]*(--force|\s-f\b|\s\+\S)')) {
    Block 'Blocked: force push overwrites history on GitHub and cannot be undone. Push normally; if the branch diverged, merge main into it.'
}
if ($bare -match ($git + '\bpush\b[^|;&\r\n]*[\s:]main(\s|$)')) {
    Block 'Blocked: never push to main directly. Open a pull request.'
}
if ($bare -match ($git + '\breset\b[^|;&\r\n]*--hard')) {
    Block 'Blocked: git reset --hard deletes uncommitted work. Commit or stash first, or restore single files with: git restore <file>.'
}
if ($bare -match ($git + '\bclean\b[^|;&\r\n]*\s-[a-z]*f')) {
    Block 'Blocked: git clean -f deletes untracked files for good. Delete the specific files you mean instead.'
}
if ($bare -match ($git + '\b(checkout\s+--|restore)\s+(--worktree\s+)?\.(\s|$)')) {
    Block 'Blocked: this throws away every uncommitted change in the folder. Restore single files by name instead.'
}
if ($bare -match '(?i)--no-verify\b') {
    Block 'Blocked: --no-verify skips checks. Fix what the check reports.'
}
if ($bare -match ($git + '\bconfig\b[^|;&\r\n]*user\.email')) {
    Block 'Blocked: the commit e-mail stays the noreply address. A different address in a public commit cannot be taken back.'
}
if ($bare -match '(?i)\bgh\s+(repo\s+delete|release\s+delete)\b') {
    Block 'Blocked: deleting the repository or a release is the human''s decision.'
}
if ($bare -match '(?i)\bgh\s+api\b[^|;&\r\n]*(-X|--method)[\s=]*DELETE') {
    Block 'Blocked: DELETE calls against the GitHub API are the human''s decision.'
}
if ($bare -match '(?i)\bgh\s+api\b[^|;&\r\n]*rulesets[^|;&\r\n]*(-X|--method)[\s=]*(PUT|PATCH|POST)' -or
    $bare -match '(?i)\bgh\s+api\b[^|;&\r\n]*(-X|--method)[\s=]*(PUT|PATCH|POST)[^|;&\r\n]*rulesets') {
    Block 'Blocked: the branch protection of main is changed by the human only.'
}

# --- 1b. Wait loops need a time limit ------------------------------------------
# A loop that sleeps until some text appears in a file runs forever when that text never comes
# (German test output says 'Fehler!', not 'Failed'; a Blender run may end without 'Blender quit').
# Such loops ran for hours and days unnoticed. So every sleeping until/while loop needs an upper
# bound: a 'timeout <seconds>' wrapper, $SECONDS, a counter compared with -lt/-le/-gt/-ge,
# or in PowerShell a deadline via Get-Date or a Stopwatch. for-loops over a fixed range are fine.

# Checked on the command with quotes kept (only heredocs, here-strings and -m messages removed),
# because loops are often wrapped: bash -c "until ...; do sleep 10; done".
$loop = [regex]::Replace($command, '(?s)<<-?\s*[''"]?(\w+)[''"]?.*?\r?\n\s*\1\b', '')
$loop = [regex]::Replace($loop, '(?s)@''.*?''@|@".*?"@', '')
$loop = [regex]::Replace($loop, '(?i)\s(-m|--message|--body|--title)[\s=]+("[^"]*"|''[^'']*'')', ' ')
$sleeps = $loop -match '(?i)\bsleep\b|\bStart-Sleep\b'
$openLoop = $loop -match '(?i)(^|[;&|\s{("''])(until|while)\b' -or $loop -match '(?i)\bdo\s*\{[^}]*\}\s*(until|while)\b'
if ($sleeps -and $openLoop) {
    $bounded = $loop -match '(?i)\btimeout\s+(-\S+\s+)*\d' -or
               $loop -match '\$SECONDS\b' -or
               $loop -match '(?i)\s-(lt|le|gt|ge)\s' -or
               $loop -match '(?i)\bGet-Date\b|\bStopwatch\b|\$deadline\b'
    if (-not $bounded) {
        Block ('Blocked: this wait loop has no time limit. If the text or file it waits for never comes, it runs for hours. ' +
               'Give it an upper bound, e.g.  timeout 3600 bash -c ''until grep -q ...; do sleep 10; done''  or count rounds: ' +
               'n=0; until ... || [ $n -ge 360 ]; do sleep 10; n=$((n+1)); done.  ' +
               'Better still: wait for the exit code of the process, not for a word in its output (dotnet test prints German words like "Fehler!").')
    }
}

# --- 1c. Release gate ----------------------------------------------------------
# No release while problems from a playtest are open (order of the human, 2026-12-24). The hard gate is the first job
# of .github/workflows/release.yml; this stops a session before the tag exists at all, because tags are never moved.
# The exception label is set by the human only, so a session can neither set it nor take an issue out of the count.

$labelCommand = [regex]::Replace($command, '(?i)\s(-b|--body|-t|--title|-m|--message)[\s=]+("[^"]*"|''[^'']*'')', ' ')
if ($labelCommand -match '(?i)\bgh\s+issue\s+(edit|create)\b[^|;&\r\n]*(--add-label|--label|\s-l)[\s=]+\S*release-ausnahme' -or
    $labelCommand -match '(?i)\bgh\s+api\b[^|;&\r\n]*labels[^|;&\r\n]*release-ausnahme') {
    Block 'Blocked: the label release-ausnahme lets an open playtest problem through the release gate. Only the human sets it.'
}
if ($labelCommand -match '(?i)\bgh\s+issue\s+edit\b[^|;&\r\n]*--remove-label[\s=]+\S*spieltest' -or
    $labelCommand -match '(?i)\bgh\s+label\s+(delete|edit)\s+["'']?(spieltest|release-ausnahme)\b') {
    Block 'Blocked: the label spieltest feeds the release gate. Only the human takes it off an issue or changes the label.'
}

$tagsRelease = $bare -match '(?i)\bgit\b(\s+-c\s+\S+)*\s+tag\s+(?!-l\b|-n|-d\b|--(list|delete|sort|contains|no-contains|merged|no-merged|points-at|format|column)\b)["''a-z-]' -or
    $bare -match ($git + '\bpush\b[^|;&\r\n]*(\s--(follow-)?tags\b|[\s:/]v\d+\.\d)') -or
    $bare -match '(?i)\bgh\s+release\s+create\b'
if ($tagsRelease) {
    $gate = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'tools/release-sperre.ps1'
    $answer = & powershell -NoProfile -ExecutionPolicy Bypass -File $gate
    if ($LASTEXITCODE -ne 0) { Block ("Blocked: release gate.`n" + ($answer -join "`n")) }
}

# --- 2. Before a pull request is created --------------------------------------

if ($bare -match '(?i)\bgh\s+pr\s+create\b') {
    $files = @(git diff --name-only origin/main...HEAD 2>$null)

    $title = ''
    if ($command -match '(?i)--title[\s=]+["'']([^"'']+)') { $title = $Matches[1] }
    $invisibleKind = $title -match '^(refactor|test|chore|ci|docs|build)(\(.+\))?:'
    $touchesGame = $files | Where-Object { $_ -match '^(src/|assets/)' }
    if ($touchesGame -and -not $invisibleKind -and ($files -notcontains 'CHANGELOG.md')) {
        Block 'Blocked: this branch changes src/ or assets/ but not CHANGELOG.md. Add the visible change under "Unveroeffentlicht" (feat/fix), or use a refactor:/test:/chore: title if players cannot see it.'
    }

    $assetPattern = '^assets/.+\.(wav|ogg|mp3|flac|png|jpg|jpeg|bmp|obj|glb|gltf|fbx|blend|ttf|otf)$'
    $newAssets = @($files | Where-Object { $_ -match $assetPattern -and (Test-Path -LiteralPath $_) })
    if ($newAssets.Count -gt 0) {
        $provenance = ''
        if (Test-Path -LiteralPath 'assets/HERKUNFT.md') { $provenance = [IO.File]::ReadAllText((Resolve-Path 'assets/HERKUNFT.md')) }
        $missing = @($newAssets | Where-Object { $provenance -notmatch [regex]::Escape(($_ -replace '^assets/', '')) })
        if ($missing.Count -gt 0) {
            Block ("Blocked: these asset files have no entry in assets/HERKUNFT.md (file, generating script, date):`n  " + ($missing -join "`n  "))
        }
    }
}

# --- 3. Merging ---------------------------------------------------------------

if ($bare -match '(?i)\bgh\s+pr\s+merge\b') {
    if ($bare -notmatch '(?i)--auto\b') {
        Block 'Blocked: Claude never merges directly. Use: gh pr merge <nr> --auto --merge. GitHub then merges once CI, review and tester are green.'
    }
    try {
        $number = ''
        if ($bare -match '(?i)\bgh\s+pr\s+merge\s+(\d+)') { $number = $Matches[1] }
        $viewArgs = @('pr', 'view')
        if ($number) { $viewArgs += $number }
        $viewArgs += @('--json', 'number,headRefOid,files')
        $pr = (& gh @viewArgs) | ConvertFrom-Json
        if (-not $pr.headRefOid) { throw 'pull request not found' }

        $guardrail = @($pr.files | ForEach-Object { $_.path } | Where-Object { $_ -match '^(CLAUDE\.md$|\.claude/|\.github/|docs/entscheidungen/)' })
        if ($guardrail.Count -gt 0) {
            Block ("Blocked: pull request #$($pr.number) changes guardrail files. Only the human merges it:`n  " + ($guardrail -join "`n  "))
        }

        $repo = (& gh repo view --json nameWithOwner | ConvertFrom-Json).nameWithOwner
        $status = (& gh api "repos/$repo/commits/$($pr.headRefOid)/status") | ConvertFrom-Json
        foreach ($context in 'review', 'tester') {
            $entry = $status.statuses | Where-Object { $_.context -eq $context } | Select-Object -First 1
            if (-not $entry -or $entry.state -ne 'success') {
                $state = if ($entry) { $entry.state } else { 'missing' }
                Block "Blocked: commit status '$context' on the latest commit of #$($pr.number) is '$state'. A fresh $context session must approve first. The author never sets this status."
            }
        }
    }
    catch {
        Block "Blocked: could not verify the pull request before merging ($($_.Exception.Message)). Nothing was merged."
    }
}

exit 0
