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

## Nachbauen

```
python tools/blender-start.py --temp tmp/t design/proben/grafik/waechter-schwachpunkt-1802/schwachpunkt.py -- tmp/out
python design/proben/grafik/waechter-schwachpunkt-1802/fotoprobe/aufbauen.py
```

`aufbauen.py` nennt im Kopf die weiteren Schritte (Bau, Fotos, Verdeckungsprüfung). Alles entsteht unter `tmp/`,
`src/` des Zweigs bleibt unberührt.
