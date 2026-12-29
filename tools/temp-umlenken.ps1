# Redirects TEMP, TMP and TMPDIR of this process to <worktree>\tmp\t, the worktree this file lies in (issue #1563):
# every 'dotnet build/test/run' writes a log into the temp folder, and our tools put their work folders there.
# Dot-source it at the start of a tool; child processes inherit it:
#   . (Join-Path $PSScriptRoot 'temp-umlenken.ps1')
# For a single command in a shell:  . tools\temp-umlenken.ps1; dotnet build
# tmp\t ignores itself (.gitignore with '*'), so it never shows in git status. Bash: tools/temp-umlenken.sh.
# No build servers are left running: they would keep this TEMP and serve other sessions with it, also after the
# worktree is gone. Git does not look for a repository above tmp\t, so a scratch folder there is not "inside" ours.
# Keep this file ASCII-only. Test: tools/platte-pruefen.tests.ps1
& {
    param([string]$root)
    $folder = [IO.Path]::Combine($root, 'tmp', 't')
    [void][IO.Directory]::CreateDirectory($folder)
    $ignore = [IO.Path]::Combine($folder, '.gitignore')
    if (-not [IO.File]::Exists($ignore)) { [IO.File]::WriteAllText($ignore, "*`n") }
    $env:TEMP = $env:TMP = $env:TMPDIR = $folder
    $env:MSBUILDDISABLENODEREUSE = '1'
    $env:UseSharedCompilation = 'false'
    $env:DOTNET_CLI_USE_MSBUILD_SERVER = '0'
    $env:GIT_CEILING_DIRECTORIES = $folder
} (Split-Path -Parent $PSScriptRoot)
