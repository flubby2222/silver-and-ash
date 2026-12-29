# Redirects TEMP, TMP and TMPDIR to <worktree>/tmp/t (issue #1563): every 'dotnet build/test/run' writes a log into
# the temp folder, and our tools put their work folders there. PowerShell: tools/temp-umlenken.ps1.
#
#   . tools/temp-umlenken.sh && temp_umlenken <root>     redirects this shell to <root>/tmp/t
#   bash tools/temp-umlenken.sh --sitzungsstart          SessionStart hook: writes into CLAUDE_ENV_FILE a line that
#                                                        redirects every later Bash command of the session
#
# The session line picks the worktree of the current folder of each command (a subagent in its own worktree gets its
# own tmp/t) and falls back to the project folder. tmp/t ignores itself, so it never shows in git status.
# No build servers are left running: they would keep this TEMP and serve other sessions with it, also after the
# worktree is gone. Git does not look for a repository above tmp/t, so a scratch folder there is not "inside" ours.
# Keep this file ASCII-only, with LF line ends. Test: tools/platte-pruefen.tests.ps1

temp_umlenken() {
    local folder="$1/tmp/t" windows
    [ -d "$folder" ] || mkdir -p -- "$folder" || return 1
    [ -e "$folder/.gitignore" ] || printf '*\n' > "$folder/.gitignore"
    windows="$folder"
    case "$folder" in
        /[a-zA-Z]/*) windows="${folder:1:1}:${folder:2}"; windows="${windows//\//\\}" ;;
        *) command -v cygpath >/dev/null 2>&1 && windows="$(cygpath -w -- "$folder")" ;;
    esac
    export TMPDIR="$folder" TEMP="$windows" TMP="$windows"
    export MSBUILDDISABLENODEREUSE=1 UseSharedCompilation=false DOTNET_CLI_USE_MSBUILD_SERVER=0
    export GIT_CEILING_DIRECTORIES="$folder"
}

# The worktree of the current folder if it has this file, else <fallback>. No process is started for the search.
temp_umlenken_hier() {
    local folder="$PWD"
    while [ -n "$folder" ]; do
        if [ -e "$folder/.git" ] && [ -f "$folder/tools/temp-umlenken.sh" ]; then
            temp_umlenken "$folder"
            return
        fi
        folder="${folder%/*}"
    done
    temp_umlenken "$1"
}

temp_sitzungsstart() {
    [ -n "${CLAUDE_ENV_FILE:-}" ] || return 0
    local root script
    root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)" || return 0
    script="$root/tools/temp-umlenken.sh"
    printf 'if [ -f %q ]; then . %q && temp_umlenken_hier %q; fi\n' "$script" "$script" "$root" >> "$CLAUDE_ENV_FILE"
}

if [ "${BASH_SOURCE[0]}" = "$0" ] && [ "${1:-}" = "--sitzungsstart" ]; then
    temp_sitzungsstart
fi
