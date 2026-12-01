# Hörprobe Runde 15 (Issue #907): vier neue Ersatzklänge und ein Stück ohne Snare

Urteil des Menschen zu Runde 14: „MIr gefallen snare und ersatz nicht, es ist gut abgemischt, aber beide passen nicht ins gesamtbild. Gib mir vier weitere ersätze und einen Track, indem sie einfach weg gelassen ist.“ Die Abmischung aus Runde 14 bleibt unverändert; nur das Kit ändert sich. Runde 14 liegt in `runde14/`.

Gleich geblieben gegenüber `runde14/hub-r14-9b-mix-2x.ogg`: Kick, Toms, Hi-Hat, Bass, Bett, Glocke, Motiv, Noten, Tempo, Aufbau (40 Takte, Schleife) und die ganze Mischkette (Hochpässe, Senken, Duck, Gruppenkompressoren, ein Hallraum, Bett unter 160 Hz mono). Lautheit je Stück -23.10 bis -23.11 LUFS (Vergleich -23.12). Grundton aller vier Ersatzklänge: 235 Hz, der gemessene Körperton der alten Snare. Kein Rauschen, kein Zufall, kein Nachbau eines echten Instruments. Jeder Klang ist auf den Effektivwert der alten Stimme abgeglichen (außer c: 6 dB leiser).

## Die Stücke

Alle Dateien Doppelläufe (2 x 80 s).

| Datei | Klang (ein Satz) |
|---|---|
| `hub-r15-a-2x.ogg` | Weicher Puls: Sinus 235 Hz mit leisem 2. Teilton, 12 ms weicher Einsatz, kein Anschlag, kein Tonhöhenabfall, langer Abfall (Snare 450 ms, Geisterschlag 300 ms). |
| `hub-r15-b-2x.ogg` | Dunkler Sägestab: Sägezahnreihe auf 235 Hz, nur die ersten acht Teiltöne, ab etwa 700 Hz stark abgesenkt, 3 ms Einsatz, mittlerer Abfall (350 / 250 ms). |
| `hub-r15-c-2x.ogg` | Kurzer Tick: ein einzelner Sinusstoß 235 Hz im Hann-Fenster, 40 ms (Geisterschlag 30 ms), ohne Ausklingen, 6 dB leiser als die alte Stimme. |
| `hub-r15-d-2x.ogg` | Dreiklang-Stoß: drei Sinus auf 235 Hz, 1,5-fach (352,5 Hz) und 2-fach (470 Hz) mit 8 ms Einsatz und langem Abfall (450 / 300 ms), der Schlag klingt als offener Akkord. |
| `hub-r15-ohne-2x.ogg` | Ohne Snare und Geisterschlag: diese Einsätze fehlen ganz, alles andere (auch Pegel der übrigen Spuren) bleibt. |

## Die Unterschiede in Zahlen (trocken, einzelne Snare)

Vollständige Tabelle mit Geisterschlägen und den Vorgängern r9-b, r13-a, r13-b in `messwerte.md`.

| Klang | Anstieg bis 90 % der Hüllkurve | -20 dB nach | -40 dB nach | Spektraler Schwerpunkt | Energie 200-270 Hz | Flachheit (Rauschmaß) | Crest |
|---|---|---|---|---|---|---|---|
| r9-b alte Snare | 6 ms | 68 ms | 138 ms | 285 Hz | 82 % | 0.048 | 16.1 dB |
| r13-a tonaler Synth-Schlag | 2 ms | 74 ms | 144 ms | 269 Hz | 72 % | 0.003 | 16.8 dB |
| r13-b FM-Schlag mit Klick | 2 ms | 66 ms | 126 ms | 370 Hz | 78 % | 0.110 | 16.0 dB |
| r15-a Weicher Puls | 12 ms | 122 ms | 250 ms | 236 Hz | 98 % | 0.000 | 14.6 dB |
| r15-b Dunkler Sägestab | 2 ms | 96 ms | 194 ms | 253 Hz | 88 % | 0.001 | 14.8 dB |
| r15-c Kurzer Tick | 16 ms | 16 ms | 18 ms | 234 Hz | 99 % | 0.000 | 7.2 dB |
| r15-d Dreiklang-Stoß | 8 ms | 116 ms | 320 ms | 267 Hz | 75 % | 0.000 | 15.9 dB |

Was sich daraus über die Unterschiede sagen lässt (Messung, kein Hörurteil): Gegenüber r13-a und r13-b haben a, c und d einen mindestens 6 ms längeren Anstieg und keinen Tonhöhenabfall und keinen Klick; b hat denselben schnellen Anstieg wie r13, aber kein Obertonband über 3 kHz (0.00 % gegen 0.67 % bei r13-b) und ein Spektrum aus gestuften Teiltönen statt einem Körperton. c ist als einzige Fassung kürzer als 40 ms (alle anderen 250 bis 450 ms Abklingzeit) und hat mit 7.2 dB den kleinsten Crest. d ist die einzige Fassung mit drei getrennten Linien (235, 352,5, 470 Hz); darum liegt nur 75 % der Energie um den Grundton. a hat den längsten Abfall und die meiste Energie am Grundton (98 %).

Alle vier haben über 3 kHz 0.00 % der Energie; die alte Snare hatte 0.42 %. Im ganzen Stück zeigt sich das als 6 bis 10 dB weniger Energie im Band 2 bis 6 kHz gegenüber r14-9b (siehe `messwerte.md`). Darum bleiben die Stücke im dunklen Bereich nach Regel 24 (2).

## Das Stück ohne Snare

Die Snare-Spur ist leer; die Fensterpegel-Angleichung überspringt sie (kleine Änderung in `bauen_r14.py`, `mischen`). Gemessene Folgen:
- Bett-Duck (jetzt nur Toms als Auslöser): höchstens 3.8 dB, 95-%-Wert 0.0 dB, im Mittel 1.5 dB in 3 % der Zeit (r14-9b: 3.6 / 0.7 / 1.2 dB in 6 %).
- Bass-Duck durch Kick: höchstens 2.9 dB (r14-9b 3.1 dB), sonst gleich.
- Schlagwerk-Bus-Kompressor: höchstens 3.5 dB, 95-%-Wert 2.5 dB (r14-9b 2.3 dB), Mittel 1.8 dB, Trimm +1.56 dB (+1.41 dB). Die Kette arbeitet also fast unverändert.
- Lautheit nach der Mischkette -22.84 LUFS, Nachregelung -0.28 dB; Korrelation 0.860 (0.841), Seite/Mitte -11.1 dB (-10.6 dB). Ohne die Snare ist der Schlagwerk-Anteil kleiner; die Spitze liegt bei -5.67 dBFS (r14-9b: -6.61 dBFS), Ursache nicht untersucht.

## Einzelproben (`einzelproben-r15/`)

`a-snare.ogg`, `a-geisterschlag.ogg` bis `d-…`, dazu `sammel-a-bis-d.ogg` (je Fassung Snare, Geisterschlag, Snare). Trocken, ohne Hall, jede Datei auf Spitze -3 dBFS einzeln normiert, mono. Im Stück liegt der Hall des Schlagwerks (Send 0,10) darauf und die Stimmen sind in den Fassungen unterschiedlich laut; Sammeldatei und Einzelproben zeigen den Klang, nicht den Pegel im Stück.

## Offene Punkte

- Die Hörprobe entscheidet allein der Mensch. Es wurde nicht gehört.
- Nicht erfragt wurde, was an Snare und Ersatz stört (Klang, Lautstärke, Rolle im Beat); darum sind die vier bewusst weit gestreut: weich und lang (a), dunkel und obertonreich (b), sehr kurz und leise (c), harmonisch (d).
- Nicht geprüft: das Verhältnis zur Hi-Hat bei ohne, und ob der Beat ohne Snare noch trägt.
