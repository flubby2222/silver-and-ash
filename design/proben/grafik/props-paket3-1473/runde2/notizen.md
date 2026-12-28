# Props Paket 3 (#1473), Runde 2: Nachbesserungen an der Kerkerzelle

Probestücke außerhalb des Spiels. **Alle Raumbilder sind ein Nachbau in Blender**, kein Spielbild. Raum, Blickwinkel
und Aufstellung sind die aus Runde 1. Sechs Stücke sind geändert; Eisenkäfig und Hängekette sind unverändert.

## Erzeugen

    blender --background --python-exit-code 1 --python props.py     # modell/*.glb, *.png, kennzahlen.json
    blender --background --python-exit-code 1 --python bilder.py    # alle Bilder (-- --nur abnahme,gitter)

Beide Skripte laden die aus Runde 1 (`../props.py`, `../bilder.py`) und ersetzen nur, was sich ändert.

## Bilder

| Bild | Zeigt |
|---|---|
| `abnahme.png` | die Zelle, 854 × 480 |
| `vergleich_r1_r2.png` | Runde 1 gegen Runde 2: Zelle, Gitter, neun Meter, jedes geänderte Stück |
| `neun_meter.png` | alle Stücke aus 9 m |
| `blick_durchs_gitter.png` | vom Gang durch die Tür in die Zelle |
| `groessen.png`, `kneiftest.png` | Maßstab neben Jäger und Gorm; 1/8-Verkleinerung |

## Was sich geändert hat

| Stück | Änderung | Dreiecke Runde 1 → 2 |
|---|---|---|
| Strohbett | Wolldecke als geschlossene Stoffbahn: sieben Bahnen mit Faltenrücken und Tälern, ungleicher Saum, hängt über die Vorderkante, zwei Webstreifen; grau gegen das gelbe Stroh, Kopfhälfte bleibt Stroh | 596 → 568 |
| Wand mit Ketten | gemauerte Spitzbogen-Nische statt aufgesetzter Quaderplatte, größere und weniger Kettenglieder | 912 → 868 |
| Wand mit Ketten (Gorm) | dieselbe Nische in Gorms Maß, Fußkette kürzer | 996 → 980 |
| Gittertür | Stäbe 9,5 statt 7 cm; heller Streifen mit fast schwarzer Kante, zur Zellenseite eine Stufe heller | 428 → 428 |
| Teller mit Krug | Krug höher, bauchiger, blasses Steinzeug mit dunkler Mündung; heller Tellerrand, höheres Brot | 312 → 312 |
| Kerkerkette | größere Kugel mit stumpfem Oberlicht, weniger und größere Glieder mit hellen Oberseiten | 560 → 480 |

## Nische statt Übergang in die Wand

Gewählt ist die **eigene, gemauerte Nische**. Die Katakombenräume haben verschiedene Wandtexturen
(`catacomb_wall` bis `_f`), und deren Fugen richten sich nach der Welt, nicht nach dem Stück. Ein Wandfeld, das
unsichtbar übergehen soll, träfe deshalb im Spiel nur zufällig. Die Nische ist dagegen absichtlich abgesetzt: Gewände
aus Lang- und Kurzsteinen, Keilsteine, Grund in der Steinteilung von `catacomb_wall_f`, zwei Stufen dunkler, Schatten
unter Bogen und linker Laibung. Die Spitzbogenform ist die der Türen (P5).

## Prüfungen

- `check_closed.py`: alle geänderten Modelle, Käfig und Hängekette geschlossen, 0 offene Kanten. Die Kettenwände haben
  je 14 Kanten mit mehr als zwei Flächen (wie Runde 1).
- `textur_pruefen.py`: 9 bis 24 Farben, alle aus `../palette.json`, keine fremden.
- Palette: kein Rot, Gold, Violett oder andere Stufenfarben.

## Schwächen

1. **Kein Spielbild.** Licht und Nebel sind nachgebaut; wie dunkel der Gang hinter dem Gitter wirklich ist, zeigt erst
   das Spiel.
2. **Neun Meter:** Teller, Bodenkette und Handfesseln bleiben schwach. Der Krug ist jetzt ein heller Fleck, die Kugel
   ein größerer dunkler Umriss; die flachen Stücke gehen im Nebel weiter fast unter.
3. **Gitter von innen:** besser als Runde 1, aber der Abstand zum Gang ist nur wenige Helligkeitsstufen.
4. **Krug:** das hellste lose Stück im Raum. Er könnte den Blick ziehen wie etwas zum Aufheben.
5. **Decke:** die Längsstreifen lesen als Falten, aber auch ein wenig wie Matratzenstoff; die Falten sind zum Teil
   gemalt.
6. **Gorm-Nische:** 3,02 m breit und 3,87 m hoch; sie braucht in der Raumvorlage ein freies Wandstück, und der Bogen
   ist mit drei Keilsteinen je Seite eher rund als spitz.
7. `eisenkaefig` und `haengekette` überlappen sich im Abnahmebild um 20 × 47 px (wie Runde 1).
8. P1: beide Kettenwände, Strohbett und Kerkerkette liegen über dem Richtwert 400 (Richtlinie des Issues: 600 bis
   1 000); Atlanten 256 × 256.
