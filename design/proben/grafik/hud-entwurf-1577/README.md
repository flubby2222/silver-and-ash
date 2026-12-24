# Entwurf: HUD, Inventar und Pausenmenü (#1577)

Bilder auf echten Spielbildern, kein Einbau. **Gewählt am 2026-12-25:** „Hud A, Inventar: A, Pause Menü B, Die platzierung der Nieten sollte bei allen nachgebessert werden.“ Runde 2 setzt die Nieten neu; Form, Farben und Aufteilung sind unverändert.

Gemeinsame Form: **Spitzbogen und Lanzenspitze** aus Silber in festen Stufen, dazu **Blutglas** (rote Rautenscheiben in Bleiruten) für alles, was Leben ist.

| Teil | Bilder in `ansichten/` | Beschreibung |
|---|---|---|
| **HUD A „Lanze“** | `hud_a_*` | Wappenschild mit großer Zahl oben links, daraus die Lanze aus Blutglas; Waffen als Arkade. Verdeckt 8,5 % (854 x 480) und 8,1 % (1920 x 1080), mit offener Tasche 10,2 % und 9,7 % |
| **Inventar A „Schrein“** | `inventar_a_*` | ganzes Fenster, das gewählte Stück groß in der Mitte |
| **Pause B** | `pause_b_*` | hohes Seitenfenster links mit den Lebensscheiben (je 25 Leben eine) |
| Schnellwechsel | `schnellwechsel_*` | Vorschlag zu HUD A, vom Menschen noch nicht beurteilt |
| Blätter | `blatt_nieten`, `blatt_lebensbalken`, `blatt_gegnerbalken` | Nieten Runde 1 gegen Runde 2; 75/100, 20/100, 177/235 (rechts Fassung B); Gegnerbalken oben heute, unten neu |

HUD B, Inventar B und Pause A bleiben als Option im Skript (`--nur hud_b,inventar_b,pause_a`); ihre Bilder aus Runde 1 liegen im Commit 18d8407d.

## Nieten

Die Setzregel steht in der Art Bible („Nieten sind Pflicht“) und wird von `tools/design/metall.py` ausgerechnet: Mitte auf der Mittellinie des Metalls, an Ecke, Bogenansatz und Spitze, dazwischen gleichmäßig geteilt, Farbe wie der Rahmen, kein Überstand. Wo ein Rahmen zu schmal ist, wird er zu einem Knoten oder Eckblech verstärkt. Jeder Lauf prüft das Ergebnis (`nieten_pruefen`) und nennt Verstöße. Ohne Nieten bleiben Erfahrungsleiste, Trennstriche und Gegnerbalken: Sie sind dünner als die kleinste Niete.

## Die acht Punkte des Menschen

| Punkt | Antwort im Entwurf |
|---|---|
| „Hud design, sowie Menü, Inventar brauchen rework“ | HUD A, Inventar A, Pause B |
| „HP Zahl ist komisch platziert“ | eigener Platz: groß im Schild am Kopf des Balkens, Höchstwert klein darunter |
| „HP Balken … haben kein stil“ | Blutglas in einer Lanze; unter 25 % wird der Schild rot |
| „Itemliste im inventar ist nur text“ | alle acht Gegenstände als drehende Spielmodelle in Nischen, Stufenfarbe als Fußlinie |
| „Layout inventar gefällt mir nicht“ | Schrein: links Waffen und Tasche, Mitte das gewählte Stück, rechts Gegenstände und Werte |
| „Schlüssel und Münz symbole … 3D objekte, die sich drehen“ | die Modelle der Aufnahme (`schluessel_a`, `silber_a`) |
| „Elite & Elite+ ja. Normal passt stilistisch noch nicht.“ | dieselbe spitze Form in schlichtem Eisen, ohne Gold und Stein; Größe unverändert, Elite und Elite+ unberührt |
| „Das wechseln aus dem inventar ist umständlich und im kampf gefählich“ | siehe unten |

**Schneller Wechsel:** Q halten klappt die Tasche über den Waffen auf, eine Ziffer (1 bis 6) tauscht sofort: Nahkampf gegen Nahkampf, Fernwaffe gegen die Waffe in der Hand. Laufen, Zielen und Schlagen gehen dabei weiter, die Welt wird nicht langsamer (Koop), Loslassen schließt.

## Einbau

**Klein und voneinander unabhängig (passt ins Release am 27.12.)**

| Teil | Wo | Aufwand |
|---|---|---|
| 1. Schlichter Gegnerbalken | `EnemyLifeBarView` (Form und Farben; das Maß 40 x 5 bleibt) | sehr klein, kein neues Bildteil |
| 2. Eigener Lebensbalken A samt Zahl, Erfahrung und Stufe | neue Atlas-Teile, `HudLayout`, `LifeBar`; `HudLayoutTests` und `LifeBarTests` ziehen mit | klein bis mittel |

Für 2 gilt: Die Nieten bei 50, 150 … Leben setzt wie bisher das Spiel (`life_rivet`), jetzt oben und unten, denn der Balken wächst. Alle anderen Nieten sind Teil der Bilder. Die Atlas-Teile kommen am einfachsten aus `metall.py` selbst, dann stimmt die Setzregel ohne Nachbau.

**Mittel, danach**

| Teil | Wo |
|---|---|
| 3. Pause B | `MenuLayout`, `MenuView`: Tafel links statt in der Mitte, Bogen als Atlas-Teil, Auswahl als goldene Lanze. Die vier Scheiben zeigen das Leben und brauchen es deshalb im Menü; ihre Zahl bei mehr als 100 Leben ist offen. Einstellungen und Titel nutzen dieselbe Tafel und müssen mitziehen oder ihre alte behalten |
| 4. Waffenfelder als Arkade, Ausdauer mit Spitzen, Geldfeld | Atlas-Teile und `HudLayout`; das gewählte Feld samt Nieten golden, zuletzt gezeichnet |
| 5. Drehende Modelle (Münze, Schlüssel, Gegenstände) | `WeaponPictureView` rendert schon drehende Waffenbilder; es kennt nur `WeaponKind` und muss auch andere Modelle annehmen |

**Groß, eigene Issues**

| Teil | Warum |
|---|---|
| 6. Inventar A „Schrein“ | `InventoryWindow` und `MenuLayout` neu; braucht 5 für die Gegenstände und größere Bildfelder als die heutigen 32 x 24 (das Fenster in der Mitte misst 190 x 150). Auswahl erst anzeigen, dann anlegen, damit der Vergleich etwas nützt |
| 7. Schnellwechsel mit Q | neue Eingabe im Tick, Regel in `Core`, Tests, Anzeige |
| 8. Minimap C | #1463; der Platz unten links ist freigehalten. Ihr Ring ist hier nach der Setzregel neu gezeichnet und sollte beim Einbau so übernommen werden |

Reihenfolge: 1, 2, 3, 4, 5, 7, 6. Der Schrein füllt das ganze Fenster und entschärft den Wechsel im Kampf nicht („im kampf gefählich“); das leistet nur der Schnellwechsel, deshalb steht 7 vor 6.

## Schwächen

- Rahmen, die schmaler sind als ihre Niete, wachsen nach innen: Die Niete sitzt dann auf der Mitte des verstärkten Metalls, bei 1920 x 1080 ein bis zwei Pixel innerhalb der Mitte des ungestörten Rahmens.
- In 854 x 480 sind die Nieten drei bis vier Pixel groß und wirken eher als Punkte; der Stufenraute bleibt dort wenig glatter Rahmen, für zweistellige Stufen ist sie eng.
- Im Inventar trägt jedes der 18 Felder fünf Nieten, zwischen Nachbarfeldern stehen sie paarweise. Wem das zu dicht ist: Die Felder können sich wie im HUD die Pfosten teilen, das änderte aber die Aufteilung.
- Bei der Drehung stehen flache Stücke (Axt, Schild, Auge, Blutegel) kurz auf der Kante und sind dann kaum zu erkennen. Abhilfe beim Einbau: hin und her schwenken statt ganz herum.
- Der Rosenkranz ist in 854 x 480 dünn, der Blutegel dunkel; der Entwurf hellt ihn auf. Mehr als acht verschiedene Gegenstände brauchen Blättern.
- Der Ring der Karte ist über das Bild der Vorlage gezeichnet; zwischen Raum und Ring bleibt deshalb ein dunkler Spalt.
- Der offene Fertigkeitspunkt („1 skill point“), Bossbalken und Zustände am Spieler sind nicht gezeichnet. Der Bossbalken beginnt heute bei 300 Einheiten, die Lanze endet bei 235 Leben bei etwa 272.
- Die Vergleichswerte der Büchse („Shots“, „Reload“) sind Platzhalter, keine Werte aus `balance.json`.
- Alle Bilder nutzen dieselbe Szene. Auf hellem Grund ist nur der Teil über dem Ärmel geprüft.

## Neu rechnen

```
"<Blender>/5.3/python/bin/python.exe" -X utf8 design/proben/grafik/hud-entwurf-1577/entwurf.py --gross
"<Blender>/5.3/python/bin/python.exe" -X utf8 design/proben/grafik/hud-entwurf-1577/entwurf.py --nietenblatt <Ordner mit den Bildern der Runde 1> --aus <Ordner der Runde 2>
"<Blender>/5.3/python/bin/python.exe" -X utf8 design/proben/grafik/hud-entwurf-1577/entwurf.py --film --nur hud_a --aus tmp/film
ffmpeg -framerate 25 -i tmp/film/b%03d.png -c:v libx264 -crf 20 -pix_fmt yuv420p drehung_hud_a.mp4
```

Bausteine: `tools/design/glb_bild.py` (Pixelbild aus einem Spielmodell, ohne Blender-Szene), `tools/design/metall.py` (Silberrahmen, Nieten, Glas, Schrift in jeder Fenstergröße). `grund/kampf.png` ist die Foto-Szene `ghouls-lifebars-4m`, `grund/karte.png` ein Ausschnitt der gewählten Minimap C.
