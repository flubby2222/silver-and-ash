# Einbau: Bewegungen des Armbrust-Skeletts (#1538)

Stand: Probe. Die Bewegungen stehen in `bewegung.py` (Haltungen je Tick), die Zerlegung in `rig.py`. Das Spiel zeichnet in der Probe nur fertige Matrizen je Knochen (`BewProbe.cs`, Commit „NICHT FÜR MAIN“). Für den Einbau werden daraus `CrossbowSkeletonPose` und Regeln in `Core`.

## Empfehlung

**A „Knochensprung“.** Von vorn sieht man sofort, dass er nicht schießen kann: Die Armbrust fliegt am gestreckten Arm zur Seite, die Beine sind angezogen. Nach der Landung taumelt er 18 Ticks; dort holt man ihn ein. B „Flucht“ liest sich nah als „läuft weg“, aber die Armbrust bleibt vor dem Bauch, und bei einem Skelett sind Rücken und Front auf Abstand kaum zu unterscheiden: Man liest nicht sicher, ob er wegläuft oder gleich anlegt.

## Knochen und Namen

Die Namen sind die von #1537. Gliedmaßen-Drehpunkte sind gleich (Schulter, Ellbogen, Handgelenk, Hüfte, Knie, Knöchel). Unterschiede:

| #1537 | in der Probe | beim Einbau |
|---|---|---|
| `becken`, `brust` | Drehpunkte (0, 0,99, −0,01) und (0, 1,06, −0,045) | Drehpunkte von #1537 nehmen (0, 0,955, 0) und (0, 0,985, −0,03) und die Bilder vergleichen |
| `hals`, `schaedel` | ein Gelenk bei (0, 1,66, 0,035) | Kopfdrehung etwa 40 : 60 auf `hals` und `schaedel` verteilen |
| `sehne_r`, `sehne_l` | ein Teil `sehne_mitte`, um 0,18 m entlang −z geschoben | je Hälfte um die Bogenspitze drehen; Zug 0 bis 1 aus der Haltung (0,18 m Weg entspricht 5,8 % Streckung, passt) |
| `bolzen`, `bolzenspitze` | ein Teil `bolzen` | beide gleich bewegen; ausgeblendet, solange nicht geladen |
| `armbrust` unter `hand_l` | frei in Figurenkoordinaten, beide Arme werden darauf gerechnet | Ziel der Armbrust berechnen, dann beide Arme per Zwei-Knochen-IK; `armbrust` relativ zu `hand_l` zurückrechnen. Beim Sprung (A) hält nur die **vordere** Hand (`hand_r`), `hand_l` ist frei |

### Gegen das neue Modell geprüft (`knoten_pruefen.py`, Stand `feat/skelett-knoten-1537`)

- Die Netze der Knoten liegen, wo die Probe ihre Stücke hat; die Haltungen passen ohne Änderung. Gefilmt ist mit der eigenen Zerlegung des alten Modells, nicht mit den neuen Netzen.
- Mit den Rumpf-Drehpunkten von #1537 erneut gemessen: Gleiten, Boden, Wand und Durchdringung bleiben grün. Der Ruck steigt: außerhalb der Aufschläge bis 330 statt 270, beim Aufschlag bis 420 statt 334 (Grenze 400, linker Unterarm bei der Landung). Beim Einbau nachstellen.
- Unterschenkel und Oberschenkel gegen Schurz: höchstens 24 mm, in Ruhe schon 23. Gegen die **Lappen: bis 25 mm** (in Ruhe 0; Treffer und Flucht). Sie brauchen beim Einbau dieselbe Ausweich-Regel wie der Schurz.
- Schulterstück: Der rechte Oberarm steckt schon in Ruhe 55 mm darunter (so gebaut), in keiner Haltung tiefer.
- Offen: `sehne_r`/`sehne_l` und `hals` sind nicht bewegt gefilmt; der Übergang Ruhe → Ansage (2–14 mm in Hals und Beinen) entfällt, weil die Ansage hier ganz aus Haltungen auf dem Ruhemodell besteht. Der Schädel braucht in der Ansage die Textur `crossbow_skeleton_announce.png`; die Probe zeigt die Ruhe-Textur.

Beine: Zwei-Knochen-IK auf feste Fußpunkte (kein Gleiten); Knie nach vorn mit höchstens 26° Verdrehung. Schädel: Blick auf den Spieler im Figurenraum, nicht gegen die Brust. `schurz` schwingt nach vorn, bevor ein Oberschenkel durchsticht; `lappen`, `koecher`, `schulterstueck`, `kiefer` federn nach.

## Phasen (60 Ticks = 1 s)

| Bewegung | Ticks | Ablauf und Verlauf |
|---|---|---|
| Stehen | Schleife 180 | Schädel ruckt bei 28, 104, 156 (6 Ticks, mit Überschwingen), Kiefer klappert; langsames Atmen |
| Gehen | Schritt 34 (Schwung 16) | 2,0 m/s, 24 Ticks an- und auslaufen; Becken 8,5 cm tiefer, Hüfte und Brust gegenläufig |
| Ansage | 60 | 0–5 Armbrust hoch (weich); 5–13 Spitze nach unten, Fuß in den Bügel (beschleunigt), Aufschlag 11–16; 13–17 Hände an die Sehne; 17–25 Zerren mit Zittern; 25–31 Ruck, **Sehne rastet bei 31**; 31–44 Bolzen aus dem Köcher, **liegt bei 44**; 45–57 aufrichten und anlegen; ab 52 still mit feinem Zittern, Kiefer öffnet sich |
| Schuss | 50 | Bolzen bei 0; 0–3 Rückschlag (abgebremst), 3–10 Nachschwingen, Fuß einen halben Schritt zurück, 27–48 weich in Bereit |
| Abbruch der Ansage | 8 | Zurückzucken, Armbrust zur Seite, Sehne schnappt leer, geladener Bolzen fällt herunter; geht direkt in Sprung oder Flucht |
| Sprung A | 46 = 9 + 19 + 18 | Ducken; Flug 1,9 m, Körper 0,46 m hoch; Fangen und Taumeln |
| Flucht B | bis Abstand 7 m | Drehen mit höchstens 17°/Tick (4,5°/Tick² Anlauf); ab Tick 4 in 14 Ticks auf 3,6 m/s; Schritt 22 (Schwung 12) |
| Fassen (nach dem Ausweichen) | 18 | umdrehen (weich), Armbrust zurück vor die Brust; erst danach darf er anlegen |
| Treffer | 22, additiv | Brust bei 3 am weitesten, Armbrust bei 5, Schädel bei 6, Kiefer klackt zweimal |
| Ecke | 16 + beliebig | tief kauern, die Armbrust schräg als Deckung vor das Gesicht (hochkant und gerade sah sie nach Zielen aus), zittern, klappern |

## Vorschlag für das Verhalten (Werte gehören nach `balance.json`, Entscheidung bei der Leitung)

| Wert | Vorschlag | Grund |
|---|---|---|
| Ausweichen ab | Spieler näher als 5 m | doppelte Reichweite der Klinge |
| Ende bei | 7 m (Hysterese) | kein Flattern an der Grenze |
| Wunschabstand | 6–12 m; weiter weg geht er mit 2,0 m/s heran | Bolzen (12 m/s) braucht 0,5–1 s, man kann ausweichen |
| Ansage | 60 Ticks, Schuss am Ende | „etwa eine Sekunde“ |
| Schusstakt | etwa 3 s (60 Ansage + 50 Schuss + Pause) | |
| Sprung A | 1,9 m in 46 Ticks, Mittel 2,5 m/s | der Spieler (6 m/s) holt ihn sicher ein |
| Flucht B | 3,6 m/s | ebenso |
| Bolzen | 12 m/s, sichtbar 2,2-fach dicker; Leuchtspur durch den Effektdesigner | langsam und lesbar |
| Treffer | unterbricht die Ansage nicht | sonst schießt er unter Beschuss nie (Entscheidung offen) |

**In der Ecke:** Er sucht zuerst schräg und quer an der Wand entlang (±40° bis ±115°), nie näher als 1,4 m am Spieler vorbei. Gibt es keinen Weg, kauert er und schießt nicht, solange der Spieler näher als 7 m ist. So lohnt es sich, ihn in die Ecke zu treiben.

**Für `Core`:** Sprung und Flucht sind Bewegungen der Simulation (Position, Dauer); die Haltung liest nur Phase und Tick. Beim Sprung hebt sich nur das Bild um 0,46 m; ob die Trefferbox mitgeht, ist eine Spielregel (Leitung). Ausweichziele müssen gegen Wände und Abgründe geprüft werden; die Probe kennt nur eine leere Halle.

## Messung

`python messung.py <repo>` und `python messung.py <repo> gegenprobe` (Python von Blender, numpy). Ergebnis in `messung.txt`.

## Dateien und Nachbau

- `ergebnis/`: Filme (`anlegen-schuss`, `ausweichen-ab`, `abbruch-ab`, `ecke-ab`, `treffer`, `gehen`, `stehen`; je nah, 9 m, Seite, dann 4× langsamer) und Phasenblätter (`phasen-*.jpg`).
- `rig.py` Zerlegung und Gelenke, `bewegung.py` Haltungen und Szenen, `messung.py` Prüfung, `knoten_pruefen.py` Vergleich mit dem neuen Modell.
- Nachbau: Probe-Commit auschecken, `dotnet build src/SilverAndAsh.Game -c Debug`, `python bewegung.py <repo> <tabellen>`, je Szene `aufnehmen.sh <repo> <tabellen> <bilder> <szene> nah neun seite` (läuft mit `--hidden`), `python filme.py <bilder> <tabellen> <ziel>`.

## Grenzen der Probe

- Der Spieler folgt einer festen Bahn; es gibt keine Spiellogik. Trefferbox, Bolzenschaden und Zielen fehlen.
- Kein Ton, keine Leuchtspur am Bolzen. Leere Halle ohne Fackeln: Auf 9 m ist die Figur dunkel und klein.
- Schurz, Lappen, Köcher, Schulterstück und Kiefer sind in der Probe mit einfachen Federn mitgeführt.
