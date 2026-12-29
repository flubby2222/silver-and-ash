# Archiv: Aufteilung der Testdateien nach `[Fact]`/`[Theory]` (Issue #1769)

`get-testsegments-alt.ps1` ist die frühere Funktion `Get-TestSegments` aus `tools/test-aenderungen.ps1`, unverändert.
Sie schlug Hilfsmethoden hinter einem Test diesem Test zu und meldete deshalb Änderungen, die es nicht gab.
Ersetzt durch eine Aufteilung nach Methoden. Die Datei wird nicht ausgeführt.
