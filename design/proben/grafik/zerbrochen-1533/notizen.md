# Zerbrochene Zustände zu den Props-Paketen 2, 3 und 4 (#1533)

Probestück außerhalb des Spiels. Urteil zu Runde 1 (24.12.2026, „Nach Empfehlung“): angenommen sind Sarg und
Sargstapel, Strohbett, Teller mit Krug, Betbank in beiden Stufen und der zerbrochene Karren; diese Modelle sind seit
Runde 1 unverändert. Runde 2 ersetzt `karren_angeschlagen`, `regal_angeschlagen` und `regal_zerbrochen`; das
Urteil zu den beiden angeschlagenen steht aus. Runde 3 (noch nicht beurteilt) bessert `regal_zerbrochen` und
`sarg_zerbrochen` nach. `zerbrochen.py` baut die Modelle aus den heilen Netzen der
Pakete (gleiche Maler, gleiche Palette, gleiche Knotennamen und Drehpunkte), `bilder.py` die Blätter. Die Ordner
`props-paket2-1465`, `props-paket3-1473` und `props-paket4-1516` auf diesem Branch sind Kopien der Vorlagen.

## Liste aller Stücke

| Paket | Stück | Zerbricht | Grund / Stand |
|---|---|---|---|
| 2 | Sargstapel | ja | Holz; neu: `sargstapel_zerbrochen`, Teilung als `sarg` + `sarg_zerbrochen` |
| 2 | Sarkophag zu | nein | Stein |
| 2 | Sarkophag offen | nein | Stein |
| 2 | Altar | nein | Stein |
| 2 | Trauernde Statue | nein | Stein |
| 2 | Kohlebecken | nein | Eisen |
| 2 | Knochenhaufen | nein | Knochen, weder Holz noch Ton |
| 2 | Schädelgruppe | nein | Knochen |
| 3 | Wand mit Ketten | nein | Stein und Eisen |
| 3 | Wand mit Ketten (Gorm) | nein | Stein und Eisen |
| 3 | Kerkerkette | nein | Eisen |
| 3 | Eisenkäfig | nein | Eisen |
| 3 | Hängekette | nein | Eisen |
| 3 | Gittertür | nein | Eisen |
| 3 | Strohbett | ja | Holzgestell; neu: `strohbett_zerbrochen` |
| 3 | Teller mit Krug | ja | Holz und Ton; neu: `teller_zerbrochen` |
| 4 | Karren | ja, zwei Stufen | Holz; neu: `karren_angeschlagen`, `karren_zerbrochen` |
| 4 | Regal | ja, zwei Stufen | Holz; neu: `regal_angeschlagen`, `regal_zerbrochen` |
| 4 | Betbank | ja, zwei Stufen | Holz; neu: `betbank_angeschlagen`, `betbank_zerbrochen` |
| 4 | Kamin | nein | Stein |
| 4 | Grabkreuz | nein | Stein |
| 4 | Kronleuchter | nein | Eisen |
| 4 | Teppich | nein | Stoff |
| 4 | Bücherstapel | nein (offene Frage) | Papier und Leder: weder Holz noch Ton; umwerfen wäre möglich |

Nicht neu gebaut: Paket 1 (Fass, Kürbis, Kistenstapel, Tisch, Stuhl, Eimer, Urne) hat abgenommene Zustände aus
#1418. Der Branch `chore/zerbrechen-rest-1457` enthält nur den Effekt-Code für Paket 1 (Tisch mit zwei
Schadensstufen, Kisten einzeln, Eimer, Stuhl) und deckt kein Stück der Pakete 2 bis 4 ab.

## Vorschlag zur Teilung: Sargstapel

Als vier Särge ins Level statt als ein Modell: `sarg` (heil, 100 Dreiecke, derselbe Bau wie im Stapel) und
`sarg_zerbrochen`. Dann zerbricht jeder Sarg einzeln wie die Kisten. `sargstapel_zerbrochen` ist der Ersatz, falls
der Stapel ein Stück bleibt. Der Stapel führt schon die Knoten `coffin_1` bis `coffin_4`.

## Dreiecke (Richtwert Props 400)

| Modell | Dreiecke |
|---|---|
| sarg | 100 |
| sarg_zerbrochen | 422 (Runde 1: 386) |
| sargstapel_zerbrochen | 970 |
| strohbett_zerbrochen | 672 |
| teller_zerbrochen | 432 |
| karren_angeschlagen | 1052 (Runde 1: 1048) |
| karren_zerbrochen | 1044 |
| regal_angeschlagen | 880 (Runde 1: 812) |
| regal_zerbrochen | 492 (Runde 1: 486) |
| betbank_angeschlagen | 436 |
| betbank_zerbrochen | 444 |

## Runde 2

- **Karren angeschlagen:** Das rechte Rad ist unten weggebrochen. Der Karren kippt 14 Grad um die Standfläche des
  linken Rades und liegt rechts auf den Speichenstümpfen; rechte Deichsel abgebrochen, Felgenstück, Spaten und ein
  Sack liegen davor.
- **Regal angeschlagen:** Der zweite Boden ist mittig durchgebrochen und hängt als V, Schädel, Rollen und Bücher
  liegen im Knick. Darüber fehlt die Rückwand, das Gestell ist um 4 Grad verzogen (dafür 12 Prozent schmaler, damit
  es in der Zone des heilen Stücks bleibt).
- **Regal zerbrochen:** zwei Stümpfe der Wangen, Böden, obere Wange und Deckel übereinander, ein Brett schräg auf der
  Kiste, Giebel mit den Löchern obenauf, Bücher und Schädel verstreut.

## Runde 3

- **Regal zerbrochen:** Deckel und Giebel sind nach rechts abgerutscht und liegen auf dem rechten Stumpf, der Giebel
  mit den Löchern nach vorn. Ein hinteres Brett kreuzt die anderen, die Schriftrollen liegen ganz unten.
- **Sarg zerbrochen:** Der Deckel ist am Bruch durchgebrochen. Beide Hälften sind zum Bruch hin in den Kasten
  gesackt und liegen an beiden Enden auf (größte Luft unter einem Ende 4 cm). Die Kopfhälfte ist kürzer als vorher,
  der Schädel bleibt frei. Die Särge im Stapel sind unverändert.

## Prüfungen

- `truemmer_pruefen.py` mit „Stütze“: Die Berührungspunkte müssen den Schwerpunkt von oben umschließen (bis 0,12 m
  Auskragung), und wer den Boden nicht berührt und nicht hängt, hat höchstens 0,30 m Luft unter dem Schwerpunkt. Ein
  gemeinsam bewegtes oder verzogenes Gefüge zählt als ein Körper.
- Angenommene Befunde stehen mit Stelle, Art, Messwert und Grund als `AUSNAHMEN` im Prüfer (Betbank, Karren
  zerbrochen, Sargstapel, Kistenstapel). Sie werden ausgegeben, zählen aber nicht; `--ohne-ausnahmen` zählt sie mit.
  Ein größerer oder ein neuer Befund an anderer Stelle fällt weiter auf.
- Betbank, nachgesehen: angeschlagen sind rechte Sitzhälfte und Pult rechts an der Wange fest. Zerbrochen ist das
  gemeldete Teil ein loses Lehnenbrett auf zwei Brettkanten, also nicht angenagelt.
- Die Gegenprobe „nur mit dem Ende aufgelegt“ legt das Teil seit Runde 3 so, dass es nach außen ragt (vorher konnte
  es in den Haufen zurückragen und dort wirklich aufliegen).
- `check_closed.py`: keine offenen Kanten. `textur_pruefen.py`: keine Farbe außerhalb der Palette.

## Blätter

`blaetter/runde3.png` (vorher und nachher: vorn, hinten, Seite, 3 m), `runde2.png` (heil, Runde 1 und Runde 2 nebeneinander), `runde2_raum.png` (3 m und 6 m), `uebersicht.png`,
`paar_*.png` (2 m und 9 m), `ansicht_*.png` (vorn, Seite, hinten, schräg oben), `raum.png` und
`raum_zerbrochen_854x480.png`, `bestand.png` (neben den angenommenen Trümmern aus #1418). Alle Bilder sind
Blender-Nachbauten, keine Spielbilder. Für `runde2.png` braucht `bilder.py` die Modelle aus Runde 1 (Commit
07bcdd59), für `runde3.png` die aus Runde 2 (Commit 2516fa6a). `uebersicht`, `paar_*`, `ansicht_*`, `raum*` und
`bestand` sind nach Runde 3 neu gerendert.

## Bekannte Schwächen

- Auf 9 m versinken alle Stücke im Nebel; dort unterscheidet fast nur der Umriss.
- Teller mit Krug ist klein: auf 9 m bleiben zwei helle Flecken.
- Karren angeschlagen: Die Schieflage ist von vorn und hinten deutlich, von der Radseite kaum; dort erzählt nur das
  unten offene Rad den Bruch.
- Regal zerbrochen: Der Haufen bleibt flächig und schmal (Tiefe 0,47 m); von der Seite liest er sich als Stapel.
- Sarg zerbrochen: Die eingesackten Hälften verdecken das Innere stärker und stehen kaum noch über den Rand, der
  Bruch liest sich auf 3 m leiser als mit dem hochstehenden Deckel. Die Lücken in den Wänden bleiben von hinten dunkel.
- Fast alle Zustände liegen über dem Richtwert von 400 Dreiecken, weil die Teile des heilen Stücks weiterverwendet
  werden.

## Nötige Kopie

`tools/models/prop_bausteine.py` ist auf diesem Branch die Fassung der Pakete 4 und 5 (mit `max_farben` und
`leuchtend`), dazu `prop_formen.py`, `prop_maler.py` und `probe_raum.py`. Kommt ein Paket-Branch zuerst auf `main`,
gilt dessen Stand.
