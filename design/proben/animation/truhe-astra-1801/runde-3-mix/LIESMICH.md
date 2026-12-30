# Einatmen mit Wirbel · Runde 3 (Mix aus A und A3) · #1801

**hoerprobe.mp4** zeigt Vampiric nacheinander in A, A3 und Mix (ab 0:00, 0:06,4, 0:12,8), dann nur den Mix: Common ab 0:19,3, Epic ab 0:22,1, Epic als erster Fund ab 0:26,7.

## Was in der Zeit vor jedem Schlag passiert

| Teil | Verlauf (t läuft im Atem von 0 bis 1) |
|---|---|
| Strahlen des vorigen Schlags | ziehen sich in 5 Ticks zurück, bevor der Atem beginnt (wie A3) |
| Lichtkegel (aus A) | wächst bis t = 0,5 abgebremst auf volle Höhe, steht kurz, wird ab t = 0,55 beschleunigt in die Truhe gezogen und dabei heller |
| Zwei Lichtspuren (aus A3) | gegenüber, kommen oben aus dem Nichts, kreisen immer schneller nach unten; das Ende ist genau auf dem Schlag verschluckt |
| Leuchtfläche in der Truhe | wird mit t² heller: Das Licht sammelt sich unten |
| Aufblitzende Modelle | unverändert an ihrem Platz und in voller Größe |

Atemdauer je Schlag: 14, 17, 20, 23 Ticks, vor dem letzten Schlag immer 29. Stärke 1 bis 4, der letzte Schlag immer 5. Schlag, Schalenbruch, Freigabe und Aufsteigen sind tickgenau wie heute, `Core` ändert nur die Aufnahme-Szenen.

## Klang

Nur der Balgzug von A, über die heutige Spur gelegt: Tonhöhe steigt in jedem Atem von 0,72 auf 1,0 des Schlagtons, die Länge folgt dem Atem im Bild, die Stärke wächst von Schlag zu Schlag. Gegenüber Runde 1 schwillt er etwas früher an (u^1,3 statt u^1,65) und drückt die heutige Spur stärker weg (0,85 statt 0,72), damit die Summe ab dem zweiten Viertel jedes Atems durchgehend lauter wird. Im ersten Viertel langer Atem liegt noch der Nachklang des vorigen Schlags darüber. Mittlerer Pegel je Stufe wie heute, Spitze darunter. Gemessen, nicht gehört.

## Schwächen

- Common hat nur einen Schlag und bekommt damit gleich den längsten und stärksten Atem (so auch in A3).
- Der Kegel ist eine dem Blick zugewandte Lichtfläche mit hellen Flanken, die nach oben ausläuft, kein Raumkörper. Von vorn liest er sich als Kegel; beim Umrunden der Truhe dreht er mit.
- **Offen für den Menschen:** Der Kegel ist weiches, addiertes Licht. Das gibt es im Spiel bisher nicht, und die Art Bible sagt für Effekte „keine weichen Ränder“ und „kein weiches Glühen“. Die Vorgabe „weicher“ stammt von der Leitung, nicht vom Menschen; er hat dazu noch nichts gesagt.
- Die ersten Atemzüge (Stärke 1 und 2) sind auf 2,4 m klein: Der erste Kegel liest sich als V, ist aber blass vor dem Holzdeckel, die Spuren sind dünn. Die Steigerung lebt davon.
- Gefilmt ist nur ein Blickwinkel (2,4 m, von vorn). Schräg, seitlich und aus der Nähe ist weder Kegel noch Wirbel geprüft.

## Nachbauen

In einer eigenen PowerShell ab Projektwurzel mit sauberem `src/` auf dem Stand von `main`, lokalem NuGet-Cache, Python 3 und FFmpeg mit drawtext.

```powershell
$env:TEMP = $env:TMP = "$PWD/tmp/t"
New-Item -ItemType Directory -Force $env:TEMP | Out-Null
[Diagnostics.Process]::GetCurrentProcess().PriorityClass = 'BelowNormal'
$d = 'design/proben/animation/truhe-astra-1801/runde-3-mix'
python -B "$d/bauen.py"
python -B "$d/film.py" --capture
```

`mix.patch` gilt für `main` (geprüft gegen `33a6ce881`). `a.patch` und `a3.patch` passen dort in `MotionScenes.cs` nicht mehr; `film.py` nimmt für sie nur den Zeichen-Teil und die Aufnahme-Szenen aus `mix.patch`. Steht der Quellbaum woanders: `--wurzel <Ordner>`.
