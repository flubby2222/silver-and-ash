# Messwerte #1589, Runde 2 (ungehört, alles gemessen)

| Datei | Länge s | Spitze dBFS | RMS dBFS | lautestes 100 ms | <300 Hz | 0,3–3 kHz | >3 kHz | bis −40 dB s | letzte 50 ms dBFS |
|---|---|---|---|---|---|---|---|---|---|
| `glocke-a-kirchturm.wav` | 4.60 | -4.6 | -23.2 | -14.5 | -12.9 | -1.0 | -23.4 | 4.18 | -90 |
| `glocke-b-hand.wav` | 2.20 | -5.0 | -23.7 | -14.5 | -43.8 | -2.4 | -7.8 | 1.86 | -84 |
| `glocke-c-totengloeckchen.wav` | 2.80 | -4.6 | -22.9 | -14.5 | -41.2 | -2.2 | -9.3 | 2.48 | -84 |
| `levelaufstieg.wav` | 0.96 | -12.9 | -23.0 | -18.5 | -30.6 | -0.3 | -31.9 | 0.88 | -120 |

**glocke-a-kirchturm**

![glocke-a-kirchturm](spektrogramme/glocke-a-kirchturm.png)

**glocke-b-hand**

![glocke-b-hand](spektrogramme/glocke-b-hand.png)

**glocke-c-totengloeckchen**

![glocke-c-totengloeckchen](spektrogramme/glocke-c-totengloeckchen.png)

**levelaufstieg**

![levelaufstieg](spektrogramme/levelaufstieg.png)


## Aufbau im Vergleich zu Runde 1 (`tools/audio/klanganalyse.py`)

| Datei | Länge s | <300 Hz | 0,3–1 kHz | 1–3 kHz | >3 kHz | Anschlag >4 kHz | 0,25 s | 0,5 s | 1 s | 2 s | Teiltöne | Spitzigkeit |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| `glocke-a-kirchturm.wav` | 4.60 | -10.4 | -6.7 | -1.7 | -18.3 | -15.2 | -1 | -1 | -5 | -12 | 14 | 0.87 |
| `glocke-b-hand.wav` | 2.20 | -63.0 | -6.0 | -2.1 | -8.5 | -7.9 | -11 | -7 | -14 | -54 | 12 | 0.94 |
| `glocke-c-totengloeckchen.wav` | 2.80 | -51.0 | -12.6 | -1.4 | -6.5 | -12.2 | -2 | -8 | -12 | -22 | 17 | 0.86 |
| `glocke-a.wav` | 1.80 | -68.9 | -2.6 | -3.6 | -18.1 | -24.0 | -0 | -9 | -15 | - | 9 | 0.94 |
| `glocke-b.wav` | 1.25 | -69.7 | -15.2 | -0.3 | -14.2 | -16.5 | -12 | -13 | -37 | - | 6 | 1.00 |
| `levelaufstieg.wav` | 0.96 | -63.3 | -0.1 | -19.2 | -56.0 | -32.1 | -8 | 1 | - | - | 5 | 1.00 |

## Warum Runde 1 nicht nach Glocke klang (gemessen)

- Nur 9 (A) und 6 (B) Teiltöne; eine gegossene Glocke hat viele, unharmonisch verteilte. B lag fast genau auf 0,5/1/2/3 und damit auf einer
  Orgel- oder Synthesizer-Reihe.
- Kein metallischer Anschlag: in den ersten 30 ms nur -24 dB (A) Energie über 4 kHz, das Klirren des Klöppels fehlte.
- Zu früh zu Ende: B war nach 1 s um 37 dB abgefallen, der Unterton war leise und kurz (bei einer Glocke klingt er am längsten).
- Nicht die Ursache: Die Klänge liefen durch keine PS1-Kette (kein ADPCM, kein 22-kHz-Umweg), und das Spiel filtert nicht.

## Aufbau Runde 2 (`bauen.py`, fester Seed)

Jede Glocke: 12 bis 14 Teiltöne in Glocken-Verhältnissen (Unterton 0,5, Prime 1, Mollterz 1,19, Quinte 1,5, Oberoktave 2, darüber
2,5 bis 11), jeder als Paar mit 0,7 bis 15 Hz Abstand (Schwebung), dazu 18 bis 28 kurze hohe Teiltöne und ein Klick als Anschlag des
Klöppels, hohe Töne klingen schnell ab, tiefe lang, Steinhall.

Skillpunkt-Ton: In Film und Vorschlag kommt er wie heute 0,97 s nach dem Aufstieg und legt sich über den Ausklang. Beim Einbau
muss dafür die Wartezeit von der Länge der Datei gelöst werden (`SoundBoard.FollowUpDelaySeconds` in `Core`, ein Test erzwingt heute
das Nicht-Überlappen).

Schwächen: A ist mit 4,6 s lang und mit Unterton 262 Hz die dunkelste, "hell" nur im Anschlag. Beim Aufstieg liegen Klingentreffer und
Todeslaut des Ghuls im selben Augenblick über dem Anschlag. Fassung C ist aus derselben Teiltonreihe wie A, nur höher, kürzer und stärker
schwebend.

Vorhersage (kein Hörurteil): Fassung A - sie hat den vollsten Aufbau und den längsten Ausklang, an dem man eine Glocke erkennt.

## Film `hoerprobe-levelaufstieg-r2.mp4`

Spitze der Tonspur -2.3 dBFS.

| von s | bis s | was |
|---|---|---|
| 3.5 | 6.8 | heute |
| 6.8 | 12.2 | a-kirchturm allein |
| 12.2 | 18.7 | a-kirchturm im Spiel |
| 18.7 | 21.6 | b-hand allein |
| 21.6 | 28.1 | b-hand im Spiel |
| 28.1 | 31.6 | c-totengloeckchen allein |
| 31.6 | 38.1 | c-totengloeckchen im Spiel |

## Gleichlauf (im fertigen mp4 gemessen)

Kreuzkorrelation je Abtastwert zwischen Glocken-Datei und Tonspur an der Sollstelle (Bild des Aufstiegs): alle sechs Einsätze
0,0 ms (A, B, C je allein und im Spiel).
