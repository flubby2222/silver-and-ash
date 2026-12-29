# Test for .claude/hooks/schluessel-check.ps1 (issue #1386): builds small git repositories in a temporary
# folder (with a local bare repository as remote), feeds the hook the way Claude Code does (JSON on stdin)
# and checks exit code and message. Nothing leaves the machine.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\schluessel-check.tests.ps1              # all cases must pass
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\schluessel-check.tests.ps1 -Gegenprobe  # one part after the other is
#       # taken out of a copy of the hook; the case that stands for it must turn red. Exit 0 = every part is covered.
# The test patterns are put together here at run time: never write a complete one into this file.
# Keep this file ASCII-only.
param([switch]$Gegenprobe)
# Temp files go to tmp\t of this worktree (#1563). A copy of this test (-Gegenprobe) has no helper beside it and
# inherits the redirected variables from the caller.
$umlenken = Join-Path $PSScriptRoot 'temp-umlenken.ps1'
if (Test-Path -LiteralPath $umlenken) { . $umlenken }

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$originalHook = Join-Path $repo '.claude/hooks/schluessel-check.ps1'
$work = Join-Path ([IO.Path]::GetTempPath()) ('schluessel-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
$utf8 = New-Object Text.UTF8Encoding $false

# --- invented values, put together from parts ---------------------------------
$anthropic = 'sk-' + 'ant-' + 'api03-' + ('Qx7v' * 10)
$githubToken = 'gh' + 'p_' + ('Qx7v' * 9)
$githubFine = 'github' + '_pat_' + ('Qx7v_' * 8)
$awsId = 'AK' + 'IA' + ('QX7V' * 4)
$awsSecretValue = 'Qx7v/Qx+' * 5
$awsSecret = 'aws_secret_access' + '_key = "' + $awsSecretValue + '"'
$google = 'AI' + 'za' + ('Qx7v-' * 7)
$googleOAuth = 'GOC' + 'SPX-' + ('Qx7v' * 7)
$pem = '-----BEGIN ' + 'OPENSSH PRIVATE ' + 'KEY-----'
$values = @($anthropic, $githubToken, $githubFine, $awsId, $awsSecretValue, $google, $googleOAuth, $pem)
# No message may contain any of these, not even in part.
$fragments = @('Qx7v', 'QX7V', 'BEGIN OPENSSH')

function Invoke-G([string]$dir) {
    $rest = $args
    $ErrorActionPreference = 'Continue'
    $out = & git -C $dir @rest 2>&1
    if ($LASTEXITCODE -ne 0 -and $rest[0] -ne 'merge') { throw "git $($rest -join ' ') failed: $out" }
    return $out
}
function Set-File([string]$dir, [string]$name, [string]$content, $encoding = $utf8) {
    $path = Join-Path $dir $name
    New-Item -ItemType Directory -Path (Split-Path -Parent $path) -Force | Out-Null
    [IO.File]::WriteAllText($path, $content, $encoding)
}
function Add-Commit([string]$dir, [string]$name, [string]$content, [string]$message = 'change') {
    Set-File $dir $name $content
    Invoke-G $dir add -- $name | Out-Null
    Invoke-G $dir commit -q -m $message | Out-Null
}
function With-Line3([string]$value) { return "first line`nsecond line`nvalue: $value`nlast line`n" }

$oldEnv = @{}
foreach ($n in 'GIT_CONFIG_GLOBAL', 'GIT_AUTHOR_NAME', 'GIT_AUTHOR_EMAIL', 'GIT_COMMITTER_NAME', 'GIT_COMMITTER_EMAIL') {
    $oldEnv[$n] = [Environment]::GetEnvironmentVariable($n)
}

try {
    [IO.File]::WriteAllText((Join-Path $work 'gitconfig'), "[core]`n`tautocrlf = false`n", $utf8)
    $env:GIT_CONFIG_GLOBAL = Join-Path $work 'gitconfig'
    $env:GIT_AUTHOR_NAME = 'test'; $env:GIT_AUTHOR_EMAIL = 'test@example.invalid'
    $env:GIT_COMMITTER_NAME = 'test'; $env:GIT_COMMITTER_EMAIL = 'test@example.invalid'

    # --- template: a repository with one pushed commit on branch 'work' --------
    $remote = Join-Path $work 'remote.git'
    $template = Join-Path $work 'template'
    $plain = Join-Path $work 'no repo'
    New-Item -ItemType Directory -Path $remote, $template, $plain | Out-Null
    Invoke-G $remote init -q --bare | Out-Null
    Invoke-G $template init -q | Out-Null
    Invoke-G $template checkout -q -b work | Out-Null
    Set-File $template 'conf/app.txt' "first line`n"
    Set-File $template '.gitignore' "*.local`n"
    Invoke-G $template add -A | Out-Null
    Invoke-G $template commit -q -m 'start' | Out-Null
    Invoke-G $template remote add origin $remote | Out-Null
    Invoke-G $template push -q -u origin work | Out-Null

    $script:counter = 0
    function New-Repo {
        $script:counter++
        $dir = Join-Path $work "repo $($script:counter)"   # with a space, like many Windows paths
        Copy-Item -LiteralPath $template -Destination $dir -Recurse -Force
        # A remote of its own, so that the pushes of one case do not get into the way of another.
        Copy-Item -LiteralPath $remote -Destination "$dir.git" -Recurse -Force
        Invoke-G $dir remote set-url origin "$dir.git" | Out-Null
        return $dir
    }
    function New-Staged([string]$content, [string]$name = 'conf/app.txt') {
        $d = New-Repo; Set-File $d $name $content; Invoke-G $d add -A | Out-Null; return $d
    }
    function New-Unstaged { $d = New-Repo; Set-File $d 'conf/app.txt' (With-Line3 $anthropic); return $d }
    function New-Untracked { $d = New-Repo; Set-File $d 'new/key.txt' (With-Line3 $anthropic); return $d }
    function New-Unpushed { $d = New-Repo; Add-Commit $d 'conf/app.txt' (With-Line3 $anthropic); return $d }
    function New-OtherBranch {
        $d = New-Repo
        Invoke-G $d checkout -q -b feat/other | Out-Null
        Add-Commit $d 'other.txt' (With-Line3 $anthropic)
        Invoke-G $d checkout -q work | Out-Null
        Add-Commit $d 'clean.txt' "clean`n"
        return $d
    }

    function New-Ignored { $d = New-Repo; Set-File $d 'sub/secret.local' (With-Line3 $anthropic); return $d }
    # Many small binary files in one commit, the last one with a value; one git process per file takes too long.
    function New-Binaries {
        $d = New-Repo
        foreach ($i in 1..1500) { Set-File $d "data/f$i.dat" "a`0b $i`n" }
        Set-File $d 'data/z.dat' "a`0b`n$anthropic`n"
        Invoke-G $d add -A | Out-Null
        Invoke-G $d commit -q -m 'data' | Out-Null
        return $d
    }

    $commit = 'git commit -m "change"'
    # Each case: Id, name, Setup (returns the repository), command ({0} = repository, {1} = the same as Git Bash
    # path, {2} = that with escaped blanks), expected exit code, texts the message must contain. Cwd 'plain' starts
    # outside the repository, 'sub' in its folder 'sub'. MaxSeconds: the hook must be done by then.
    $cases = @(
        @{ Id = 'anthropic'; Name = 'staged Anthropic key: file, line and kind'; Code = 2; Has = @('conf/app.txt:3 - Anthropic key');
           Setup = { New-Staged (With-Line3 $anthropic) }; Command = $commit },
        @{ Id = 'github'; Name = 'staged GitHub token'; Code = 2; Has = @(':3 - GitHub token');
           Setup = { New-Staged (With-Line3 $githubToken) }; Command = $commit },
        @{ Id = 'githubfine'; Name = 'staged GitHub fine-grained token'; Code = 2; Has = @(':3 - GitHub fine-grained token');
           Setup = { New-Staged (With-Line3 $githubFine) }; Command = $commit },
        @{ Id = 'awsid'; Name = 'staged AWS access key ID'; Code = 2; Has = @(':3 - AWS access key ID');
           Setup = { New-Staged (With-Line3 $awsId) }; Command = $commit },
        @{ Id = 'awssecret'; Name = 'staged AWS secret access key'; Code = 2; Has = @(':3 - AWS secret access key');
           Setup = { New-Staged (With-Line3 $awsSecret) }; Command = $commit },
        @{ Id = 'google'; Name = 'staged Google API key'; Code = 2; Has = @(':3 - Google API key');
           Setup = { New-Staged (With-Line3 $google) }; Command = $commit },
        @{ Id = 'googleoauth'; Name = 'staged Google OAuth client secret'; Code = 2; Has = @(':3 - Google OAuth client secret');
           Setup = { New-Staged (With-Line3 $googleOAuth) }; Command = $commit },
        @{ Id = 'pem'; Name = 'staged private key block'; Code = 2; Has = @(':3 - private key block (PEM)');
           Setup = { New-Staged (With-Line3 $pem) }; Command = $commit },
        @{ Id = 'escaped'; Name = 'key behind a written \n is found'; Code = 2; Has = @('Anthropic key');
           Setup = { New-Staged "{`"a`": `"x\n$anthropic`"}`n" }; Command = $commit },

        @{ Id = 'clean'; Name = 'clean change passes silently'; Code = 0; Silent = $true;
           Setup = { New-Staged "first line`nsecond line`n" }; Command = $commit },
        @{ Id = 'falsealarm'; Name = 'checksums, commit ids, longer words, hook and test file pass'; Code = 0; Silent = $true;
           Setup = {
               $sha = [Security.Cryptography.SHA256]::Create()
               $lines = 1..40 | ForEach-Object { (($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes("model $_")) | ForEach-Object { $_.ToString('x2') }) -join '') + "  models/m$_.glb" }
               $d = New-Repo
               Set-File $d 'models.sha256' (($lines -join "`n") + "`n")
               Set-File $d 'ids.txt' ((Invoke-G $d rev-parse HEAD) + "`ndi$anthropic`nZm9v" + $awsId + "YmFy`nrisk-" + "anthology-of-very-long-hyphenated-words`n")
               Copy-Item -LiteralPath $originalHook -Destination (Join-Path $d 'hook.ps1')
               Copy-Item -LiteralPath (Join-Path $repo 'tools/schluessel-check.tests.ps1') -Destination (Join-Path $d 'test.ps1')
               Invoke-G $d add -A | Out-Null
               return $d
           }; Command = $commit },

        @{ Id = 'unstaged'; Name = 'plain commit ignores what is not staged'; Code = 0;
           Setup = { New-Unstaged }; Command = $commit },
        @{ Id = 'commit-a'; Name = 'commit -am takes unstaged changes'; Code = 2; Has = @('conf/app.txt:3');
           Setup = { New-Unstaged }; Command = 'git commit -am "change"' },
        @{ Id = 'add'; Name = 'git add ... && git commit: not staged yet'; Code = 2; Has = @('conf/app.txt:3');
           Setup = { New-Unstaged }; Command = 'git add conf/app.txt && git commit -m "change"' },
        @{ Id = 'commitpath'; Name = 'git commit <path>'; Code = 2; Has = @('conf/app.txt:3');
           Setup = { New-Unstaged }; Command = 'git commit conf/app.txt -m "change"' },
        @{ Id = 'untracked'; Name = 'git add -A && git commit: new file'; Code = 2; Has = @('new/key.txt:3');
           Setup = { New-Untracked }; Command = 'git add -A && git commit -m "change"' },
        @{ Id = 'untrackedonly'; Name = 'plain commit ignores an untracked file'; Code = 0;
           Setup = { New-Untracked }; Command = $commit },
        @{ Id = 'forced'; Name = 'git add -f of an ignored file'; Code = 2; Has = @('secret.local:3');
           Setup = { $d = New-Repo; Set-File $d 'secret.local' (With-Line3 $anthropic); return $d };
           Command = 'git add -f secret.local && git commit -m "change"' },
        @{ Id = 'oldsecret'; Name = 'an old, already committed key is not searched (not the whole repository)'; Code = 0;
           Setup = { $d = New-Unpushed; Invoke-G $d push -q | Out-Null; Set-File $d 'clean.txt' "clean`n"; Invoke-G $d add -A | Out-Null; return $d };
           Command = 'git commit -m "change" && git push' },

        @{ Id = 'push'; Name = 'push: commit not yet on the remote'; Code = 2; Has = @('conf/app.txt (commit ', ':3 - Anthropic key');
           Setup = { New-Unpushed }; Command = 'git push' },
        @{ Id = 'pushed'; Name = 'push: what is already on the remote is not checked'; Code = 0;
           Setup = { $d = New-Unpushed; Invoke-G $d push -q | Out-Null; Add-Commit $d 'clean.txt' "clean`n"; return $d }; Command = 'git push' },
        @{ Id = 'removed'; Name = 'push: key added and removed again is still in a commit'; Code = 2; Has = @('Anthropic key');
           Setup = { $d = New-Unpushed; Add-Commit $d 'conf/app.txt' "first line`n" 'remove'; return $d }; Command = 'git push' },
        @{ Id = 'message'; Name = 'push: key in a commit message'; Code = 2; Has = @('message of commit ', ':3 - Anthropic key');
           Setup = { $d = New-Repo; Add-Commit $d 'clean.txt' "clean`n" "subject`n`n$anthropic"; return $d }; Command = 'git push' },
        @{ Id = 'merge'; Name = 'push: key written while solving a merge conflict'; Code = 2; Has = @('Anthropic key');
           Setup = {
               $d = New-Repo
               Invoke-G $d checkout -q -b side | Out-Null
               Add-Commit $d 'conf/app.txt' "side`n"
               Invoke-G $d checkout -q work | Out-Null
               Add-Commit $d 'conf/app.txt' "work`n"
               Invoke-G $d push -q origin side work | Out-Null
               Invoke-G $d merge -q side | Out-Null
               Set-File $d 'conf/app.txt' (With-Line3 $anthropic)
               Invoke-G $d add -A | Out-Null
               Invoke-G $d commit -q -m 'merge' | Out-Null
               return $d
           }; Command = 'git push' },
        @{ Id = 'branch'; Name = 'push of another branch by name'; Code = 2; Has = @('other.txt (commit ');
           Setup = { New-OtherBranch }; Command = 'git push -u origin feat/other' },
        @{ Id = 'head'; Name = 'plain push checks HEAD, not the branches of others'; Code = 0;
           Setup = { New-OtherBranch }; Command = 'git push' },
        @{ Id = 'switch'; Name = 'git checkout x && git push'; Code = 2; Has = @('other.txt');
           Setup = { New-OtherBranch }; Command = 'git checkout feat/other && git push' },
        @{ Id = 'redirect'; Name = 'redirection is no path to commit'; Code = 0;
           Setup = { New-Unstaged }; Command = 'git commit -m "change" 2>&1 | tail -3' },

        @{ Id = 'dashc'; Name = 'git -C "<repo>" from another folder'; Code = 2; Has = @('Anthropic key'); Cwd = 'plain';
           Setup = { New-Staged (With-Line3 $anthropic) }; Command = 'git -C "{0}" commit -m "change"' },
        @{ Id = 'cd'; Name = 'cd "<repo>" && git commit'; Code = 2; Has = @('Anthropic key'); Cwd = 'plain';
           Setup = { New-Staged (With-Line3 $anthropic) }; Command = 'cd "{0}" && git commit -m "change"' },
        @{ Id = 'msys'; Name = 'cd with a Git Bash path'; Code = 2; Has = @('Anthropic key'); Cwd = 'plain';
           Setup = { New-Staged (With-Line3 $anthropic) }; Command = 'cd "{1}" && git commit -m "change"' },
        @{ Id = 'unknown'; Name = 'unknown folder blocks'; Code = 2; Has = @('cannot tell which repository');
           Setup = { New-Repo }; Command = 'git -C "$someFolder" commit -m "change"' },
        @{ Id = 'powershell'; Name = 'PowerShell: Set-Location and a here-string message'; Code = 2; Has = @('Anthropic key'); Cwd = 'plain'; Tool = 'PowerShell';
           Setup = { New-Staged (With-Line3 $anthropic) }; Command = "Set-Location '{0}'; git commit -m @'`nchange`n'@" },
        @{ Id = 'heredoc'; Name = 'git and cd inside a heredoc message are not read as commands'; Code = 0;
           Setup = { New-Staged "clean`n" }; Command = "git commit -F - <<'EOF'`nfix: git -C `$x push`ncd `$y && git commit`nEOF" },

        @{ Id = 'other'; Name = 'other commands stay silent, even with a staged key'; Code = 0; Silent = $true;
           Setup = { New-Staged (With-Line3 $anthropic) }; Command = 'git status && git log --grep=commit -- push.txt' },
        @{ Id = 'norepo'; Name = 'folder without repository'; Code = 0; Cwd = 'plain';
           Setup = { New-Repo }; Command = $commit },
        @{ Id = 'utf16'; Name = 'UTF-16 file (git calls it binary), staged'; Code = 2; Has = @('wide.txt:3 - Anthropic key');
           Setup = { $d = New-Repo; Set-File $d 'wide.txt' (With-Line3 $anthropic) ([Text.Encoding]::Unicode); Invoke-G $d add -A | Out-Null; return $d }; Command = $commit },
        @{ Id = 'utf16push'; Name = 'UTF-16 file in a commit not yet pushed'; Code = 2; Has = @('wide.txt (commit ');
           Setup = { $d = New-Repo; Set-File $d 'wide.txt' (With-Line3 $anthropic) ([Text.Encoding]::Unicode); Invoke-G $d add -A | Out-Null; Invoke-G $d commit -q -m 'wide' | Out-Null; return $d };
           Command = 'git push' },
        @{ Id = 'commandtext'; Name = 'key in the command itself'; Code = 2; Has = @('the command itself:1 - Anthropic key');
           Setup = { New-Staged "clean`n" }; Command = "git commit -m `"$anthropic`"" },
        @{ Id = 'filename'; Name = 'a file name that is a key is hidden'; Code = 2; Has = @('<hidden>');
           Setup = { New-Staged (With-Line3 $anthropic) "$githubToken.txt" }; Command = $commit },

        # --- long paths, push chains, folders that cannot be read, heredocs, add -f ---
        @{ Id = 'longpath'; Name = 'long unquoted path, another subcommand, then commit: ends quickly'; Code = 2; Has = @('Anthropic key'); MaxSeconds = 15;
           Setup = { New-Staged (With-Line3 $anthropic) };
           Command = 'git -C /d/Some/Rather/Long/Folder/.claude/worktrees/agent-a07afb13868f0344f0123456789 status && git commit -m "change"' },

        @{ Id = 'pullpush'; Name = 'git pull && git push: a branch that is not pushed does not block'; Code = 0;
           Setup = { New-OtherBranch }; Command = 'git pull && git push' },
        @{ Id = 'mergeremote'; Name = 'git merge origin/x && git push: a branch that is not pushed does not block'; Code = 0;
           Setup = { New-OtherBranch }; Command = 'git merge origin/work && git push' },
        @{ Id = 'newbranch'; Name = 'checkout -b, add, commit, push -u of the new branch'; Code = 0;
           Setup = { $d = New-OtherBranch; Set-File $d 'a.txt' "clean`n"; return $d };
           Command = 'git checkout -b feat/neu && git add a.txt && git commit -m x && git push -u origin feat/neu' },
        @{ Id = 'variable'; Name = 'push of a variable branch checks the current one only'; Code = 0;
           Setup = { New-OtherBranch }; Command = 'git push -u origin "$branch"' },
        @{ Id = 'mergelocal'; Name = 'git merge <local branch> && git push'; Code = 2; Has = @('other.txt (commit ');
           Setup = { New-OtherBranch }; Command = 'git merge feat/other && git push' },
        @{ Id = 'cherry'; Name = 'git cherry-pick <commit> && git push'; Code = 2; Has = @('other.txt (commit ');
           Setup = { New-OtherBranch }; Command = 'git cherry-pick feat/other && git push' },
        @{ Id = 'binaries'; Name = 'push with 1500 binary files: read in one go'; Code = 2; Has = @('data/z.dat (commit '); MaxSeconds = 10;
           Setup = { New-Binaries }; Command = 'git push' },
        @{ Id = 'noremote'; Name = 'clone without remote branches: push ends in time'; Code = 2; Has = @('data/z.dat (commit '); MaxSeconds = 10;
           Setup = { $d = New-Binaries; Invoke-G $d remote remove origin | Out-Null; return $d }; Command = 'git push origin work' },
        @{ Id = 'media'; Name = 'images are not read'; Code = 0;
           Setup = { $d = New-Repo; Add-Commit $d 'art/x.png' "a`0b`n$anthropic`n"; return $d }; Command = 'git push' },

        @{ Id = 'substfolder'; Name = 'git -C $(...) blocks and says why'; Code = 2; Has = @('cannot tell which repository');
           Setup = { New-Staged (With-Line3 $anthropic) }; Command = 'git -C $(git rev-parse --show-toplevel) commit -m x' },
        @{ Id = 'parenfolder'; Name = 'PowerShell: git -C (Get-Location).Path blocks and says why'; Code = 2; Has = @('cannot tell which repository'); Tool = 'PowerShell';
           Setup = { New-Staged (With-Line3 $anthropic) }; Command = 'git -C (Get-Location).Path commit -m x' },
        @{ Id = 'blankfolder'; Name = 'git -C with escaped blank blocks and says why'; Code = 2; Has = @('cannot tell which repository'); Cwd = 'plain';
           Setup = { New-Staged (With-Line3 $anthropic) }; Command = 'git -C {2} commit -m x' },

        @{ Id = 'bashpush'; Name = 'git push in a heredoc that bash runs'; Code = 2; Has = @('Anthropic key');
           Setup = { New-Unpushed }; Command = "bash <<'EOF'`ngit push`nEOF" },
        @{ Id = 'bashcommit'; Name = 'git add -A and commit in a heredoc that bash runs'; Code = 2; Has = @('new/key.txt:3');
           Setup = { New-Untracked }; Command = "bash <<'EOF'`ngit add -A`ngit commit -m x`nEOF" },
        @{ Id = 'scriptfile'; Name = 'heredoc written to a script that is run'; Code = 2; Has = @('Anthropic key');
           Setup = { New-Unpushed }; Command = "cat > run.sh <<'EOF'`ngit push`nEOF`nbash run.sh" },
        @{ Id = 'herestring'; Name = 'PowerShell: git push in a here-string given to powershell'; Code = 2; Has = @('Anthropic key'); Tool = 'PowerShell';
           Setup = { New-Unpushed }; Command = "powershell -Command @'`ngit push`n'@" },
        @{ Id = 'prtext'; Name = 'heredoc text that only mentions git push does not block'; Code = 0; Silent = $true;
           Setup = { New-Unpushed }; Command = "gh pr comment 1 --body-file - <<'EOF'`nRun git push, then git add -A && git commit.`nEOF" },
        @{ Id = 'prstring'; Name = 'PowerShell: here-string text that only mentions git push does not block'; Code = 0; Silent = $true; Tool = 'PowerShell';
           Setup = { New-Unpushed }; Command = "`$body = @'`nRun git push.`n'@`ngh pr create --body `$body" },

        @{ Id = 'subforced'; Name = 'cd sub && git add -f'; Code = 2; Has = @('sub/secret.local:3');
           Setup = { New-Ignored }; Command = 'cd sub && git add -f secret.local && git commit -m x' },
        @{ Id = 'cwdforced'; Name = 'git add -f while the session is in a subfolder'; Code = 2; Has = @('sub/secret.local:3'); Cwd = 'sub';
           Setup = { New-Ignored }; Command = 'git add -f secret.local && git commit -m x' },
        @{ Id = 'dashcforced'; Name = 'git -C sub add -f'; Code = 2; Has = @('sub/secret.local:3');
           Setup = { New-Ignored }; Command = 'git -C sub add -f secret.local && git commit -m x' },

        @{ Id = 'capital'; Name = 'Git commit'; Code = 2; Has = @('Anthropic key');
           Setup = { New-Staged (With-Line3 $anthropic) }; Command = 'Git commit -m x' },
        @{ Id = 'capitalexe'; Name = 'git.EXE commit'; Code = 2; Has = @('Anthropic key'); Tool = 'PowerShell';
           Setup = { New-Staged (With-Line3 $anthropic) }; Command = 'git.EXE commit -m x' },
        @{ Id = 'quotedsub'; Name = 'git "commit"'; Code = 2; Has = @('Anthropic key');
           Setup = { New-Staged (With-Line3 $anthropic) }; Command = 'git "commit" -m x' },
        @{ Id = 'combining'; Name = 'line that starts with a combining accent'; Code = 2; Has = @('conf/app.txt:1 - Anthropic key');
           Setup = { New-Staged ([string][char]0x301 + " $anthropic`n") }; Command = $commit },

        @{ Id = 'nogit'; Name = 'the check fails (git missing): blocks and says so'; Code = 2; Has = @('check itself failed', 'git could not be started');
           Setup = { New-Repo }; Command = $commit; HookArgs = '-GitExe no-such-git-program' },
        @{ Id = 'timeout'; Name = 'the check runs out of time: blocks and says so'; Code = 2; Has = @('check itself failed', 'time limit');
           Setup = { New-Repo }; Command = $commit; HookArgs = '-ZeitgrenzeSekunden 0' },
        @{ Id = 'badinput'; Name = 'unreadable input: blocks without quoting it'; Code = 2; Has = @('check itself failed');
           Setup = { New-Repo }; Command = $commit; Input = "{`"broken`": git commit $anthropic" }
    )

    function Run-Case($c, [string]$hook) {
        $dir = & $c.Setup
        $msys = '/' + $dir.Substring(0, 1).ToLower() + ($dir.Substring(2) -replace '\\', '/')
        $command = $c.Command.Replace('{0}', $dir).Replace('{1}', $msys).Replace('{2}', $msys.Replace(' ', '\ '))
        $cwd = if ($c.Cwd -eq 'plain') { $plain } elseif ($c.Cwd -eq 'sub') { Join-Path $dir 'sub' } else { $dir }
        $tool = if ($c.Tool) { $c.Tool } else { 'Bash' }
        $json = if ($c.Input) { $c.Input } else {
            @{ hook_event_name = 'PreToolUse'; tool_name = $tool; tool_input = @{ command = $command }; cwd = $cwd } | ConvertTo-Json -Depth 4 -Compress
        }
        $psi = New-Object Diagnostics.ProcessStartInfo 'powershell.exe'
        $psi.Arguments = '-NoProfile -ExecutionPolicy Bypass -File "' + $hook + '" ' + $c.HookArgs
        $psi.RedirectStandardInput = $true; $psi.RedirectStandardError = $true; $psi.RedirectStandardOutput = $true
        $psi.UseShellExecute = $false
        $limit = if ($c.MaxSeconds) { $c.MaxSeconds } else { 60 }
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $p = [Diagnostics.Process]::Start($psi)
        $errTask = $p.StandardError.ReadToEndAsync(); $outTask = $p.StandardOutput.ReadToEndAsync()
        $bytes = $utf8.GetBytes($json); $p.StandardInput.BaseStream.Write($bytes, 0, $bytes.Length); $p.StandardInput.Close()
        if (-not $p.WaitForExit($limit * 1000)) {
            $p.Kill()   # the hook started here
            return @{ Ok = $false; Text = "still running after $limit s" }
        }
        $err = $errTask.Result; $out = $outTask.Result
        $all = $err + $out
        $leaks = @($fragments | Where-Object { $all.Contains($_) }).Count
        $ok = ($p.ExitCode -eq $c.Code) -and ($leaks -eq 0) -and ((-not $c.Silent) -or ($all.Trim() -eq ''))
        foreach ($h in $c.Has) { if ($h -and -not $err.Contains($h)) { $ok = $false } }
        $shown = if ($leaks) { '(message not shown: it contains a part of a value)' } else { $all.Trim() }
        return @{ Ok = $ok; Text = "exit $($p.ExitCode) (expected $($c.Code)) after $([Math]::Round($clock.Elapsed.TotalSeconds, 1)) s, output: $shown" }
    }

    if (-not $Gegenprobe) {
        $failed = 0
        foreach ($c in $cases) {
            $r = Run-Case $c $originalHook
            if ($r.Ok) { Write-Host "ok     $($c.Name)" } else { $failed++; Write-Host "FAILED $($c.Name): $($r.Text)" }
        }
        # The registration belongs to the hook: without it nothing is checked.
        $settings = [IO.File]::ReadAllText((Join-Path $repo '.claude/settings.json'), $utf8) | ConvertFrom-Json
        $entry = @($settings.hooks.PreToolUse | Where-Object { $_.matcher -eq 'Bash|PowerShell' } | ForEach-Object { $_.hooks } |
            Where-Object { $_.command -like '*/.claude/hooks/schluessel-check.ps1*' })
        if ($entry.Count -eq 1 -and $entry[0].onFailure -eq 'block') { Write-Host 'ok     registered in settings.json for Bash and PowerShell, onFailure block' }
        else { $failed++; Write-Host 'FAILED registration in settings.json (PreToolUse, Bash|PowerShell, onFailure block)' }
        if ($failed -gt 0) { Write-Host "$failed case(s) failed."; exit 1 }
        Write-Host "All $($cases.Count + 1) cases passed."; exit 0
    }

    # --- Gegenprobe --------------------------------------------------------------
    $original = [IO.File]::ReadAllText($originalHook).Replace("`r`n", "`n")
    $mutations = @(
        @{ Name = 'pattern Anthropic'; Old = "'sk-ant-[A-Za-z0-9_-]{20,}'"; New = "'NeverMatches'"; Case = 'anthropic' },
        @{ Name = 'pattern GitHub token'; Old = "'gh[pousr]_[A-Za-z0-9]{36,}'"; New = "'NeverMatches'"; Case = 'github' },
        @{ Name = 'pattern GitHub fine-grained'; Old = "'github_pat_[A-Za-z0-9_]{22,}'"; New = "'NeverMatches'"; Case = 'githubfine' },
        @{ Name = 'pattern AWS key ID'; Old = "'(?:AKIA|ASIA)[0-9A-Z]{16}(?![0-9A-Za-z])'"; New = "'NeverMatches'"; Case = 'awsid' },
        @{ Name = 'pattern AWS secret'; Old = '(?i:aws_secret_access_key|aws_secret_key)["'''']?'; New = 'NeverMatches'; Case = 'awssecret' },
        @{ Name = 'pattern Google API key'; Old = "'AIza[0-9A-Za-z_-]{35}(?![0-9A-Za-z_-])'"; New = "'NeverMatches'"; Case = 'google' },
        @{ Name = 'pattern Google OAuth'; Old = "'GOCSPX-[0-9A-Za-z_-]{28}'"; New = "'NeverMatches'"; Case = 'googleoauth' },
        @{ Name = 'pattern PEM'; Old = "Text = '-----BEGIN [A-Z0-9 ]{0,40}PRIVATE KEY"; New = "Text = 'NeverMatches"; Case = 'pem' },
        @{ Name = 'written \n in front of a key'; Old = '|(?<=\\[nrt])'; New = ''; Case = 'escaped' },
        @{ Name = 'start of a word'; Old = "`$start = '(?:(?<![A-Za-z0-9])|"; New = "`$start = '(?:|"; Case = 'falsealarm' },
        @{ Name = 'staged changes'; Old = "Read-Diff (Invoke-Git `$root `"diff --cached `$diffOptions`") `$root 'index'"; New = ''; Case = 'anthropic' },
        @{ Name = 'unstaged changes'; Old = "Read-Diff (Invoke-Git `$root `"diff `$diffOptions`") `$root 'folder'"; New = ''; Case = 'add' },
        @{ Name = 'only when the command stages'; Old = "        if (-not `$takeWorktree) { return }`n"; New = ''; Case = 'unstaged' },
        @{ Name = 'commit -a'; Old = "'aiop'.IndexOf"; New = "'iop'.IndexOf"; Case = 'commit-a' },
        @{ Name = 'commit <path>'; Old = '{ $takeWorktree = $true }   # a path'; New = '{ }   # a path'; Case = 'commitpath' },
        @{ Name = 'untracked files'; Old = "([string](Invoke-Git `$root 'ls-files --others --exclude-standard -z')).Split([char]0)"; New = '@()'; Case = 'untracked' },
        @{ Name = 'git add -f'; Old = 'ls-files --others --ignored --exclude-standard'; New = 'ls-files --others --exclude-standard'; Case = 'forced' },
        @{ Name = 'push scan'; Old = 'if ($doPush) { Test-Push $root }'; New = ''; Case = 'push' },
        @{ Name = 'only commits not on a remote'; Old = '$list --not --remotes --'; New = '$list --'; Case = 'pushed' },
        @{ Name = 'commit messages'; Old = 'Add-Hit "message of commit $sha"'; New = '& {} "message of commit $sha"'; Case = 'message' },
        @{ Name = 'merge commits'; Old = '--diff-merges=remerge '; New = ''; Case = 'merge' },
        @{ Name = 'named branch'; Old = '{ $refs += $from }'; New = "{ `$refs += 'HEAD' }"; Case = 'branch' },
        @{ Name = 'branch switch in the same command'; Old = 'if ($switches) { $previous = $head[0]; $head = @($name) } else { $joined += $name }'; New = '$null = 1'; Case = 'switch' },
        @{ Name = 'redirections removed'; Old = "`$code = [regex]::Replace(`$code, '(?<=\s)(?:\d|\*)?>>?"; New = "`$null = [regex]::Replace(`$code, '(?<=\s)(?:\d|\*)?>>?"; Case = 'redirect' },
        @{ Name = 'heredoc bodies removed'; Old = "`$code = [regex]::Replace(`$command, '(?m)(?<!<)<<"; New = "`$code = `$command; `$null = [regex]::Replace(`$command, '(?m)(?<!<)<<"; Case = 'heredoc' },
        @{ Name = 'cd is followed'; Old = "`$current = Resolve-Dir `$e.Groups['dir'].Value `$current; continue"; New = 'continue'; Case = 'cd' },
        @{ Name = 'Git Bash paths'; Old = "`$value = `$Matches[1] + ':\' + `$value.Substring(`$Matches[0].Length)"; New = '$null = 1'; Case = 'msys' },
        @{ Name = 'git -C is followed'; Old = '$i++; $dir = Resolve-Dir $globals[$i] $dir'; New = '$i++'; Case = 'dashc' },
        @{ Name = 'unknown folder'; Old = "if (-not `$dir) {`n                Block"; New = "if (`$false) {`n                Block"; Case = 'unknown' },
        @{ Name = 'binary files from git'; Old = "        Read-Blobs `$root `$wanted`n"; New = ''; Case = 'utf16push' },
        @{ Name = 'command text'; Old = "Find-Keys `$command 'the command itself'"; New = ''; Case = 'commandtext' },
        @{ Name = 'file names hidden'; Old = "`$where = `$q.Anywhere.Replace(`$where, '<hidden>')"; New = '$null = 1'; Case = 'filename' },
        @{ Name = 'own failure blocks'; Old = "    Block (`"Blocked by the key check: the check itself failed"; New = "    exit 0; Block (`"Blocked by the key check: the check itself failed"; Case = 'nogit' },
        # Also/With: a second replacement for the same part.
        @{ Name = 'atomic reading of a path'; Old = "`$value = '(?>(?:"; New = "`$value = '(?:(?:"; Also = '(?>[^\s"''''`;|&()<>$\\]+)'; With = '[^\s"''''`;|&()<>$\\]+'; Case = 'longpath' },
        @{ Name = 'unclear target: current branch only (chain)'; Old = '$refs += $joined'; New = "`$refs += `$joined; if (`$steps.Count -gt 1) { `$refs += '--branches' }"; Case = 'mergeremote' },
        @{ Name = 'push without a target: current branch only'; Old = "{ `$specs = @('HEAD') }"; New = "{ `$specs = @('HEAD'); `$refs += '--branches' }"; Case = 'pullpush' },
        @{ Name = 'new branch in the same command'; Old = 'else { $refs += $head }'; New = "else { `$refs += '--branches' }"; Case = 'newbranch' },
        @{ Name = 'variable branch'; Old = 'else { $refs += $head }'; New = "else { `$refs += '--branches' }"; Case = 'variable' },
        @{ Name = 'merged branch'; Old = '$refs += $joined'; New = ''; Case = 'mergelocal' },
        @{ Name = 'cherry-picked commit'; Old = 'foreach ($one in $picked) {'; New = 'foreach ($one in @()) {'; Case = 'cherry' },
        @{ Name = 'one git process for all files'; Old = "        Read-Blobs `$root `$wanted`n"; New = "        foreach (`$w in `$wanted) { `$single = New-Object System.Collections.Generic.List[object]; `$single.Add(`$w); Read-Blobs `$root `$single }`n"; Case = 'binaries' },
        @{ Name = 'one git process without remote'; Old = "        Read-Blobs `$root `$wanted`n"; New = "        foreach (`$w in `$wanted) { `$single = New-Object System.Collections.Generic.List[object]; `$single.Add(`$w); Read-Blobs `$root `$single }`n"; Case = 'noremote' },
        @{ Name = 'images skipped'; Old = "if (`$path -match `$media) { continue }"; New = ''; Case = 'media' },
        @{ Name = '$(...) as folder'; Old = "`$group + '|' + `$escape"; New = '$escape'; Case = 'substfolder' },
        @{ Name = '(...) as folder'; Old = "`$group + '|' + `$escape"; New = '$escape'; Case = 'parenfolder' },
        @{ Name = 'escaped blank in a folder'; Old = "if (-not `$isPs -and `$bare -match '\\\s') { return `$null }"; New = ''; Case = 'blankfolder' },
        @{ Name = 'heredoc that is run (push)'; Old = '{ return "`n$body`n" }'; New = "{ return '' }"; Case = 'bashpush' },
        @{ Name = 'heredoc that is run (commit)'; Old = '{ return "`n$body`n" }'; New = "{ return '' }"; Case = 'bashcommit' },
        @{ Name = 'heredoc written to a script'; Old = 'return $rest -match ('; New = 'return $false -and ('; Case = 'scriptfile' },
        @{ Name = 'here-string that is run'; Old = '{ return "`n$body`n" }'; New = "{ return '' }"; Case = 'herestring' },
        @{ Name = 'heredoc text is no command'; Old = "if (-not `$expands) { return '' }"; New = 'if (-not $expands) { return "`n$body`n" }'; Case = 'prtext' },
        @{ Name = 'here-string text is no command'; Old = "if (-not `$expands) { return '' }"; New = 'if (-not $expands) { return "`n$body`n" }'; Case = 'prstring' },
        @{ Name = 'add -f in a subfolder (cd)'; Old = 'Invoke-Git $f.Dir'; New = 'Invoke-Git $root'; Case = 'subforced' },
        @{ Name = 'add -f in a subfolder (session)'; Old = 'Invoke-Git $f.Dir'; New = 'Invoke-Git $root'; Case = 'cwdforced' },
        @{ Name = 'add -f in a subfolder (git -C)'; Old = 'Invoke-Git $f.Dir'; New = 'Invoke-Git $root'; Case = 'dashcforced' },
        @{ Name = 'Git with a capital'; Old = '(?i:git(?:\.exe)?)'; New = 'git(?:\.exe)?'; Case = 'capital' },
        @{ Name = 'git.EXE'; Old = '(?i:git(?:\.exe)?)'; New = 'git(?:\.exe)?'; Case = 'capitalexe' },
        @{ Name = 'quoted subcommand'; Old = '[ \t]+["'''']?(?<sub>'; New = '[ \t]+(?<sub>'; Case = 'quotedsub' },
        @{ Name = 'ordinal comparison of a line start'; Old = "if ([int]`$out[`$lineStart] -ne 43) { continue }"; New = "if (-not `$out.Substring(`$lineStart, 2).StartsWith('+')) { continue }"; Case = 'combining' }
    )
    $notCovered = 0
    $mutated = Join-Path $work 'hook-mutated.ps1'
    foreach ($m in $mutations) {
        if (-not $original.Contains($m.Old)) { throw "Gegenprobe: text for '$($m.Name)' not found in the hook" }
        $copy = $original.Replace($m.Old, $m.New)
        if ($m.Also) {
            if (-not $copy.Contains($m.Also)) { throw "Gegenprobe: second text for '$($m.Name)' not found in the hook" }
            $copy = $copy.Replace($m.Also, $m.With)
        }
        [IO.File]::WriteAllText($mutated, $copy, $utf8)
        $c = $cases | Where-Object { $_.Id -eq $m.Case }
        if (-not $c) { throw "Gegenprobe: no case '$($m.Case)'" }
        $r = Run-Case $c $mutated
        $why = ($r.Text -replace '\s+', ' ')
        if ($why.Length -gt 150) { $why = $why.Substring(0, 150) }
        if ($r.Ok) { $notCovered++; Write-Host "GREEN  without '$($m.Name)': case '$($c.Name)' does not notice" }
        else { Write-Host "red    without '$($m.Name)': $($c.Name) [$why]" }
    }
    if ($notCovered -gt 0) { Write-Host "Gegenprobe: $notCovered part(s) not covered."; exit 1 }
    Write-Host "Gegenprobe: all $($mutations.Count) parts turn their case red."; exit 0
}
finally {
    foreach ($n in $oldEnv.Keys) { [Environment]::SetEnvironmentVariable($n, $oldEnv[$n]) }
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
