# Logic for tools/stryker.ps1 (no Stryker, no dotnet needed). Keep this file ASCII-only.
# Tests: tools/stryker.tests.ps1

# A bare file name ("Player.cs") becomes the glob "**/Player.cs". Anything with a
# wildcard, a slash, a "!" or a span "{a..b}" is left alone.
function Resolve-StrykerMuster([string]$Muster) {
    if ($Muster -match '[*?/\\{}!]') { return $Muster }
    return "**/$Muster"
}

# Glob ("**/Physics/**", "**/Door.cs") to an anchored regex over paths with "/".
function ConvertTo-GlobRegex([string]$Glob) {
    $g = $Glob -replace '\\', '/'
    $sb = New-Object System.Text.StringBuilder
    [void]$sb.Append('^')
    $i = 0
    while ($i -lt $g.Length) {
        $c = $g[$i]
        if ($c -eq '*') {
            if ($i + 1 -lt $g.Length -and $g[$i + 1] -eq '*') {
                if ($i + 2 -lt $g.Length -and $g[$i + 2] -eq '/') { [void]$sb.Append('(.*/)?'); $i += 3; continue }
                [void]$sb.Append('.*'); $i += 2; continue
            }
            [void]$sb.Append('[^/]*')
        }
        elseif ($c -eq '?') { [void]$sb.Append('[^/]') }
        else { [void]$sb.Append([regex]::Escape([string]$c)) }
        $i++
    }
    [void]$sb.Append('$')
    return $sb.ToString()
}

# Pattern without span suffix and without leading "!".
function Get-StrykerMusterOhneSpanne([string]$Muster) {
    return (($Muster -replace '(\{\d+\.\.\d+\})+$', '').TrimStart('!'))
}

# Full paths of the .cs files below $Wurzel that the pattern matches.
function Find-StrykerDateien([string]$Muster, [string]$Wurzel) {
    $regex = ConvertTo-GlobRegex (Get-StrykerMusterOhneSpanne $Muster)
    $root = (Resolve-Path -LiteralPath $Wurzel).Path.TrimEnd([char]92, [char]47)
    return @(Get-ChildItem -LiteralPath $root -Recurse -File -Filter '*.cs' -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' } |
        Where-Object { $_.FullName.Substring($root.Length + 1).Replace([string][char]92, '/') -match $regex } |
        ForEach-Object { $_.FullName })
}

# Throws if the pattern matches no file below $Wurzel.
function Assert-StrykerMusterTrifft([string]$Muster, [string]$Wurzel) {
    if ((Find-StrykerDateien $Muster $Wurzel).Count -eq 0) { throw "-Mutate: Das Muster '$Muster' trifft keine Datei unter $Wurzel." }
}

# Exactly one file for a line-range pattern; throws on none or several.
function Find-StrykerEineDatei([string]$Muster, [string]$Wurzel) {
    $f = @(Find-StrykerDateien $Muster $Wurzel)
    if ($f.Count -eq 0) { throw "-Zeilen: Das Muster '$Muster' trifft keine Datei unter $Wurzel." }
    if ($f.Count -gt 1) { throw "-Zeilen: Das Muster '$Muster' trifft $($f.Count) Dateien; ein Dateiname muss eindeutig sein (Ordner davor, z. B. Gameplay/Player.cs)." }
    return $f[0]
}

# "100-200,300-350" -> @(@(100,200), @(300,350)); throws on anything else.
function ConvertFrom-ZeilenBereiche([string]$Text) {
    $out = @()
    foreach ($part in ($Text -split ',')) {
        $p = $part.Trim()
        if ($p -notmatch '^(\d+)(?:-(\d+))?$') { throw "Zeilenbereich '$p' ist ungueltig (erwartet: 12 oder 12-40)." }
        $a = [int]$Matches[1]
        $b = if ($Matches[2]) { [int]$Matches[2] } else { $a }
        if ($a -lt 1 -or $b -lt $a) { throw "Zeilenbereich '$p' ist ungueltig (Zeilen zaehlen ab 1, Ende nicht vor Anfang)." }
        $out += , @($a, $b)
    }
    return , $out
}

# Line ranges to Stryker text spans. Stryker counts characters (Roslyn text spans), not
# lines: line range a-b becomes {start..end} with start = first character of line a and
# end = EXCLUSIVE end: the index just behind the last character of line b, i.e. the index of
# its line break (the break itself is not part of the span). A mutant only counts when it lies
# completely inside a span. Ranges are merged when they touch.
function ConvertTo-StrykerSpannen([string]$Inhalt, [object[]]$Bereiche) {
    $starts = New-Object System.Collections.Generic.List[int]
    $starts.Add(0)
    for ($i = 0; $i -lt $Inhalt.Length; $i++) { if ($Inhalt[$i] -eq "`n") { $starts.Add($i + 1) } }
    $lineCount = $starts.Count
    $spans = @()
    $order = @(0..($Bereiche.Count - 1) | Sort-Object { $Bereiche[$_][0] })
    foreach ($idx in $order) {
        $r = $Bereiche[$idx]
        $a = $r[0]; $b = [Math]::Min($r[1], $lineCount)
        if ($a -gt $lineCount) { continue }
        $from = $starts[$a - 1]
        $to = if ($b -lt $lineCount) { $starts[$b] - 1 } else { $Inhalt.Length }
        if ($to -gt $from -and $Inhalt[$to - 1] -eq "`n") { $to-- }
        if ($to -gt $from -and $Inhalt[$to - 1] -eq "`r") { $to-- }
        if ($spans.Count -gt 0 -and $from -le $spans[-1][1] + 2) { $spans[-1][1] = [Math]::Max($spans[-1][1], $to) }
        else { $spans += , @($from, $to) }
    }
    return , $spans
}

# "Player.cs:100-200,300" plus the file content -> "**/Player.cs{a..b}{c..d}".
function New-StrykerZeilenMuster([string]$Datei, [string]$Inhalt, [object[]]$Bereiche) {
    $spans = ConvertTo-StrykerSpannen $Inhalt $Bereiche
    if ($spans.Count -eq 0) { throw "Die Zeilenbereiche liegen hinter dem Ende von $Datei." }
    $suffix = ($spans | ForEach-Object { '{' + $_[0] + '..' + $_[1] + '}' }) -join ''
    return (Resolve-StrykerMuster $Datei) + $suffix
}

# Parses "git diff -U0" output: file -> line ranges in the new version (pure additions and
# changes; deleted lines have no new line). Only .cs files.
function Get-GeaenderteBereiche([string[]]$DiffZeilen) {
    $result = [ordered]@{}
    $file = $null
    foreach ($l in $DiffZeilen) {
        # git appends a TAB to the name when it contains a space.
        if ($l -match '^\+\+\+ b/(.+)$') { $file = $Matches[1].TrimEnd("`t"); continue }
        if ($l -match '^\+\+\+ ') { $file = $null; continue }
        if ($file -and $l -match '^@@ -\d+(?:,\d+)? \+(\d+)(?:,(\d+))? @@') {
            $start = [int]$Matches[1]
            $count = if ($null -ne $Matches[2] -and $Matches[2] -ne '') { [int]$Matches[2] } else { 1 }
            if ($count -eq 0) { continue }
            if (-not $result.Contains($file)) { $result[$file] = @() }
            $result[$file] += , @($start, ($start + $count - 1))
        }
    }
    return $result
}

# Per-file counts from the Stryker json report: only files with at least one tested or
# uncovered mutant (files with nothing but compile errors are left out). Returns text lines.
function Format-StrykerBericht([string]$JsonPfad) {
    $report = Get-Content -LiteralPath $JsonPfad -Raw -Encoding UTF8 | ConvertFrom-Json
    $lines = @('Datei | getoetet | Zeitgrenze | ueberlebt | ohne Abdeckung | Kompilierfehler | Score')
    foreach ($prop in $report.files.PSObject.Properties) {
        $m = @($prop.Value.mutants | Where-Object { $_.status -ne 'Ignored' })
        if ($m.Count -eq 0) { continue }
        $k = @($m | Where-Object { $_.status -eq 'Killed' }).Count
        $t = @($m | Where-Object { $_.status -eq 'Timeout' }).Count
        $s = @($m | Where-Object { $_.status -eq 'Survived' }).Count
        $n = @($m | Where-Object { $_.status -eq 'NoCoverage' }).Count
        $c = @($m | Where-Object { $_.status -eq 'CompileError' }).Count
        $den = $k + $t + $s + $n
        if ($den -eq 0) { continue }
        $score = if ($den -gt 0) { '{0:N1} %' -f (100.0 * ($k + $t) / $den) } else { '-' }
        $name = (($prop.Name -replace '^.*[\\/]src[\\/]SilverAndAsh\.Core[\\/]', '')).Replace([string][char]92, '/')
        $lines += "$name | $k | $t | $s | $n | $c | $score"
    }
    return $lines
}

# The source text of a mutant (location: line and column from 1, end column exclusive) on one line;
# '' if the report has no source or the span does not fit into it.
function Get-StrykerStelle([string[]]$Zeilen, $Ort) {
    $a = [int]$Ort.start.line; $b = [int]$Ort.end.line
    if ($a -lt 1 -or $b -lt $a -or $b -gt $Zeilen.Count) { return '' }
    $teile = @($Zeilen[($a - 1)..($b - 1)] | ForEach-Object { $_.TrimEnd("`r") })
    $von = [int]$Ort.start.column - 1; $bis = [int]$Ort.end.column - 1
    if ($von -lt 0 -or $von -gt $teile[0].Length -or $bis -lt 0 -or $bis -gt $teile[-1].Length) { return '' }
    # The end first: with a single line it is measured in the line that the start cut shortens.
    $teile[-1] = $teile[-1].Substring(0, $bis)
    if ($von -gt $teile[0].Length) { return '' }
    $teile[0] = $teile[0].Substring($von)
    return ($teile -join ' ')
}

function Format-StrykerKurz([string]$Text) {
    $t = ($Text -replace '\s+', ' ').Trim()
    if ($t.Length -gt 120) { return $t.Substring(0, 117) + '...' }
    return $t
}

# A mutant with status "Timeout" only ran into the time limit: no test failed because of it. The score of
# Stryker (and of the table above) counts it as killed, and under load many of them survive (issues #661,
# #1709, #1746). Lists each one with file, line and mutator, and the score without them. Returns text lines.
function Format-StrykerZeitueberschreitungen([string]$JsonPfad) {
    $report = Get-Content -LiteralPath $JsonPfad -Raw -Encoding UTF8 | ConvertFrom-Json
    $killed = 0; $den = 0; $timeouts = @()
    foreach ($prop in $report.files.PSObject.Properties) {
        $name = ($prop.Name.Replace([string][char]92, '/')) -replace '^.*/src/SilverAndAsh\.Core/', ''
        $zeilen = $null
        if ($prop.Value.source) { $zeilen = [string[]]($prop.Value.source -split "`n") }
        foreach ($m in $prop.Value.mutants) {
            if (@('Killed', 'Timeout', 'Survived', 'NoCoverage') -notcontains $m.status) { continue }
            $den++
            if ($m.status -eq 'Killed') { $killed++ }
            if ($m.status -ne 'Timeout') { continue }
            $original = ''
            if ($zeilen -and $m.location) { $original = Get-StrykerStelle $zeilen $m.location }
            $timeouts += [pscustomobject]@{
                Datei = $name; Zeile = [int]$m.location.start.line; Spalte = [int]$m.location.start.column
                Mutator = [string]$m.mutatorName; Vorher = (Format-StrykerKurz $original); Nachher = (Format-StrykerKurz ([string]$m.replacement))
            }
        }
    }
    if ($den -eq 0) { return @() }
    if ($timeouts.Count -eq 0) { return @('Zeitueberschreitungen: keine.') }
    $lines = @(
        ''
        "Zeitueberschreitungen: $($timeouts.Count). Diese Mutanten sind NICHT als getoetet belegt (kein Test wurde rot)."
        ('Wirklich getoetet: {0} von {1}, Score ohne Zeitueberschreitungen {2:N1} % (mit: {3:N1} %).' -f $killed, $den, (100.0 * $killed / $den), (100.0 * ($killed + $timeouts.Count) / $den))
        'Datei:Zeile | Mutator | vorher -> nachher'
    )
    foreach ($t in ($timeouts | Sort-Object Datei, Zeile, Spalte)) {
        $lines += "src/SilverAndAsh.Core/$($t.Datei):$($t.Zeile) | $($t.Mutator) | $($t.Vorher) -> $($t.Nachher)"
    }
    $lines += 'Jeden ohne offensichtliche Endlosschleife einzeln nachfahren (Git Bash):'
    $lines += "  tools/gegenprobe.sh <Datei> '<vorher>' '<nachher>' <Testklasse>"
    $lines += 'Exit 0 = ein Test wird rot, Exit 1 = er ueberlebt, Exit 4 mit TIMED OUT = ein Test haengt (bei einer Endlosschleife).'
    $lines += 'Kommt der Text mehrfach vor oder ging er ueber mehrere Zeilen: --regex mit mehr Umgebung und \s+ statt Umbruch.'
    return $lines
}
