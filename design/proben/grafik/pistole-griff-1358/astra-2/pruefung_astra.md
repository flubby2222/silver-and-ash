# Pistolenhand · Runde 2 · FINAL · #1358

**Visuell abgenommen am 21.12.2026** · [Originalaufnahme der finalen Ruheposition](FINAL.png) · Git-Tag `pistole-astra-1358-final`

[Heute, Runde 1 und Runde 2](vergleich.png) · [Kerbe vorher und nachher](kerbe.png) · [Sechs Ansichten](ansichten.png) · [Schuss und Nachladen](schuss-und-nachladen.mp4)

Die Kerbe über dem Zeigefinger ist geschlossen. Der Arm sitzt tiefer. Nach der seitlichen Korrektur von Hand und Pistole rückte der ganze Arm mit der Waffe nach vorn. Die Oberkante der Manschette liegt in Ruhe 1,6 Prozentpunkte über „Heute“, beim Schuss 8,4 Prozentpunkte darunter. In der Mitte des Nachladens fällt der Saum unter den Bildrand. Das Handgelenk läuft aus dem Bild, ohne dass ein offenes Ende sichtbar wird.

## Übergang zum Zeigefinger

In Runde 1 waren Handfläche und Zeigefinger einzeln geschlossene, ineinandergesteckte Körper. Zwei Dreiecke der hinteren Fingerkappe waren von der Kamera aus sichtbar. Ihre steile Fläche erzeugte die dunkle Kerbe.

Drei Punkte der Fingerwurzel und zwei am Handrücken bilden jetzt den Übergang. Blender vereinigt beide Körper zu einer gemeinsamen Außenhaut und entfernt dabei die inneren Kappenflächen. Die Farbzuordnung bleibt gleich. Die Nahaufnahmen verwenden dieselbe Kamera und dasselbe Licht.

- **Netzprüfung in Blender** ergab 0 offene Kanten, 0 widersprüchlich orientierte Kanten, 0 Selbstschnitte zwischen nicht benachbarten Dreiecken und positives eingeschlossenes Volumen.
- **Am exportierten GLB** bilden Handrücken und Zeigefinger eine zusammenhängende Fläche mit 242 Punkten, 720 Kanten und 480 Dreiecken. Jede Kante tritt an genau zwei Dreiecken in Gegenrichtung auf. Für die Zählung werden gleiche Positionen an Material- und Normalengrenzen zusammengefasst.
- **Unverändert gegenüber Runde 1** sind die komplette Pistolendatei einschließlich Hahn und Schlossblock, sämtliche Texturpixel der Handdatei sowie die Dreiecke von Daumen, Mittel-, Ring- und kleinem Finger. Die Form von Manschette und Unterarm bleibt erhalten. Der Zeigefinger bleibt starr. Die linke Hand wurde nicht bearbeitet.

## Lage im Bild

Je Zelle steht zuerst die **Oberkante in Prozent der Bildhöhe von oben**, dann die **linke Kante in Prozent der Bildbreite von links**. Größere Werte bedeuten tiefer bzw. weiter rechts.

| Stand | Ruhe | Schuss | Mitte Nachladen |
| --- | ---: | ---: | ---: |
| Heute | 71,9 / 60,3 | 72,5 / 61,8 | 84,4 / 55,4 |
| Runde 1 | 49,1 / 76,6 | 57,2 / 78,2 | 91,6 / 66,3 |
| Runde 2 | **70,3 / 78,7** | **80,9 / 82,5** | **107,5 / 68,1** (projiziert) |

Die sichtbaren Kanten sind am hellen Saum im Vergleichsblatt gemessen. Die Spalten sind 569 bis 570 Pixel breit und jede Reihe ist 320 Pixel hoch. „Heute“ und „Runde 1“ stammen aus dem Vergleichsblatt der ersten Runde. Wo Beschläge an den Saum grenzen, begrenzt das Messskript die Suche auf den Stoff. Durch Skalierung und Farbschwelle sind Abweichungen von etwa 1–2 Pixeln möglich. Für die letzte Zelle gibt es keine sichtbaren Saumpixel. Die Werte stammen aus der Projektion des Manschettennetzes bei voller Nachladeneigung ohne vertikalen Stoß. Die Oberkante liegt dann rund 36 Pixel unter dem 480 Pixel hohen Spielbild.

### Neigung des Laufs

Winkel der projizierten Laufmittelachse zur Waagerechten nach links oben, berechnet aus den beiden Endpunkten in `build_barrel`. Für „Heute“ dient die ursprüngliche Haltung `PISTOL_HAND` aus `tools/models/pistol.py`. Der volle Rückstoß ist eine definierte Extremstellung. Der Schuss im Foto kann einen etwas anderen Zeitpunkt zeigen.

| Stand | Ruhe | Voller Rückstoß | Volle Nachladeneigung |
| --- | ---: | ---: | ---: |
| Heute | 36,5° | 45,0° | 61,6° |
| Runde 1 | 7,7° | 29,8° | 61,2° |
| Runde 2 | 25,6° | 39,3° | 60,8° |

### Haltung und Grenzen

Nur die zwei erlaubten Positionswerte in `WeaponPose.cs` ändern sich. Der Griff liegt bei (0,134565 / −0,075 / 0,263), die Schulter bei (0,736877 / −0,341709 / −0,752088). Bei der seitlichen Anpassung hielten wir den Ärmel in Ruhe fest. Danach rückten Griff und Schulter gemeinsam um 0,005 und nochmals 0,010 entlang der z-Achse nach vorn. Der Gegenversatz im Modell berücksichtigt die Drehung um 15°. Bei der seitlichen Anpassung weichen die Eckpunkte des Ärmels dadurch um weniger als 0,00004 mm von ihrer vorherigen Position ab. In Bewegung dreht der Gegenversatz mit der Pistole mit.

Der Handschuh schließt am bisherigen Manschettenansatz an. Damit der Ballen die Manschette nicht durchdringt, weichen dort 17 Punkte der exportierten Datei um bis zu 11,52 mm entlang der Unterarmachse aus. Der Bildcheck misst 72,5 px Abstand zur Mittelspalte, 81,2 px zum Fadenkreuz, Oberkante y = 263 und 9,7 % Bildfläche. Die Regeln für aufrechte Waffen sind für die Klasse „seitlich“ unverbindlich.

In Ruhe liegt der Saum 1,6 Prozentpunkte höher und 18,4 Prozentpunkte weiter rechts als im Original. Der Lauf steht in Ruhe 10,9° flacher als im Original. Die beiden Positionswerte erlauben keine unabhängige Drehung des Laufs. Zum Anheben des Saums allein beim Nachladen fehlt ein **eigener vertikaler Versatz der Pistole in der Nachladephase**. Dafür müsste die y-Komponente von `ReloadShift` für die Pistole separat einstellbar sein. Ein global höherer Griff würde den Arm in Ruhe wieder anheben. Die vorgegebene Nachladebewegung blieb unverändert.

## Geometrie und Bewegung

| Prüfung | Ergebnis |
| --- | --- |
| Hand gegen Waffe, Hand gegen Manschette, Manschette gegen Waffe | Je 0 schneidende Dreieckspaare. Der kleinste vorzeichenbehaftete Abstand der Handeckpunkte zur Waffe beträgt +0,55 mm im Entwurf und +0,99 mm im GLB. Das ist eine Eckpunktmessung. |
| Hahnbewegung | 0 Schnitte mit Hand oder Manschette bei 0 bis 38° in Schritten von 1°. |
| Handgelenk | Die Handachse weicht in Ruhe um weniger als 0,00001° von Unterarm und Manschettenachse ab. Die Hand bleibt starr zur Manschette. Hinter der Manschette dreht das Spiel den Unterarm zur Schulter, um 14,06° bei vollem Rückstoß und 56,30° bei voller Nachladeneigung. |
| Nahebene bei 5 mm | Pistole in Ruhe 88,25 mm Luft, im Bewegungsraster mindestens 81,73 mm. Handschuh 81,02 bzw. 67,10 mm. |
| Hinterer Manschettenteil | Außerhalb des Sichtfelds bis 0,98 mm hinter der Nahebene in Ruhe und 8,24 mm in Bewegung. Innerhalb des Bilds mindestens 33,55 mm davor, berechnet aus dem kleinsten x-Wert und dem horizontalen Öffnungswinkel. |
| Armende | Die Endkappe bleibt außerhalb des Bilds. Kein offener Schnitt in den Spielaufnahmen oder in den Prüfungen der Unterarmdreiecke. |

Das Messraster enthält 101 Rückstoßstufen und 101 Nachladephasen bei jeweils halbem und vollem Gewicht. Der Film verbindet 32 Bilder aus `pistol-shot` mit 67 aus `pistol-reload`. Auf 3,3 Sekunden Echtzeit folgen 13,2 Sekunden in vierfacher Zeitlupe. Alle 99 Ausgangsbilder wurden als Bildfolge geprüft, die Einzelbilder und Modellansichten zusätzlich vergrößert.

## Tests mit der endgültigen Haltung

- Release-Build erfolgreich, 0 Warnungen, 0 Fehler.
- `ReloadAndSwingPoseTests` und `SleeveForearmTests` zusammen 35 bestanden, 0 fehlgeschlagen, 0 übersprungen. Die Prüfung zur Nachladeanzeige ist grün.
- `FirstPersonReachTests` vollständig in Release ausgeführt. 16 von 18 Fällen bestanden. **Beide Pistolenfälle überschreiten die Testgrenze von 299 mm.** Bei Sprung, Ausweichbewegung und ruckartiger Drehung um 67,5° erreicht die Pistole im Spielverlauf 302,1 mm und im Test mit wechselnder Bildrate 302,6 mm. Damit kann die Waffe nahe an einer Wand in die Oberfläche ragen. Die visuell abgenommene Position bleibt unverändert. Insgesamt bestanden 51 von 53 Prüfungen.

## Nachstellen

PowerShell in der Worktree-Wurzel. Die Ausgabeordner für die Spielaufnahmen müssen neu sein. Der Fotohelfer kopiert beide GLBs lokal nach `assets/models/` und aktualisiert die Prüfsummen. Diese Änderungen bleiben außerhalb des Commits.

```powershell
$p = 'design/proben/grafik/pistole-griff-1358'
$a = "$p/astra-2"
$b = 'D:/Program Files/Blender Foundation/Blender 5.3/blender.exe'
& $b --background --python-exit-code 1 --python "$a/astra.py"
& $b --background --python-exit-code 1 --python "$a/ansichten.py"
python "$p/probe_fotos.py" $a scratch/fotos
foreach ($s in 'pistol-shot','pistol-reload') {
    & 'src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe' --clip $s --out "scratch/clips/$s" --window 854x480
}
python "$a/medien.py" scratch/fotos scratch/clips
python "$a/messen.py"
dotnet build -c Release --no-restore -p:BaseOutputPath=bin/doppelt/
dotnet test tests/SilverAndAsh.Core.Tests -c Release -p:BaseOutputPath=bin/doppelt/ --no-build --filter "FullyQualifiedName~ReloadAndSwingPoseTests|FullyQualifiedName~SleeveForearmTests|FullyQualifiedName~FirstPersonReachTests"
```
