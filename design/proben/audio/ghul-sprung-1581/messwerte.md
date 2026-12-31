# Messwerte Ansage Ghul-Sprung (#1581)

Erzeugt von `bauen.py`. Gemessen, nicht gehört.

| Datei | Länge s | Spitze dBFS | RMS dBFS | lauteste 400 ms LUFS | Schwerpunkt Hz | <300 Hz % | 300–2000 Hz % | >2000 Hz % | da nach s (−10 dB) | lauteste Stelle s | Einsätze (30 / 10 ms) | letzte 50 ms dBFS |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| a Hochziehen | 0.92 | -8.1 | -18.4 | -17.1 | 428 | 64 | 33 | 3 | 0.005 | 0.61 | 1 / 2 | -240 |
| b Rasseln | 0.92 | -4.4 | -17.7 | -17.1 | 463 | 66 | 28 | 5 | 0.005 | 0.56 | 1 / 6 | -240 |
| p1-ghul-ankuendigung.wav | 1.00 | -2.4 | -20.2 | -17.1 | 525 | 56 | 36 | 7 | 0.595 | 0.91 | 1 / 6 | -3 |
| p1-ghul-entdecken.wav | 0.90 | -4.7 | -19.8 | -18.1 | 457 | 61 | 36 | 3 | 0.070 | 0.44 | 1 / 2 | -30 |
| p1-ghul-entdecken-2.wav | 0.85 | -6.0 | -19.6 | -17.7 | 451 | 47 | 52 | 1 | 0.005 | 0.23 | 1 / 1 | -51 |
| p1-ghul-sterben.wav | 1.30 | -1.5 | -21.9 | -17.3 | 1101 | 24 | 58 | 17 | 0.000 | 0.03 | 1 / 1 | -46 |
| p1-ghul-sterben-2.wav | 1.30 | -6.0 | -20.5 | -17.7 | 281 | 60 | 39 | 0 | 0.010 | 0.07 | 1 / 1 | -90 |

Grundton a, gemessen bei 0,05 / 0,30 / 0,55 s: 61 Hz / 88 Hz / 120 Hz. Laut Skript: a zieht 56 → 122 Hz, b bleibt bei 47 → 56 Hz (am gerollten Signal nicht sauber messbar), heutiges Ausholen 60 → 70 Hz (Anschwellen über 1 s), Entdecken 75 → 105 → 70 Hz (Bogen).

## Im Spielmix

| Datei (aus 7 m) | erste 100 ms gegen Musik dB | erste 0,3 s gegen Musik dB | bei 0,6 s gegen Musik dB | erste 100 ms gegen Pistolenschuss dB |
|---|---|---|---|---|
| a Hochziehen | +3.5 | +3.9 | +7.6 | -11.1 |
| b Rasseln | +5.1 | +6.4 | +7.8 | -9.6 |
| heutiges Ausholen | -17.9 | -14.6 | +2.0 | -32.6 |

## Schwächen und offene Punkte

- Beide sind am Anfang rund 21 bis 23 dB lauter als das heutige Ausholen. Gewollt, damit die Ansage früh da ist; der Mensch
  hat aber die Skelett-Vorbereitung 9 dB leiser gewollt. Wenn zu laut: ein Faktor, ohne den Klang zu ändern.
- a ist wie das Entdecken eine stimmhafte Ghul-Kehle. Unterschieden durch den Anstieg (56 → 122 Hz) und den Abriss.
- b wird mit Stößen schneller, so wie der Schrei der Fledermaus (dort weit höher). Die Stöße sind nur wenige dB tief und
  können in der Musik verschwimmen.
- Ein Pistolenschuss im selben Augenblick liegt rund 10 dB darüber und verdeckt den Anfang.
- Beide enden mit dem Absprung (Tick 42), der Treffer kommt 0,4 s später in die Stille. Soll der Laut bis zum Treffer
  tragen, ist das ein Parameter.
- Wird die Ansage durch Treffer abgebrochen, muss der Einbau den Laut stoppen (Code, nicht Teil der Probe).

![Spektrogramme](spektrogramme.png)
