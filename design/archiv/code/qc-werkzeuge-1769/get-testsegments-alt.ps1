# Splits a test file into [Fact]/[Theory] segments: name -> text. Text before the first test (helper
# methods, constants) is its own segment, so a check removed there is seen too.
function Get-TestSegments([string]$text) {
    $segments = @{}
    $starts = [regex]::Matches($text, '\[(Fact|Theory)\b')
    if ($starts.Count -gt 0 -and $starts[0].Index -gt 0) { $segments['(vor dem ersten Test)'] = $text.Substring(0, $starts[0].Index) }
    for ($i = 0; $i -lt $starts.Count; $i++) {
        $end = if ($i + 1 -lt $starts.Count) { $starts[$i + 1].Index } else { $text.Length }
        $body = $text.Substring($starts[$i].Index, $end - $starts[$i].Index)
        $m = [regex]::Match($body, '\b(?:void|Task)\s+(\w+)\s*\(')
        if ($m.Success) { $segments[$m.Groups[1].Value] = $body }
    }
    return $segments
}
