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
