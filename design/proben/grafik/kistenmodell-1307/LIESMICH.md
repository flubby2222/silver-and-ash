# Kistenmodell (#1307) - geltende Modelle

**Urteil des Menschen zur Deckel-Innenseite (Runde 5), wörtlich: „b, rohes Holz“.** Damit gilt Variante (b) für Deckel und Korpus. Variante (a) (schlichtes Futter mit Holzrand) bleibt als Option im Baustein `tools/models/kiste_neutral.py` (Atlas `h2f5`/`h2i5`).

Geltende Modelle (Runde 5, Treibholz H2, Beschläge A1, hohl):

- `modelle_r5/kiste_h2_platte_holz.glb` (Deckel offen, 424 Dreiecke)
- `modelle_r5/kiste_h2_verschlossen_holz.glb` (Deckel zu, 448 Dreiecke)
- Atlas: `modelle_r5/kiste_h2_holz.png`

Beide sind rundum geschlossen (`python tools/models/check_closed.py`: 0 offene Kanten).

Erzeugung: `blender --background --python tools/models/kiste_neutral.py -- <Ausgabeordner> r5`. Bilder: `bilder_r5.py`, Ergebnisse in `bilder/r5_*.png`. Frühere Runden (`modelle`, `modelle_r2` bis `modelle_r4`) gelten nicht mehr.
