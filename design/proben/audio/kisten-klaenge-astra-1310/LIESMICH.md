# Kistenklänge · Astra · #1310

Im [Vampiric-Clip](clips/r5_front_stufe5_vampiric_schwarz.mp4) steckt der ganze Bogen. Der Deckel schlägt mit hohlen Brettern und einem kurzen Eisenklang auf. Über den wechselnden Gegenständen streicht ein trockenes Rascheln. Dann soll es wirken, als würde unter der Truhe etwas lebendig.

Der Audiodesigner steigert den Schlag auf den Beschlag bis zur dunklen Glocke. Hier bleibt das Eisen am Deckel. Die Stufen beginnen mit einem kurzen Steinbruchgeräusch. Bei Rare tritt der tiefe Druck hervor, bei Epic wird der Stein rau, bei Legendary vibriert er länger. Bei Vampiric bleibt ein verzerrter Puls mit 68 Hz stehen. Der Schwerpunkt fällt von 1519 auf 751 Hz, während der RMS-Pegel um 8 dB steigt. Selbst die letzte Spitze bleibt 3 dB unter den beiden gemessenen Waffentreffern.

Die Schläge liegen auf Tick 74, 128, 182, 236 und 290 bei 60 Hz. Die einzelne Blitzfolge zeigt alle 45 Wechsel von Vampiric ab dem ersten Blitz. Die kürzeren Abläufe berechnen ihre eigenen Abstände ab Tick 12. Nach dem letzten Schlag verstreichen 26 Ticks bis zum leisen, körnigen Schimmer. Nur Vampiric zeigt einen neuen Fund. Dort brechen ab Tick 366 große, einzeln nachschwingende Scherben ab.

## Nachbauen

In Windows PowerShell 5.1 im Probeordner `python -B bauen.py` ausführen. Benötigt Python 3, das enthaltene Projektmodul `tools/audio/synth.py`, ffmpeg und ffprobe. Standardmäßig kommen die R5-Clips aus dem benachbarten Worktree anim-1309. Ein anderer Clipordner kann als erstes Argument folgen. `python -B messen.py` erneuert nur [Messwerte](messwerte.md) und [Spektrogramm](spektrum.png).

Die WAVs entsprechen den Spielgeräuschen unter `assets/audio/` (PCM mono, 16 Bit, 44,1 kHz). Geprüft wurden Signalwerte, Spektrogramm und Spurlängen. Ich kann die Probe nicht hören und habe nichts abgespielt. Offen bleibt besonders, ob Rare und Common auch auf kleinen Lautsprechern klar auseinanderliegen und ob die Scherben dem letzten Schlag zu viel Aufmerksamkeit nehmen.
