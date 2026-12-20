# Kistenöffnung (#1309) - Probestück

Ablauf, Zeiten, Strahlen, Partikel und Kameras: `r5_zeitverlauf.md` (baut auf `r4_`, `r3_`, `r2_` auf). Film und Prüfung: `r5_kiste_film.py` (Blender, `--kiste` wählt das Modell), Clips: `clips/`.

## Runde 6: Deckel innen als rohes Holz

Urteil des Menschen zur Deckel-Innenseite (Runde 5), wörtlich: **„b, rohes Holz“**. Gilt jetzt das Modell `modelle_r5/kiste_h2_platte_holz.glb` (Atlas `kiste_h2_holz.png`), kopiert aus `origin/chore/kistenmodell-probe-1307` (Commit ffa9d427, `design/proben/grafik/kistenmodell-1307/modelle_r5/`). Knoten wie vorher (`base`, `lid`, `lock`, `glow`), gleiche Maße; der Deckel hat 204 statt 92 Dreiecke (Bretter und Nagelenden innen).

Sonst nichts geändert: dieselben Skripte (`r5_kiste_film.py`, `r5_kiste_zeit.py`), nur mit `--kiste`. Neu sind `r6_lauf.sh` (Prüfung und Bilder) und `r6_clips.sh` (Clips).

- Clips: `clips/r6_front_*`, `r6_schraeg_*`, `r6_seite_*` für Stufe 1 Common, Stufe 3 Epic, Stufe 5 Vampiric (schwarz, mit Absplittern), je GIF und MP4, 480x360, 30 Bilder je Sekunde. Die Runde-5-Clips bleiben.
- Längen (Bilder, 30/s): Common 121 (4,03 s), Epic 175 (5,83 s), Vampiric 259 (8,63 s); in Runde 5 ebenso (121 und 259; Epic 175 nach Bilderzahl der r5-Läufe). Länge und Ablauf sind gleich.
- Kontaktblatt: `bilder/r6_deckel_im_ablauf.png` (Stufe 5; Zeilen front, schräg, seite; Spalten Tick 0, 40, 290, 510).
- Prüfung je Tick (Stufe 1, 3, 5): 0 Ticks mit Befund (kein Durchdringen Deckel/Kiste, Stück, Leuchtfläche, Wand).
- Kisteninhalt: die atmende Farbfläche bleibt wie in Runde 5 (Oberkante 0,286 m, Wand zu Wand). Das neue Modell hat denselben Hohlraum; die Fläche verdeckt den dunklen Boden vollständig, darüber sind die rohen Innenwände (bis 0,42 m) zu sehen. Nichts musste geändert werden.
