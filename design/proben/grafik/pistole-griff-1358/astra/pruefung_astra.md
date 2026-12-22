# Pistolenhand · Probe #1358

[Heute und Neu im Spiel](vergleich.png) · [Sechs Modellansichten](ansichten.png) · [Schuss und vollständiges Nachladen](schuss-und-nachladen.mp4)

Die rechte Hand ist neu aufgebaut. Der Daumen kommt aus dem Ballen, steigt hinter dem Hahn über den Griffhals und fällt links zur Kuppe ab. Die drei unteren Finger laufen von der rechten Handfläche um das Holz. Der Zeigefinger greift von rechts in den Bügel. Seine Kuppe liegt vor dem Abzug. Die Klinge und die linke Hand blieben unangetastet.

## Wahl der Teile

- Die Dreiecke von Schaft (368), Lauf (112) und Beschlägen (684) stimmen einschließlich ihrer Positionen exakt mit D3 überein. Alle 128 × 128 Texturpixel der Pistole entsprechen D3. Kein separates Mündungsfeuer.
- **Hahn aus D6 mit Schlossblock.** Beim Import von D3 hat der Hahn im Ruhezustand keinen Schnitt mit dem übrigen Modell. Der nächste gemessene Hahn-Eckpunkt liegt 3,91 mm von den Beschlägen entfernt. Die zwölf zusätzlichen Dreiecke des Blocks schließen den Ansatz. Der Block reicht konstruktiv in Schaft und Lauf. Die 126 Dreiecke des Hahnknotens stimmen mit D6 überein.
- Manschette und Unterarm stammen aus `tools/models/arm.py`. Beide Teile sind einzeln starr gedreht und versetzt. Je 50 unterschiedliche Punkte und 96 Dreiecke. Der Vergleich aller paarweisen Punktabstände mit dem Ärmel aus D3 ergibt höchstens 0,00013 mm Abweichung im GLB. Das Ärmelfeld stimmt pixelweise mit dem vor der Probe gesicherten Spielärmel überein.
- Das Lederfeld stammt aus `assets/models/blade_fist.glb`. Die Flächen greifen wie bei der Klingen-Faust je nach Licht und Lage auf die vorhandenen Farbstufen zu. Die Hand sitzt im Knoten `arm_cuff`. Das Abstandsverfahren stammt aus `hand_bausteine.py`. Der GLB-Leser für die Gegenprüfung stammt aus `runde-5/quelle/faust_in_manschette.py`.
- Nur `PistolGrip` und `PistolGripShoulder` sind geändert. Die Pistole behält die vorgegebene Rollung von 15°. Der Abstand zum Auge und die Lage des Handgelenks geben dem Daumen Platz vor dem Ärmel.

## Was aus den Fotos übernommen wurde

Die drei letzten Vorlagen zeigten linke Hände und wurden für die Haltung gedanklich gespiegelt. Alle sieben dienten ausschließlich der Betrachtung.

| Foto | Merkmal |
| --- | --- |
| imagilues.jpg | Schmaler Übergang vom Handgelenk zum breiteren Rücken, Knauf unter der Faust frei |
| imalges.jpg | Versetzte Knöchel und Abstand des Zeigefingers zu den drei gebeugten Fingern |
| images.jpg | Langer erster Abschnitt des Zeigefingers vor der Beugung in den Bügel |
| imakuzflges.jpg | Hoher Daumenansatz am Griffhals hinter dem Hahn |
| euswqzhgk8qw93wh1.jpeg | Gestaffelte, nach unten kürzere Fingerkuppen an der Gegenseite |
| 1077G-18th-Century-Flintlock-Pistol_10.jpg | Gebogener Daumen über dem Mittelfinger, Zeigefinger im Bügel vor dem Abzug |
| blunderbuss.jpg | Ballen am Griffrücken und von unten anliegende Finger, Holz bis zur Kappe sichtbar |

## Messungen

Blender prüft die Dreiecke über räumliche Suchbäume vor dem gemeinsamen Skalieren und Exportieren. Die Abstände zur Kamera beziehen sich dagegen auf das exportierte Modell in Spielhaltung mit dem Faktor 0,5 des Renderers.

| Prüfung | Ergebnis |
| --- | --- |
| Hand gegen Pistole einschließlich Bügel, Beschläge und Hahn in Grundstellung | 0 schneidende Dreieckspaare. Kleinster vorzeichenbehafteter Eckpunktabstand +0,55 mm im Entwurf, entsprechend +0,99 mm im GLB. Das ist kein Mindestabstand aller Flächen. In 39 Hahnstellungen von 0 bis 38° gibt es keinen Schnitt mit Hand oder Manschette. |
| Hand gegen Manschette, Manschette gegen Waffe | Je 0 schneidende Dreieckspaare. Der Handgelenkring ist auf die geschlossene Kappe eingepasst, mit kleiner Luft gegen Flimmern. |
| Verbindung der 1.424 Handschuhdreiecke | Die vier Fingerwurzeln überlappen die Handfläche. Der Daumen überlappt den Ballen, der Ballen die Handfläche. Die Teilnetze im Leder sind absichtlich ineinandergesteckt. |
| Hand zu Unterarm in Ruhe | 0,0000044° zwischen konstruierter Handgelenkachse und Unterarm. Achse von der Manschettenmitte zum Drehpunkt ebenfalls unter 0,00001° Abweichung. |
| Drehung hinter der Manschette | In Ruhe rund 0°, bei vollem Rückstoß 14,18°, bei voller Nachladeneigung ohne Absenken 56,99°. Die Hand bleibt starr zur Manschette. Das Spiel dreht das anschließende Rohr zur Schulter. |
| Luft vor der Nahebene von 5 mm | Pistole in Ruhe 89,25 mm, im Bewegungsraster mindestens 82,73 mm. Handschuh 77,55 bzw. 64,82 mm. |
| Manschette und Armende | Der hintere Manschettenteil reicht außerhalb des Bildes in Ruhe 3,98 mm und in Bewegung bis 11,12 mm hinter die Nahebene. **Im Bild** bleiben an der Manschette mindestens 29,92 mm Luft, abgeleitet aus der kleinsten Kamerakoordinate x und dem horizontalen Öffnungswinkel. Die Unterarmtests prüfen die Endkappe mit Randreserve und die Schnitte mit der Nahebene. Kein offenes Ende in den 99 Spielbildern. |
| Bildlage bei 854 × 480 | 55,2 px zur Mitte, 54,5 px zur Mittelspalte, Oberkante y = 204, 0 px am oberen Rand, Achse −34,5°, Fläche 15,9 %. Der Check meldet 0 Verletzungen. In der Klasse „seitlich“ sind die Grenzen für aufrechte Waffen unverbindlich. |

Das Bewegungsraster umfasst 101 Rückstoßstufen und 101 Nachladephasen bei jeweils 0,5 und 1 Gewicht. Die beiden kurzen vertikalen Bewegungen beim Einsetzen der Munition verändern weder x noch die Tiefe.

## Spielprüfung

- Release-Build mit separatem Ausgabeordner erfolgreich, 0 Warnungen, 0 Fehler. Ein früherer paralleler Build traf auf eine vom laufenden Reichweitentest gesperrte DLL.
- `ReloadAndSwingPoseTests` und `SleeveForearmTests` mit den lokalen Probemodellen **35 bestanden, 0 fehlgeschlagen, 0 übersprungen**. Darunter `Over_the_whole_reload_the_pistol_stays_right_of_the_middle_and_off_the_reload_display_of_the_hud`. Der Test misst den Pistolenrumpf. Der Ärmel kann hinter der Anzeige liegen.
- Bei z = 0,279 m waren die beiden zusätzlichen Pistolenfälle von `FirstPersonReachTests` rot (301,1 und 301,5 mm bei erlaubten 299 mm). Der Verbund sitzt jetzt bei z = 0,265 m. Beide Fälle bestanden im abschließenden Release-Lauf mit 293,4 und 293,9 mm. Damit sind alle 37 abschließend ausgeführten Tests grün.
- Für „Heute“ dient die obere Reihe von Runde 6. „Neu“ zeigt die Spielaufnahmen `rest-blade-pistol`, `pistol-recoil` und `hud-reload-mid`. Die alte Reihe zeigt noch den damaligen Stand der linken Hand. Die aktuelle Klingen-Faust kommt aus dem Worktree.
- Der Film verbindet die Spielszenen `pistol-shot` und `pistol-reload` mit 32 und 67 Bildern. Auf 3,3 s Echtzeit folgen 13,2 s bei einem Viertel der Geschwindigkeit. 854 × 480, 30 Bilder/s, ohne Ton.

## Was im Bild noch auffällt

Die Kamera zeigt viel Daumen und nur den oberen Teil des Handrückens. Die Knöchel sind von rechts deutlicher zu erkennen. Über dem Zeigefinger bleibt in der Nahansicht eine dunkle Falte. Die Kuppen liegen dicht am Holz, die Lederflächen bleiben facettiert. Beim tiefsten Nachladepunkt sieht man nur einen schmalen Saum unter dem Handgelenk. Beim Schuss liegt die Munitionszahl kurz vor dem hellen Saum. Die Finger sind starr modelliert, eine gesonderte Abzugsbewegung gibt es nicht.

## Nachstellen

Aus der Worktree-Wurzel in PowerShell. Der Fotohelfer ersetzt lokal die beiden Pistolenmodelle und aktualisiert die Prüfsummen. Diese drei Änderungen gehören nicht in den Commit.

```powershell
$p = 'design/proben/grafik/pistole-griff-1358'
$b = 'D:/Program Files/Blender Foundation/Blender 5.3/blender.exe'
& $b --background --python-exit-code 1 --python "$p/astra/astra.py"
& $b --background --python-exit-code 1 --python "$p/astra/ansichten.py"
python "$p/astra/messen.py"
python "$p/probe_fotos.py" "$p/astra" scratch/fotos-neu
dotnet build -c Release --no-restore -p:BaseOutputPath=bin/astra/
dotnet test tests/SilverAndAsh.Core.Tests -c Release -p:BaseOutputPath=bin/astra/ --no-build --filter "FullyQualifiedName~ReloadAndSwingPoseTests|FullyQualifiedName~SleeveForearmTests"
dotnet test tests/SilverAndAsh.Core.Tests -c Release -p:BaseOutputPath=bin/astra/ --no-build --filter "FullyQualifiedName~FirstPersonReachTests&DisplayName~Pistol"
```
