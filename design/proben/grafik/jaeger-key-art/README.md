# Jäger für die Key-Art (Issue #938)

Der Jäger als ganze Figur für die Steam-Key-Art (ADR 0012), gebaut in 25 Runden. Am 2026-12-07 vom Menschen angenommen.

## Ergebnis

- `runde-25/jaeger_final_gurt_unter_mit_hut_keyart.glb` und `…_ohne_hut_keyart.glb`: Fassungen für die Key-Art (Atlas 1024).
- `runde-25/jaeger_final_gurt_unter_mit_hut.glb` und `…_ohne_hut.glb`: spielnahe Fassungen (Atlas 128).
- `runde-25/rundum_blatt_final_mit_hut.png` und `…_ohne_hut.png`: acht Ansichten der fertigen Figur.
- Drehfilme: `runde-23/filme/` (Studio, Blutmond, Fackel) und `runde-25/filme/drehung_kopf_blutmond.mp4`.

Angenommene Entscheidungen:
- Gesicht B, hager, mit hellen Augen.
- Haar braun, schulterlang und gelockt.
- Hut mit rotem Band (vorläufig).
- Bandelier unter der Pelerine, Dolchscheide am Rücken.
- Hose mit Schritt, Stiefel A mit Stulpe.

## Was hier liegt und was nicht

Hier liegen die Skripte aller Runden, das angenommene Ergebnis und die Bilder, auf die sich die Urteile beziehen (CLAUDE.md, *Probestücke kommen schlank auf `main`*). Zwischen-Modelle und Einzelansichten der Runden 1 bis 24 bleiben auf dem Branch `feat/jaeger-key-art-938`, der dafür nicht gelöscht wird. Abgelehnte Varianten (Stiefel B und C, Gurt über der Pelerine, Gesicht „weich“, Augen „etwas“, das alte Gesicht) bleiben als Option in den Bausteinen unter `tools/models/` (siehe `tools/models/README.md`).

Die Skripte einer Runde verweisen teils auf Skripte früherer Runden (etwa `runde-13/buehne13.py`). Deshalb bleiben alle Skripte hier.
