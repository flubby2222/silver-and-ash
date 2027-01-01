# Props-Paket 5 gekürzt (#1544): Fassstapel, Statue, Laterne, Spinnweben, großer Kerzenständer

Probestücke außerhalb des Spiels. **Alle Bilder sind ein Nachbau in Blender** (854 × 480, 70° senkrecht, Augen 1,6 m,
Nebel und Punktmuster wie im Spiel), kein Spielbild. Eingebaut ist nichts; der Einbau kommt nach dem Urteil des Menschen.

## Erzeugen

    python tools/blender-start.py --temp tmp/t design/proben/grafik/props-kuerzen-1544/kuerzen.py

Schreibt nach `modell/`. Vorlage sind `../props-paket5-1521/props.py` (Runde 1) und `../props-paket5-1521/runde2/props2.py`
(Spinnweben A, zerbrochener Fassstapel): gleiche Maße auf 1 cm, gleiche Knoten und Ansatzpunkte. Der Vergleich steht in
`bilder.py` (Aufruf im Kopf der Datei).

## Dreiecke

| Stück | abgenommen | gekürzt | Richtwert |
|---|---:|---:|---:|
| Fassstapel heil | 992 | 380 | 400 |
| Fassstapel zerbrochen | 876 | 596 | 600 |
| Kopflose Statue | 536 | 400 | 400 |
| Laterne | 590 | 386 | 400 |
| Spinnweben A | 496 | 396 | 400 |
| Großer Kerzenständer | 796 | 400 | 400 |
| zusammen | 4286 | 2558 | 2600 |

## Wo gespart ist

- **Fassstapel heil:** ein Körper je Fass (116 Dreiecke), Reifen, Deckel und Brandzeichen sind gemalt.
- **Fassstapel zerbrochen:** Dauben des halben Fasses innen gerade, Deckel mit 18 Dreiecken, Reifen mit dreieckigem
  Querschnitt. Die vier losen Dauben sind unverändert, an ihnen sieht man die Wölbung.
- **Statue:** Gewand und Kragen sind ein Körper, die Ärmelbehänge sind Keile, die Splitter haben je 8 Dreiecke.
- **Laterne und Kerzenständer:** dreikantige Stäbe (`dreikantzug`), schlanke Kettenglieder (`glied_schlank`), Schaft mit
  vier Ecken, Kerzen mit weniger Ecken. Zahl und Ort der Kerzen sind gleich.
- **Spinnweben:** die zwei innersten Ringe und die kurzen losen Fäden sind gerade, alle Fäden gleich dick wie vorher.
  Neue Palettenreihe `Webgrau` mit zwei Tönen, zurückgerechnet aus der Vorschau `spinnweben-vorher-nachher.png`.

## Abweichungen vom abgenommenen Stand

- **Fassstapel heil:** Die Eisenreifen laufen jetzt rundum durch und fallen mehr auf. In der abgenommenen Fassung waren sie nur stellenweise zu sehen. So passen sie besser zum zerbrochenen Zustand, aber es ist eine sichtbare Abweichung. Das Brandzeichen ist schärfer und eckiger.
- **Fassstapel zerbrochen:** Der Reif am stehenden Fass ist dunkler und rostiger, der lose Reif am Boden ebenso.
- **Laterne:** Die vier Bögen und die Querstreben sind fleckiger, auf dem Dach liegen schräge Lichtflecken. Die kleine Öse über dem Dach ist dunkler. Aus 2 m sieht man das kaum.
- **Großer Kerzenständer:** Der Schaft hat vier Kanten, man sieht mehr Rost. Die Tropfschalen sind flacher, die kleinen Kerzen schmaler.
- **Kopflose Statue:** Der Kragen ist eine glatte Schräge, die vier kleinen Steinsplitter sind spitzer.
- **Spinnweben:** Im grauen Ton heben sie sich aus 5 m schwächer von der Wand ab als im gelblichen. Die Fäden sind gleich dick.

## Geprüft

- Zweimal gebaut, alle 13 Dateien gleich. `check_closed.py`: 0 offene Kanten an allen sechs Modellen.
- `textur_pruefen.py` mit `palette.json`, höchstens 32 Farben: sechsmal OK. Texeldichte im Median 55 bis 65 px/m; die
  Spinnweben sind einfarbig gemalt und haben keine.
- `truemmer_pruefen.py`: am zerbrochenen Fassstapel schwebt nichts, nichts ragt über die Maße des heilen.
- `ebenen_pruefen.py`: kein Flimmern. Die abgenommene Laterne flimmerte noch an der Öse (196 mm²).

## Offen für den Einbau

- Kein Stück bringt ein eigenes Leuchten mit. Die Flammen brauchen die Ansatzpunkte `anchor_flame_0` (Laterne) und
  `anchor_flame_0` bis `_5` (Kerzenständer); sie sitzen wie in der Vorlage (Regel 47).
