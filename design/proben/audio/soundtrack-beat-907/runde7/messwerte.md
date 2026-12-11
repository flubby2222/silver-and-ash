# Messwerte Runde 7 (#907): Hub-Stück bei 120 BPM, weicher, je Teil höchstens zwei Instrumente weniger

Gemessen, nicht gehört. Runde 6 liegt unverändert in `runde6/`. Messungen mit `tabelle.md` (`messen.py`), dem Log von `bauen_r7.py` und `messen_uebergang_r7.py`. Die Teile mit Zeitmarken und die fehlenden Instrumente je Teil stehen in `ablauf-r7.md`.

## Dateien

| Datei | Länge | Spitze | Mittel | Lautheit | Naht (einfach / doppelt gegen 99,9-%-Nachbar) |
|---|---|---|---|---|---|
| `hub-r7-a.ogg` (Tonwechsel hart: 0,06 s / 0,18 s) | 96,00 s (48 Takte zu 2,0 s) | -6,8 dBFS | -24,0 dBFS | -23,8 LUFS | 0,00071 / 0,00011 gegen 0,01371 / 0,01378: ok |
| `hub-r7-b.ogg` (Tonwechsel mittel: 0,11 s / 0,34 s) | 96,00 s | -6,7 dBFS | -24,0 dBFS | -23,8 LUFS | 0,00080 / 0,00023 gegen 0,01370 / 0,01379: ok |

Bänder (beide): unter 300 Hz -1 dB, 300 bis 3000 Hz -16 dB (a) / -15 dB (b), über 3 kHz -34 dB. Das Ende liegt bei -21 dBFS, weil der Loop nicht ausblendet.

## Pegel je Teil (RMS / Spitze, dBFS, Mischung)

| Teil | Takte | a | b |
|---|---|---|---|
| A | 1-8 | -24,1 / -7,0 | -24,1 / -7,0 |
| B | 9-16 | -23,0 / -7,3 | -23,0 / -7,3 |
| C | 17-24 | -24,2 / -8,1 | -24,2 / -8,2 |
| D | 25-32 | -23,8 / -8,1 | -23,8 / -8,1 |
| E | 33-40 | -25,7 / -9,2 | -25,7 / -9,3 |
| F | 41-48 | -23,7 / -6,8 | -23,7 / -6,9 |

Spanne der Teile 2,7 dB (RMS). Stems (RMS je Teil): Bett -28,3 bis -30,2, in C -35,8; Schlagwerk -31,3 bis -32,9 (Spitze -14, vom Kick); Bass -25,3 bis -27,0, in E -37,4; Motiv in a -35 bis -38, in D stumm.

## Der einzige Unterschied: Tonwechsel im Chor-Motiv

Gemessen als Gewinnkurve einer einzelnen Note (Hüllkurve geteilt durch dieselbe Note mit 1 ms Einsatz), nach Vokalformung, 120 BPM.

| | r5-a (Vergleich) | Fassung b | Fassung a |
|---|---|---|---|
| Einsatz nominell / Ausklang nominell | 0,16 s / 0,50 s | 0,11 s / 0,34 s | 0,06 s / 0,18 s |
| Anstieg 10 bis 90 % (gemessen) | 95 ms | 66 ms | 36 ms |
| Abfall 90 bis 10 % (gemessen) | 295 ms | 201 ms | 106 ms |
| Überlappung alter/neuer Ton (nominell) | 500 ms | 340 ms | 180 ms |
| größter Sprung in ±60 ms um Einsätze (trocken, normiert) | 0,0371 | 0,0345 | 0,0245 |

Ehrlicher Hinweis: Der Sprungwert im Motiv-Stem der Dateien (nach Hall) ist in a und b gleich (0,00522 um die Einsätze, 0,00555 sonst, 99,9-%-Nachbar 0,00418); er trennt die Fassungen nicht. Belegt ist der Unterschied durch die Hüllkurvenzeiten oben, nicht durch ein Knackser-Maß. Ein Hinweis auf Knackser ist in keiner Fassung zu sehen.

## Gleichheit und Wiederholbarkeit (gerechnet)

- Nur die Motivspur unterscheidet sich: Beide Fassungen laufen durch dieselbe Kette; b wird durch die Rohspitze von a geteilt (Spitzenverhältnis roh b/a 0,9579), also kein Pegelunterschied durch Normieren. Probe: max |(a - b) - (Motiv-Stem a - Motiv-Stem b)| = 1,1e-16. Größte Differenz der Motiv-Stems 0,0404.
- Motiv-Kette gegen die Runde-3-Kette: 1,1e-16 Abweichung.
- Zwei Läufe liefern dasselbe SHA-256 für a und alle Stems (`wav-r7.sha256`).

## Nicht gemessen

Ob der weichere Wechsel angenehmer klingt, ob 120 BPM und die ausgedünnten Teile tragen und ob die Übergänge zwischen den Teilen weich genug sind, kann nur eine Hörprobe zeigen.
