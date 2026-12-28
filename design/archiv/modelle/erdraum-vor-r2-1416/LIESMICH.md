# Archiv: Erdraum vor Runde 2 (#1416)

**Woher:** `assets/models/erde_*.glb` und `assets/textures/earth_*.png` auf dem Zweig `feat/erdraum-1416`, Stand `ba7ac2a2`.

**Warum weg:** Der Mensch hat am 27.12.2026 die Runde 2 angenommen („43 passt“): neue Erdkacheln mit 15 statt 12 Farbstufen und ein
Durchbruch mit gezackter Mauerkante. Der Türstock entfällt damit ganz; die übrigen Teile haben jetzt die neuen Erdfarben.

**Neu erzeugen:** Kacheln mit `tools/textures/erdraum.py --fassung r1`, Modelle mit `tools/models/erdraum_bauen.py` und den Optionen
`--erde r1 --mit-tuerstock`.

**Türstock wieder einsetzen:** in `assets/rooms/secret/nook.fittings` die Zeile `model erde_tuerstock 7 0 2.16 0`.
