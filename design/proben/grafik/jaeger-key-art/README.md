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

## Haltungen

Die angenommene Figur gibt es in zwei Haltungen. Das Aussehen ist gleich, nur der rechte Arm und die Pistole ändern sich (Nacharbeit zu #938, Runde 26).

- **erhoben** (Vorgabe, die Runde-25-Dateien): Pistole in Schulterhöhe, Lauf nach oben.
- **gesenkt**: `runde-26/jaeger_final_gesenkt_mit_hut_keyart.glb` (Atlas 1024) und `runde-26/jaeger_final_gesenkt_mit_hut.glb` (Atlas 128). Pistole neben dem Oberschenkel, Lauf schräg nach vorn unten, Arm locker, Ärmel fällt wie am linken Arm.

Erzeuger: `runde-26/jaeger26.py` schaltet nur die Haltung um (`JAEGER_HALTUNG=erhoben|gesenkt`, Vorgabe erhoben); die Werte stehen in `tools/models/haltung_bausteine.py`. Geprüft mit `runde-26/pruefen26.sh` (Durchdringung, Hand am Griff, Texturfarben): frei, 44 Farben im großen und 32 im kleinen Atlas, keine fremden. Beide Haltungen haben 14442 Dreiecke (mit Hut, Zählung wie in Runde 25).

„erhoben“ blieb unverändert: Mit `JAEGER_HALTUNG=erhoben` baut `jaeger26.py` alle vier GLBs aus `runde-25/` neu, und `tools/models/glb_vergleichen.py` findet Binärteil (Ecken, Indizes, UVs, Atlas) Byte für Byte gleich; das JSON ist ohne Bildnamen gleich.

Bilder in `runde-26/` (erzeugt mit `bilder26.sh`):
- `gegenlicht_erhoben_vs_gesenkt.png`: beide Haltungen vor rotem Himmel, je von hinten und schräg hinten.
- `gegenlicht_erhoben.png`, `gegenlicht_gesenkt.png`: je vorn, Seite, schräg hinten, hinten.
- `haltungen_studiolicht_erhoben_oben_gesenkt_unten.png`: Vergleich im Studiolicht.

### Empfehlung für die Key-Art „Titan“: erhoben

Grund: Die Figur steht groß links im Vordergrund und wird von hinten vor dem Blutmond gesehen. Im Gegenlicht sind Hut, Pelerine und Mantel eine dunkle Fläche; eine Waffe liest nur, wenn sie frei vor dem hellen Himmel steht. Die erhobene Pistole steht mit Lauf, Hahn und Hand über der Schulterlinie im Himmel und sagt in einem Blick „Jäger mit Pistole“. Die gesenkte Pistole hängt vor dunklem Mantel und Boden, ist von hinten ein kleiner Stummel neben der Hüfte und geht in der Silhouette fast unter. Sie wirkt ruhiger und passt zu einer Ankunfts-Szene, trägt aber die Aussage der Key-Art schlechter. Das deckt sich mit der Empfehlung der Steam-Rolle bei Skizze B. „gesenkt“ bleibt als Reserve, etwa für ein Capsule-Format, in dem die Figur kleiner steht und der Arm nicht in die Bildkante läuft.

Zu „nur die Pistole als Waffe“: Im Gegenlicht liest die Pistole als Waffe, der Dolch an der Rückseite des Gürtels schaut mit Griff und Parierstange aus der Silhouette und ist in beiden Haltungen sichtbar (am deutlichsten von hinten). Er ist klein und hängt am Körper; wer die Key-Art streng „nur Pistole“ liest, müsste ihn weglassen (Option `JAEGER_DOLCH` gibt es noch nicht).
