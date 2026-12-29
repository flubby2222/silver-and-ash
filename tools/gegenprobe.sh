#!/usr/bin/env bash
# Gegenprobe (issue #573): break one place in the code on purpose, run the filtered tests and count the red ones,
# then put the file back byte for byte - also on Ctrl+C or an error. A control run without the change comes first:
# the filtered tests must exist and be green, otherwise the result would mean nothing.
#
# Usage (Git Bash, from anywhere inside the repository):
#   tools/gegenprobe.sh [options] <file> <search> <replace> <test filter>
#   tools/gegenprobe.sh [options] --list <list file>
#
#   <file>         file to change, relative to the repository root (e.g. src/SilverAndAsh.Core/Gameplay/GameWorld.cs)
#   <search>       text to find - taken literally (no regex) unless --regex is given
#   <replace>      text to put in its place - literal; with --regex, $1, $2 ... or ${1} insert the groups of
#                  <search> (\$ writes a plain $, \\ a plain \, every other backslash stays as it is)
#   <test filter>  a class or test name part (becomes FullyQualifiedName~<filter>),
#                  or a full dotnet test filter expression if it contains = ~ | & or !
#                  with --bot: the arguments of the bot run instead (e.g. 'slam --seeds 1')
#
# Options:
#   --all            replace every place the text occurs (default: it must occur exactly once)
#   --regex          <search> is a Perl regular expression
#   --project PATH   test project (default: tests/SilverAndAsh.Core.Tests)
#   --name NAME      name of this probe in the output (default: the search text)
#   --bot            check with a bot run (tools/SilverAndAsh.BotRun, issue #647) instead of tests: the control run
#                    must end without findings, the change is caught if the bot reports a finding; the output names
#                    the exit code of the bot (1 with findings) besides the one of this script (issue #660)
#   --message        when caught, also show the message of the first red test as listed (issue #682), at most
#                    30 lines, paths shortened; tests only - with --bot it stops with exit code 2
#   --list FILE      run the probes of FILE one after another (issue #749), each as its own run of this script. One probe
#                    per line: <file>, <search>, <replace>, <test filter> and, if wanted, its own options, separated by
#                    tabs; options of one line are split at spaces. Empty lines and lines starting with # are skipped.
#                    The whole file is checked before the first probe starts; a line asking for the help (-h, --help) is
#                    refused, as such a probe would not run and yet end with 0. Options before --list hold for every probe
#                    (not --name). Keep the file under tmp/: a new file elsewhere makes the working folder unclean.
#                    Exit code: 0 = all caught, 1 = at least one survived, 2 = a wrong list or at least one probe without
#                    a result (its exit code 2, 3 or 4), 130 = interrupted (no further probe starts).
#   --timeout SECONDS  end a test that runs longer than this (issue #712, default 120, #733): dotnet test gets
#                    --blame-hang-timeout, so a change that makes a test loop forever ends the run with "TIMED OUT"
#                    instead of blocking it; 0 = no limit, as before; tests only - with --bot it stops with exit code 2
#
# Every new option or way out of this script gets a case in its self-test tools/gegenprobe.tests.sh (issue #660).
# Log lines it shows (build errors, the end of an aborted run) have their absolute paths shortened to ".../<name>", so
# no temp folder or user name ends up in a PR comment - see shorten_paths for what it does not catch. The message of
# the lock names the absolute path of the git folder on purpose (it is needed to act on it): do not copy that one.
#
# Only one run per working folder at a time (issue #604): a second run started while the first one has the file
# changed would take the broken file for the original. It stops at once with exit code 2 and names the running one.
# A lock left behind by a run that is gone is taken over by exactly one run (issue #639, tools/gegenprobe-lock.sh).
#
# Afterwards the build output still holds the changed code: build again before anything runs with --no-build (also
# after exit code 3: no result came out, but parts of the change may have been built). Closing the output early
# (2>&1 | head) still puts the file back and lets go of the lock (issue #651).
#
# Exit code: 0 = caught (at least one test red, with --bot: a finding), 1 = survived (all green, no finding), 2 = could
# not run (a wrong call such as an option without its value, another run in this working folder, unclean working folder, text not found or found more than once without
# --all, control run red, with findings or timed out, the bot ended with another code than 0 or 1 ...), 3 = no result with the change (it does not compile, a built file could not be copied, or the test
# project does not build: no statement about the tests), 4 = the test run with the change was aborted (fewer tests ran
# than in the control run, e.g. the test process crashed, or a test ran longer than --timeout: no statement about the
# tests, issues #657 and #712).
#
# Example (issue #578): the restart must reset the doors.
#   tools/gegenprobe.sh src/SilverAndAsh.Core/Gameplay/GameWorld.cs \
#     'GameWorld Restarted() => new(_levelWithOpenDoors,' 'GameWorld Restarted() => new(Level,' GrateTests
#
# The same with --regex and a group (issue #604): ${1} puts back what the brackets in <search> matched.
#   tools/gegenprobe.sh --regex src/SilverAndAsh.Core/Gameplay/GameWorld.cs \
#     '(GameWorld Restarted[(][)] => new[(])_levelWithOpenDoors,' '${1}Level,' GrateTests
#
# With --bot (issue #647): a grid half as fine must make mode "slam" report a finding.
#   tools/gegenprobe.sh --bot tools/SilverAndAsh.BotRun/BossPortalRuns.cs \
#     'PortalSite.Steps(-1.95f, 1.95f, 0.05f)' 'PortalSite.Steps(-1.95f, 1.95f, 0.1f)' 'slam --seeds 1'

set -u

all=0
regex=0
bot=0
message=0
project="tests/SilverAndAsh.Core.Tests"
name=""
list=""
timeout=120
timeout_given=0
# An option that needs a value but stands last (or, for --project and --name, has an empty one) is a wrong call:
# exit code 2, not the 1 of "${2?...}" - that would read as "survived" in a list of probes (issue #733).
missing_value() {
    echo "gegenprobe: $1 needs $2 after it (see --help)" >&2
    exit 2
}
while [ $# -gt 0 ]; do
    case "$1" in
        --all) all=1; shift ;;
        --timeout) [ $# -ge 2 ] || missing_value "$1" 'a number of seconds'; timeout="$2"; timeout_given=1; shift 2 ;;
        --regex) regex=1; shift ;;
        --bot) bot=1; shift ;;
        --message) message=1; shift ;;
        --list) [ -n "${2:-}" ] || missing_value "$1" 'a file'; list="$2"; shift 2 ;;
        --project) [ -n "${2:-}" ] || missing_value "$1" 'a path'; project="$2"; shift 2 ;;
        --name) [ -n "${2:-}" ] || missing_value "$1" 'a text'; name="$2"; shift 2 ;;
        -h|--help) sed -n '2,/^$/p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
        --) shift; break ;;
        -*) echo "gegenprobe: unknown option $1 (see --help)" >&2; exit 2 ;;
        *) break ;;
    esac
done

if [ -z "$list" ] && [ $# -ne 4 ]; then
    echo "gegenprobe: need <file> <search> <replace> <test filter> (see --help)" >&2
    exit 2
fi
if [ -n "$list" ] && [ $# -ne 0 ]; then
    echo "gegenprobe: --list takes the probes from its file - no <file> <search> <replace> <test filter> beside it" >&2
    exit 2
fi
if [ -n "$list" ] && [ -n "$name" ]; then
    echo "gegenprobe: --name names one probe - in a list it goes into the options of its line" >&2
    exit 2
fi
if [ "$message" = 1 ] && [ "$bot" = 1 ]; then
    echo "gegenprobe: --message shows the message of a red test - the bot has none, its findings are shown anyway" >&2
    exit 2
fi
case "$timeout" in
    ''|*[!0-9]*)
        echo "gegenprobe: --timeout needs a whole number of seconds (0 = no limit), not '$timeout'" >&2
        exit 2 ;;
esac
timeout=$((10#$timeout))
if [ "$timeout_given" = 1 ] && [ "$bot" = 1 ]; then
    echo "gegenprobe: --timeout limits a test of dotnet test - the bot run has no such limit" >&2
    exit 2
fi

# The fields of one line of a list, split at every tab - "read" with IFS=tab would melt two tabs into one and so lose an
# empty <replace>. Sets "fields".
split_fields() {
    local rest="$1" tab=$'\t'
    fields=()
    while [[ "$rest" == *"$tab"* ]]; do
        fields+=("${rest%%"$tab"*}")
        rest="${rest#*"$tab"}"
    done
    fields+=("$rest")
}

# Reads and checks the whole list; sets "probes" (the lines) or ends with exit code 2 before anything runs.
read_list() {
    local line number=0
    local -a fields
    probes=()
    [ -f "$list" ] || { echo "gegenprobe: list file $list not found" >&2; exit 2; }
    while IFS= read -r line || [ -n "$line" ]; do
        number=$((number + 1))
        line="${line%$'\r'}"
        [ "$number" = 1 ] && line="${line#$'\xef\xbb\xbf'}"
        case "$line" in '#'*) continue ;; esac
        [ -n "${line//[[:space:]]/}" ] || continue
        split_fields "$line"
        if [ "${#fields[@]}" -lt 4 ] || [ "${#fields[@]}" -gt 5 ]; then
            echo "gegenprobe: line $number of the list needs 4 or 5 fields separated by tabs (file, search, replace," >&2
            echo "   test filter, options), it has ${#fields[@]}" >&2
            exit 2
        fi
        if [ -z "${fields[0]}" ] || [ -z "${fields[1]}" ] || [ -z "${fields[3]}" ]; then
            echo "gegenprobe: line $number of the list has an empty <file>, <search> or <test filter>" >&2
            exit 2
        fi
        # The help ends with exit code 0 without a run: in a list that would read as "caught".
        case " ${fields[4]:-} " in
            *' -h '*|*' --help '*)
                echo "gegenprobe: line $number of the list asks for the help (-h, --help) - that probe would not run" >&2
                exit 2 ;;
        esac
        probes+=("$line")
    done < "$list"
    if [ "${#probes[@]}" = 0 ]; then
        echo "gegenprobe: the list $list holds no probe" >&2
        exit 2
    fi
}

# With --list (issue #749): the probes one after another, each as its own run of this script, so every one has its
# control run, its lock and its clean-up. Ends the script.
run_list() {
    local -a probes fields common=() options=() summary=()
    local number=0 status verdict caught=0 survived=0 without=0 interrupted=0 line
    read_list
    [ "$all" = 1 ] && common+=(--all)
    [ "$regex" = 1 ] && common+=(--regex)
    [ "$bot" = 1 ] && common+=(--bot)
    [ "$message" = 1 ] && common+=(--message)
    [ "$timeout_given" = 1 ] && common+=(--timeout "$timeout")
    common+=(--project "$project")
    # A signal reaches a run in front of this one only after that run has ended; then no further probe starts.
    trap 'interrupted=1' INT TERM HUP
    for line in "${probes[@]}"; do
        number=$((number + 1))
        split_fields "$line"
        options=()
        [ "${#fields[@]}" = 5 ] && read -r -a options <<< "${fields[4]}"
        echo "== probe $number of ${#probes[@]}"
        "$BASH" "$0" "${common[@]}" "${options[@]}" -- "${fields[0]}" "${fields[1]}" "${fields[2]}" "${fields[3]}" < /dev/null
        status=$?
        case "$status" in
            0) verdict='caught'; caught=$((caught + 1)) ;;
            1) verdict='SURVIVED'; survived=$((survived + 1)) ;;
            2) verdict='could not run'; without=$((without + 1)) ;;
            3) verdict='no result'; without=$((without + 1)) ;;
            4) verdict='aborted'; without=$((without + 1)) ;;
            *) verdict='interrupted'; interrupted=1; without=$((without + 1)) ;;
        esac
        summary+=("$(printf '   %-13s (exit %s)  %s | %s' "$verdict" "$status" "${fields[0]}" "${fields[1]}")")
        [ "$interrupted" = 0 ] || break
    done
    echo "== gegenprobe list: $number of ${#probes[@]} probe(s) run - $caught caught, $survived survived, $without without a result"
    printf '%s\n' "${summary[@]}"
    if [ "$interrupted" = 1 ]; then
        echo "gegenprobe: interrupted - no further probe of the list starts" >&2
        exit 130
    fi
    [ "$without" = 0 ] || exit 2
    [ "$survived" = 0 ] || exit 1
    exit 0
}
[ -n "$list" ] && run_list

file="$1"
export GEGENPROBE_SEARCH="$2"
export GEGENPROBE_REPLACE="$3"
filter="$4"
name="${name:-$2}"
if [ "$bot" = 0 ]; then
    case "$filter" in
        *[=~\|\&!]*) ;;
        *) filter="FullyQualifiedName~$filter" ;;
    esac
fi

tools="$(cd "$(dirname "$0")" && pwd)" || exit 2
root="$(git rev-parse --show-toplevel 2>/dev/null)" || { echo "gegenprobe: not inside a git repository" >&2; exit 2; }
cd "$root" || exit 2

work=""
last_trx=""
bot_exit=""
hung=""
changed=0
built_changed=0

restore() {
    # The output may be closed already (2>&1 | head): a message must not end the clean-up before the lock is let go
    # (issue #651).
    trap '' PIPE
    if [ "$changed" = 1 ]; then
        cp -- "$backup" "$file"
        changed=0
    fi
    if [ -n "$work" ]; then
        rm -rf -- "$work"
        if [ -n "$(git status --porcelain)" ]; then
            echo "gegenprobe: WARNING - the working folder is not clean after restoring:" >&2
            git status --short >&2
        fi
    fi
    if [ "$built_changed" = 1 ]; then
        # The build output still holds the changed code until the next build (issue #639).
        echo "gegenprobe: the build output still holds the changed code - build again before running anything with" >&2
        echo "   --no-build: dotnet build -c Release" >&2
        built_changed=0
    fi
    if declare -F lock_release >/dev/null; then
        lock_release
    fi
}
trap restore EXIT
trap 'echo "gegenprobe: interrupted - restoring $file" >&2; exit 130' INT TERM HUP

# One run per working folder (issues #604, #639), see tools/gegenprobe-lock.sh: of two runs started together exactly
# one gets the lock, also when both find the same stale lock. It lives in the git folder of this working folder (each
# worktree has its own), so git status never shows it.
. "$tools/gegenprobe-lock.sh" || exit 2
lock_take "$(git rev-parse --absolute-git-dir)/gegenprobe.lock" || exit 2

if [ -n "$(git status --porcelain)" ]; then
    echo "gegenprobe: the working folder is not clean - commit or set your changes aside first:" >&2
    git status --short >&2
    exit 2
fi

if ! git ls-files --error-unmatch -- "$file" >/dev/null 2>&1; then
    echo "gegenprobe: $file is not a tracked file of this repository" >&2
    exit 2
fi

# The replacement step (count, change) is tools/gegenprobe-replace.pl; tools/gegenprobe.tests.sh checks it.
modes=()
[ "$regex" = 1 ] && modes+=(--regex)
[ "$all" = 1 ] && modes+=(--all)
hits="$(perl "$tools/gegenprobe-replace.pl" "${modes[@]}" --count "$file")" || exit 2
if [ "$hits" = 0 ]; then
    echo "gegenprobe: '$GEGENPROBE_SEARCH' not found in $file - nothing to change" >&2
    exit 2
fi
if [ "$hits" != 1 ] && [ "$all" = 0 ]; then
    echo "gegenprobe: '$GEGENPROBE_SEARCH' occurs $hits times in $file - make it unique or pass --all" >&2
    exit 2
fi

# The work folder, and with it every log dotnet writes, goes to tmp/t of this working folder, never to the temp folder
# on C: (issue #1563). The temp folders of the caller stay known, so paths in them are still shortened.
export GEGENPROBE_CALLER_TEMP="${TEMP:-}" GEGENPROBE_CALLER_TMP="${TMP:-}"
. "$tools/temp-umlenken.sh" || exit 2
temp_umlenken "$root" || exit 2
work="$(mktemp -d "$root/tmp/t/gegenprobe.XXXXXXXXXX")" || exit 2
backup="$work/original"
cp -- "$file" "$backup"

# The changed file is made before the control run, so a wrong <replace> (a group <search> does not have) stops at
# once.
perl "$tools/gegenprobe-replace.pl" "${modes[@]}" "$file" > "$work/changed-file" || exit 2
if cmp -s -- "$work/changed-file" "$backup"; then
    echo "gegenprobe: the change did not apply (<replace> gives the same text)" >&2
    exit 2
fi

# Lines of a log shown to the reader may end up in PR comments, so no user name may be in them (issue #660). First the
# known roots - TEMP, TMP, USERPROFILE, HOME, each also as cygpath writes it (C:\..., /c/..., C:/..., long and 8.3
# names) - are replaced literally, whatever spaces they hold: the temp folders by <temp>, the user folders by ~. Then
# every absolute path made of parts without spaces becomes ".../<last part>".
# Not shortened: a path with a space outside these roots keeps the part from the space on (D:\My Games\x\y.cs ->
# ...\My Games\x\y.cs), a path straight after , : or < keeps all of it, and a user name outside these roots (another
# user's folder, a share \\server\...) stays.
path_roots() {
    local name value holder form
    for name in TEMP TMP GEGENPROBE_CALLER_TEMP GEGENPROBE_CALLER_TMP USERPROFILE HOME; do
        value="${!name:-}"
        [ -n "$value" ] || continue
        holder='~'
        case "$name" in *TEMP|*TMP) holder='<temp>' ;; esac
        printf '%s\t%s\n' "$holder" "$value"
        if command -v cygpath >/dev/null 2>&1; then
            for form in -u -w -m '-w -l' '-w -s' '-m -l' '-m -s'; do
                # shellcheck disable=SC2086 # the form is one or two options
                printf '%s\t%s\n' "$holder" "$(cygpath $form -- "$value" 2>/dev/null)"
            done
        fi
    done | awk -F '\t' 'length($2) >= 4 && !seen[tolower($2)]++ { print length($2) "\t" $0 }' | sort -rn | cut -f 2-
}
GEGENPROBE_PATH_ROOTS="$(path_roots)"
export GEGENPROBE_PATH_ROOTS
read -r -d '' shorten_paths_perl <<'PERL'
BEGIN { @roots = map { [split /\t/, $_, 2] } grep { length } split /\n/, ($ENV{GEGENPROBE_PATH_ROOTS} // ""); }
for my $root (@roots) {
    my ($holder, $path) = @$root;
    s{\Q$path\E(?=[\\/\s"']|$)}{$holder}gi;
}
s{(?<![^\s"'(\[=])(?:<temp>|~|[A-Za-z]:)?([\\/])(?:[^\s\\/:"']+[\\/])+}{...$1}g;
PERL
shorten_paths() {
    perl -pe "$shorten_paths_perl"
}

# The error lines of a build log (error CS..., error MSB...), each once, at most ten.
build_errors() {
    grep -E "error [A-Z]+[0-9]+" "$1" | sed -E 's/ \[[^]]*\]$//' | shorten_paths | sort -u | head -n 10 >&2
}

# With --timeout (issue #712, default 120 s since #733): dotnet test ends a test that runs longer and the run with it. No dump:
# it would take minutes and some hundred MB, and nobody reads it here.
hang_limit=()
if [ "$timeout" -gt 0 ]; then
    hang_limit=(--blame-hang-timeout "${timeout}s" --blame-hang-dump-type none)
fi

# The name of the test that ran longer than --timeout in the run <label>, or nothing. That it was the limit and not a
# crash only the output says, in the language of dotnet ("inactivity time" / German "Inaktivit..."); which test it was
# says the sequence file of the blame collector in any language: the one not completed. "?" if that file is missing.
hung_test() {
    local label="$1"
    [ "$timeout" -gt 0 ] || return 0
    grep -q -E 'Blame.*(inactivity|Inaktivit)' "$work/$label.log" 2>/dev/null || return 0
    local name
    name="$(find "$work/$label" -name 'Sequence_*.xml' 2>/dev/null | head -n 1 | while read -r sequence; do
        perl -ne 'if (/<Test\b[^>]*\bName="([^"]*)"[^>]*\bCompleted="False"/) { print "$1\n"; exit }' "$sequence"
    done)"
    echo "${name:-?}"
}

# Runs the filtered tests; sets total, failed, red (names), hung (the test that ran longer than --timeout, empty if
# none did) and returns 3 if nothing could be run (build error). A run ended after the limit without a result file
# sets total to "" (how many finished is unknown).
run_tests() {
    local label="$1"
    local results="$work/$label"
    dotnet test "$project" -c Release --filter "$filter" "${hang_limit[@]}" \
        --logger "trx;LogFileName=results.trx" --results-directory "$results" > "$work/$label.log" 2>&1
    hung="$(hung_test "$label")"
    local trx
    trx="$(find "$results" -name '*.trx' 2>/dev/null | head -n 1)"
    if [ -z "$trx" ] && [ -n "$hung" ]; then
        # The time-out first (issue #733): without a result file it is still no build error.
        total=""
        failed=0
        red=""
        return 0
    fi
    if [ -z "$trx" ]; then
        build_errors "$work/$label.log"
        return 3
    fi
    total="$(perl -ne 'print $1 if /<Counters\b[^>]*\btotal="(\d+)"/' "$trx")"
    failed="$(perl -ne 'print $1 if /<Counters\b[^>]*\bfailed="(\d+)"/' "$trx")"
    red="$(perl -ne 'while (/<UnitTestResult\b[^>]*>/g) { my $t = $&; print "$1\n" if $t =~ /outcome="Failed"/ && $t =~ /testName="([^"]*)"/ }' "$trx" | sort)"
    total="${total:-0}"
    failed="${failed:-0}"
    last_trx="$trx"
    return 0
}

# With --message (issue #682): the message of the first red test as listed in $red, read from the result file of the
# last run, XML signs decoded, paths shortened, at most 30 lines.
show_message() {
    local first
    first="$(echo "$red" | head -n 1)"
    echo "   message of the first red test ($first):"
    GEGENPROBE_FIRST_RED="$first" perl -0777 -ne '
        while (/<UnitTestResult\b([^>]*?)(?:\/>|>(.*?)<\/UnitTestResult>)/gs) {
            my ($attributes, $body) = ($1, $2 // "");
            next unless $attributes =~ /\boutcome="Failed"/ && $attributes =~ /\btestName="([^"]*)"/;
            next unless $1 eq $ENV{GEGENPROBE_FIRST_RED};
            my ($text) = $body =~ /<ErrorInfo>.*?<Message>(.*?)<\/Message>/s;
            last unless defined $text;
            $text =~ s/&#x([0-9A-Fa-f]+);/chr(hex($1))/ge;
            $text =~ s/&#([0-9]+);/chr($1)/ge;
            $text =~ s/&lt;/</g; $text =~ s/&gt;/>/g; $text =~ s/&quot;/"/g; $text =~ s/&apos;/\x27/g;
            $text =~ s/&amp;/&/g;
            $text =~ s/\r\n?/\n/g;
            print $text, "\n";
            last;
        }' "$last_trx" > "$work/message"
    if [ ! -s "$work/message" ]; then
        echo "     (the result file holds no message for it)"
        return
    fi
    local lines
    lines="$(wc -l < "$work/message" | tr -d ' ')"
    # Indented with perl, not sed: sed in Git Bash drops a CR on its own, so the line ends would differ by platform.
    head -n 30 "$work/message" | shorten_paths | perl -pe 's/^/     /'
    if [ "$lines" -gt 30 ]; then
        echo "     ... and $((lines - 30)) more line(s)"
    fi
}

# With --bot: builds the bot and runs it with the arguments in $filter (word by word); sets total (1: the run),
# failed (1 if it reported a finding) and red (its FINDING lines). Returns 3 if the bot does not build, 2 if it could
# not run: any exit code of the bot but 0 and 1 (2: wrong arguments or the tool itself failed, 3: the bot does not fit
# the Core, 134: a crash ...).
run_bot() {
    local label="$1"
    local bot_project="tools/SilverAndAsh.BotRun"
    if ! dotnet build "$bot_project" -c Release > "$work/$label.build.log" 2>&1; then
        build_errors "$work/$label.build.log"
        return 3
    fi
    local args
    read -r -a args <<< "$filter"
    dotnet run --project "$bot_project" -c Release --no-build -- "${args[@]}" > "$work/$label.log" 2>&1
    bot_exit=$?
    total=1
    red="$(grep -E '^FINDING ' "$work/$label.log" | head -n 10)"
    case "$bot_exit" in
        0) failed=0 ;;
        1) failed=1 ;;
        *) tail -n 5 "$work/$label.log" | shorten_paths >&2; return 2 ;;
    esac
    return 0
}

check() {
    if [ "$bot" = 1 ]; then
        run_bot "$1"
    else
        run_tests "$1"
    fi
}

# No result came out with the change (exit code 3). That has three causes (issue #657): the change does not compile
# (nothing was built with it), a built file could not be copied (locked by another process), or the test project or
# the bot does not build - in the last two the changed code is built already, at least in part. So say neither that
# the output holds the change nor that it does not.
no_result() {
    built_changed=0
    echo "   result: no result with the change - no statement about the tests"
    echo "gegenprobe: no result with the change: the change did not compile, a built file could not be copied (locked" >&2
    echo "   by another process?), or the test project does not build - see the errors above. Parts of the build output" >&2
    echo "   may hold the changed code: build again before running anything with --no-build: dotnet build -c Release" >&2
    exit 3
}

# The result of the bot run with the change: a finding means caught.
report_bot() {
    if [ "$failed" = 0 ]; then
        echo "   result: SURVIVED - the bot reports no finding with the change (bot exit code $bot_exit)"
        exit 1
    fi
    # The exit code of this script is 0 here; the one of the bot is 1 (issue #660).
    echo "   result: CAUGHT - the bot reports findings (bot exit code $bot_exit), the first ten:"
    echo "$red" | sed 's/^/     /'
    exit 0
}

# The result of the test run with the change: timed out, aborted, survived or caught.
report_tests() {
    if [ -n "$hung" ]; then
        report_timed_out
    fi
    if [ "$total" -lt "$control_total" ]; then
        report_aborted
    fi
    if [ "$failed" = 0 ]; then
        echo "   result: SURVIVED - $total test(s), all green with the change"
        exit 1
    fi
    echo "   result: CAUGHT - $failed of $total test(s) red:"
    echo "$red" | sed 's/^/     /'
    [ "$message" = 1 ] && show_message
    exit 0
}

# Fewer tests ran with the change than in the control run (issue #657): the test process ended early - a change that
# makes it crash (endless recursion, stack overflow) leaves a result file with total="0" - or the change took tests
# away. Either way the green ones say nothing; this is neither "caught" nor "survived".
report_aborted() {
    echo "   result: ABORTED - only $total of $control_total test(s) ran with the change - no statement about the tests"
    if [ "$failed" != 0 ]; then
        echo "   red before the run ended:"
        echo "$red" | sed 's/^/     /'
    fi
    echo "gegenprobe: the test run with the change was aborted (the test process crashed?) or the change took tests" >&2
    # After a crash the end of the output is the stack; the cause ("Stack overflow") stands further up (issue #660).
    local cause
    # Shortened first, so two lines that differ only in their path count as one.
    cause="$(grep -i -E 'Stack overflow|crashed|abgebrochen|aborted' "$work/mutated.log" | shorten_paths | awk '!seen[$0]++' | head -n 5)"
    if [ -n "$cause" ]; then
        echo "   away. The cause:" >&2
        echo "$cause" | sed 's/^/   /' >&2
        echo "   The end of its output:" >&2
    else
        echo "   away. The end of its output:" >&2
    fi
    tail -n 5 "$work/mutated.log" | shorten_paths | sed 's/^/   /' >&2
    exit 4
}

# A test ran longer than --timeout with the change (issue #712): dotnet test ended it and the run with it, so the tests
# after it did not run. Most likely the change makes it loop forever; it may also only need longer than the limit.
report_timed_out() {
    echo "   result: TIMED OUT - a test ran longer than $timeout s with the change and was ended (endless loop?):"
    echo "     $hung"
    if [ -n "$total" ]; then
        echo "   $total of $control_total test(s) finished before - no statement about the tests"
    else
        echo "   no result file was written, how many test(s) finished before is unknown - no statement about the tests"
    fi
    if [ "$failed" != 0 ]; then
        echo "   red before the run ended:"
        echo "$red" | sed 's/^/     /'
    fi
    echo "gegenprobe: the test run with the change was ended after the limit of $timeout s. If the test only needs" >&2
    echo "   longer, raise the limit (--timeout 300) or pass --timeout 0 for none." >&2
    exit 4
}

echo "== gegenprobe: $name"
echo "   file:   $file"
if [ "$bot" = 1 ]; then
    echo "   bot:    $filter"
else
    echo "   filter: $filter"
fi

check control
status=$?
control_total="${total:-0}"
if [ "$status" = 3 ]; then
    echo "gegenprobe: control run does not build" >&2
    exit 2
fi
if [ "$status" = 2 ]; then
    echo "gegenprobe: the bot could not run with '$filter' (bot exit code $bot_exit)" >&2
    exit 2
fi
if [ "$bot" = 1 ] && [ "$failed" != 0 ]; then
    echo "gegenprobe: control run of the bot already reports findings - fix those first:" >&2
    echo "$red" | sed 's/^/   /' >&2
    exit 2
fi
if [ "$bot" = 1 ]; then
    echo "   control run: bot without findings (bot exit code $bot_exit)"
else
    if [ -n "$hung" ]; then
        echo "gegenprobe: control run already has a test that ran longer than $timeout s - fix that first, or raise the" >&2
        echo "   limit (--timeout 300) if it only needs longer:" >&2
        echo "   $hung" >&2
        exit 2
    fi
    if [ "$total" = 0 ]; then
        echo "gegenprobe: the filter '$filter' selects no tests" >&2
        exit 2
    fi
    if [ "$failed" != 0 ]; then
        echo "gegenprobe: control run already has $failed red test(s) - fix those first:" >&2
        echo "$red" | sed 's/^/   /' >&2
        exit 2
    fi
    echo "   control run: $total test(s), all green"
fi

changed=1
built_changed=1
cp -- "$work/changed-file" "$file"

check mutated
status=$?
if [ "$status" = 3 ]; then
    no_result
fi
if [ "$status" = 2 ]; then
    echo "gegenprobe: the bot could not run with the change (bot exit code $bot_exit) - no statement" >&2
    exit 2
fi
if [ "$bot" = 1 ]; then
    report_bot
fi
report_tests
