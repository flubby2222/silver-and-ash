# Wendeltreppe bis Issue #1813

**Woher:** `assets/models/`, unverändert.

**Warum weg:** Die Treppe endete mit 6 m unter der Decke und ragte dabei durch das Gewölbe (ab 4,25 m). Seit #1813 fährt sie durch
ein gemauertes Loch, und das Spiel zeichnet die 8 m hohe Fassung `stairs_spiral_hoch_<v>`.

**Abgeschrieben aus Commit:** `17aa8790` (`main`).

**Beim Wiederverwenden zu beachten:** Das Modell füllt den Kasten von `Stairs` genau (±1,2 m, 6 m hoch, Lampe bei 5,75 bis 6 m).
`StairsLook.FileName`, `ModelHeight` und `BoundingRadius` müssen dazu passen. Neu bauen: `tools/models/stairs.py` unverändert
starten; `tools/models/gorms_halle/loch_bauen.py` baut damit die hohe Fassung.
