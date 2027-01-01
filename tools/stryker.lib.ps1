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
    $lines = @('Datei | getoetet | Zeitgrenze | ueberlebt | ohne Abdeckung | Kompilierfehler | Score ohne Zeitgrenze')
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
        # A mutant that only ran into the time limit is not killed (issue #1836).
        $score = '{0:N1} %' -f (100.0 * $k / $den)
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

# Text for a single-quoted argument in Git Bash.
function ConvertTo-BashArgument([string]$Text) { return "'" + $Text.Replace("'", "'\''") + "'" }

# A line of code as a literal part of a Perl regex, and as a part of the replacement under --regex.
function ConvertTo-PerlLiteral([string]$Text) { return [regex]::Replace($Text, '[\x21-\x2F\x3A-\x40\x5B-\x5E\x60\x7B-\x7E]', '\$0') }
function ConvertTo-PerlErsatz([string]$Text) { return $Text.Replace('\', '\\').Replace('$', '\$') }

# What tools/gegenprobe.sh needs to build this mutant again: the mutated line(s) as they stand in the source, with
# as many lines around them as it takes to occur only once (Regex says whether Suchen is a pattern). $null if there
# is no such call (no source, a span that does not fit, a replacement with a comment over several lines, no unique
# place within 12 lines).
function Get-StrykerGegenprobeTeile([string[]]$Zeilen, $Ort, [string]$Ersatz) {
    if (-not $Zeilen -or -not $Ort) { return $null }
    $a = [int]$Ort.start.line - 1; $b = [int]$Ort.end.line - 1
    if ($a -lt 0 -or $b -lt $a -or $b -ge $Zeilen.Count) { return $null }
    $z = [string[]]@($Zeilen | ForEach-Object { $_.TrimEnd("`r") })
    $von = [int]$Ort.start.column - 1; $bis = [int]$Ort.end.column - 1
    if ($von -lt 0 -or $von -gt $z[$a].Length -or $bis -lt 0 -or $bis -gt $z[$b].Length) { return $null }
    if ($Ersatz -match '\n' -and $Ersatz.Contains('//')) { return $null }
    $neu = ($z[$a].Substring(0, $von) + ($Ersatz -replace '\s*\r?\n\s*', ' ') + $z[$b].Substring($bis)).Trim()
    $quelle = $z -join "`n"
    if ($a -eq $b) {
        $alt = $z[$a].Trim()
        $erste = $quelle.IndexOf($alt, [StringComparison]::Ordinal)
        if ($alt -and $erste -ge 0 -and $quelle.IndexOf($alt, $erste + 1, [StringComparison]::Ordinal) -lt 0) {
            return [pscustomobject]@{ Regex = $false; Suchen = $alt; Ersetzen = $neu }
        }
    }
    $mitte = @($z[$a..$b] | ForEach-Object { $_.Trim() } | Where-Object { $_ } | ForEach-Object { ConvertTo-PerlLiteral $_ }) -join '\s+'
    $davor = @(); $danach = @(); $unten = $a - 1; $oben = $b + 1
    for ($runde = 0; $runde -le 12; $runde++) {
        # Lines around the mutant are kept as they are: the line breaks between them are groups.
        $muster = ''; $ersatzText = ''; $gruppe = 0
        foreach ($zeile in $davor) { $gruppe++; $muster += (ConvertTo-PerlLiteral $zeile) + '(\s+)'; $ersatzText += (ConvertTo-PerlErsatz $zeile) + '${' + $gruppe + '}' }
        $muster += $mitte; $ersatzText += ConvertTo-PerlErsatz $neu
        foreach ($zeile in $danach) { $gruppe++; $muster += '(\s+)' + (ConvertTo-PerlLiteral $zeile); $ersatzText += '${' + $gruppe + '}' + (ConvertTo-PerlErsatz $zeile) }
        if ([regex]::Matches($quelle, $muster).Count -eq 1) {
            return [pscustomobject]@{ Regex = $true; Suchen = $muster; Ersetzen = $ersatzText }
        }
        while ($unten -ge 0 -and -not $z[$unten].Trim()) { $unten-- }
        if ($unten -ge 0) { $davor = @($z[$unten].Trim()) + $davor; $unten-- }
        while ($oben -lt $z.Count -and -not $z[$oben].Trim()) { $oben++ }
        if ($oben -lt $z.Count) { $danach += $z[$oben].Trim(); $oben++ }
    }
    return $null
}

# The finished call of tools/gegenprobe.sh for one mutant; '' if there is none.
function New-StrykerGegenprobe([string]$Datei, [string[]]$Zeilen, $Ort, [string]$Ersatz, [string]$Klasse) {
    $p = Get-StrykerGegenprobeTeile $Zeilen $Ort $Ersatz
    if (-not $p) { return '' }
    $schalter = if ($p.Regex) { '--regex ' } else { '' }
    return "tools/gegenprobe.sh $schalter$Datei $(ConvertTo-BashArgument $p.Suchen) $(ConvertTo-BashArgument $p.Ersetzen) $Klasse"
}

# Test methods of a .trx file of which at least one case ran longer than $Sekunden, as filter terms
# "FullyQualifiedName!=Namespace.Class.Method"; a class of which every method is slow gives one term
# "FullyQualifiedName!~Namespace.Class.".
function Get-StrykerLangsameTests([string]$TrxPfad, [double]$Sekunden) {
    if (-not (Test-Path -LiteralPath $TrxPfad)) { throw "-OhneLangsame: Die Datei '$TrxPfad' gibt es nicht." }
    [xml]$trx = Get-Content -LiteralPath $TrxPfad -Raw -Encoding UTF8
    $methoden = @{}
    foreach ($t in $trx.GetElementsByTagName('UnitTest')) {
        $m = $t['TestMethod']
        $klasse = [string]$m.GetAttribute('className')
        $name = ([string]$m.GetAttribute('name')) -replace '\(.*$', ''
        if ($name.StartsWith("$klasse.")) { $name = $name.Substring($klasse.Length + 1) }
        $methoden[$t.GetAttribute('id')] = @($klasse, $name)
    }
    $alle = @{}; $langsam = @{}
    $ergebnisse = $trx.GetElementsByTagName('UnitTestResult')
    if ($ergebnisse.Count -eq 0) { throw "-OhneLangsame: '$TrxPfad' enthaelt keine Testergebnisse (erwartet wird eine .trx-Datei von dotnet test)." }
    foreach ($r in $ergebnisse) {
        $mk = $methoden[$r.GetAttribute('testId')]
        if (-not $mk) { continue }
        $klasse = $mk[0]; $name = $mk[1]
        if (-not $alle.ContainsKey($klasse)) { $alle[$klasse] = @{}; $langsam[$klasse] = @{} }
        $alle[$klasse][$name] = $true
        $dauer = [TimeSpan]::Zero
        if ([TimeSpan]::TryParse($r.GetAttribute('duration'), [Globalization.CultureInfo]::InvariantCulture, [ref]$dauer) -and $dauer.TotalSeconds -gt $Sekunden) { $langsam[$klasse][$name] = $true }
    }
    $terme = @()
    foreach ($klasse in ($alle.Keys | Sort-Object)) {
        if ($langsam[$klasse].Count -eq 0) { continue }
        if ($langsam[$klasse].Count -eq $alle[$klasse].Count) { $terme += "FullyQualifiedName!~$klasse." }
        else { $terme += @($langsam[$klasse].Keys | Sort-Object | ForEach-Object { "FullyQualifiedName!=$klasse.$_" }) }
    }
    return $terme
}

# The --test-case-filter from -TestFilter and the excluded slow tests. A command line of Windows ends at 32767
# characters, so a longer filter is refused instead of being cut off.
function Join-StrykerTestFilter([string]$Filter, [string[]]$Ausschluss) {
    $teile = @()
    if ($Filter -and $Ausschluss) { $teile += "($Filter)" } elseif ($Filter) { $teile += $Filter }
    if ($Ausschluss) { $teile += $Ausschluss }
    $gesamt = $teile -join '&'
    if ($gesamt.Length -gt 30000) { throw "-OhneLangsame: Der Testfilter waere $($gesamt.Length) Zeichen lang (Grenze 30000). Mit -LangsamAb eine hoehere Zeit waehlen." }
    return $gesamt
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
                Aufruf = (New-StrykerGegenprobe "src/SilverAndAsh.Core/$name" $zeilen $m.location ([string]$m.replacement) ([IO.Path]::GetFileNameWithoutExtension($name)))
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
        if ($t.Aufruf) { $lines += "  $($t.Aufruf)" } else { $lines += '  (keine fertige Zeile: die Stelle von Hand nach dem Muster unten nachfahren)' }
    }
    $lines += 'Jeden ohne offensichtliche Endlosschleife einzeln nachfahren (Git Bash): die Zeile darunter einfuegen. Ihr Testfilter'
    $lines += 'ist der Dateiname; heisst keine Testklasse so (Exit 2), die passende Klasse einsetzen. Muster von Hand:'
    $lines += "  tools/gegenprobe.sh <Datei> '<vorher>' '<nachher>' <Testklasse>"
    $lines += 'Exit 0 = ein Test wird rot, Exit 1 = er ueberlebt, Exit 4 mit TIMED OUT = ein Test haengt (bei einer Endlosschleife).'
    $lines += 'Kommt der Text mehrfach vor oder ging er ueber mehrere Zeilen: --regex mit mehr Umgebung und \s+ statt Umbruch.'
    return $lines
}

# ---- The small test project (issue #1836). Stryker starts one test process per mutant; with the whole test project
# ---- that takes about 45 s before the first test runs, with a project of only the fitting files about 4 s.

# Source without comments (strings stay: interpolations name types).
function Remove-StrykerKommentare([string]$Text) {
    return [regex]::Replace($Text, '("(?:\\.|[^"\\\r\n])*"|''(?:\\.|[^''\\\r\n])'')|//[^\r\n]*|/\*[\s\S]*?\*/', '$1')
}

# Names of the types a source declares. With -NurOben only those of the namespace level (not indented), falling back
# to all if there is none.
function Get-StrykerTypen([string]$Code, [switch]$NurOben) {
    $regel = '\b(?:class|struct|interface|enum|record)\s+(?:(?:class|struct)\s+)?([A-Z_]\w*)|\bdelegate\s+[\w<>\[\]?, ]+?\s+([A-Z]\w*)\s*[<(]'
    if ($NurOben) {
        $oben = @([regex]::Matches($Code, '(?m)^(?:(?:public|internal|file|static|sealed|abstract|partial|readonly|ref)\s+)*(?:class|struct|interface|enum|record)\s+(?:(?:class|struct)\s+)?([A-Z_]\w*)') |
            ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique)
        if ($oben.Count -gt 0) { return $oben }
    }
    return @([regex]::Matches($Code, $regel) | ForEach-Object { if ($_.Groups[1].Success) { $_.Groups[1].Value } else { $_.Groups[2].Value } } | Select-Object -Unique)
}

# Every .cs file of the test project with what the selection needs.
function Get-StrykerTestDateien([string]$TestOrdner) {
    $root = (Resolve-Path -LiteralPath $TestOrdner).Path.TrimEnd([char]92, [char]47)
    $alle = @(Get-ChildItem -LiteralPath $root -Recurse -File -Filter '*.cs' |
        Where-Object { $_.FullName.Substring($root.Length) -notmatch '^([\\/].*)?[\\/](obj|bin)[\\/]' } | Sort-Object FullName)
    foreach ($f in $alle) {
        $code = Remove-StrykerKommentare ([IO.File]::ReadAllText($f.FullName))
        $namen = @()
        $methoden = @([regex]::Matches($code, '\[(?:Fact|Theory)\b[\s\S]*?\bpublic\s+[^(=;{]*?\b(\w+)\s*\(') | ForEach-Object { $_.Groups[1].Value })
        if ($methoden.Count -gt 0) {
            $ns = [regex]::Match($code, '(?m)^\s*namespace\s+([\w.]+)').Groups[1].Value
            $klassen = @([regex]::Matches($code, '\bclass\s+([A-Z_]\w*)') | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique)
            $namen = @(foreach ($k in $klassen) { foreach ($m in $methoden) { "$ns.$k.$m" } })
        }
        [pscustomobject]@{
            Pfad = $f.FullName
            Relativ = $f.FullName.Substring($root.Length + 1).Replace([string][char]92, '/')
            Code = $code
            # Only the namespace level: a nested type is named through the type around it.
            Typen = @(Get-StrykerTypen $code -NurOben)
            Tests = $namen
            # Files whose effect nothing names: they are always part of the small project.
            Immer = [bool]($code -match '\bglobal\s+using\b|\[assembly:|\[ModuleInitializer\]|\[CollectionDefinition\b|\(\s*this\s+[A-Za-z_]')
        }
    }
}

# The test files (of Get-StrykerTestDateien) that mention one of the type names.
function Find-StrykerErwaehnungen([object[]]$Dateien, [string[]]$Typen) {
    if (-not $Typen) { return @() }
    $regel = New-Object Text.RegularExpressions.Regex ('\b(?:' + (($Typen | ForEach-Object { [regex]::Escape($_) }) -join '|') + ')\b')
    return @($Dateien | Where-Object { $_.Tests.Count -gt 0 -and $regel.IsMatch($_.Code) })
}

# The test files whose tests a "dotnet test --filter" expression names (positive terms only). $null if the filter has
# no positive term on the name, then something else has to choose the files.
function Find-StrykerFilterDateien([object[]]$Dateien, [string]$Filter) {
    $terme = @($Filter -split '[|&()]' | ForEach-Object { $_.Trim() } | Where-Object { $_ } | ForEach-Object {
        if ($_ -match '^(FullyQualifiedName|Name|DisplayName)?\s*([~=])\s*(.+)$') { [pscustomobject]@{ Genau = $Matches[2] -eq '='; Text = $Matches[3] } }
        elseif ($_ -notmatch '[~=!]') { [pscustomobject]@{ Genau = $false; Text = $_ } }
    })
    if ($terme.Count -eq 0) { return $null }
    return , @($Dateien | Where-Object {
        $tests = $_.Tests
        $treffer = $false
        foreach ($t in $terme) {
            foreach ($n in $tests) {
                if ($t.Genau) { if ($n -ieq $t.Text) { $treffer = $true; break } }
                elseif ($n.IndexOf($t.Text, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $treffer = $true; break }
            }
            if ($treffer) { break }
        }
        $treffer
    })
}

# The chosen files plus all files that declare a type they name, and so on (partial classes come whole), plus the
# files that act without being named.
function Add-StrykerHilfsklassen([object[]]$Dateien, [object[]]$Gewaehlt) {
    $wo = New-Object 'System.Collections.Generic.Dictionary[string, System.Collections.Generic.List[object]]' ([StringComparer]::Ordinal)
    foreach ($d in $Dateien) {
        foreach ($t in $d.Typen) {
            if (-not $wo.ContainsKey($t)) { $wo[$t] = New-Object 'System.Collections.Generic.List[object]' }
            $wo[$t].Add($d)
        }
    }
    $drin = @{}
    $offen = New-Object System.Collections.Queue
    foreach ($d in (@($Gewaehlt) + @($Dateien | Where-Object { $_.Immer }))) {
        if ($d -and -not $drin.ContainsKey($d.Relativ)) { $drin[$d.Relativ] = $d; $offen.Enqueue($d) }
    }
    while ($offen.Count -gt 0) {
        foreach ($m in [regex]::Matches($offen.Dequeue().Code, '\b[A-Z_]\w*')) {
            if (-not $wo.ContainsKey($m.Value)) { continue }
            foreach ($d in $wo[$m.Value]) {
                if (-not $drin.ContainsKey($d.Relativ)) { $drin[$d.Relativ] = $d; $offen.Enqueue($d) }
            }
        }
    }
    return @($drin.Values | Sort-Object Relativ)
}

# The project file of the small test project, made from the one of the big project (same packages, references and
# linked sources, so nothing drifts): paths become absolute, the test files are listed one by one. It keeps the
# assembly name, which Core lets see its internals.
function New-StrykerKleinesProjekt([string]$CsprojPfad, [object[]]$Dateien) {
    $quelle = (Resolve-Path -LiteralPath $CsprojPfad).Path
    $ordner = Split-Path -Parent $quelle
    $name = [IO.Path]::GetFileNameWithoutExtension($quelle)
    $xml = New-Object Xml.XmlDocument
    $xml.Load($quelle)
    foreach ($item in @($xml.SelectNodes('/Project/ItemGroup/*[@Include]'))) {
        if (@('Compile', 'ProjectReference', 'None', 'Content', 'EmbeddedResource') -notcontains $item.Name) { continue }
        $item.SetAttribute('Include', [IO.Path]::GetFullPath((Join-Path $ordner $item.GetAttribute('Include').Replace('*', '__STERN__'))).Replace('__STERN__', '*'))
    }
    $props = $xml.CreateElement('PropertyGroup')
    foreach ($p in @(@('EnableDefaultCompileItems', 'false'), @('TreatWarningsAsErrors', 'false'), @('AssemblyName', $name), @('RootNamespace', $name))) {
        $e = $xml.CreateElement($p[0]); $e.InnerText = $p[1]; [void]$props.AppendChild($e)
    }
    [void]$xml.DocumentElement.AppendChild($props)
    $gruppe = $xml.CreateElement('ItemGroup')
    foreach ($d in $Dateien) {
        $e = $xml.CreateElement('Compile')
        $e.SetAttribute('Include', $d.Pfad)
        $e.SetAttribute('Link', $d.Relativ)
        [void]$gruppe.AppendChild($e)
    }
    [void]$xml.DocumentElement.AppendChild($gruppe)
    return $xml.OuterXml
}

# The Stryker settings of the repository with another test project.
function New-StrykerKleineEinstellung([string]$ConfigPfad, [string]$Projektdatei) {
    $config = Get-Content -LiteralPath $ConfigPfad -Raw -Encoding UTF8 | ConvertFrom-Json
    $config.'stryker-config'.'test-projects' = @($Projektdatei)
    return ($config | ConvertTo-Json -Depth 8)
}

# ---- After the run.

function Get-StrykerCoreName([string]$Pfad) { return ($Pfad.Replace([string][char]92, '/')) -replace '^.*/src/SilverAndAsh\.Core/', '' }

# How many tests of the run went over each mutated file (from the coverage of the json report): a test that the
# small project lacks shows here as a number that is too low.
function Format-StrykerTestzahlen([string]$JsonPfad) {
    $report = Get-Content -LiteralPath $JsonPfad -Raw -Encoding UTF8 | ConvertFrom-Json
    $klasse = @{}
    if ($report.testFiles) {
        foreach ($f in $report.testFiles.PSObject.Properties) {
            foreach ($t in @($f.Value.tests)) { if ($t) { $klasse[[string]$t.id] = ([string]$t.name -replace '\(.*$', '') -replace '\.[^.]*$', '' } }
        }
    }
    $lines = @("Tests im Lauf: $($klasse.Count) im Testprojekt. Davon liefen zur geaenderten Datei:")
    foreach ($prop in $report.files.PSObject.Properties) {
        $m = @($prop.Value.mutants | Where-Object { @('Killed', 'Timeout', 'Survived', 'NoCoverage') -contains $_.status })
        if ($m.Count -eq 0) { continue }
        $ids = @{}
        foreach ($mutant in $m) { foreach ($id in @($mutant.coveredBy)) { if ($id) { $ids[[string]$id] = $true } } }
        $klassen = @($ids.Keys | ForEach-Object { $klasse[$_] } | Where-Object { $_ } | Select-Object -Unique)
        $lines += "  $(Get-StrykerCoreName $prop.Name): $($ids.Count) Tests aus $($klassen.Count) Klassen"
        if ($ids.Count -eq 0) { $lines += '  WARNUNG: Zu dieser Datei lief kein Test; dem Testprojekt oder dem Filter fehlen die passenden Dateien.' }
    }
    return $lines
}

# The test files of the big project that name a type of a mutated file but are not in the small project.
function Format-StrykerAusgelassen([object[]]$Erwaehnt, [object[]]$Gewaehlt) {
    $drin = @{}
    foreach ($d in $Gewaehlt) { $drin[$d.Relativ] = $true }
    $fehlt = @($Erwaehnt | Where-Object { -not $drin.ContainsKey($_.Relativ) })
    if ($fehlt.Count -eq 0) { return @('Nicht im kleinen Projekt: keine Testdatei, die einen Typ der geaenderten Dateien nennt.') }
    $lines = @("Nicht im kleinen Projekt, obwohl sie einen Typ der geaenderten Dateien nennen: $($fehlt.Count) Testdatei(en).")
    $lines += @($fehlt | Select-Object -First 15 | ForEach-Object { "  $($_.Relativ)" })
    if ($fehlt.Count -gt 15) { $lines += "  ... und $($fehlt.Count - 15) weitere" }
    return $lines
}

# The types of the mutated files plus those of the Core files that name one of them (their direct callers): a test
# of a caller can catch a mutant although it never names the mutated type.
function Get-StrykerAufrufer([string]$CoreOrdner, [string[]]$Typen) {
    if (-not $Typen) { return @() }
    $regel = New-Object Text.RegularExpressions.Regex ('\b(?:' + (($Typen | ForEach-Object { [regex]::Escape($_) }) -join '|') + ')\b')
    $alle = @($Typen)
    foreach ($f in Get-ChildItem -LiteralPath $CoreOrdner -Recurse -File -Filter '*.cs') {
        if ($f.FullName -match '[\\/](obj|bin)[\\/]') { continue }
        $code = Remove-StrykerKommentare ([IO.File]::ReadAllText($f.FullName))
        if ($regel.IsMatch($code)) { $alle += @(Get-StrykerTypen $code -NurOben) }
    }
    return @($alle | Select-Object -Unique)
}

function Get-StrykerTestKlassen([object[]]$Dateien) {
    return @($Dateien | ForEach-Object { $_.Tests } | ForEach-Object { $_ -replace '\.[^.]*$', '' } | Sort-Object -Unique)
}

# The broader filter for running mutants again on the big project: the test classes that name a mutated type, plus
# those named after a mutated type or one of its direct callers (GhoulLeapTests for a file Ghoul calls). Every class
# that merely mentions a caller would be most of the suite, and each probe would take many minutes. All tests if there
# is none or the expression gets too long for a command line.
function Get-StrykerNachfahrFilter([object[]]$Direkt, [object[]]$AlleDateien, [string[]]$Aufrufer) {
    $benannt = @(Get-StrykerTestKlassen $AlleDateien | Where-Object {
            $kurz = ($_ -split '\.')[-1]
            @($Aufrufer | Where-Object { $kurz.StartsWith($_, [StringComparison]::Ordinal) }).Count -gt 0
        })
    $klassen = @(@(Get-StrykerTestKlassen $Direkt) + $benannt | Sort-Object -Unique)
    $woher = 'Testklassen, die einen mutierten Typ nennen oder nach ihm oder einem direkten Aufrufer heissen'
    $filter = ($klassen | ForEach-Object { "FullyQualifiedName~$_." }) -join '|'
    if (-not $filter -or $filter.Length -gt 20000) {
        return [pscustomobject]@{ Filter = 'FullyQualifiedName~SilverAndAsh.Core.Tests.'; Beschreibung = 'alle Tests' }
    }
    return [pscustomobject]@{ Filter = $filter; Beschreibung = "$($klassen.Count) $woher" }
}

# A list file for "tools/gegenprobe.sh --list": every survivor, time limit and uncovered mutant of the report.
# Returns Zeilen (the file), Proben (how many run) and VonHand (mutants without a finished call).
function New-StrykerNachfahrListe([string]$JsonPfad, [string]$Filter) {
    $report = Get-Content -LiteralPath $JsonPfad -Raw -Encoding UTF8 | ConvertFrom-Json
    $zeilenDatei = @("# Made by tools/stryker.ps1: survivors, time limits and uncovered mutants, run again with a broader filter.")
    $proben = 0; $vonHand = @()
    foreach ($prop in $report.files.PSObject.Properties) {
        $name = Get-StrykerCoreName $prop.Name
        $quelle = $null
        if ($prop.Value.source) { $quelle = [string[]](([string]$prop.Value.source).TrimStart([char]0xFEFF) -split "`n") }
        $offen = @($prop.Value.mutants | Where-Object { @('Survived', 'Timeout', 'NoCoverage') -contains $_.status } |
            Sort-Object { $_.location.start.line }, { $_.location.start.column })
        foreach ($m in $offen) {
            $stelle = "$($name):$($m.location.start.line) $($m.status) $($m.mutatorName)"
            $p = $null
            if ($quelle) { $p = Get-StrykerGegenprobeTeile $quelle $m.location ([string]$m.replacement) }
            if (-not $p -or "$($p.Suchen)$($p.Ersetzen)".Contains("`t")) { $vonHand += $stelle; continue }
            $felder = @("src/SilverAndAsh.Core/$name", $p.Suchen, $p.Ersetzen, $Filter)
            # The broad filter holds long seed series: the default limit of 120 s per test would abort them under load.
            $optionen = "--timeout 300 --name $($m.status):$([IO.Path]::GetFileName($name)):$($m.location.start.line):$($m.location.start.column)"
            if ($p.Regex) { $optionen = "--regex $optionen" }
            $zeilenDatei += "# $stelle"
            $zeilenDatei += (($felder + $optionen) -join "`t")
            $proben++
        }
    }
    return [pscustomobject]@{ Zeilen = $zeilenDatei; Proben = $proben; VonHand = $vonHand }
}

# ---- Progress while Stryker runs. The "dots" reporter writes one character per finished mutant ("." killed, "S"
# ---- survived, "T" time limit), without a line break; log lines start with "[".

function New-StrykerFortschritt { return [pscustomobject]@{ Gesamt = 0; Fertig = @{ '.' = 0; 'S' = 0; 'T' = 0 }; Zeile = '' } }

# Feeds a piece of the output into the state.
function Add-StrykerAusgabe($Stand, [string]$Stueck) {
    $teile = ($Stand.Zeile + $Stueck) -split "`n"
    for ($i = 0; $i -lt $teile.Count - 1; $i++) {
        $z = ($teile[$i] -replace '\x1b\[[0-9;]*m', '').TrimEnd("`r")
        if ($z -match '(\d+)\s+total mutants will be tested') { $Stand.Gesamt = [int]$Matches[1] }
        elseif ($Stand.Gesamt -gt 0 -and $z -cmatch '^([.ST]+)(?=\[|$)') {
            foreach ($c in $Matches[1].ToCharArray()) { $Stand.Fertig["$c"]++ }
        }
    }
    $Stand.Zeile = $teile[-1]
}

# "Fortschritt: 23/60 ..." from the state, also counting the unfinished line of dots; '' before the run starts.
function Format-StrykerFortschritt($Stand, [TimeSpan]$Vergangen) {
    if ($Stand.Gesamt -le 0) { return '' }
    $n = @{ '.' = $Stand.Fertig['.']; 'S' = $Stand.Fertig['S']; 'T' = $Stand.Fertig['T'] }
    $z = $Stand.Zeile -replace '\x1b\[[0-9;]*m', ''
    if ($z -cmatch '^([.ST]+)(?=\[|\r|$)') { foreach ($c in $Matches[1].ToCharArray()) { $n["$c"]++ } }
    $fertig = $n['.'] + $n['S'] + $n['T']
    return ('Fortschritt: {0}/{1} Mutanten (getoetet {2}, ueberlebt {3}, Zeitgrenze {4}) nach {5:N1} Minuten' -f $fertig, $Stand.Gesamt, $n['.'], $n['S'], $n['T'], $Vergangen.TotalMinutes)
}

# Runs "dotnet <args>" in the current folder, passes its output through as it comes and writes a progress line
# about every 20 s (and every minute without any output). Returns the exit code.
function Invoke-StrykerMitFortschritt([string[]]$Argumente) {
    $info = New-Object Diagnostics.ProcessStartInfo
    $info.FileName = @(Get-Command dotnet -CommandType Application)[0].Source
    # The values are checked before (no quotes, no backslash at the end), so plain quoting is enough.
    $info.Arguments = ($Argumente | ForEach-Object { '"' + $_ + '"' }) -join ' '
    $info.WorkingDirectory = (Get-Location).ProviderPath
    $info.UseShellExecute = $false
    $info.RedirectStandardOutput = $true
    $stand = New-StrykerFortschritt
    $uhr = [Diagnostics.Stopwatch]::StartNew()
    $puffer = New-Object char[] 4096
    $letzte = ''; $gemeldet = [TimeSpan]::Zero
    $prozess = [Diagnostics.Process]::Start($info)
    try {
        $lesen = $prozess.StandardOutput.ReadAsync($puffer, 0, $puffer.Length)
        while ($true) {
            $da = $lesen.Wait(1000)
            if ($da) {
                $n = $lesen.Result
                if ($n -le 0) { break }
                $stueck = New-Object string ($puffer, 0, $n)
                [Console]::Out.Write($stueck)
                Add-StrykerAusgabe $stand $stueck
                $lesen = $prozess.StandardOutput.ReadAsync($puffer, 0, $puffer.Length)
            }
            $seit = ($uhr.Elapsed - $gemeldet).TotalSeconds
            if ($seit -lt 20) { continue }
            $text = Format-StrykerFortschritt $stand $uhr.Elapsed
            $kurz = $text -replace ' nach .*$', ''
            if (-not $text -and $seit -ge 60) { $text = 'Fortschritt: noch im Vorlauf (Bauen, Testlauf ohne Mutanten) nach {0:N1} Minuten' -f $uhr.Elapsed.TotalMinutes }
            if (-not $text -or ($kurz -eq $letzte -and $seit -lt 60)) { continue }
            [Console]::Out.WriteLine([Environment]::NewLine + $text)
            [Console]::Out.Flush()
            $letzte = $kurz; $gemeldet = $uhr.Elapsed
        }
        $prozess.WaitForExit()
        $text = Format-StrykerFortschritt $stand $uhr.Elapsed
        if ($text) { [Console]::Out.WriteLine([Environment]::NewLine + $text) }
        return $prozess.ExitCode
    }
    finally {
        if (-not $prozess.HasExited) { $prozess.Kill() }
        $prozess.Dispose()
    }
}
