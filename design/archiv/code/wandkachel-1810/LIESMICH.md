# Wandkachel „gargoyle“: der Speierkopf mit Flügeln

**Woher:** `tools/models`, abgeschrieben aus Commit `34014b5a` (`main`).

- `speier_hoch.py`: `speier_hoch` aus `wall_tiles.py`, die hohe Kachel: Spitznische mit Keilsteinen, Kragstein in drei Stufen und
  darin der Kopf, auf das 1,75-fache vergrößert.
- `speierkopf.py`: `wasserspeier` aus `wall_tile_shapes.py`, der Kopf mit Hörnern, Flügeln und Klauen aus Probe #1517.

Nichts davon wird kompiliert oder geladen. 864 Dreiecke.

**Warum weg:** „Wandkachel Fledermauskopf mit flügeln und füßen & hörnern Überarbeiten – ergiebt keinen sinn“ (Spieltest 0.15.0,
29.12.2026). Gewählt am 30.12.2026: Fassung b „Betende“ aus `design/proben/grafik/wasserspeier-1810/` (Issue #1810).

**Beim Wiederverwenden zu beachten:** Das fertige Modell liegt nur in der Git-Geschichte (`assets/models/wall_tile_gargoyle*` bis
Commit `34014b5a`). Um es neu zu bauen, braucht es `wall_tiles.py` und `wall_tile_shapes.py` aus diesem Commit. Die frühere Probe
`design/proben/grafik/modell-kacheln-1517/` bringt ihren eigenen Kopf mit und ist davon unberührt.
