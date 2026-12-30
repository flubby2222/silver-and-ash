# Einatmen · Runde 2 · #1801

**hoerprobe.mp4** zeigt A aus Runde 1 und danach A1, A2, A3. Vampiric beginnt bei 0:00, Common bei 0:25,7 und Epic bei 0:36,9. Ab 0:55,4 folgen die drei neuen Erstfunde.

| Fassung | Was zieht die Truhe ein? | Schwäche |
|---|---|---|
| A1 · Rücklauf | Die Strahlen zerfallen in kurze Lichtstücke, die auf ihren bisherigen Bahnen immer schneller zurückfließen, während sich der vorige Grundton nach oben zieht. | Der Übergang vom vollen Strahl zu den einzelnen Stücken fällt abrupt aus. |
| A2 · Atempause | Funken steigen an beiden Rändern auf und fallen zur Mitte, der Luftzug schwillt an und vor dem letzten Schlag bleiben vier Ticks dunkel und still. | Die Pause dauert nur 67 ms und kann wie ein kurzes Flackern wirken. |
| A3 · Wirbel | Zwei Lichtspuren kreisen abwärts, das aufblitzende Modell sinkt und schrumpft dazu, während im Atem tiefe und hohe Teiltöne wechseln. | Die Bewegung erschwert das Erkennen der wechselnden Modelle. |

Die 14 stehenden Linien von A entfallen. A1 übernimmt die vorherigen Strahlen, bei A2 und A3 ziehen sie sich vor dem Einatmen zurück. Mit jeder Stufe steigen Dauer und Stärke. Common bekommt sofort den langen Schlussatem. Schlag, Schalenbruch und Freigabe bleiben auf den Spielticks. Alle WAVs basieren auf den fünf Spielspuren, mono mit 44,1 kHz. Die offene Truhe ist Bild null. Für den Ausklang steht das letzte Bild kurz still.

## Nachbauen

In einer eigenen PowerShell ab Projektwurzel mit sauberem `src/`, lokalem NuGet-Cache, Python 3, FFmpeg mit drawtext und freien Aufnahmeordnern unter `tmp/r2/` ausführen.

```powershell
$env:TEMP = $env:TMP = "$PWD/tmp/t"
New-Item -ItemType Directory -Force $env:TEMP | Out-Null
[Diagnostics.Process]::GetCurrentProcess().PriorityClass = 'BelowNormal'
$d = 'design/proben/animation/truhe-astra-1801/runde-2'
python -B "$d/bauen.py"
python -B "$d/film.py" --capture
```

Der Nachbau wendet die Patches einzeln an, filmt im versteckten Debug-Modus jeden Tick, nimmt die Änderungen zurück und löscht nach dem Schnitt die Einzelbilder. Der vorliegende Schnitt nutzte direkt die RGBA-Bilder vor dem PNG-Export.
