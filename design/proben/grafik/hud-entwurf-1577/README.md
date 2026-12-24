# Entwurf: HUD, Inventar und Pausenmenü (#1577)

Bilder auf echten Spielbildern, kein Einbau. Beide Fassungen folgen Richtung A „harte Pixel“, Silber in festen Stufen, Nieten an jedem Rahmen. Neu ist die gemeinsame Form: **Spitzbogen und Lanzenspitze**, dazu **Blutglas** (rote Rautenscheiben in Bleiruten) für alles, was Leben ist.

| | Fassung A | Fassung B |
|---|---|---|
| **HUD** (`ansichten/hud_a_*`, `hud_b_*`) | „Lanze“: Wappenschild mit großer Zahl oben links, daraus die Lanze aus Blutglas; Waffen als Arkade | „Kirchenfenster“: unten in der Mitte je 25 Leben eine Scheibe; Waffe in der Hand groß, Patronen als Zeichen |
| **Verdeckt** (854 / 1920) | 8,4 % / 8,0 % | 8,6 % / 8,2 % |
| **Inventar** (`inventar_a_*`, `inventar_b_*`) | „Schrein“: ganzes Fenster, das gewählte Stück groß in der Mitte | „Gürtel“: eine Reihe am unteren Rand, der Kampf darüber bleibt sichtbar |
| **Pause** (`pause_a_*`, `pause_b_*`) | schmale Tafel als Spitzbogen in der Mitte | hohes Seitenfenster links mit den Lebensscheiben |

Die Prozentwerte schließen den Platz der gewählten Minimap C (#992, #1463) und die Meldungen ein. Dazu: `schnellwechsel_*`, `blatt_lebensbalken.png` (75/100, 20/100, 177/235), `blatt_gegnerbalken.png` (oben heute, unten neu) und ein Film der vollen Drehung (5,2 s, `drehung_inventar_b.mp4`; liegt nur in der Vorlage, Aufruf unten).

**Empfehlung: HUD A, Inventar B, Pause A.** Die Lanze gehört sichtbar zur Familie der Elite-Balken und lässt die Bildmitte unten frei; der Gürtel beantwortet als einziger die Gefahr im Kampf. HUD B und Inventar B vertragen sich nicht: Beide wollen den unteren Rand.

## Die acht Punkte des Menschen

| Punkt | Antwort im Entwurf |
|---|---|
| „Hud design, sowie Menü, Inventar brauchen rework“ | zwei Fassungen für alle drei |
| „HP Zahl ist komisch platziert“ | eigener Platz: groß im Schild am Kopf des Balkens (B: Schild links der Scheiben), Höchstwert klein darunter |
| „HP Balken … haben kein stil“ | Blutglas in Lanze oder Fenstern; unter 25 % wird in A der Schild rot |
| „Itemliste im inventar ist nur text“ | alle acht Gegenstände als drehende Spielmodelle in Nischen, Stufenfarbe als Fußlinie |
| „Layout inventar gefällt mir nicht“ | Schrein oder Gürtel |
| „Schlüssel und Münz symbole … 3D objekte, die sich drehen“ | die Modelle der Aufnahme (`schluessel_a`, `silber_a`) |
| „Elite & Elite+ ja. Normal passt stilistisch noch nicht.“ | dieselbe spitze Form in schlichtem Eisen, ohne Gold und Stein; Größe unverändert, Elite und Elite+ unberührt |
| „Das wechseln aus dem inventar ist umständlich und im kampf gefählich“ | siehe unten |

**Schneller Wechsel:** Q halten klappt die Tasche über den Waffen auf, eine Ziffer (1 bis 6) tauscht sofort: Nahkampf gegen Nahkampf, Fernwaffe gegen die Waffe in der Hand. Laufen, Zielen und Schlagen gehen dabei weiter, die Welt wird nicht langsamer (Koop), Loslassen schließt.

## Einbau

**Klein und voneinander unabhängig (passt ins Release am 27.12.)**

| Teil | Wo | Aufwand |
|---|---|---|
| 1. Schlichter Gegnerbalken | `EnemyLifeBarView` (Form und Farben; das Maß 40 x 5 bleibt) | sehr klein, kein neues Bildteil |
| 2. Eigener Lebensbalken A samt Zahl, Erfahrung und Stufe | neue Atlas-Teile aus `tools/hud/`, `HudLayout`, `LifeBar`; `HudLayoutTests` und `LifeBarTests` ziehen mit | klein bis mittel |

**Mittel, danach**

| Teil | Wo |
|---|---|
| 3. Drehende Münze und Schlüssel | `WeaponPictureView` rendert schon drehende Waffenbilder; es kennt nur `WeaponKind` und muss auch andere Modelle annehmen |
| 4. Waffenfelder als Arkade, Ausdauer mit Spitzen, Geldfeld | Atlas-Teile und `HudLayout` |
| 5. Pausenmenü A | `MenuLayout`, Bogen als Atlas-Teil; gilt dann für alle Menütafeln |

**Groß, eigene Issues**

| Teil | Warum |
|---|---|
| 6. Schnellwechsel mit Q | neue Eingabe im Tick, Regel in `Core`, Tests, Anzeige |
| 7. Inventar B | Fenster neu; braucht 3 für die Gegenstände, größere Bildfelder als die heutigen 32 x 24 und die Regel aus 6 |
| 8. Minimap C | #1463; der Platz unten links ist hier freigehalten |

Reihenfolge: 1, 2, dann 3, dann 6, dann 7.

## Schwächen

- Bei der Drehung stehen flache Stücke (Axt, Schild, Auge, Blutegel) kurz auf der Kante und sind dann kaum zu erkennen; im Film zu sehen. Abhilfe beim Einbau: hin und her schwenken statt ganz herum. Im Film drehen alle Stücke fast im Gleichtakt; im Spiel hat jedes Feld seine eigene Phase (Regel 32).
- Der Rosenkranz ist in 854 x 480 dünn, der Blutegel dunkel; der Entwurf hellt ihn auf.
- Im Gürtel sind die Schaltflächen bei 854 x 480 nur 45 Einheiten breit, und mehr als acht verschiedene Gegenstände brauchen Blättern.
- Die Karte des Gürtels verdeckt einen Gegner links der Mitte; sie steht nie über dem Fadenkreuz.
- Der offene Fertigkeitspunkt („1 skill point“), Bossbalken und Zustände am Spieler sind nicht gezeichnet. Der Bossbalken beginnt heute bei 300 Einheiten, die Lanze endet bei 235 Leben bei etwa 272.
- Die Vergleichswerte der Büchse („Shots“, „Reload“) sind Platzhalter, keine Werte aus `balance.json`.
- Alle Bilder nutzen dieselbe Szene. Auf hellem Grund ist nur der Teil über dem Ärmel geprüft.

## Neu rechnen

```
"<Blender>/5.3/python/bin/python.exe" -X utf8 design/proben/grafik/hud-entwurf-1577/entwurf.py --gross
"<Blender>/5.3/python/bin/python.exe" -X utf8 design/proben/grafik/hud-entwurf-1577/entwurf.py --film --nur inventar_b --aus tmp/film
ffmpeg -framerate 25 -i tmp/film/b%03d.png -c:v libx264 -crf 20 -pix_fmt yuv420p drehung_inventar_b.mp4
```

Bausteine: `tools/design/glb_bild.py` (Pixelbild aus einem Spielmodell, ohne Blender-Szene), `tools/design/metall.py` (Silberrahmen, Nieten, Glas, Schrift in jeder Fenstergröße). `grund/kampf.png` ist die Foto-Szene `ghouls-lifebars-4m`, `grund/karte.png` ein Ausschnitt der gewählten Minimap C.
