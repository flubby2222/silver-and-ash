# Silver & Ash · Drei Truhenproben · #1801

**hoerprobe.mp4** zeigt jeweils Heute, A, B und C. Vampiric beginnt bei 0:00, Common bei 0:25,7, Epic bei 0:36,9 und Epic als Erstfund bei 0:55,4. Für den direkten Vergleich die Schrift oben abdecken.

- **A · Einatmen** — In den 24 Ticks vor jedem Schlag wachsen feine Lichtlinien aus der Truhe, ziehen sich zur Mitte zusammen und verschwinden mit einem anschwellenden Luftzug im Anschlag. Bei fünf Schlägen konkurriert das wiederholte Vorspiel mit den wechselnden Modellen.
- **B · Fächer** — Mit einem tiefen, kurzen Holzklopfen springen die Strahlen sofort breit auf und ziehen sich zu einem kleineren Bündel zusammen. Bei Rot verdeckt der erste Lichtstoß kurz viel von der Truhe.
- **C · Auftrieb** — Auf dem letzten Schlag hebt das Stück sofort mit einer Dreivierteldrehung ab, steigt über die Schwebehöhe und setzt sich, während der Klang in die höhere Oktave wandert. Bis zum letzten Schlag bleibt C sehr nah an Heute.

Alle verwenden die Spielspur a1, mono bei 44,1 kHz, mit höchstens 0,01 dB RMS-Abweichung je Stufe. Die Schläge liegen auf 50, 104, 158, 212 und 266, die Freigabe 46 Ticks nach dem letzten Schlag. Beim Erstfund kommt F3 auf Tick 194 hinzu. Die Clips beginnen mit offenem Deckel. Das letzte Bild steht für den Rest des Ausklangs.

## Nachbauen

In einer eigenen PowerShell ab Projektwurzel mit sauberem `src/`, lokalem NuGet-Cache, Python 3 und FFmpeg mit drawtext. Die drei Patches sind Alternativen. Jeder enthält auch Epic und die Aufnahme jedes Ticks. Für Heute verwendet das Skript nur die Szenenänderungen. Die Aufnahme braucht freie Ordnernamen `tmp/run{h,a,b,c}{5,1,3,f}`.

```powershell
$env:TEMP = $env:TMP = "$PWD/tmp/t"
New-Item -ItemType Directory -Force $env:TEMP | Out-Null
[Diagnostics.Process]::GetCurrentProcess().PriorityClass = 'BelowNormal'
$d = 'design/proben/animation/truhe-astra-1801'
python -B "$d/bauen.py"
python -B "$d/film.py" --capture
```

Der Nachbau nutzt die reguläre PNG-Ausgabe, der vorliegende Schnitt direkt die unkomprimierten RGBA-Bilder derselben Debug-Aufnahme. Nach jedem Durchgang wird der Patch zurückgenommen, nach erfolgreichem Schnitt werden die Einzelbilder entfernt.
