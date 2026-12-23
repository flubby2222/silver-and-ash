# Bildprobe Minimap (#992)

Nur Entwurf, kein Einbau. Bilder: `bogen.png` (Entwürfe nebeneinander, vier Erkundungsstände), je Entwurf `A|B|C_854|1280|1920|kampf|hellwand|klein.png`, `meldung-ueber-karte.png`.

## Kurzauftrag

1. Was: feste Karte unten links an Stelle der Itemanzeige. 2. Wo: im HUD, ständig sichtbar, 854 × 480 aufwärts. 3. Wer: der Jäger liest sie im Laufen und im Kampf. 4. Alter: wie der übrige HUD (Silberrahmen mit Nieten). 5. Stimmung: Grundriss auf dunklem Grund, still. 6. Gehört dazu: Räume, Wände, Türen, Schloss, Schädel, Truhe, Teleporter, Standpfeil. Vorbild: die große Karte und die Rahmen im Spiel.

## Die Entwürfe

| | A Ganze Karte | B Ausschnitt | C Mitdrehend |
|---|---|---|---|
| Norden | fest | fest (wie große Karte) | Blickrichtung oben, „N“ am Ring |
| Maßstab (Flächenpixel je Zelle) | 4,6 früh, 2,5 Mitte, 1,6 spät | 8 | 8 |
| Sichtfeld | alles Entdeckte | 17 × 13 Zellen (35 × 27 m) | Kreis 14,5 Zellen (29 m) |
| Ziele außerhalb | entfällt | kleine Zeichen am Rand | kleine Zeichen am Rand |
| Fläche (Flächenpixel) | 128 × 128, 4,0 % | 144 × 112, 3,9 % | 124 × 124, Achteck 3,1 % |

## Empfehlung: B

Zeichen und Räume bleiben in jedem Erkundungsstand gleich groß und lesbar, Norden stimmt mit der großen Karte überein, und bekannte Schlösser, Bosstor und Teleporter zeigen ihre Richtung am Rand. Den Überblick gibt weiter die große Karte.

## Zeichen (in Flächenpixeln; bei 854 × 480 gleich Bildpixeln)

Schloss 9 × 10, Schädel 9 × 10, Truhe 11 × 8, Teleporter-Raute 9 × 9, Randzeichen 7 × 7 bis 7 × 8, Standpfeil etwa 12 × 12, Tür 6 × 6 (bei B und C). Schloss, Schädel und Truhe folgen den Formen aus `MapView.cs`. **Die große Karte zeichnet keine Teleporter**; verwendet ist die blasse Raute aus dem Reisefenster.

Farben: Karteninhalt 24 Farben, alle aus `hauptpalette.json` (vom Skript geprüft), jeweils die nächste Stufe zur Farbe der großen Karte, deckend, ohne Glättung. Ab 4 Pixeln je Zelle: dunkle Fläche mit heller Wandkante (in A nur im frühen Stand). Rahmen und Grund sind die vorhandenen HUD-Farben (A und B: Teil `frame_item_0` neunfach geteilt; C: Achteck in denselben Silberstufen, Nieten aus `tools/hud/hud_nieten.py`).

## Überdeckung

| Nachbar | Lage (Flächenpixel) | Ergebnis |
|---|---|---|
| Ausrüstungskarte links, längster Stand (17 Teile) | endet bei Zeile 251 | frei (Karte beginnt ab Zeile 346) |
| Ausdauerleiste | ab x 247 (854), x 204 (768 breit) | frei (Karte endet bei x 150) |
| Waffen, Münzen, Lebensleiste | rechts und oben | frei |
| Aufsammel-Meldung | heute Spiellage der Karte | **muss nach oben**: Zeilen 340 bis 356 (B), siehe `meldung-ueber-karte.png` |
| Vier Itemfelder unten links, auch bei 640 × 480 | gleiche Stelle | **überdeckt**: erst #993, dann die Karte (`*_klein.png`) |

HUD-Fläche gesamt mit Karte etwa 8 % von 854 × 480 (Schätzung aus den Rahmenmaßen), Richtwert unter 10 %.

## Schwächen

- B zeigt nur die Umgebung; große Räume sind angeschnitten.
- A ist spät im Lauf zu klein (Räume 4 bis 12 Pixel, Zeichen und Standpfeil decken sie zu).
- C hat beim Drehen treppige Kanten und eine andere Ausrichtung als die große Karte.
- Alle: Die Karte liegt auf dem linken Ärmel und ist gut viermal so groß wie die vier Itemfelder.
- 640 × 480: Der HUD wird dort verkleinert (0,83), einzelne Pixelzeilen der Zeichen fallen weg; noch lesbar.
- 1280 × 720: Maßstab 1,5, Pixel abwechselnd 1 und 2 breit, wie beim ganzen HUD.

## Nicht geprüft

Bewegung (Scrollen, Drehen), Verhalten im Nebel-Effekt des Spiels, Koop mit zweitem Spieler. Kampfbild (Testarena) und helle Wand (Geheimraum) tragen die Kartendaten anderer Szenen; die Erkundungsstände sind per Skript gesetzt (Seed 1, `kartendaten.cs`).

## Offen für die Leitung

ADR 0005 und 0011 schließen eine dauerhafte Minimap aus; #992 widerspricht dem. Das braucht die Entscheidung des Menschen (Leitplanken-PR).

## Neu erzeugen

`dotnet build src/SilverAndAsh.Game`, dann mit Blenders Python (numpy):

`"<Blender>\5.3\python\bin\python.exe" -I design/proben/grafik/minimap-992/minimap_probe.py`

Fotos (`--photo --hidden`) und fehlende `kartendaten.json` erzeugt das Skript selbst.
