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
