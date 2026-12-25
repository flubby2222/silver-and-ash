# Messwerte #1587 (ungehört, alles gemessen)

| Datei | Länge s | Spitze dBFS | RMS dBFS | lautestes 100 ms | <300 Hz | 0,3–3 kHz | >3 kHz | bis −40 dB s | letzte 50 ms dBFS |
|---|---|---|---|---|---|---|---|---|---|
| `silber-a-1.wav` | 0.42 | -11.6 | -24.7 | -19.0 | -52.0 | -0.5 | -18.6 | 0.36 | -58 |
| `silber-a-2.wav` | 0.42 | -10.5 | -24.8 | -19.0 | -51.9 | -0.6 | -18.3 | 0.35 | -58 |
| `silber-a-3.wav` | 0.42 | -8.6 | -24.6 | -19.0 | -49.8 | -0.5 | -18.8 | 0.35 | -55 |
| `silber-b-1.wav` | 0.40 | -8.1 | -24.1 | -19.0 | -50.1 | -3.2 | -8.7 | 0.34 | -56 |
| `silber-b-2.wav` | 0.40 | -8.9 | -24.0 | -19.0 | -52.9 | -4.0 | -7.3 | 0.34 | -55 |
| `silber-b-3.wav` | 0.40 | -7.1 | -24.0 | -19.0 | -46.3 | -2.8 | -9.5 | 0.34 | -52 |
| `p1-aufheben-silber.wav` | 0.60 | -8.0 | -30.0 | -22.2 | -10.0 | -1.6 | -33.0 | 0.31 | -69 |

**silber-a-1**

![silber-a-1](spektrogramme/silber-a-1.png)

**silber-a-2**

![silber-a-2](spektrogramme/silber-a-2.png)

**silber-a-3**

![silber-a-3](spektrogramme/silber-a-3.png)

**silber-b-1**

![silber-b-1](spektrogramme/silber-b-1.png)

**silber-b-2**

![silber-b-2](spektrogramme/silber-b-2.png)

**silber-b-3**

![silber-b-3](spektrogramme/silber-b-3.png)

**p1-aufheben-silber**

![p1-aufheben-silber](spektrogramme/p1-aufheben-silber.png)

## Aufbau (Synthese, `bauen.py`, fester Seed)

- Fassung A: ein Pling auf E6 (1319 Hz) mit Schwebung, Oktave und zwei Metall-Teiltönen, dazu 2 ms Anschlag; drei Dateien mit 0 / +0,6 / -0,5 Halbtönen.
- Fassung B: zwei Anschläge im Abstand von 42 ms (H6, dann E7) mit den unharmonischen Verhältnissen einer Metallscheibe; drei Dateien mit 0 / +1 / -0,8 Halbtönen.
- Beide Fassungen im lautesten 100-ms-Fenster auf -19 dBFS (heute -22,2), Spitze unter -7 dBFS.

Schwächen: Heute gibt es nur eine Datei, beide Fassungen brauchen beim Einbau drei Einträge in `SoundPack` (wechseln sich ab). B hat deutlich mehr
über 3 kHz (-8 dB gegen -19 dB bei A) und kann bei vielen Münzen spitz wirken. Bei 50 ms Abstand klingt kein Pling aus, bevor das nächste kommt.
Gleichlauf-Werte bis +7 ms stammen aus sich überlappenden gleichen Klängen (Messfenster), unter einem halben Bild.

Vorhersage (kein Hörurteil): Fassung A - ein klarer Ton ist das Gewünschte ("mehr Pling"), und er bleibt bei vielen Münzen der weichere.

## Viele Münzen

18 Münzen in der Szene, kürzester Abstand 3 Ticks (50 ms). Die Münzfolge allein, wie das Spiel sie spielt (eine Stimme je Datei, x 0,7):

| Fassung | Spitze dBFS | lautestes 100 ms | >3 kHz (dB gegen gesamt) |
|---|---|---|---|
| heute | -11.1 | -22.9 | -32.5 |
| A | -7.4 | -18.0 | -18.5 |
| B | -7.3 | -17.9 | -8.4 |

## Film `hoerprobe-silber.mp4`

Spitze der Tonspur -6.2 dBFS.

| von s | bis s | was |
|---|---|---|
| 3.0 | 8.3 | heute |
| 8.3 | 13.7 | a |
| 13.7 | 19.1 | b |

## Gleichlauf (im fertigen mp4 gemessen)

| neuer Klang | bei s | Ton gegen Sollzeit ms | erster Bildwechsel gegen Soll (Bilder) |
|---|---|---|---|
| a: p1-aufheben-silber.wav | 9.30 | +2.3 | - |
| a: p1-aufheben-silber.wav | 9.53 | +9.5 | - |
| a: p1-aufheben-silber.wav | 9.77 | +1.5 | - |
| a: p1-aufheben-silber.wav | 10.00 | +2.3 | - |
| a: p1-aufheben-silber.wav | 10.37 | +6.6 | - |
| a: p1-aufheben-silber.wav | 10.42 | +11.7 | - |
| a: p1-aufheben-silber.wav | 10.47 | +27.3 | - |
| a: p1-aufheben-silber.wav | 10.53 | +6.6 | - |
| a: p1-aufheben-silber.wav | 10.58 | -0.8 | - |
| a: p1-aufheben-silber.wav | 10.63 | +10.6 | - |
| a: p1-aufheben-silber.wav | 10.68 | +5.9 | - |
| a: p1-aufheben-silber.wav | 10.73 | -1.5 | - |
| a: p1-aufheben-silber.wav | 10.80 | +10.6 | - |
| a: p1-aufheben-silber.wav | 10.85 | +6.6 | - |
| a: p1-aufheben-silber.wav | 10.90 | -0.8 | - |
| a: p1-aufheben-silber.wav | 10.95 | +10.6 | - |
| a: p1-aufheben-silber.wav | 11.00 | +6.6 | - |
| a: p1-aufheben-silber.wav | 11.07 | +0.8 | - |
| b: p1-aufheben-silber.wav | 14.65 | +6.1 | - |
| b: p1-aufheben-silber.wav | 14.88 | +7.2 | - |
| b: p1-aufheben-silber.wav | 15.12 | +3.2 | - |
| b: p1-aufheben-silber.wav | 15.35 | +6.1 | - |
| b: p1-aufheben-silber.wav | 15.72 | +7.2 | - |
| b: p1-aufheben-silber.wav | 15.77 | +3.2 | - |
| b: p1-aufheben-silber.wav | 15.82 | +1.5 | - |
| b: p1-aufheben-silber.wav | 15.88 | +7.2 | - |
| b: p1-aufheben-silber.wav | 15.93 | +3.2 | - |
| b: p1-aufheben-silber.wav | 15.98 | +6.1 | - |
| b: p1-aufheben-silber.wav | 16.03 | +7.2 | - |
| b: p1-aufheben-silber.wav | 16.08 | +3.2 | - |
| b: p1-aufheben-silber.wav | 16.15 | +6.1 | - |
| b: p1-aufheben-silber.wav | 16.20 | +7.2 | - |
| b: p1-aufheben-silber.wav | 16.25 | +3.2 | - |
| b: p1-aufheben-silber.wav | 16.30 | +6.1 | - |
| b: p1-aufheben-silber.wav | 16.35 | +7.2 | - |
| b: p1-aufheben-silber.wav | 16.42 | +3.2 | - |
