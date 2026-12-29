# --- Are the pull request's own changes still the same after main came in? ----------------
# This decides whether approvals are carried over. Lines next to the pull request's lines
# may have changed on main; its own added and removed lines must be the same, in the same
# file, in the same order and at the same place. Anything unclear is "no".

function Test-SameLines {
    # The same lines in the same order. Ordinal on purpose: -ceq compares by culture and
    # skips characters such as the soft hyphen, one byte of many UTF-8 letters read as Latin-1.
    param($Old, $New)
    if ($Old.Count -ne $New.Count) { return $false }
    for ($i = 0; $i -lt $Old.Count; $i++) {
        if (-not [string]::Equals([string]$Old[$i], [string]$New[$i], [StringComparison]::Ordinal)) { return $false }
    }
    return $true
}

function Get-FileChange {
    # One file between two commits: all its old and new lines and the hunks between them,
    # read from one diff with all context. A missing newline at the end is part of the line.
    # $null if that cannot be read or the file is binary.
    param([string]$From, [string]$To, [string]$Path)
    $patch = Get-GitDiffText @('--full-index', '-U1000000', '--indent-heuristic', $From, $To, '--', (ConvertTo-LiteralPathspec $Path))
    if ($null -eq $patch -or $patch.IndexOf([char]0) -ge 0) { return $null }
    $old = New-Object 'System.Collections.Generic.List[string]'
    $new = New-Object 'System.Collections.Generic.List[string]'
    $hunks = New-Object System.Collections.ArrayList
    $hunk = $null; $body = $false; $last = ''
    foreach ($line in $patch -split "`n") {
        if ($line.Length -eq 0) { continue }
        if (-not $body) { $body = $line.StartsWith('@@ ', [StringComparison]::Ordinal); continue }
        $mark = $line.Substring(0, 1)
        $text = $line.Substring(1)
        if ($mark -eq '\') {
            if ($last -ne '+' -and $old.Count -gt 0) { $old[$old.Count - 1] += "`n(no newline)" }
            if ($last -ne '-' -and $new.Count -gt 0) { $new[$new.Count - 1] += "`n(no newline)" }
            continue
        }
        if ($mark -eq ' ') { $old.Add($text); $new.Add($text); $hunk = $null }
        elseif ($mark -eq '+' -or $mark -eq '-') {
            if (-not $hunk) {
                $hunk = [pscustomobject]@{ OldStart = $old.Count; OldCount = 0; NewStart = $new.Count; NewCount = 0 }
                [void]$hunks.Add($hunk)
            }
            if ($mark -eq '-') { $old.Add($text); $hunk.OldCount++ } else { $new.Add($text); $hunk.NewCount++ }
        }
        else { return $null }   # a second hunk or a second file: not what was asked for
        $last = $mark
    }
    if (-not $body) { return $null }
    return [pscustomobject]@{ Old = $old; New = $new; Hunks = $hunks }
}

function Get-IndentWidth([string]$Line) {
    $width = 0
    foreach ($c in $Line.ToCharArray()) {
        if ($c -eq ' ') { $width++ } elseif ($c -eq "`t") { $width += 4 } else { break }
    }
    return $width
}

function Get-LineScope {
    # What the line at index $At stands inside: every line above with less indentation
    # (method, class, "if", YAML key, list item), in full if its round brackets go on over
    # several lines, and for an "else" or "catch" also the "if" or "try" before it; in
    # Markdown also the headings and whether this is inside a code block, everywhere else
    # also the number of open braces. Headers are the indexes of those lines, nearest first.
    param($Lines, [int]$At, [int]$Indent, [bool]$Markdown)
    $path = New-Object 'System.Collections.Generic.List[string]'
    $headers = New-Object 'System.Collections.Generic.List[int]'
    $current = $Indent
    for ($i = $At - 1; $i -ge 0 -and $current -gt 0; $i--) {
        $text = $Lines[$i].Trim()
        if ($text -match '^[{}()\[\];,]*$' -or $text -match '^(//|#)') { continue }
        $width = Get-IndentWidth $Lines[$i]
        if ($width -lt $current) {
            $headers.Add($i)
            $statement = $text
            $open = ($text.Length - $text.Replace('(', '').Length) - ($text.Length - $text.Replace(')', '').Length)
            for ($k = $i + 1; -not $Markdown -and $open -gt 0 -and $k -lt $At; $k++) {
                $next = $Lines[$k].Trim()
                $statement += " $next"
                $open += ($next.Length - $next.Replace('(', '').Length) - ($next.Length - $next.Replace(')', '').Length)
            }
            $path.Add($statement)
            $current = if ($text -cmatch '^(\}\s*)?(else|elif|elseif|catch|finally|except)\b') { $width + 1 } else { $width }
        }
    }
    $depth = 0; $fence = $false; $headings = New-Object string[] 7
    for ($i = 0; $i -lt $At; $i++) {
        $line = $Lines[$i]
        if (-not $Markdown) {
            $depth += ($line.Length - $line.Replace('{', '').Length) - ($line.Length - $line.Replace('}', '').Length)
        }
        elseif ($line -match '^ {0,3}(```|~~~)') { $fence = -not $fence }
        elseif (-not $fence -and $line.TrimEnd("`r") -match '^(#{1,6})\s+(.*?)\s*#*\s*$') {
            $level = $Matches[1].Length
            $headings[$level] = $Matches[2]
            for ($k = $level + 1; $k -lt 7; $k++) { $headings[$k] = $null }
        }
    }
    $text = (@("$depth $fence") + @($headings) + @($path)) -join "`n"
    return [pscustomobject]@{ Text = $text; Headers = $headers }
}

function Test-ReframingLine {
    # A line that can change what OTHER lines, far above or below, are: it opens or closes a
    # block comment or a string over several lines, or is a preprocessor condition.
    param([string]$Line, [string]$Path)
    $rest = $Line.TrimEnd("`r") -replace '<!--.*?-->', ''
    if ($Path -match '\.md$') { return $rest -match '<!--|-->' }
    $rest = $rest -replace '/\*.*?\*/', '' -replace '<#.*?#>', ''
    if ($Path -match '\.cs$' -and $rest -cmatch '^\s*#\s*(if|elif|else|endif)\b') { return $true }
    return $rest -match '/\*|\*/|<#|#>|<!--|-->|"""|''''''|@"[^"]*$|@''\s*$|^\s*["'']@' -or
        $rest -cmatch '<<-?\s*["'']?[A-Z_]{2,}["'']?\s*$'
}

function Test-JumpLine([string]$Line) {
    # A line that can keep the lines below it from running.
    return ($Line -replace '//.*$', '') -cmatch '(^|[^\w.$-])(return|throw|raise|goto|break|continue|exit)($|[^\w-])'
}

function Test-JumpAbove {
    # Did main add or remove a jump between the start of the method or function the pull
    # request's change stands in and the change itself ($At, in main's new file), or one
    # without any indentation anywhere above it (a script)? $Headers is from Get-LineScope.
    # Not asked if the change stands right in a type or namespace: those are members.
    param($Main, $Base, $Headers, [int]$At)
    $from = -1
    for ($h = 0; $h -lt $Headers.Count; $h++) {
        if ($Base[$Headers[$h]] -cmatch '(^|\s)(class|struct|record|interface|namespace|enum)\s') {
            if ($h -eq 0) { return $false }
            break
        }
        $from = $Headers[$h]
    }
    foreach ($m in $Main.Hunks) {
        for ($i = $m.NewStart; $i -lt $m.NewStart + $m.NewCount; $i++) {
            $line = $Main.New[$i]
            if ($i -lt $At -and ($i -gt $from -or (Get-IndentWidth $line) -eq 0) -and (Test-JumpLine $line)) { return $true }
        }
        if ($m.NewStart -le $At) {
            for ($i = $m.OldStart; $i -lt $m.OldStart + $m.OldCount; $i++) {
                $line = $Main.Old[$i]
                if (($m.NewStart -gt $from -or (Get-IndentWidth $line) -eq 0) -and (Test-JumpLine $line)) { return $true }
            }
        }
    }
    return $false
}

function Test-SameFileChange {
    # A file that both the pull request and main changed: are the pull request's hunks still
    # the same lines at the same place?
    param([string]$Path, [string]$OldBase, [string]$OldHead, [string]$NewBase, [string]$NewHead)
    $before = Get-FileChange $OldBase $OldHead $Path
    $after = Get-FileChange $NewBase $NewHead $Path
    $main = Get-FileChange $OldBase $NewBase $Path
    if (-not $before -or -not $after -or -not $main) { return $false }
    if ($before.Hunks.Count -eq 0 -or $before.Hunks.Count -ne $after.Hunks.Count) { return $false }

    foreach ($m in $main.Hunks) {
        $touched = @($main.Old.GetRange($m.OldStart, $m.OldCount)) + @($main.New.GetRange($m.NewStart, $m.NewCount))
        foreach ($line in $touched) { if (Test-ReframingLine $line $Path) { return $false } }
    }

    $markdown = $Path -match '\.md$'
    for ($h = 0; $h -lt $before.Hunks.Count; $h++) {
        $a = $before.Hunks[$h]; $b = $after.Hunks[$h]
        $removed = $before.Old.GetRange($a.OldStart, $a.OldCount)
        $added = $before.New.GetRange($a.NewStart, $a.NewCount)
        if (-not (Test-SameLines $removed $after.Old.GetRange($b.OldStart, $b.OldCount))) { return $false }
        if (-not (Test-SameLines $added $after.New.GetRange($b.NewStart, $b.NewCount))) { return $false }

        # Where the hunk has to lie now: moved by what main added and removed above it. A
        # change of main that touches it leaves the place open.
        $start = $a.OldStart; $end = $start + $a.OldCount; $shift = 0
        foreach ($m in $main.Hunks) {
            if ($m.OldStart + $m.OldCount -lt $start) { $shift += $m.NewCount - $m.OldCount }
            elseif ($m.OldStart -le $end) { return $false }
        }
        if ($b.OldStart -ne $start + $shift) { return $false }

        # The same place in the sense of meaning: still inside the same method, block, section.
        $widths = @(@($removed) + @($added) | Where-Object { $_.Trim() } | ForEach-Object { Get-IndentWidth $_ })
        $indent = if ($widths.Count -gt 0) { ($widths | Measure-Object -Minimum).Minimum } else { 0 }
        $wasBase = Get-LineScope $before.Old $a.OldStart $indent $markdown
        $isBase = Get-LineScope $after.Old $b.OldStart $indent $markdown
        if (-not [string]::Equals($wasBase.Text, $isBase.Text, [StringComparison]::Ordinal)) { return $false }
        $wasHead = Get-LineScope $before.New $a.NewStart $indent $markdown
        $isHead = Get-LineScope $after.New $b.NewStart $indent $markdown
        if (-not [string]::Equals($wasHead.Text, $isHead.Text, [StringComparison]::Ordinal)) { return $false }
        if (-not $markdown -and (Test-JumpAbove $main $after.Old $isBase.Headers $b.OldStart)) { return $false }
    }
    return $true
}

function Test-SameOwnChanges {
    <#
    May the approvals of $OldHead go to $NewHead (which has newer commits of $Main merged
    in)? Compares what the pull request changes before and after:
    - the same files with the same modes;
    - a file main did not touch: the very same content as before;
    - a file main touched too: the same added and removed lines at the same place
      (Test-SameFileChange). Binary, new, deleted and linked files cannot be compared
      this way and are "no";
    - list files ($ListFiles): the same added and removed lines under the same headings.
    $false also on any error. Lines main changed next to the pull request's lines do not count.
    #>
    param(
        [Parameter(Mandatory)] [string]$OldHead,
        [Parameter(Mandatory)] [string]$NewHead,
        [string]$Main = $MainRef,
        [string]$Repository = '.'
    )
    $root = Get-RepositoryRoot $Repository
    if (-not $root) { return $false }
    Push-Location -LiteralPath $root
    try {
        $ids = @{}
        foreach ($pair in @(@('old', $OldHead), @('new', $NewHead), @('main', $Main))) {
            $id = Invoke-CleanGit @('rev-parse', '--verify', '--quiet', "$($pair[1])^{commit}")
            if (-not $id) { return $false }
            $ids[$pair[0]] = ([string]$id).Trim()
        }
        $oldBase = ([string](Invoke-CleanGit @('merge-base', $ids.main, $ids.old))).Trim()
        $newBase = ([string](Invoke-CleanGit @('merge-base', $ids.main, $ids.new))).Trim()
        if (-not $oldBase -or -not $newBase) { return $false }
        Invoke-CleanGit @('merge-base', '--is-ancestor', $oldBase, $newBase) | Out-Null
        if ($LASTEXITCODE -ne 0) { return $false }

        $before = Get-ChangedPaths $oldBase $ids.old
        $after = Get-ChangedPaths $newBase $ids.new
        if ($null -eq $before -or $null -eq $after) { return $false }
        if ($before.Count -eq 0 -or $before.Count -gt 300 -or $before.Count -ne $after.Count) { return $false }
        $now = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([StringComparer]::Ordinal)
        foreach ($entry in $after) { $now[$entry.Path] = $entry }

        $plain = @('100644', '100755')
        $lists = @()
        foreach ($was in $before) {
            if (-not $now.ContainsKey($was.Path)) { return $false }
            $is = $now[$was.Path]
            if ($was.OldMode -ne $is.OldMode -or $was.NewMode -ne $is.NewMode) { return $false }
            if (Test-ListFile $was.Path $was.OldMode $was.NewMode) { $lists += $was.Path; continue }
            if ($was.OldId -eq $is.OldId) {
                if ($was.NewId -ne $is.NewId) { return $false }
                continue
            }
            if ($plain -notcontains $was.OldMode -or $plain -notcontains $was.NewMode) { return $false }
            if (-not (Test-SameFileChange $was.Path $oldBase $ids.old $newBase $ids.new)) { return $false }
        }

        if ($lists.Count -gt 0) {
            $specs = @($lists | ForEach-Object { ConvertTo-LiteralPathspec $_ })
            $was = Get-GitDiffText (@('--full-index', '-U1000000', $oldBase, $ids.old, '--') + $specs)
            $is = Get-GitDiffText (@('--full-index', '-U1000000', $newBase, $ids.new, '--') + $specs)
            if ($null -eq $was -or $null -eq $is) { return $false }
            if (-not [string]::Equals((ConvertTo-ListChangeLines $was), (ConvertTo-ListChangeLines $is), [StringComparison]::Ordinal)) { return $false }
        }
        return $true
    }
    finally { Pop-Location }
}

