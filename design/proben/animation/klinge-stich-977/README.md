# Standardklinge: Stichanimation (Probestück zu #977)

Probe außerhalb des Spiels: nur Entwurf, kein Spielcode, kein PR. Alles aus dem echten Spiel gefilmt
(Foto-Szene `blade-probe` mit örtlichem Hilfs-Patch, `skripte/probe-tabelle.patch`; nicht eingecheckt, nur Probenwerkzeug).

## Dateien
- `blatt-heute.png`: der heutige Hieb (Tick 0 = Tastendruck, 18 Ticks).
- `blatt-A.png`, `blatt-B.png`, `blatt-A-neben-B.png`: je 18 Ticks in gleichem Abstand.
- `clip-heute.gif`, `clip-stich-A.gif`, `clip-stich-B.gif`: stumm, 20 Bilder/s bei 60 Ticks/s Quelle, also **dreifach verlangsamt** (Echtzeit wäre 0,3 s).
- `tabellen/tabelle-A.csv`, `tabelle-B.csv`: Haltung je 0,1 Tick (roll, kipp, gier, Verschiebung x/y/z); `messung-*.txt`: Spitzenpixel und Abstand je Tick.
- `skripte/`: `entwurf.py` (Fassungen, erzeugt die Tabellen), `haltung.py` (gleiche Rechnung wie `WeaponPose.Blade`), `glb.py`, `blatt.ps1` (Bildblatt), `probe-tabelle.patch` (Tabelle ins Spiel laden, Umgebungsvariable `STICH_TABELLE`).

## Heute
Hieb über 0,28 s = 16,8 Ticks: Schlag 0 bis 4 Ticks, Halten mit 6 % Überschwung bis etwa Tick 6,7, Rückweg mit Beruhigung. Gier 50 Grad, Roll plus 8, Nicken 12; die Klinge fegt waagerecht durchs Bild.

## Gemeinsame Zeit beider Stiche (Summe 16,8 Ticks wie heute)
| Phase | Ticks | Verlauf |
|---|---|---|
| Ausholen | 0 bis 3,4 | Kosinus, sanft an- und auslaufend; Hand zieht zurück |
| Anspannung | 3,4 bis 4,2 | Kriechen, 3 % weiter, fast Stillstand |
| Stoß | 4,2 bis 6,8 | beschleunigt (u hoch 2,4), schnell am Ende |
| Treffer-Halt | 6,8 bis 8,4 | 4 % Überschwung, abklingend |
| Rückholen | 8,4 bis 16,8 | 0,75 Smoothstep + 0,25 doppelter Smoothstep |

Ruhe-Roll 20 Grad bleibt in der Nähe (Ausholen 24, Stoß 22): Daumenseite und Manschette bleiben wie heute, es gibt keine Hand.

- **A, gerader Stoß aus der Hüfte:** Hand zieht tief links und nah an den Körper (Verschiebung -0,040 / -0,012 / -0,085 m), Spitze zeigt dabei flach nach vorn rechts (Pixel 300/300); Stoß zur Hand (0,010 / -0,030 / 0,095), Spitze im Fadenkreuz (427/238).
- **B, Stoß von oben über die Schulter:** Hand hoch und zurück (-0,010 / 0,085 / -0,055), Klinge steht hoch im Bild (Spitze 395/95); Stoß in einem Bogen nach vorn unten in dasselbe Ziel (Hand 0,010 / -0,035 / 0,095).

Geprüft: größter Spitzenabstand 0,272 m (A) und 0,271 m (B) nach dem Schrumpfen, Grenze 0,30 m; Spitze zeigt Tick 7 bis 9 auf das Fadenkreuz; Rückweg Ruhe wieder bei Tick 17. Alle Phasen an den gefilmten Bildern angesehen (kein Durchstich, keine dunkle Kappenfläche sichtbar, Hand und Klinge im Bild, Manschette in A Tick 4 bis 5 am linken Rand nur anliegend).

## Vorschlag Trefferfläche (nur Vorschlag, `balance.json` unverändert)
Der Stoß braucht eine schmale, lange Fläche: etwa Reichweite 3,0 m (heute 2,5 m Klinge, Stich reicht weiter) bei Breite/Winkel etwa 30 Grad statt 90. A und B gleich, da die Spitze beide Male im Fadenkreuz endet. Bleibt der Hieb daneben bestehen, behält er 2,5 m und 90 Grad.

## Zeitpunkt des Treffers
Das Spiel löst den Treffer heute beim Tastendruck aus (Ereignis `MeleeSwung`). Der sichtbare Stoß trifft bei A und B um Tick 6 bis 7. Die Treffer-Zeit müsste sich bei der Einbau-Aufgabe nach hinten verschieben; ich habe nichts daran geändert.

## Offene Frage an den Menschen
Ersetzt der Stoß den Hieb der Standardklinge oder kommt er als zweite Bewegung dazu (etwa Hieb und Stoß im Wechsel, oder Stoß auf die zweite Taste)?

## Empfehlung
**B.** Das Ausholen hoch über der Schulter ist schon im ersten Bild klar als Ausholen lesbar und die Klinge ist die ganze Zeit groß zu sehen; A bleibt im Ausholen näher an der Ruhe, sein Stoß ist weniger deutlich vom Ruhebild zu unterscheiden.

## Was noch schwach ist (ehrlich)
- Der Stoß selbst (Tick 6 bis 8) ist in beiden Fassungen der kürzeste Abschnitt und kommt als Sprung an: Der Weg nach vorn ist durch die Reichweitengrenze (Spitze maximal 0,30 m) auf wenige Zentimeter beschränkt; die Wirkung kommt aus dem Ausholen.
- In beiden Fassungen sieht die Stoß-Endstellung fast wie die Ruhehaltung aus (Spitze nur etwas näher zur Mitte). Mehr Vorwärtsweg bräuchte ein größeres Limit oder eine Hand tiefer im Bild.
- B Tick 4 bis 6: Die Manschette ist groß und belegt die linke obere Ecke; ein kleines graues Teil (Parierstange) sticht unter der Manschette heraus. Bitte im Spiel ansehen.
- Gemessen sind Klinge und Manschette; der Unterarm ist nur an den Bildern geprüft, nicht gemessen.
- Kein Ton, keine Nachschwingen der Schulter, kein Kamerawackeln.

## Gegenüber dem letzten Stück besser / Nächstes
Besser: erst die Bahn in Python mit der Spiel-Rechnung ausgelegt und gemessen (Spitzenpixel, Abstand) und dann gefilmt, statt Winkel zu raten; zweite Runde nach dem ersten Blatt (Stoß sichtbar gemacht, Manschette im Bild gehalten). Nächstes: den Stoß selbst länger und mit Nachfedern des Unterarms entwerfen und mit der Leitung ein größeres Limit abstimmen.

---

# Runde 2 (Urteil: "A passt am besten, sollte aber anatomisch nochmal überarbeitet werden", dazu "Teile der Textur kommen am Ende durch", dazu "Hand einfügen wie bei der Axt")

Richtung A (gerader Stoß aus der Hüfte) bleibt, B entfällt. Der Stoß ersetzt den heutigen Schlag der Standardklinge (Entscheidung). Dauer unverändert 16,8 Ticks. Dateien: `blatt-A1-A2-A3.png` (je 18 Ticks, unten klein das alte A), `clip-stich-A1/A2/A3.gif` (dreifach verlangsamt, 20 Bilder/s), `tabellen\tabelle-A*.csv` und `messung-A*.txt`, Belege `beleg-*.png`. Skripte: `skripte\entwurf2.py` (Fassungen), `skripte\anatomie.py` (Messung), `erkunden*.py`/`suche*.py` (Suchläufe).

## Hand: nicht gebaut
Die Axt-Faust (#1064) liegt nicht auf `main` (14 und mehr Runden der Grafik, nur auf Arbeits-Branches). Der Baustein `tools/models/hand_bausteine.py` braucht Blender und numpy, und eine Faust mit Daumen auf der richtigen Seite ist Modellarbeit mit eigenen Urteilsrunden. Das ist Sache des Grafikdesigners; die Bewegung ist ohne Hand geliefert, die Manschette sitzt dort, wo später die Faust sitzt.

## Ursache der durchscheinenden Textur im alten A
Im alten A lag der Handdrehpunkt in Tick 3 bis 6 hinter der Kameraebene (z = -0,085); Handgelenk 70 bis 72 Grad, Unterarmdrehung bis 28 Grad (heutiger Schlag: 50 und 39). Die Nahebene schneidet die Manschette an, der offene Ring (innen, Rückseite) wird sichtbar: in Tick 7 ein flaches beiges Textur-Stück, in Tick 8 bis 11 ein gezackter Manschettenrand neben der Klingenspitze. Beleg: `beleg-textur-alt.png`.

## Gemessene Fassungen (alle Ticks in `tabellen\`)
| | Handgelenk max (Ruhe 44, heutig 50) | Unterarmdrehung max (heutig 39) | Mund der Manschette im Bild min | minZ Manschette (Ruhe 0,020) | Spitzenweg Stoß | Spitze im Fadenkreuz Tick 7 bis 9 |
|---|---|---|---|---|---|---|
| altes A | 72 | 28 | Hand hinter Kamera | 0 (angeschnitten) | 145 px | ja |
| A1 | 57,0 | 16,4 | 0,55 | 0,020 | 124 px | ja (427/238) |
| A2 | 55,5 | 19,7 | 0,50 | 0,020 | 124 px | ja |
| A3 | 53,8 | 16,9 | 0,45 | 0,020 | 128 px | ja |

- A1: Hand bleibt beim Ausholen im Bild, Klinge läuft in Richtung Unterarm, Stoß schiebt den Ärmel ins Bild (Handweg 0,107 m, vorher 0,187 m, davon Teile hinter der Kamera).
- A2: wie A1, dazu Unterarmdrehung im Stoß (Rollwinkel 34 auf 6: Handrücken dreht nach oben), kräftigeres Nachvorne.
- A3 (Empfehlung): Kette Hüfte, Arm, Handgelenk: Hand läuft mit u^1,8, Drehung mit u^3,0 (Drehung kommt zuletzt), kleines Einsinken vor dem Stoß.

## Was geprüft ist
Jedes gefilmte Bild (3 Fassungen, je Tick 0 bis 17 im Blatt, dazu alle 37 Bilder je Clip über `minZ` und Mund im Bild) ohne Nahebenen-Schnitt: minZ nie unter Ruhe. In den Ausschnitten (`beleg-detail-A*.png`, Ticks 0 bis 17) ist kein Innen-, Rück- oder Deckelflächenstück zu sehen, nur der Außenrand der Manschette. Kein Durchstich durch Bildrand: die Manschette bleibt unten links im Bild.

## Was noch nicht stimmt (ehrlich)
- Gerades Handgelenk (0 Grad) geht mit diesem Modell nicht: schon in Ruhe 44 Grad, weil die Schulter 0,65 m unter der Kamera liegt. Dafür braucht der Ärmel ein Ellbogengelenk (Modelländerung, nicht meine).
- Ausholen und Stoß lesen sich verhalten: sichtbarer Weg wird von Nahebene und Reichweite 0,30 m begrenzt. Größeres Limit oder Ellbogen-Modell würde mehr Streckung bringen. Ein Suchlauf (`suche3.py`) zeigt, dass der Stoßpunkt mit Handgelenk 35 und Drehung 8 erreichbar wäre; nicht mehr eingebaut.
- Ticks 8 bis 11 zeigt der Unterarm links einen dunklen Knick (Kante der Unterarmröhre): Modell, keine Texturdurchsicht.
- A1 und A3 sehen sich ähnlich; A2 ist an der Handrückendrehung zu erkennen.
- Trefferzeitpunkt muss auf Tick 6 bis 7 vorgezogen werden (nicht von mir geändert).

## Gegenüber dem letzten Stück besser / Nächstes
Besser: Anatomie vor dem Filmen gemessen (Handgelenk, Unterarmdrehung, Nahebene) und am heutigen Schlag geeicht, statt nach Bild zu entscheiden. Nächstes: Stoß mit Nachfedern und eigene Unterarm-Gelenkkette, sobald das Modell einen Ellbogen hat.
