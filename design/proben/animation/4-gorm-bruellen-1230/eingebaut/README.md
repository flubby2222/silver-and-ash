# Gorms Brüllen im Spiel (Issue #1241)

Aufnahmen aus dem Spiel (Debug-Build, Clip-Szene mit lokalem, nicht eingecheckten Zusatz: versteckt, ohne Ton), Gorm aus 8 m in einer 6 m hohen Halle, Phase 2 beginnt in Tick 0, Bild alle 2 Ticks.

- `zeitleiste.png`: acht Bilder bei Tick 0, 10, 20, 28, 40, 60, 80, 92 (Brüllzeit 90 Ticks; danach beginnt der Sturmangriff-Vorlauf).
- `bruellen.gif`: alle Bilder, 30 je Sekunde Spielzeit, 480 px breit.

Ablauf bei 90 Ticks: Ducken 0-14, Aufrichten bis 24, Setzen bis 31, Brüllen mit Zittern bis 77, Rückweg in die Ruhe bis 90.
