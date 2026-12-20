# Beute-Modelle (Issue 1000): geweihte Munition, Schlüssel, Silber

Probestück außerhalb des Spiels. Je Art zwei Varianten (a, b). Alles per Skript: `beute_modelle.py` (Modelle, glb und Texturen nach `modelle/`), `bilder.py` (Blätter nach `bilder/`). Aufruf steht jeweils im Kopf der Datei (`blender --background --python ... -- <Ausgabeordner>`, absoluter Pfad).

## Werte (Spiel-Achsen, Ursprung = Fußmitte, Maße in Metern, nach Skalierung)

| Modell | Dreiecke | Breite x | Höhe y | Tiefe z | Farben (Textur 64 x 64) | Schwebehöhe im Spiel |
|---|---|---|---|---|---|---|
| munition_a (Patronenbund, drei Hülsen mit Lederband und weißem Kreuz) | 230 | 0,252 | 0,408 | 0,294 | 15 | 0,12 |
| munition_b (Munitionskasten, Eisen mit Messingecken, sechs Geschosse) | 216 | 0,324 | 0,270 | 0,199 | 13 | 0,12 |
| schluessel_a (Messing, Ringgriff) | 184 | 0,167 | 0,386 | 0,059 | 6 | 0,18 |
| schluessel_b (dunkles Eisen, Kreuzgriff mit Spitzen, Messingknauf) | 136 | 0,290 | 0,360 | 0,290 | 11 | 0,18 |
| silber_a (Münzstapel mit angelehnter Münze, Rautenzeichen) | 180 | 0,346 | 0,258 | 0,281 | 6 | 0 (liegt) |
| silber_b (drei Barren, Kreuzstempel) | 36 | 0,299 | 0,167 | 0,302 | 6 | 0 (liegt) |

Alle: geschlossene Netze (`check_closed.py`), Textur nur Palettenfarben, höchstens 15 Farben, keine Körnung (`textur_pruefen.py`).
Maßstab: Munition ist 1,2-fach, Silber 1,45- bis 1,5-fach größer als „echt“ (Konstante `SCALE`), weil 1 m aus 5 m nur etwa 68 Pixel ergibt; ein echtes Geldstück wäre dort 3 Pixel groß.

## Farben und Vergleich mit der Phiole

- Silber: Eisen 2 bis 7, kühl und hell; Messing nur Stufen 1 bis 4 und 6 (nicht die Stufenfarbe Messing 5), Eisen dunkel Stufen 0 bis 3 und 6, nie Eisen 4; Holz (Lederband) Stufen 0, 1, 2, 4, nicht die Stufenfarbe 3. Kein Rot außer der Phiole (Vergleichsstück, Farben aus `PickupView.cs`).
- Unterscheidung aus 5 m: Phiole = rot, Schlüssel = hohe dünne Form mit Ring oder Kreuz, Munition = Büschel heller Spitzen auf Messing oder dunklem Kasten, Silber = flach, breit, hellgrau.

## Bilder (`bilder/`)

- `blatt_alle.png`: alle sechs und Phiole, Maßstab neben dem Jäger (1,8 m), Nahaufnahme, Spiel aus 5 m und 8 m, 5-m-Ausschnitt vergrößert.
- `blatt_munition.png`, dazu `blatt_schluessel.png`, `blatt_silber.png`: je beide Varianten aus vier Blickwinkeln, im Spiel aus 5 m und 3 m (a, Phiole, b nebeneinander), 5 m vergrößert.
- `spiel_*_5m.png`, `spiel_*_3m.png`, `spiel_alle_5m.png`, `spiel_alle_8m.png`: Einzelbilder in Spielauflösung 854 x 480 (Augen 1,6 m, 70 Grad, Nebel, Körnung).

## Empfehlung

- Munition: **b** (Kasten). Die Silberspitzen über dem dunklen Kasten heben sich auch im Dämmer klar vom Boden ab, die Form ist breit und unverwechselbar. Bei a verschwimmen die braunen Teile (Band, Messing) im Dämmer, nur die drei Spitzen tragen.
- Schlüssel: **a** (Messing, Ring). Im Gegensatz zu b hebt sich das Messing auf dem dunklen Boden am deutlichsten ab; die Ringform liest man auch aus 5 m. Nachteil: nur 0,06 m dick, von der Seite ein Strich; im Spiel dreht er sich, das fällt kaum auf.
- Silber: **a** (Münzstapel). Die Münzform sagt „Geld“, die angelehnte Münze macht die Silhouette unregelmäßig. b liest eher als „Metallklotz“ und ist mit 36 Dreiecken ärmer.

## Offen

- Silber ist die schwächste Art aus 5 m: hellgrau auf Steinboden. Entweder Schwebehöhe und Glanz aus dem Spiel (Regel D5) oder weiter vergrößern.
- Das Lederband (munition_a) liegt farblich nahe an der Stufenfarbe Holz 3; falls das stört, Band auf Stoff oder Violett.
