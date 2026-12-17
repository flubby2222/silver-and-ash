# Gorms Brüllen im Spiel (Issue #1241)

Aufnahmen aus dem Spiel (Debug-Build, Clip-Szene mit lokalem, nicht eingecheckten Zusatz: versteckt, ohne Ton), Gorm aus 8 m in einer 6 m hohen Halle, Phase 2 beginnt in Tick 0, Bild alle 2 Ticks.

- `zeitleiste.png`: acht Bilder bei Tick 0, 14, 28, 36, 60, 90, 108, 124 (Brüllzeit 2,0 s = 120 Ticks; danach beginnt der Sturmangriff-Vorlauf).
- `bruellen.gif`: alle Bilder, 30 je Sekunde Spielzeit, 480 px breit.

Ablauf bei 120 Ticks: Ducken 0-18, Aufrichten bis 32, Setzen bis 41, Brüllen mit Zittern bis 104, Rückweg in die Ruhe bis 120. Die Gewichte der Abschnitte (16/12/8/54/14) sind unverändert; die Bewegung wird nur gedehnt, Kiefer ganz offen ab 27 %, Brüllen endet bei 86,5 %.
