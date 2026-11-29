# Runde 3: Haltung der Hand für Gewehr und Donnerbüchse (Issue #839)

Urteil zu Runde 2: Gewehr b mit „g2 Schaftgriff“, Donnerbüchse a mit „g3 Kolbenhals“. Die Modelle bleiben, wie sie
sind (`../runde-2/gewehr-b-g2-schaftgriff.glb`, `../runde-2/donner-a-g3-kolbenhals.glb`). Diese Runde entwirft nur die
Haltung: wo die Stulpe am Schaft sitzt, wie die Waffe im Bild steht, wie sie beim Schuss zurückstößt. Nichts davon ist
im Spiel.

## Der Sitz (für alle Haltungen gleich)

In `LONG_HOLD` aus Runde 1 liegt der Ursprung der Waffe im Ursprung der Hand; der Schaft sticht dabei durch den Stoff
der Stulpe (Gewehr 22, Donnerbüchse 15 Schnittpaare, Regel 30). Neu sitzt die Waffe verschoben in der Hand, so dass
der Kolben durch den Deckel der Stulpe läuft und die Faust direkt hinter dem Abzugsbügel um den Kolbenhals liegt. Der
Sitz ist in 5-mm-Schritten abgetastet (`sitz-abtastung.json`) und liegt in der Mitte des freien Fensters:

| Waffe | Sitz der Waffe im Raum der Hand (x, y, z in m) | Stecktiefe | Luft bis zum Stoff | Stoff / Unterarm / Deckel |
| --- | --- | --- | --- | --- |
| Gewehr | (0, -0.075, +0.065) | 77 mm | 5 mm in jede Richtung | 0 / 0 / 52 Paare |
| Donnerbüchse | (0, -0.075, +0.035) | 82 mm | 5 mm in jede Richtung | 0 / 0 / 60 Paare |

Schnitte mit dem Deckel sind gewollt (dort tritt der Schaft ein). Abstand Faust–Schaft ist bei allen Haltungen 0 mm:
Der Schaft steckt in der Stulpe, es gibt keine Lücke mehr (Runde 2: 5 mm Luft bei g3).

## Haltungen

Kameraraum: x rechts, y oben, z nach vorn, Meter. Winkel in Grad. „Versatz“ ist der Ursprung der Waffe gegenüber
`LONG_HOLD` (0.100, -0.125, 0.200), „Drehung“ gegenüber Gieren 0, Heben 4, Rollen 12. Reichweite: größter Wert über
den ganzen Rückstoß, in Klammern zusätzlich mit Wiegen und vollem Nachlauf.

| Haltung | Griffpunkt der Hand | Gieren / Heben / Rollen | Versatz der Waffe (mm) | Drehung | Stoffpaare (alle Phasen) | Reichweite (Grenze 0,300) | Waffe im Bild | Stulpe im Bild | Fadenkreuz frei (160 x 160) | Mündung zur Bildmitte |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Gewehr Runde 1 `LONG_HOLD` | (0.100, -0.125, 0.200) | 0 / 4 / 12 | – | – | 22 (+15 Deckel) | 0,299 | 5,86 % | 0,27 % | 94,6 % | 52 px |
| Gewehr a Kolbenhals | (0.105, -0.050, 0.125) | 0 / 4 / 12 | +21, +6, -5 | 0 / 0 / 0 | 0 | 0,298 (mit Wiegen und vollem Nachlauf 0,303) | 3,16 % | 8,01 % | 97,7 % | 65 px |
| **Gewehr b Schulter** | (0.142, -0.058, 0.120) | -8 / 6 / 6 | +40, 0, -7 | -8 / +2 / -6 | 0 | 0,291 (0,295) | 6,85 % | 2,45 % | 95,9 % | 52 px |
| Gewehr c Hüfte | (0.112, -0.092, 0.105) | -3 / 3 / 18 | +32, -35, -25 | -3 / -1 / +6 | 0 | 0,291 (0,296) | 4,41 % | 0,03 % | 97,5 % | 78 px |
| Donnerb. Runde 1 `LONG_HOLD` | (0.100, -0.125, 0.200) | 0 / 4 / 12 | – | – | 15 (+5 Deckel) | 0,251 | 6,64 % | 0,41 % | 88,2 % | 38 px |
| Donnerb. a Kolbenhals | (0.100, -0.055, 0.170) | 0 / 4 / 12 | +16, -1, +10 | 0 / 0 / 0 | 0 | 0,260 (0,264) | 2,62 % | 9,34 % | 92,2 % | 49 px |
| **Donnerb. b Schulter** | (0.160, -0.070, 0.150) | -9 / 6 / 6 | +61, -16, -7 | -9 / +2 / -6 | 0 | 0,253 (0,258) | 6,54 % | 3,42 % | 94,2 % | 58 px |
| Donnerb. c Hüfte | (0.120, -0.125, 0.190) | -5 / 7 / 24 | +47, -64, +36 | -5 / +3 / +12 | 0 | 0,276 (0,281) | 3,73 % | 1,29 % | 93,8 % | 64 px |

In allen neuen Haltungen und allen Phasen (Ruhe, Gehen, voller Nachlauf beim Drehen, Rückstoß über die ganze Dauer):
Unterarm 0 Paare, Nahebene 0 Paare, offenes Ärmelende nie im Bild. Alle Bilder schneiden den unteren Bildrand
(wie jede Waffe im Spiel), a und b auch den rechten.

- **a Kolbenhals:** Die Waffe steht wie in Runde 1, nur die Hand ist an den Kolbenhals gerückt. Die Stulpe füllt 8 bis
  9 % des Bildes und verdeckt das Schloss; die Waffe selbst schrumpft auf die Hälfte. Beim Gewehr reicht die Mündung
  mit vollem Nachlauf 3 mm über die Reichweite.
- **b Schulter (Empfehlung für beide):** Kolben nach rechts außen aus dem Bild, Mündung 8 bis 9 Grad nach innen
  gegiert, weniger gerollt. Man sieht Lauf, Schloss und Abzugsbügel von der Seite, die Stulpe sitzt als Faust in der
  Ecke. Größter Anteil der Waffe am Bild bei kleiner Stulpe, Reichweite mit dem meisten Abstand zur Grenze, Fadenkreuz
  freier als in Runde 1.
- **c Hüfte:** tief und nah, stark gerollt. Lässt die Bildmitte am freiesten (Gewehr), aber die Hand ist beim Gewehr
  praktisch nicht zu sehen (0,03 %), die Waffe wirkt abgeschnitten statt gehalten.

## Rückstoß und Wiegen

| | Schub bei vollem Rückstoß (m) | Heben | Dauer | Verlauf |
| --- | --- | --- | --- | --- |
| Pistole (im Spiel, zum Vergleich) | (0, 0.012, -0.035) | 14° | 0,18 s (11 Ticks) | (1-u)² |
| Gewehr | (0, 0.006, -0.045) | 5° | 0,30 s (18 Ticks) | (1-u)² |
| Donnerbüchse | (0, 0.016, -0.055) | 12° | 0,42 s (25 Ticks) | (1-u)² · (1 - 2,2u): schwingt einmal etwa 5 % unter die Ruhelage |

Das Gewehr stößt gerade zurück und hebt kaum (langer, schwerer Lauf), die Donnerbüchse bäumt sich auf und fällt nach.
Beide Dauern liegen unter der Abklingzeit der Waffe (1,4 s und 0,5 s aus `balance.json`, nicht geändert). Im Spiel
gibt es heute eine einzige Rückstoßdauer (0,18 s) und keinen Nachschwinger; beides wären neue Darstellungswerte.

Wiegen und Nachlauf sind die des Spiels (Wiegen nur beim Gehen, 4 mm, Nachlauf höchstens 25 mm). Der Film zeigt eine
Sekunde Gehen mit vollem Tempo, eine halbe Sekunde Auslaufen, dann den Schuss im Stand.

## Für die Übernahme in `WeaponPose`

Rechnung mit Zeilenvektoren wie `System.Numerics`; `kick` 0..1:

    Hand  = Scale(-1, 1, 1) * RotZ(roll) * RotX(-(lift + recoilLift * kick)) * RotY(yaw)
            * Translation(grip + recoilShift * kick)
    Waffe = Translation(sitz) * Hand
    Unterarm wie bei der Pistole (ForearmTurn um denselben Drehpunkt zur selben Schulter)

Empfehlung Gewehr: `grip (0.142, -0.058, 0.120)`, `yaw -8`, `lift 6`, `roll 6`, `sitz (0, -0.075, 0.065)`,
`recoilShift (0, 0.006, -0.045)`, `recoilLift 5`.
Empfehlung Donnerbüchse: `grip (0.160, -0.070, 0.150)`, `yaw -9`, `lift 6`, `roll 6`, `sitz (0, -0.075, 0.035)`,
`recoilShift (0, 0.016, -0.055)`, `recoilLift 12`.

`haltungen.py` rechnet genau so und prüft die Rechnung an der Pistole gegen die Haltung aus Runde 1 (`assert`).

## Erzeugen

    blender --background --python design/proben/grafik/gewehr-donnerbuechse-839/runde-3/haltungen.py -- <fotos> [schritte]

Schritte: `sitz` (Abtastung, etwa eine Minute), `mass`, `bilder`, `filme` (drei Minuten), `beute`, `blatt`. Ohne
Angabe laufen alle außer `sitz`. `<fotos>` ist der Ordner mit den Spielfotos für die Beute-Szene wie in Runde 1.

## Bilder

- `vergleichsblatt-runde-3.png`: je Waffe links `LONG_HOLD` aus Runde 1, daneben a, b, c mit Messwerten.
- `ansichten/<waffe>-<haltung>-ich-sicht-854x480.png`, `sitz-<waffe>-zweite-kamera.png` (Sitz von der Seite, Regel 30).
- `filme/<waffe>-<haltung>.gif` (854 x 480, 30 Bilder je Sekunde, Echtzeit, 2,5 s), `phasen-<waffe>.png` und
  `einzelbilder/` (Gehen, Ruhe, Schuss, 2, 4 und 8 Bilder danach).
- `beute-runde-3.gif` und `ansichten/beute-*.png`: beide Modelle als Beute am Boden mit Schimmer (Regel 31), die
  Pistole als Maßstab dazwischen.

## Offen

- **Mündungsfeuer vorläufig:** Die gewählten Modelle haben kein `flash`-Teil. Der Film zeigt das der Pistole, an die
  Mündung versetzt (Donnerbüchse 1,6-fach), zwei Bilder lang. Ein eigenes Mündungsfeuer wäre Sache des Grafikdesigners.
- **Zweite Hand weggelassen:** Die Art Bible sieht keine vor. Einhändig am Kolbenhals ist für eine lange Waffe die
  größte Stilisierung dieser Probe.
- **Nur 5 mm Luft im Sitz.** Das reicht für Wiegen und Rückstoß (die Waffe bewegt sich mit der Hand), lässt aber keinen
  Spielraum für eine Bewegung der Waffe in der Hand (Spannen, Nachladen).
- **Die Mündung des Gewehrs liegt 50 bis 80 px neben der Bildmitte**, in jeder Haltung: In b reicht die Waffe vom Kolben bei z = 0,046 m bis 0,583 m vor
  die Kamera, die Grenze liegt bei 0,600 m (vor dem Schrumpfen). Weiter weg ginge nur mit einer anderen Grenze (Code).
- Bei vollem Rückstoß verschwindet die Stulpe in b für zwei Bilder aus dem Bild.
- Nachladen, Spannen und der Wechsel von und zu anderen Waffen sind nicht entworfen.
- Die Filme sind in Blender nachgestellt, nicht aus dem Spiel. Wie sich Haltung und Rückstoß beim Spielen anfühlen und
  ob sie zum Klang passen, zeigt erst der Einbau.
