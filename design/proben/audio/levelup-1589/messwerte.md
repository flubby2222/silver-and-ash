# Messwerte #1589 (ungehört, alles gemessen)

| Datei | Länge s | Spitze dBFS | RMS dBFS | lautestes 100 ms | <300 Hz | 0,3–3 kHz | >3 kHz | bis −40 dB s | letzte 50 ms dBFS |
|---|---|---|---|---|---|---|---|---|---|
| `glocke-a.wav` | 1.80 | -6.8 | -22.3 | -16.0 | -22.0 | -0.6 | -21.6 | 1.57 | -78 |
| `glocke-b.wav` | 1.25 | -7.5 | -24.6 | -16.0 | -34.4 | -0.5 | -16.9 | 1.03 | -75 |
| `levelaufstieg.wav` | 0.96 | -12.9 | -23.0 | -18.5 | -30.6 | -0.3 | -31.9 | 0.88 | -120 |

**glocke-a**

![glocke-a](spektrogramme/glocke-a.png)

**glocke-b**

![glocke-b](spektrogramme/glocke-b.png)

**levelaufstieg**

![levelaufstieg](spektrogramme/levelaufstieg.png)

## Aufbau (Synthese, `bauen.py`, fester Seed)

- Fassung A: ein Schlag einer kleinen Kirchenglocke, Grundton G5 (784 Hz) mit Unterton, Mollterz und Quinte, jeder Teilton doppelt (Schwebung), kurzer Schlag, Steinhall; 1,8 s.
- Fassung B: silberne Glocke, C6 (1047 Hz), fast nur Oktaven, ohne Mollterz, 1,25 s.
- Beide im lautesten 100-ms-Fenster auf -16 dBFS (heute -18,5).

Schwächen: Beide sind länger als der heutige Klang (0,96 s); beim Einbau wartet der Skillpunkt-Ton entsprechend länger
(`SoundBoard.LevelUpSoundSeconds` und damit `FollowUpDelaySeconds`), bei A 1,8 s. A kann mit ihrer Mollterz ernster wirken als ein Lob.

Vorhersage (kein Hörurteil): Fassung B - "heller Glockenschlag" spricht für die hellere, und sie hält den Skillpunkt-Ton weniger lang auf.

## Film `hoerprobe-levelaufstieg.mp4`

Spitze der Tonspur -2.7 dBFS.

| von s | bis s | was |
|---|---|---|
| 3.0 | 6.5 | heute |
| 6.5 | 10.0 | a |
| 10.0 | 13.6 | b |

## Gleichlauf (im fertigen mp4 gemessen)

| neuer Klang | bei s | Ton gegen Sollzeit ms |
|---|---|---|
| a | 7.22 | 0.0 |
| b | 10.73 | 0.0 bis +4.8 (beide Lagen passen fast gleich gut, unter einem Drittel Bild) |
