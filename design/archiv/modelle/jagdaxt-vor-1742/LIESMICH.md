# Jagdaxt bis Issue #1742

**Woher:** `assets/models/` und, mit `karte_` davor, `assets/hud/karten/`; unverändert.

**Warum weg:** Die Axt trug noch die Hauptpalette (blaues Eisen, gelbes Holz); Waffen tragen nur die Farben der Waffenpalette
(Art Bible, Farben, Regel 10, #1476). Form, UVs und Maße sind in der neuen Fassung dieselben.

**Abgeschrieben aus Commit:** `0282be6a` (`main`).

**Beim Wiederverwenden zu beachten:** Form und UVs passen zum Stand im Spiel, die Texturen lassen sich also einfach tauschen.
Neu bauen: in `tools/models/hunters_axe.py` die beiden Zeilen weglassen, die `jagdaxt.EISEN` und `jagdaxt.HOLZ` setzen, in
`tools/models/drop_waffen.py` `EISEN` und `HOLZ` aus den Reihen „Eisen“ und „Holz“ der Hauptpalette laden.
Die flachen HUD-Zeichen `icon_axe` und `icon_axe_active` sind danach mit `tools/hud/hud_axt.py` aus dem Modell neu zu rendern.
