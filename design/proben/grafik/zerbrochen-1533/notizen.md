# Zerbrochene Zustände zu den Props-Paketen 2, 3 und 4 (#1533)

Probestück außerhalb des Spiels, noch nicht beurteilt. `zerbrochen.py` baut die Modelle aus den heilen Netzen der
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
| sarg_zerbrochen | 386 |
| sargstapel_zerbrochen | 970 |
| strohbett_zerbrochen | 672 |
| teller_zerbrochen | 432 |
| karren_angeschlagen | 1048 |
| karren_zerbrochen | 1044 |
| regal_angeschlagen | 812 |
| regal_zerbrochen | 486 |
| betbank_angeschlagen | 436 |
| betbank_zerbrochen | 444 |

## Prüfungen

- `truemmer_pruefen.py` (Zone, Boden, Auflage): alle zehn Zustände OK, Vergleich gegen die heilen Stücke. In der
  Gegenprobe wird beim Regal das angehobene Teil nicht als schwebend gemeldet (das große Oberteil berührt auch
  angehoben noch die hohe Wange).
- `check_closed.py`: keine offenen Kanten.
- `textur_pruefen.py`: keine Farbe außerhalb der Palette des jeweiligen Pakets.

## Blätter

`blaetter/uebersicht.png` (alle Stände je Stück), `paar_*.png` (2 m und 9 m nebeneinander), `ansicht_*.png` (vorn,
Seite, hinten, schräg oben), `raum.png` und `raum_zerbrochen_854x480.png` (Spielauflösung), `bestand.png` (neben den
angenommenen Trümmern aus #1418). Alle Bilder sind Blender-Nachbauten, keine Spielbilder.

## Bekannte Schwächen

- Auf 9 m versinken alle Stücke im Nebel; dort unterscheidet fast nur der Umriss.
- Teller mit Krug ist klein: auf 9 m bleiben zwei helle Flecken, Krughals und Henkel sind nur aus der Nähe zu lesen.
- Karren und Regal angeschlagen unterscheiden sich auf 9 m nur wenig von heil (Sack und Brett, schiefer Boden); beim
  Karren liegt das schiefe Rad vom Betrachter oft verdeckt.
- Regal zerbrochen liest eher als eingestürztes Gerüst als als Haufen; das schräge Oberteil liegt nur an zwei Kanten auf.
- Fast alle Zustände liegen über dem Richtwert von 400 Dreiecken, weil die Teile des heilen Stücks weiterverwendet
  werden.

## Nötige Kopie

`tools/models/prop_bausteine.py` ist auf diesem Branch die Fassung der Pakete 4 und 5 (mit `max_farben` und
`leuchtend`), dazu `prop_formen.py`, `prop_maler.py` und `probe_raum.py`. Kommt ein Paket-Branch zuerst auf `main`,
gilt dessen Stand.
