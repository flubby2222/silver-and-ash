# Kistenklänge · Astra · #1310

## Runde 2

Die [Tonfolge](r2-tonfolge.wav) enthält nur die fünf Schläge im Abstand von 54 Ticks (0,9 s). Im [Vampiric-Clip](clips/r2_r5_front_stufe5_vampiric_schwarz.mp4) kommt der ganze Ablauf dazu. Zum Vergleich enden [Common](clips/r2_r5_front_stufe1_common.mp4) und [Epic](clips/r2_r5_front_stufe3_epic.mp4) bereits auf dem ersten und dritten Ton.

Die eigene Folge steht in **harmonischem a-Moll**. Die Halbtonschritte E–F und Gis–A sollen den Zug nach oben verstärken. Über dem Stein und dem tiefen Puls aus Runde 1 schwingt jetzt eine angeschlagene Eisenplatte. Ihre leicht gespreizten Obertöne halten von Stufe zu Stufe länger an.

| Fund | Tick | Ton | Hz | Schwerpunkt des Schlussklangs |
|---|---:|---|---:|---:|
| Common | 74 | C5 | 523,25 | 808 Hz |
| Rare | 128 | E5 | 659,26 | 928 Hz |
| Epic | 182 | F5 | 698,46 | 1042 Hz |
| Legendary | 236 | Gis5 | 830,61 | 1434 Hz |
| Vampiric | 290 | A5 | 880,00 | 1786 Hz |

Auf dem Weg zum Fund reibt sich der Hauptton mit einem leisen Ton einen Halbton darüber. Die Platte wird vor dem nächsten Schlag abgedämpft. Beim Fund entfällt die Reibung und eine tiefere Saite schwingt mit. So endet Common mit der kleinen Terz A–C, Legendary mit E–Gis und Vampiric mit der Oktave A–A. Die fünf einzelnen Schlagdateien enthalten jeweils diesen Schluss. Die Scherben sind um 9 dB zurückgenommen und in den Höhen gedämpft, das Funkeln um 5 dB abgesenkt.

In PowerShell erzeugt `python -B bauen.py --runde 2` die neuen Dateien. `python -B messen.py 2` aktualisiert die Messung und das [Spektrogramm](r2-spektrum.png). Für Runde 1 gilt `--runde 1` oder der Aufruf ohne Schalter.

Ich habe nichts abgespielt. Tonhöhen, Einsatzzeiten, Pegel und Spektren sind geprüft. Ob die Reibung Spannung erzeugt, die kurzen Abläufe geschlossen wirken und die Scherben genug Platz lassen, muss die Hörprobe zeigen.

## Runde 1

Im [Vampiric-Clip](clips/r5_front_stufe5_vampiric_schwarz.mp4) steckt der ganze Bogen. Der Deckel schlägt mit hohlen Brettern und einem kurzen Eisenklang auf. Über den wechselnden Gegenständen streicht ein trockenes Rascheln. Dann soll es wirken, als würde unter der Truhe etwas lebendig.

Der Audiodesigner steigert den Schlag auf den Beschlag bis zur dunklen Glocke. Hier bleibt das Eisen am Deckel. Die Stufen beginnen mit einem kurzen Steinbruchgeräusch. Bei Rare tritt der tiefe Druck hervor, bei Epic wird der Stein rau, bei Legendary vibriert er länger. Bei Vampiric bleibt ein verzerrter Puls mit 68 Hz stehen. Der Schwerpunkt fällt von 1519 auf 751 Hz, während der RMS-Pegel um 8 dB steigt. Selbst die letzte Spitze bleibt 3 dB unter den beiden gemessenen Waffentreffern.

Die Schläge liegen auf Tick 74, 128, 182, 236 und 290 bei 60 Hz. Die einzelne Blitzfolge zeigt alle 45 Wechsel von Vampiric ab dem ersten Blitz. Die kürzeren Abläufe berechnen ihre eigenen Abstände ab Tick 12. Nach dem letzten Schlag verstreichen 26 Ticks bis zum leisen, körnigen Schimmer. Nur Vampiric zeigt einen neuen Fund. Dort brechen ab Tick 366 große, einzeln nachschwingende Scherben ab.

## Nachbauen

In Windows PowerShell 5.1 im Probeordner `python -B bauen.py` ausführen. Benötigt Python 3, das enthaltene Projektmodul `tools/audio/synth.py`, ffmpeg und ffprobe. Standardmäßig kommen die R5-Clips aus dem benachbarten Worktree anim-1309. Ein anderer Clipordner kann als erstes Argument folgen. `python -B messen.py` erneuert nur [Messwerte](messwerte.md) und [Spektrogramm](spektrum.png).

Die WAVs entsprechen den Spielgeräuschen unter `assets/audio/` (PCM mono, 16 Bit, 44,1 kHz). Geprüft wurden Signalwerte, Spektrogramm und Spurlängen. Ich kann die Probe nicht hören und habe nichts abgespielt. Offen bleibt besonders, ob Rare und Common auch auf kleinen Lautsprechern klar auseinanderliegen und ob die Scherben dem letzten Schlag zu viel Aufmerksamkeit nehmen.
