# Ausholposen Runde 2 (#1026): Fledermaus-Speien und Ghul-Erholung

Probestück, nichts davon ist im Spiel. Spielzeiten unverändert (`balance.json` und Core). Gemessen Tick für Tick am echten
Ablauf von Core auf `origin/main` (`ablauf.cs.txt`), Modelle: Fledermaus aus `assets/models`, Ghule aus `e9d2f866`.
Zahlen in [messung.txt](messung.txt). Die Bilder sind in einem eigenen Renderer mit Spiel-Look entstanden
(854x480, Sichtfeld 70, Auge 1,6 m, Nebel, 15-Bit-Raster), nicht im Spiel selbst.

## Abgabe (`ergebnis/`)

| Datei | Inhalt |
|---|---|
| `fledermaus.mp4`, `fledermaus_zeitlupe.mp4` | heute, A, B nebeneinander; erst 5 m, dann 8 m |
| `fledermaus_blatt.png` | 9 Ticks je Fassung, 5 m und 8 m |
| `ghul_spieler.mp4`, `ghul_spieler_zeitlupe.mp4` | Spielersicht heute gegen neu; Spieler bleibt, dann Spieler weicht aus |
| `ghul_seite.mp4`, `ghul_seite_zeitlupe.mp4` | dasselbe von der Seite |
| `ghul_blatt.png` | 16 Ticks, Spieler und Seite, heute gegen neu |

Zeitlupe = ein Viertel. Neu bauen: `sh filme.sh <lauf.json> <Modelle> <Einzelbilder> <Ergebnis> fledermaus ghul_spieler ghul_seite`,
Blätter mit `film.py blatt_ghul` und `blatt_fledermaus`.

## Fledermaus: zwei Entwürfe

**Empfehlung: B „Umhang".** Der Umriss ändert sich am frühesten und am stärksten: Übereinstimmung mit dem normalen
Flügelschlag (IoU, 4 m) bei Tick 3 0,58 (A 0,81), bei Tick 6 0,25 (A 0,38). Aus einem flachen Strich wird eine aufrechte
Gestalt, das passt zum Gothic-Vampir, und das Aufreißen beim Schuss ist ein eigenes „Jetzt". A ist heller und größer,
liest sich aber eine Spur später und ähnelt beim Niederschlag wieder dem normalen Flattern.

| Ticks | A „Schild" | B „Umhang" |
|---|---|---|
| 0 bis 3 | Gegenbewegung: duckt die Flügel (abgebremst) | Gegenbewegung: Flügel hoch (abgebremst) |
| 3 bis 8 bzw. 9 | reißt beide Flügel als Flächen neben den Kopf, überschwingt (abgebremst) | schlägt sich in die Flügel ein (abgebremst) |
| bis 19 | setzt sich, Flügel weiten sich, Beben ab Tick 9 (weich) | Kopf hebt sich im Umhang, Beben (weich) |
| 19 bis 24 | letzte Spannung, weicht 8 cm zurück, hält 1 Tick | zieht sich enger, weicht 6 cm zurück, hält 1 Tick |
| 24 bis 27 (Schuss bei 24) | Schlag nach unten durch, 12 cm vor (abgebremst) | reißt den Umhang weit auf, 10 cm vor (abgebremst) |
| 27 bis 36 | zurück in den Flügelschlag (weich) | zurück in den Flügelschlag (weich) |

Spitzenhaltungen in Grad (Körper/Kopf/Kiefer, innen hoch, außen hoch, innen vor, Hautdrehung): A 52/-42/-70, 66, 16, -24,
30; B -30/46/-70, -60, -14, -66, 20, ein Flügel 14 vor dem anderen. Drehpunkte: Innenflügel (±0,06, 0,02, 0,05),
Außenflügel (±0,30, 0,04, 0,11). Der Außenflügel wird nie um die Hochachse gedreht: Das riss im ersten Versuch die
Flughaut an der Naht bis 35 cm auf.

**Geprüft** (8 Phasen des Flügelschlags, Ticks 0 bis 36): kein Flügel durch den anderen, Naht höchstens 2,8 cm
(heute 1,9), Flügelkanten im Rumpf 36 wie heute in jedem Tick, nichts Neues.

## Ghul: Erholung nach dem Hieb (36 Ticks)

Die Krallen schlagen weit außen auf, die Brust fällt zwischen die Arme, die Ellbogen spreizen sich, die Hüfte bleibt oben,
der Kiefer klappt. Er keucht zweimal, drückt sich aus den Beinen zurück und setzt die Hände nacheinander wieder
unter die Schultern.

| Erholungstick | Was | Verlauf |
|---|---|---|
| 0 bis 3 | Aufschlag, Brust federt durch, Kiefer klappt | gleichmäßig, dann abgebremst |
| 3 bis 7 | Kopf kommt schief hoch: offen | weich |
| 7 bis 23 | zweimal aus- und einatmen (je 4 Ticks), Kopf pendelt | weich |
| 23 bis 30 / 27 bis 34 | rechte, dann linke Hand in Bögen (7,5 cm) zurück; ab 23 drückt er sich zurück | weich |
| 27 bis 36 | richtet sich auf, schwingt kurz über die Ruhe, landet | weich |

Arme und Beine löst je Tick eine Rückwärtsrechnung (Hände und Zehen bleiben in der Welt stehen), Ellbogen behalten die
Beugerichtung. Abspreizen der Schulter 20 bis 75 Grad.

**Damit der Hieb nicht springt:** Heute springen die Arme im Treffer-Tick in einem Bild 1,85 m (stark: 2,0 m) von über dem
Kopf auf den Boden. Neu: Das Ausholen ist bei 25/30 voll, die Arme schlagen in Tick 26 bis 30 nach vorn und unten,
höchstens 57 cm je Tick (stark 62), Aufschlag genau beim Schaden.

**Geprüft** (echter Lauf, Spieler bleibt und weicht aus, beide Modelle): keine Arm-Kanten durch Rumpf, Beine oder den
anderen Arm; Hände wandern beim Stützen höchstens 1,8 cm, Zehen 0,0 cm.

## Schwächen

- **Warnung wird sichtbar kürzer:** Das volle Ausholen steht nur noch bis Tick 25 statt bis 30, ab 26 kommt der Schlag
  schon. Wer das nicht will: Schlag in die Erholungsticks 0 bis 3 legen, dann hinkt das Bild dem Schaden 3 Ticks nach.
  Das ist eine Entscheidung der Leitung.
- Ghul in Spielersicht: Der Unterschied ist in Tick 0 bis 7 deutlich, von 11 bis 23 eher mäßig (breite Liegestütz-Haltung,
  Brust tiefer). Er ist „offen", aber nicht so dramatisch wie das Ausholen.
- Kopf in Tick 0 bis 4 bis zu 2 cm vor und 3 cm unter der Kopf-Trefferzone (Zone bis 0,44 vorn, ab 0,69 hoch).
- Unterkante: Schienbein bis 19 mm im Boden (Ruhe schon 12 mm; heute beim Kriechen 30 mm). Unverändertes Modell.
- Ellbogen stehen in Tick 0 bis 4 bis 0,50 m seitlich, danach 0,42 m; der Trefferradius ist 0,42 m, ein Schuss auf den
  Ellbogen geht beim Aufschlag daneben.
- Fledermaus: Sie kreist im Spiel, die Filme zeigen sie stehend. B ist dunkel (Rückseite der Haut) und bei 9 m nur
  22x27 Pixel; die rote Tönung trägt dort mit. Kreischen direkt nach dem Speien ist nicht entworfen.
- Kein Bild aus dem Spiel selbst, kein Ton.

## Was der Einbau braucht

- **Ghul:** Arme brauchen ein Abspreizen (Drehung um die Tiefenachse) in `GhoulPose`; heute nur heben. Die Erholung als
  Tabelle je Modell wie `GhoulCrawlTable` (37 Zeilen; die Schultern des Starken sitzen anders), Vorwärtsversatz und
  Höhe der Figur je Tick statt `Lunge`. Core braucht eine lesende Eigenschaft `RecoverProgress` (heute nur
  `WindUpProgress`); Betäubung und Rückstoß halten den Zeitgeber an, das bleibt so. Stirbt das Ziel oder der Ghul, muss
  die Darstellung aus der Haltung ausblenden.
- **Fledermaus:** `BatAngles` braucht die Hautdrehung (`it`) und den Versatz je Flügel; die Darstellung einen Zeitgeber
  ab `BatSpat` (12 Ticks), der Kreischen und Sturzflug den Vortritt lässt und bei Betäubung in 6 Ticks ausblendet.
  Die rote Tönung bleibt wie heute.
- **Nebenbefunde:** Die Fledermausflügel schneiden schon heute Rumpf und Beine; die Außenschwenks bei Kreischen und
  Sturzflug öffnen die Naht etwas.
