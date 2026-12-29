# Archiv: `_boss()` aus `tools/audio/lautstaerke.py` (#1591)

`boss.py` ist die Funktion unverändert, Stand `4ae1b72e`. Sie hob die Bossmusik an (#1582) und entfiel, weil `lautstaerke.py`
die Datei sonst mit der alten Fassung mit 34 Takten überschrieben hätte. Heute baut `design/proben/audio/bossmusik-1591/bauen.py`
die Datei. Allein läuft `boss.py` nicht: `subprocess`, `BITGENAU` und `probe` kamen aus `lautstaerke.py`.

Wichtig bleibt die Begründung im Docstring: Die OGG-Datei wird über eine WAV-Zwischendatei kodiert, sonst meldet sie
131 Abtastwerte zu viel.
