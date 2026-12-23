# Probestück: Kerzenflammen auf dem Kerzenständer (#1419)

Stand: Bewegung angenommen (23.12.2026), Licht gewünscht; Größe nicht gewählt, B gilt vorläufig.
Licht und Schein: [runde2/](runde2/README.md). Für Runde 1 gilt: Alle Bilder sind ein **Nachbau in Blender** (Raum, Kamera, Nebel und 15-Bit-Punktmuster wie bei den
angenommenen Bildern zu #1399), **kein Spielbild**. Das Kerzenlicht an Wachs, Wand und Boden gehört zu #1409 und fehlt hier.

## Kurzauftrag

1. Was: drei kleine goldene Flammen auf den Dochten eines eisernen Kerzenständers.
2. Wo: in Katakombenräumen an Wand und Ecke, meist aus 2 bis 6 m gesehen.
3. Wer: die Wächter der Gruft haben sie aufgestellt, und jemand zündet sie noch an.
4. Alter: rostiges Eisen, gelbliches Wachs; die Flamme selbst ist das einzig Neue im Raum.
5. Stimmung: still und bewacht, eine ruhige Wärme, zu der man hingeht.
6. Dazu: ruhiges Züngeln mit Luftzug; später Licht (#1409) und vielleicht ein leises Knistern (Audio).

## Varianten

Sie unterscheiden sich **nur in der Größe** (Kantenlänge eines Texels). Textur, Farben, Takt und Sitz sind gleich.

| | Texel | Höhe | bei 2 m hoch x breit | gemalte Form bis | bei 10 m |
|---|---|---|---|---|---|
| A klein | 0,8 cm | 8,8 cm | 13 bis 16 x 7 px | 3,8 m | 4 bis 5 x 3 px |
| **B mittel** | 1,1 cm | 12,1 cm | 18 bis 22 x 9 px | 5,2 m | 4 bis 5 x 3 px |
| C groß | 1,4 cm | 15,4 cm | 23 bis 28 x 11 px | 6,6 m | 5 bis 6 x 3 px |

Zum Vergleich: die Fackelflamme (#855) ist 42 cm hoch (15 Texel zu 2,8 cm).

**Empfehlung B.** Die gemalte Form mit Docht bleibt bis 5,2 m erhalten (A nur bis 3,8 m). Bei C wird der Docht zu einem
schwarzen Klotz von etwa 4 x 4 Bildpunkten, und die Flamme ist fast doppelt so lang wie das Wachs der kurzen Kerzen.
A ist die Wahl, wenn die Flamme maßstäblicher und leiser sein soll.

## Die Flamme

- Wie die Fackel: gemalte Textur als Daumenkino, immer zur Kamera gedreht, harte Pixel, Messing/Gold, unbeleuchtet und
  nur vom Nebel verdeckt (so zeichnet das Spiel auch die Flammen der Reinigenden Flamme).
- Neu: 7 x 11 Texel, sechs von Hand gemalte Posen, dunkler Docht (Eisen 0) im Flammenfuß, keine Funken, kein abgerissenes
  Züngchen.
- Takt: 5 Posen je Sekunde (12 Ticks je Pose), Schleife 2 s (120 Ticks). Jede Kerze beginnt an einer anderen Stelle.
- Ein **Luftzug** je Schleife: die Spitzen legen sich nacheinander von links nach rechts (je 12 Ticks, 9 Ticks versetzt).
- Sitz: Dochtfuß aus dem Modell gelesen (Knoten `candles`, die drei Teile unter 2 cm Breite), Flammenfuß 1 cm darüber.
- Von weitem (unter 8 px Höhe) eine eigene Fern-Flamme: 3 px breit, mindestens 4 px hoch, damit nichts flimmert.

## Messwerte (B, wenn nicht anders gesagt)

| Was | Wert |
|---|---|
| Flammen sichtbar | 3 von 3 in allen 40 Bildern, bei 2 m und 10 m, alle Varianten |
| Sitz waagrecht | -0,2 bis +0,5 px neben dem Docht (2 m), -0,1 bis +0,5 px (10 m) |
| Sitz senkrecht | Unterkante 0,7 bis 1,1 px über dem Dochtfuß (2 m), -0,1 bis +0,3 px (10 m) |
| Lücke zur Kerze | keine: direkt unter der Flamme liegen zu 100 % Bildpunkte der Kerze |
| Gegenprobe | Anker 5 px zu hoch: Unterkante 5,7 bis 6,1 px über dem Dochtfuß, darunter 0 % Kerze |
| Ruhe, Fackel | 10 Bilder/s, 22 % der Texel je Bild geändert, Spitze wandert 8,4 cm, Leuchtkraft ±6 % |
| Ruhe, Kerze B | 5 Posen/s, 9 % je Pose geändert, Spitze 2,2 cm (mit Luftzug 3,3 cm), Leuchtkraft ±2 % |
| Helligkeit 2 m | Flammenpunkte 157 von 255, ohne Flamme an derselben Stelle 65 |
| Helligkeit 10 m | 107 gegen 21, aber nur 24 Bildpunkte für alle drei Flammen |

## Was schwach ist

- **10 m:** Die Flammen sind drei ockerfarbene Punkte. Man sieht, dass dort etwas brennt, mehr nicht. Im Kneif-Test
  (`blatt-kneif.png`) verschwinden sie ganz. Deutlich wird der Ständer von weitem erst mit dem Licht aus #1409.
- **A und B sind bei 10 m pixelgleich** (beide Fern-Flamme); die Wahl zwischen ihnen wirkt nur in der Nähe.
- Ohne #1409 bleibt das Wachs unter der Flamme dunkel; die Flamme wirkt aufgesetzt.
- Ein Texel ist bei 2 m 1,4 bis 2,4 Bildpunkte groß; die Texel sind deshalb ungleich breit (1, 2 oder 3 px).
- In den schrägen Posen hängt die Spitze der Fern-Flamme (10 m) nur über Eck an.
- Nur gerade von vorn geprüft; von der Seite oder von oben ist nichts gerechnet.

## Dateien

| Datei | Inhalt |
|---|---|
| `bewegung-vergleich.mp4` | A, B, C nebeneinander, oben 2 m, unten 10 m, 6 s |
| `bewegung-2m-A.mp4` / `-B` / `-C` | volles Bild aus 2 m, doppelt vergrößert, 4 s |
| `still-2m-ohne.png`, `still-2m-A.png` ... | Standbilder 854 x 480 aus 2 m und 10 m, ohne und mit Flamme |
| `blatt-stills.png` | Ausschnitte davon nebeneinander |
| `streifen-A.png` / `-B` / `-C`, `blatt-streifen.png` | 10 Bilder über die ganze Schleife (alle 0,2 s, nicht nur 1 s) |
| `familie.png` | Fackelflamme und Kerzenflamme B im selben Maßstab |
| `blatt-kneif.png` | auf 1/8 verkleinert und zurück, 2 m und 10 m, ohne und mit B |

## Neu erzeugen

`blender --background --python kerzenflammen.py` (TEMP/TMP auf einen freien Ordner, `ffmpeg` im PATH, gut 3 Minuten).
Zwei Läufe hintereinander ergeben byte-gleiche Dateien.
