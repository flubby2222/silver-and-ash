# Knoten des Armbrust-Skeletts (#1537)

Verbindlich für #1537 (Modell), #1538 (Bewegungen) und #1264 (Tod). Achsen wie im Spiel: x seitlich, y oben, z vorn, Meter, Ursprung zwischen den Füßen, Blick nach +z. **`_r` = −x = rechte Seite der Figur** (wie in der Todes-Tabelle), `_l` = +x. Reihenfolge der Tabelle = Reihenfolge im `Rig` (Eltern vor Kindern). Drehpunkte in Ruhehaltung.

| # | Knoten | Eltern | Drehpunkt x, y, z | Gelenk |
|---|---|---|---|---|
| 0 | `becken` | – | 0, 0.955, 0 | Mitte zwischen den Hüftgelenken; mit Gürtel |
| 1 | `brust` | `becken` | 0, 0.985, −0.030 | Kreuzbein: Fuß der Wirbelsäule; mit Rippen, Schlüsselbein, Schulterblatt, Bandelier |
| 2 | `hals` | `brust` | 0, 1.490, −0.045 | Halsansatz |
| 3 | `schaedel` | `hals` | 0, 1.7022, 0.0477 | Schädelbasis (oberes Ende des Halses) |
| 4 | `kiefer` | `schaedel` | 0, 1.7169, 0.0708 | Kiefergelenk |
| 5 | `oberarm_r` | `brust` | −0.210, 1.500, 0.030 | Schulter |
| 6 | `unterarm_r` | `oberarm_r` | −0.1872, 1.3101, 0.2345 | Ellbogen |
| 7 | `hand_r` | `unterarm_r` | −0.0110, 1.3050, 0.4520 | Handgelenk; **vordere Hand am Schaft** |
| 8 | `oberarm_l` | `brust` | 0.210, 1.500, 0.030 | Schulter |
| 9 | `unterarm_l` | `oberarm_l` | 0.3445, 1.2544, 0.0293 | Ellbogen |
| 10 | `hand_l` | `unterarm_l` | 0.0910, 1.2920, 0.1420 | Handgelenk; **Hand am Abzug** |
| 11 | `armbrust` | `hand_l` | 0.0550, 1.3400, 0.2300 | Griff in der Abzugshand |
| 12 | `sehne_r` | `armbrust` | −0.4650, 1.4300, 0.5500 | Bogenspitze −x |
| 13 | `sehne_l` | `armbrust` | 0.5750, 1.4300, 0.5500 | Bogenspitze +x |
| 14 | `bolzen` | `armbrust` | 0.0550, 1.4320, 0.9600 | vorderes Ende des Schafts |
| 15 | `bolzenspitze` | `armbrust` | 0.0550, 1.4300, 0.9500 | Fuß der Spitze |
| 16 | `koecher` | `brust` | 0.105, 1.500, −0.112 | Bandelier hinter der Schulter (+x) |
| 17 | `schulterstueck` | `brust` | −0.212, 1.512, 0.030 | Mitte der Platte über der Schulter (−x) |
| 18 | `schurz` | `becken` | 0, 1.040, 0.098 | Gürtel vorn |
| 19 | `lappen_r` | `becken` | −0.167, 1.040, 0.050 | Gürtel, Seite −x |
| 20 | `lappen_l` | `becken` | 0.167, 1.040, 0.050 | Gürtel, Seite +x |
| 21 | `oberschenkel_r` | `becken` | −0.072, 0.955, 0 | Hüfte |
| 22 | `schienbein_r` | `oberschenkel_r` | −0.110, 0.510, 0.020 | Knie |
| 23 | `fuss_r` | `schienbein_r` | −0.110, 0.090, −0.060 | Knöchel |
| 24 | `oberschenkel_l` | `becken` | 0.072, 0.955, 0 | Hüfte |
| 25 | `schienbein_l` | `oberschenkel_l` | 0.110, 0.510, 0.100 | Knie |
| 26 | `fuss_l` | `schienbein_l` | 0.110, 0.090, 0.100 | Knöchel |

Längen: Ober- und Unterarm je 0,280 m. Oberschenkel 0,447 (r) / 0,458 (l), Schienbein 0,428 (r) / 0,420 (l).

## Gegenüber der Liste in `einbau.md` (#1264)

Alle 22 Körper heißen gleich. Fünf Knoten sind dazugekommen:

- `hals` (in der Tabelle des Todes Teil von `brust`): Der Kopf senkt sich in der Ansage 45 mm zur Seite auf den Schaft; ohne eigenen Hals risse er ab.
- `sehne_r`, `sehne_l` (Tabelle: `armbrust`): Die Sehne spannt sich als V zur Nuss. Jede Hälfte dreht um ihre Bogenspitze und wird dabei entlang x um bis zu 5,8 % länger (Maßstab in der Drehmatrix).
- `bolzen`, `bolzenspitze` (Tabelle: `armbrust`): Im heutigen Modell reicht der Schaft in Ruhe bis zur Sehne und in der Ansage bis zur Nuss. `bolzen` ist nur der Schaft und wird dafür nach hinten gestreckt (Maßstab entlang z, 1 bis 1,49), die Spitze bleibt stehen. Nach dem Schuss beide ausblenden.

Beide Hände greifen die Armbrust. Sie hängt an `hand_l` (Abzug): Bewegt sich dieser Arm, geht sie mit, und die vordere Hand kann loslassen. Soll `hand_r` am Schaft bleiben, muss der rechte Arm (zwei Gelenke) auf ihren Platz gerechnet werden.

## Ansage: dasselbe Netz, andere Haltung

Es gibt nur noch ein Modell, `assets/models/crossbow_skeleton_rest.glb` (Ruhe). Die Ansage ist eine Tabelle von Drehungen in `CrossbowSkeletonLook.Pose`; der Schädel trägt dann das Bild `crossbow_skeleton_announce.png` (rote Augen). Der Generator baut die alte Ansage weiter als Ziel, passt jeden Knoten darauf ein und druckt die Zeilen `HALTUNG` mit der Abweichung.

| | größte Abweichung zur alten Ansage |
|---|---|
| Schädel, Kiefer, beide Arme, Hände, Armbrust, Sehne, Bolzen, Füße | 0,00 mm |
| Hals | 5,0 mm |
| Oberschenkel r / l | 3,8 / 11,8 mm |
| Schienbein r / l | 3,9 / 2,5 mm |

Hals und Beine sind im alten Ansage-Modell etwas länger als in Ruhe (Oberschenkel +18 mm). Ein starrer Knochen kann das nicht; deshalb rutschen Hals, Hüfte, Knie und Knöchel dort 2 bis 14 mm (`slip` in der Tabelle), Lücken sieht man nicht. Für #1538: Beim Übergang Ruhe zu Ansage diese Verschiebung mitblenden. Der Schritt nach vorn steckt in den Beinen, das Becken bleibt stehen.

## Bildvergleich im Spiel

`--photo … --hidden`, 854 × 480, 409 920 Pixel je Bild, vorher `main` (bd02ddf0). Blatt: `vorher-nachher.png` (vorher, nachher, Unterschied vierfach; Ansage vorn, schräg, Seite; Ruhe schräg), gemacht mit `tools/foto_vergleichsblatt.py`.

| Szene | verschiedene Pixel |
|---|---|
| `crossbow-skeleton-rest-4m` | 0 |
| Ruhe, 2 m, fünf Richtungen / 10 m | 0 bis 19 / 0 |
| `crossbow-skeleton-announce-4m` | 207 (0,05 %) |
| `crossbow-skeleton-announce-2m` | 897 (0,22 %) |
| Ansage, 2 m, fünf Richtungen / 10 m | 878 bis 1560 (höchstens 0,38 %) / 23 |

## Beweglichkeit und Schwächen

`probehaltung-schraeg.png`, `probehaltung-seite.png`: Knie 75°, Hüfte 60°, Oberkörper und Kopf gedreht, vordere Hand los, Armbrust gesenkt. Alle Gelenke halten zusammen. Zu beachten:

- **Schurz und Lappen sind starr.** Hebt sich ein Oberschenkel, sticht er durch den Stoff; die drei Knoten müssen mitdrehen (Muster: Rock des Gruftwächters).
- **Das Schulterstück hängt an der Brust**, nicht am Arm: Beim weit gehobenen rechten Arm wird der Oberarm vermutlich hineinfahren (nicht geprüft).
- **Die Wirbelsäule ist ein Stück** und dreht am Kreuzbein; geprüft sind 12° Beugung und 15° Drehung, stärkeres Beugen kann wie ein Knick aussehen.
- Finger und Rippen sind nicht einzeln beweglich.

## Tod A

`skelett_A.tod` ist die angenommene Tabelle aus #1264, mit `tod_umrechnen.py` auf die 27 Knoten umgerechnet (Format „TOD1“ unverändert, 91 Zeilen für Tick 0 bis 90, ein Körper je Knoten in der Reihenfolge oben). Geprüft an allen Ecken des alten Modells: ab Tick 12 höchstens 0,0001 mm Abweichung. Davor bis 8,8 mm, mit Absicht: In der alten Tabelle sprangen die Beine bei Tick 0 um 8,4 mm aus der Ruhelage, das ist herausgerechnet. `skelett.py` aus #1264 läuft mit dem neuen Modell nicht mehr, weil es die Stücke des alten Netzes abzählt.
