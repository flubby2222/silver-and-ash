# Gruftwächter ohne Wunde

**Woher:** `assets/models`, Stand vor Issue #1802, unverändert verschoben (`git mv`).

- `warden_r6.glb`: die Figur mit 2992 Dreiecken und geschlossenem Rücken (Überholung „O1“ aus #1445, eingebaut mit #1455). Sein Bild
  steckt in der Datei; dasselbe liegt weiter als `assets/models/warden_r6.png` im Spiel, weil die neue Figur es ebenfalls trägt.

**Warum weg:** Der Gruftwächter bekam einen Schwachpunkt. Fassung d der Probe zu #1802 öffnet dafür den Rumpf; Urteil des Menschen
vom 2026-12-30: „65 passr“. Im Spiel stehen seitdem `warden_r7.glb` und `warden_wound.glb`.

**Abgeschrieben aus Commit:** `33a6ce88` (`main`).

**Beim Wiederverwenden zu beachten:** Drehpunkte, Teile und Textur sind dieselben wie bei `warden_r7.glb`; der Name in
`CryptWardenLook.FileName` genügt, dann aber ohne das Zusatzstück. `tools/models/warden_r6.py` erzeugt die Datei und schreibt sie
hierher; `warden_r7.py` baut auf seinen Teilen auf.
