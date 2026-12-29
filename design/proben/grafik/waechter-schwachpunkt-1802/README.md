# Gruftwächter: Schwachpunkt am Rücken – Probestück (#1802)

Wortlaut des Menschen: „Schwachpunkt Grabwächer unklar (Rücken ist gut, dann aber ein spezeiller gekennzeichneter Punkt“.

Die abgenommene Figur (`warden_r6`) bleibt unverändert. Jede Fassung ist ein kleines Zusatzmodell mit zwei Knoten
(`mark` wird beleuchtet, `core` leuchtet selbst), Drehpunkt wie der Rumpf (0, 1.0, 0), gezeichnet mit der Matrix des
Rumpfes. Die Textur ist der Atlas des Wächters mit drei schmalen Farbstreifen in einer freien Zeile: 128 x 128,
32 Farben, alle aus `assets/palette/hauptpalette.json`. Neu am Wächter sind nur (126,145,178) und (198,205,210).

| Fassung | Was | Dreiecke Zeichen | zusammen |
|---|---|---|---|
| a | gesprengte Eisenplatte, Kern, Sprünge, zwei hochgerissene Lamellen | 254 | 3246 |
| b | Bannsiegel an Ketten, zwei Bannnägel neben dem Kopf | 540 | 3532 |
| c | aufgerissene Binden, Herzglut hinter Rippen, abgebrochener Pfahl (**empfohlen**) | 348 | 3340 |

Heute 2992, Richtwert für große Gegner 2000–4000.

**Empfehlung c.** Die Wunde sitzt in der Figur selbst, statt ihr eine Rückenplatte zu geben, die sie sonst nirgends hat.
Was leuchtet, ist ein einziger kompakter Punkt und deckt sich mit dem Trefferkörper (bei a leuchten die Sprünge weit
darüber hinaus). Der Pfahl erzählt, dass es schon einmal jemand versucht hat, und ragt so weit, dass man ihn von vorn
und von der Seite sieht.

## Bilder (`bilder/`)

Spielbilder in 854 x 480, echter Raum (Seed 1, `combat/t-crossing`): `hinten.png` (2, 5, 8 m), `seiten.png`
(schräg hinten, Seite, vorn), `bewegung.png` (Ausholen, Schlag, Lichtring), `spielbild_5m_*.png` (ganzes Bild).
Modelle: `rundum_a/b/c.png` (vorn, Seite, hinten, schräg oben), `bestand.png` (Gorm, Armbrust-Skelett, Wächter mit c,
gleicher Maßstab).

## Verdeckung in Bewegung

Strahlen von Augenpunkten in 2, 5 und 8 m, 135–225 Grad zur Vorderseite; Anteil des leuchtenden Teils, der frei bleibt
(schlechtester Fall je Bewegung). Ruf = Haltung aus `feat/waechter-ruf-haltung-1567`.

| | Wache, Gehen, Ring | Ausholen | Schlag | Ruf | Treffer |
|---|---|---|---|---|---|
| a | 86 % | 80 % | 85 % | 84 % | 82 % |
| b | 64 % | 64 % | 64 % | 64 % | 67 % |
| c | 77 % | 72 % | 77 % | 72 % | 75 % |

Der Rest ist gewollt davor (Rippen, Ring des Siegels) oder durch die eigene Wölbung abgewandt. Arme und Kettenkragen
verdecken die Stelle in keiner Haltung. Der Wächter hat keinen Gehzyklus; beim Gehen und beim Anschwellen des Rings
steht er in der Wachhaltung.

## Trefferkörper (Fassung c)

Relativ zum Drehpunkt der Figur (Mitte zwischen den Füßen; x Seite, y oben, z vorn) in Ruhe:

- Quader um (0.00, 1.45, -0.31), 0.32 breit, 0.38 hoch, 0.22 tief; oder Kugel mit Radius 0.20.
- Er muss dem Rumpf folgen: Die Mitte wandert zwischen x -0.12 und +0.32, y 1.31 und 1.44, z -0.51 und -0.02.
  Am Rumpf sind das (0, 0.45, -0.31) ab Drehpunkt (0, 1.0, 0).

Für den Einbau braucht es `Core` (Trefferkörper, der `CryptWardenSwing.Pose` und `WardenRecoilPose` folgt, als Krit) und
`Rendering` (Zusatzmodell mit der Matrix des Rumpfes, `core` mit `SetGlow(1)` und unbeleuchtet; beim Tod erlischt das
Leuchten), dazu die Zeilen in `models.sha256` und `HERKUNFT.md`.

## Schwächen

- Von genau der Seite sieht man das Leuchten selbst kaum, bei c nur den Pfahl und den Rand.
- c: Die Rippen quer über der Glut wirken aus 2 m etwas wie ein Korb; von vorn zeigt nur die Pfahlspitze neben der
  Kapuze, dass hinten etwas ist.
- a: Die Lamellen sehen von der Seite dünn wie Haken aus. b: am dunkelsten aus 8 m, die Nägel lesen sich als Bolzen,
  das Siegel kann wie ein Abzeichen wirken.
- Das Leuchten steht still. Ein langsames Pulsieren wäre der nächste Schritt und ist nur in Bewegung zu beurteilen.

## Runde 2: Fassung d (2026-12-30)

Urteil zu Runde 1: „Wunde mit Pfahl klingt top, Ist aber grafisch nicht gut umgesetzt. bitte überarbeiten“. a und b entfallen.

| | Runde 1 (c) | Runde 2 (d) |
|---|---|---|
| Figur mit Zeichen | 3340 Dreiecke | **3848** (Figur 3138, Zusatzstück 710; Grenze 4000) |
| Textur des Zusatzstücks | 128 x 128 | **64 x 64**, 22 Farben, alle aus der Hauptpalette |
| Rumpf | unverändert, Scheibe davor | echte Höhle, sichtbar rund 13 cm tief; 564 -> 710 Dreiecke |

**Was anders ist als in Runde 1**

- Der Rücken ist wirklich offen: Man sieht in die Höhle hinein, die Glut liegt hinten drin.
- Der Pfahl steckt in der Wunde. Seine Spitze steht dunkel vor der Glut, der längste Riss läuft unter ihm nach oben, und er
  hat die obere Rippe durchschlagen: links und rechts steht je ein Stumpf.
- Drei kräftige Rippenstücke statt des Gitters; aufgeworfener Rand; gerissene Binden links, umgeschlagene Lappen vom Wams rechts.
- Holz mit Fasern und gesplittertem Ende, ohne Eisenring.
- **Leuchtfarbe Violett**, innen fast weiß, nach außen dunkler, in groben Stufen. Grund: Es ist die einzige Farbe, die an der
  Figur und an ihren Warnungen nicht vorkommt. Rot ist der Konter-Blitz, Gelb die Laterne, Blau Kettenzeug und Grave Chill,
  Knochenweiß sind Binden und Markierung.

Gebaut wird in `wunde_r2.py`: `warden_d.glb` ist die abgenommene Figur mit geöffnetem Rumpf (Boolean nur in der Rumpfhülle; die
übrigen 17 Teile sind byte-gleich mit `warden_r6.glb`, Drehpunkte, Namen, Reihenfolge und Umriss-Quader ebenso, die Textur bleibt
`warden_r6.png`). `mark_d.glb` ist das Zusatzstück mit `mark` (beleuchtet) und `core` (leuchtet), Drehpunkt (0, 1.0, 0). Alle
Körper sind geschlossen. Bilder: `vorlagen/offen/1802-waechter-schwachpunkt/r2-*.png` (nicht im Repository).

**Trefferkörper** (ab Mitte zwischen den Füßen; x Seite, y oben, z vorn), in Ruhe: Quader um (0.00, 1.42, -0.28), 0.34 breit,
0.42 hoch, 0.24 tief. Er folgt dem Rumpf (ab Drehpunkt (0, 1.0, 0): (0, 0.42, -0.28)). Der Pfahl gehört nicht dazu.
In Bewegung wandert die Mitte der Glut zwischen x -0.17 und +0.29, y 1.27 und 1.42, z -0.40 und +0.06.

Sichtbare Leuchtfläche in cm² (`posen/Program.cs`, schlechtester Fall gerade von hinten / schräg bei 150 und 210 Grad):

| | Wache | Ausholen | Schlag | Ruf | Treffer |
|---|---|---|---|---|---|
| c | 534 / 447 | 342 / 330 | 390 / 376 | 444 / 386 | 404 / 380 |
| d | 421 / 317 | 183 / 189 | 268 / 205 | 365 / 278 | 261 / 237 |

**Schwächen**

- Aus 8 m ist der Fleck kleiner und dunkler als die weiße Scheibe aus Runde 1. Man findet ihn, aber er springt weniger ins Auge;
  Pulsieren (beim Einbau) würde helfen.
- Weil es eine echte Höhle ist, verdeckt ihr Rand die Glut, wenn er sich wegdreht. Sichtbare Leuchtfläche gerade von hinten in
  der Wache 421 cm² (c: 534), im schlechtesten Moment des Ausholens 183 cm² (c: 342).
- Genau von der Seite sieht man nur Pfahl und Lappen, kein Leuchten; von vorn nur das Ende des Pfahls neben der Kapuze.
- Violett haben auch Leech (wirkt laut Code nie auf Gegner) und epische Beute (helleres Violett, nur an Gegenständen).

## Nachbauen

Runde 2: `python tools/blender-start.py --temp tmp/t design/proben/grafik/waechter-schwachpunkt-1802/wunde_r2.py -- tmp/r2`,
dann `aufbauen.py`, Bau wie dort beschrieben, `QUELLE=$PWD/tmp/r2 fotoprobe/fotos_r2.sh c d` und `fotoprobe/blaetter_r2.sh <ordner>`.

Runde 1:


```
python tools/blender-start.py --temp tmp/t design/proben/grafik/waechter-schwachpunkt-1802/schwachpunkt.py -- tmp/out
python design/proben/grafik/waechter-schwachpunkt-1802/fotoprobe/aufbauen.py
```

`aufbauen.py` nennt im Kopf die weiteren Schritte (Bau, Fotos, Verdeckungsprüfung). Alles entsteht unter `tmp/`,
`src/` des Zweigs bleibt unberührt.
