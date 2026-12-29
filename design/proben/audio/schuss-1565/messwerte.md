# Messwerte #1565 (ungehört, alles gemessen)

| Datei | Länge s | Spitze dBFS | RMS dBFS | lautestes 100 ms | <300 Hz | 0,3–3 kHz | >3 kHz | bis −40 dB s | letzte 50 ms dBFS |
|---|---|---|---|---|---|---|---|---|---|
| `gewehr-a.wav` | 0.90 | -1.6 | -18.1 | -10.0 | -1.2 | -10.3 | -11.8 | 0.63 | -81 |
| `gewehr-b.wav` | 0.68 | -1.9 | -17.6 | -10.0 | -4.1 | -5.5 | -9.6 | 0.55 | -69 |
| `donner-a.wav` | 0.80 | -3.7 | -17.2 | -10.0 | -1.1 | -9.9 | -18.9 | 0.67 | -68 |
| `donner-b.wav` | 0.60 | -2.9 | -17.2 | -10.0 | -3.6 | -5.5 | -9.9 | 0.46 | -71 |
| `p1-schuss-1.wav` | 0.60 | -1.5 | -19.7 | -12.5 | -9.3 | -2.2 | -11.8 | 0.51 | -47 |

**gewehr-a**

![gewehr-a](spektrogramme/gewehr-a.png)

**gewehr-b**

![gewehr-b](spektrogramme/gewehr-b.png)

**donner-a**

![donner-a](spektrogramme/donner-a.png)

**donner-b**

![donner-b](spektrogramme/donner-b.png)

**p1-schuss-1**

![p1-schuss-1](spektrogramme/p1-schuss-1.png)

## Aufbau (alles Synthese aus Rauschen und Sinus, `bauen.py`, fester Seed)

- `gewehr-a`: Peitschknall (Rauschen über 1,4 kHz, 7 ms), Schnitt um 2,3 kHz, fallender Sinus 210→58 Hz; vier Echos nach 95/190/315/455 ms, jedes dumpfer.
- `gewehr-b`: harter Anschlag, Sinus 260→66 Hz, fünf unharmonische Eisenrohr-Moden (236–2710 Hz), Geschossflug (Rauschband 3400→600 Hz).
- `donner-a`: tiefes Rauschen unter 330 Hz, Sinus 130→41 Hz, gesättigt; 46 Schrotkörner 55–385 ms als Ausklang.
- `donner-b`: Feuerstoß (Tiefpass fährt 7000→300 Hz), Sinus 170→72 Hz, Trichter-Moden 188–1419 Hz, stark gesättigt, trocken.

Gewählt für gleiche Lautheit: alle vier -10 dBFS im lautesten 100-ms-Fenster, die Pistole liegt bei -12,5 (schwere Waffen 2,5 dB lauter).

Schwächen: `gewehr-a` (0,90 s), `donner-a` (0,80 s) und `gewehr-b` (0,68 s) überschreiten die vorläufige Grenze der Audio Bible für Schüsse (0,6 s);
`gewehr-b` und `donner-b` liegen in der Verteilung der Bänder nah beieinander. Nachladen klingt weiter wie das der Pistole.

Vorhersage (kein Hörurteil): `gewehr-b` und `donner-a`. `gewehr-b` hat Metall und Geschossflug (Audio Bible: hart, kurz, metallisch; Flug-Lage seit #203),
`donner-a` ist von Pistole und Gewehr am weitesten entfernt (tief, mit Schrot).

## Film `hoerprobe-schuesse.mp4`

Spitze der Tonspur -4.6 dBFS.

| von s | bis s | was |
|---|---|---|
| 3.0 | 5.3 | Pistole heute |
| 5.3 | 10.4 | gewehr-a |
| 10.4 | 15.4 | gewehr-b |
| 15.4 | 23.4 | donner-a |
| 23.4 | 31.4 | donner-b |
| 31.4 | 32.7 | gewehr-a direkt |
| 32.7 | 34.0 | gewehr-b direkt |
| 34.0 | 35.4 | donner-a direkt |
| 35.4 | 36.7 | donner-b direkt |

## Gleichlauf (im fertigen mp4 gemessen)

| neuer Klang | bei s | Ton gegen Sollzeit ms | erster Bildwechsel gegen Soll (Bilder) |
|---|---|---|---|
| gewehr-a (Tick 30) | 5.87 | +0.1 | +0 |
| gewehr-a (Tick 126) | 7.47 | +0.1 | +0 |
| gewehr-a (Tick 222) | 9.07 | +0.1 | +0 |
| gewehr-b (Tick 30) | 10.88 | +0.1 | +0 |
| gewehr-b (Tick 126) | 12.48 | +0.1 | +0 |
| gewehr-b (Tick 222) | 14.08 | -0.1 | +0 |
| donner-a (Tick 30) | 15.90 | -0.1 | +0 |
| donner-a (Tick 220) | 19.07 | -0.1 | +0 |
| donner-a (Tick 410) | 22.23 | -0.1 | +0 |
| donner-b (Tick 30) | 23.92 | +0.1 | +0 |
| donner-b (Tick 220) | 27.08 | +0.1 | +0 |
| donner-b (Tick 410) | 30.25 | +0.1 | +0 |
| gewehr-a direkt (Tick 30) | 31.63 | -0.1 | +0 |
| gewehr-b direkt (Tick 30) | 32.95 | +0.1 | +0 |
| donner-a direkt (Tick 30) | 34.27 | -0.1 | +0 |
| donner-b direkt (Tick 30) | 35.58 | +0.1 | +0 |
