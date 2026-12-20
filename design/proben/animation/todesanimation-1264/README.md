# Todesanimationen, Runde 1 (Issue 1264, Probestück außerhalb des Spiels)

Clips (GIF, 30 Bilder/s = 2 Ticks je Bild, also Echtzeit; je Variante Spielkamera `*_spiel.gif` und Seitenansicht `*_seite.gif`, alle unter 0,6 MB). Der Balken unten zeigt den Tickfortschritt, weiße Striche sind Phasengrenzen. Alle 8 Clips liegen in diesem Ordner.

Ghul-Ausgang: Kriechhaltung h1 (Tick 65 des Kriechzyklus). Gorm: Ruhehaltung. Gorm fällt nach vorn (zur Kamera hin).

## Zeitverläufe (Ticks, 60/s)

| Figur / Variante | Phasen (Ende-Tick, Verlauf) |
|---|---|
| Ghul A "Sacken" | Treffer 0-6 (schnell, abgebremst) / Einknicken -18 (gleichmäßig weich) / Fallen -36 (beschleunigt) / Aufprall -42 (abgebremst) / Erschlaffen -56 / Liegen bis 96 (Clip) |
| Ghul B "Überschlag" | Treffer -8 / Kippen -20 (weich) / Überschlag -46 (beschleunigt, rollt auf den Rücken) / Aufprall -52 / Einkrampfen -84 / Liegen bis 124 |
| Gorm A "Einknicken" | Treffer -8 / Einknicken auf die Knie -30 / Halten -44 / Kippen nach vorn -80 (beschleunigt) / Aufprall -88 / Liegen bis 128 |
| Gorm B "Baum" | Treffer -10 / Schwanken -30 / Fallen -84 (beschleunigt, über die Zehen) / Aufprall -92 / Liegen bis 132 |

Die Zeit ab "Liegen" (40 Ticks) ist nur Clip-Länge; wie lange ein Körper wirklich liegt, ist Teil des Standards unten.

## Messung (tod.py, Modus messung; messung_*.json je Tick)

Der Auflagewert hebt je Tick die Figur so weit an, dass der tiefste Punkt auf y = 0 liegt. Gemessen wurde der tiefste Punkt vor und nach der Auflage.

| Variante | tiefster Punkt nach Auflage (alle Ticks) | größte Auflage | Auflage im letzten Tick | liegt am Ende |
|---|---|---|---|---|
| Ghul A | 0,000 | 0,23 m (Tick 29, Körper wirft sich auf den Boden) | 0,076 | z -0,39 bis 1,69, Kopf y 0,37 |
| Ghul B | 0,000 | 0,05 m (Tick 77) | 0,045 | z 0,45 bis 1,41, Kopf y 0,55 |
| Gorm A | 0,000 | 0,84 m (Tick 57, Drehpunkt-Näherung, siehe Hinweise) | 0,001 | z 0,43 bis 4,59, x ±1,5 |
| Gorm B | 0,000 | 0,30 m (Tick 84) | 0,001 | z 0,34 bis 5,06, x ±1,5 |

Arme/Keule gegen Rumpf/Kopf: Eindringen nie größer als im Ausgangszustand (Ghul 0,011 m, Gorm 0,096 m).

## Vorschlag Standard für alle Gegner (ohne Balancing-Werte)

| Phase | Ticks | Inhalt |
|---|---|---|
| Treffer | 6-10 | Kopf zurück, Kiefer auf, Körper ruckt in Schlagrichtung; schnell, abgebremst |
| Zusammenbrechen | 20-60 (nach Größe: Ghul kurz, Gorm lang) | Gewicht fällt, beschleunigt (Schwerkraft), nie gleichmäßig |
| Aufprall | 6-8 | abgebremster Schlag, Kopf federt, Staub/Erschütterung als Effekt |
| Erschlaffen | 15-30 | letztes Zucken, Glieder sinken |
| Liegen | wie bisher je Gegner | Körper bleibt unverändert, nichts rutscht |
| Verschwinden | 30-40 | Absinken in den Boden (Körper wird flach nach unten geschoben, 0,2-0,3 m) statt plötzlichem Weg |

Regeln: Der Körper endet immer am Boden, nie schwebend; große Gegner (Gorm) brauchen mehr Ticks, nicht größere Winkel; fliegende (Fledermaus) fallen als Kurve zum Boden und folgen dann derselben Kette ab Aufprall.

## Empfehlung

Je Figur Variante B (Ghul "Überschlag", Gorm "Baum") als Standardart: Sie sind klar anders als der heutige Tod, tragen das Gewicht über beschleunigten Fall und Aufprall statt über Winkel, und lesen sich in der Spielkamera sofort (Gorm fällt der Kamera entgegen, der Ghul rollt auf den Rücken). A ist die ruhigere Alternative.

## Befunde

- Keine: Nichts sticht in den Boden (tiefster Punkt 0,000 in allen Ticks, alle Varianten).

## Hinweise

- Gorm fällt nach vorn: `GormCorpse` (Behind/InFront/HalfWidth) und `BossLootPlacement` rechnen mit Rückenlage; der Einbau ändert Core, Beute-Platzierung und Tests. Liegefläche nach vorn: z 0,3 bis 5,1 vom Fußpunkt, x ±1,5.
- Gorm A: Der Kipp-Drehpunkt an den Knien ist genähert; die Auflage hebt mitten im Kippen (Tick 57) bis 0,84 m an, das heißt, die Drehung ist dort kein echtes Scharnier. Im Clip fällt das als leichtes Schweben auf; vor Einbau mit Drehpunkt pro Tick nachführen.
- Kette und Haken von Gorm sind ausgeblendet.
- Nicht geprüft: Durchstich gegen Wände (Probe ohne Level), Übergang aus beliebigen Angriffsphasen, Clips nur aus Spielkamera-Annäherung (Blender, kein Spielbild).

## Dateien

`tod.py` (Blender-Skript: Rig, Messung, Skizze, Film), `entwuerfe.py` (Schlüsselhaltungen), `skizze.sh`, `clips.sh`, `kriech_haltung.py` (Kopie vom Ghul-PR 1298), `info.py`, `messung_*.json`.

# Runde 2: einfacher und anatomisch geprueft

Der Mensch lehnte Runde 1 ab („Das ist in keinem Fall anatomisch korrekt. Es kann ruhig simpel bleiben.“). Neu gebaut: wenige Schluesselhaltungen (Treffer, Zusammenbrechen, Aufprall, Liegen), kein Ueberschlag, kein Rollen, hoechstens zwei Varianten je Figur. Entwuerfe: `entwuerfe_r2.py`; Pruefung: `python tod.py --modus pruefen` (Blender -b), Protokolle `r2_pruefung_<figur>_<var>.txt`.

Ursache der Ablehnung in Runde 1: Gelenkwinkel wurden frei und ohne Grenztabelle gesetzt (ueberstreckte Knie/Ellbogen, Schultern und Huefte weit ueber ihren Bereich) und mit Ganzkoerper-Drehung um einen erfundenen Drehpunkt gemischt, sodass der Koerper schwebte oder rutschte; geprueft wurde nur am Standbildblatt.

## Gelenktabelle (jeden Tick je Variante geprueft, Toleranz 3 Grad)

- Knie: Beugung nur nach hinten, Ghul -135..15, Gorm -140..5; Seitenverdrehung hoechstens 12 Grad.
- Ellbogen: nur nach vorn, Ghul -25..150, Gorm -5..150.
- Schulter: Winkel zur Haengelage je Richtung (hinten 55, seitlich 50 bis 175 oben, vorn 175).
- Huefte: hinten 30, seitlich 25 bis 55, vorn 120.
- Hals Nicken -50..50, seitlich 35; Kiefer -50..5; Wirbelsaeule +-40 nach vorn/hinten, 25 seitlich.
- Zusammenhalt: Abstand zwischen Eltern- und Kindteil hoechstens Ruheabstand + 4 cm; Boden: Koerper wird nie unter den Boden gesetzt (Auflage), gemessen werden Schweben und Rutschen.

## Zeiten (Ticks, 60 je Sekunde)

| Variante | Treffer | Zusammenbrechen | Aufprall | Liegen | Verlauf |
|---|---|---|---|---|---|
| Ghul A Zusammensacken | 8 | 30 | 48 (ein) | 62 (io) | Aufprall beschleunigt, Liegen sanft |
| Ghul B Seitlich umkippen | 8 | 34 | 52 (ein) | 66 (io) | Kippen beschleunigt |
| Gorm A Kniefall (Core-Aenderung) | 8 | 34 | 42 (aus) | 80 Sinken (ein), 96 Liegen | Knie schlagen ab, Oberkoerper sinkt langsam |
| Gorm B Nach hinten fallen | 8 | 30 | 66 (ein) | 92 (io), 108 Keule kippt | Sturz ueber die Fersen beschleunigt |

Nach dem Liegen jeweils 40 Ticks Halten. Clips: `r2_<figur>_<var>_spiel.gif` und `_seite.gif` in Echtzeit mit Zeitleiste; Schluesselhaltungen: `r2_blatt_<figur>_<var>.png`.

## Messung

| Variante | Gelenk-/Lueckenverstoesse | Schweben (Ticks) | Rutschen Liegephase / davor (m je Tick) |
|---|---|---|---|
| Ghul A | 0 | 5 (15-19) | 0.008 / 0.036 |
| Ghul B | 0 | 25 (27-51, Kippen um die Seite) | 0.002 / 0.004 |
| Gorm A | 0 | 0 | 0.006 / 0.064 |
| Gorm B | 1 (Tick 102, Luecke Unterarm-Oberarm 6 cm statt 2) | 20 (37-56) | 0.017 / 0.013 |

Runde 1 mit derselben Pruefung: Ghul A 267, Gorm A 270, Gorm B 296 Verstoesse, Ghul B 0 Gelenkverstoesse, aber 31 Ticks Schweben.

## Gorm und Core

Gorm B (nach hinten) braucht keine Core-Aenderung: Leiche liegt wie heute auf dem Ruecken. Gorm A (Kniefall) aendert die Leichenform und damit `GormCorpse`, `BossLootPlacement`, `BossLootScenes.Fallen` und Tests.

## Ehrlich noch falsch

- Ghul A endet geduckt auf den Knien, nicht liegend; nach Tick 48 fast still.
- Ghul B: Aufprall nur ca. 18 Ticks, wirkt eilig; ein Oberarm steht am Ende etwas ab.
- Gorm A: Verbeugung ist zart, liest sich eher als Hinknien.
- Gorm B: Keule steht im Sturz hoch, kippt erst spaet (Tick 92-108); eine Luecke von 1 Tick am Unterarm; Schweben ist vermutlich Messartefakt (Drehpunkt an der Ferse, kein Eckpunkt innerhalb 3 cm).
- Fuesse und Haende gleiten ohne IK leicht (Gorm A 6 cm je Tick beim Knien).
