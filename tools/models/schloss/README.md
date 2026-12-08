# Schloss-Bausteine (Key-Art, Issue #939)

Bausteine und Entwürfe des Vampirschlosses für die Key-Art. Angenommen ist **Entwurf g** (Runde 6, „kräftige gotische Türme“). Die abgelehnten Entwürfe bleiben hier als Option für spätere Stücke (Schloss im Spiel, Ruinen, Fernansichten):

| Datei | Inhalt |
|---|---|
| `schloss_bau.py` | Baukasten: Quader, Prismen, Spitzbögen, Fenster, Rosetten, Kronen, Gelände, Texturen (Stein, Dach, Fels, Rahmen) |
| `schloss_entwuerfe.py` | Entwürfe a und b (Runde 1) |
| `schloss_runde2.py` | Entwurf c (Hochburg) |
| `schloss_runde3.py` | Entwurf d (dichter, tiefer gestaffelt; Palas, Erker, Strebebögen) |
| `schloss_runde4.py` | Entwurf e (hohe Türme, lesbare Brücken) |
| `schloss_runde5.py` | Entwurf f (Mix aus d und e) |
| `schloss_runde6.py` | **Entwurf g (angenommen)** |

Aufruf aus dem Probestück: `blender --background --python design/proben/grafik/schloss-key-art/schloss_render.py -- <a bis g> <test|bilder|export>`. Das Modell von g liegt in `design/proben/grafik/schloss-key-art/runde-6/modelle/schloss_g.glb`; ein Lauf von `export` ergibt dieselben Bytes. Die Zwischenstände (Modelle und Texturen der Runden 1 bis 5, Einzelansichten) liegen auf dem Branch `feat/schloss-key-art-939`.
