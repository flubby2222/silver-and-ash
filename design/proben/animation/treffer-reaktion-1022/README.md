# Probe #1022, Runde 1: Treffer-Reaktion für Ghul und Fledermaus

Probestück, nicht im Spiel. Der Probecode liegt im Commit mit dem Vermerk „NICHT FÜR MAIN“. Alle Spalten außer Taumeln B sind im Spiel selbst aufgenommen (`--clip … --hidden`).

## Filme (`ergebnis/`)

| Datei | Inhalt |
|---|---|
| `ghul.mp4` | heute, A, B: Pistole von vorn, Seite, hinten; Keule; drei Treffer in 34 Ticks; im Kriechen. Echtzeit (je zweimal), dann 1/4 |
| `fledermaus.mp4` | heute, A, B: Pistole, Seite, hinten, Keule, drei Treffer |
| `unterscheiden-ghul.mp4` | Treffer A, Treffer B, Taumeln B (#1089, anderer Renderer), Stun, eigener Angriff |
| `unterscheiden-fledermaus.mp4` | Treffer A, Treffer B, Kreischen vor dem Sturzflug |

## Heute zu sehen

Ghul: Blitz 0,15 s (Kopftreffer 0,35 s rot) und ein Zucken der ganzen Figur (12 Grad, 6 cm, 0,2 s), aus jeder Richtung gleich. Fledermaus: nur der Blitz. Dazu bei Nahkampf Hit-Stop (0,06 / 0,115 s) und Kamerawackeln.

## Die Fassungen

- **Ghul A „Wegducken“:** Rumpf und Kopf klappen unter dem Schlag weg, Krallen bleiben stehen. 16 Ticks.
- **Ghul B „Kopf fliegt zurück“:** Kopf in den Nacken, Kiefer auf, Rumpf hebt sich, Kopf 3 Ticks hinterher, Rückschlag. 15 Ticks.
- **Fledermaus A „Schirm klappt um“:** Flügel schlagen um, Nase hoch.
- **Fledermaus B „halbe Rolle“:** Rolle vom Stoß weg, ein Flügel gefaltet.

Zahlen je Tick: `tabellen.md`. Einbau: `einbau.md`.

## Empfehlung

**Ghul A, Fledermaus B** – jeweils die Fassung, die man eher sieht: bei Tick 1 bis 6 nach dem Treffer weichen beim Ghul rund 4700 bis 5100 Pixel von „heute“ ab (B: 2000 bis 2600), bei der Fledermaus B 4000 bis 4400 (A: 2200 bis 3800), 1280 x 720, Ghul 3,8 m, Fledermaus 4 m. Auf 9 m im Dunkeln liest sich beim Ghul nur A.

## Schwächen

- Ghul A: 3 bis 5 Ticks lang ist der Kopf unten und kaum als Kopf zu lesen; die Haltung erinnert kurz an die Erholung nach dem eigenen Schlag.
- Ghul auf 9 m: beide Fassungen sind nur wenige Pixel groß, dort trägt vor allem der Blitz.
- Die Drehung zum Angreifer sieht man allein fast nur beim lauernden Ghul (`Core` dreht einen alarmierten ohnehin sofort). Die Fledermaus blickt allein immer zum Spieler: Seite und hinten sind mit angenommenem zweitem Angreifer gefilmt.
- Drehung und Versatz folgen die Trefferzonen nicht (bis 0,3 s, 9 cm).
- Beginnt Ausholen, Kreischen oder Spucken mitten in der Reaktion, bricht sie hart ab (die Ansage geht vor).
- Der Mündungsrauch verdeckt ab etwa Tick 10 oft den Gegner, vor allem die Fledermaus.
- Taumeln B stammt aus dem eigenen Renderer der Probe #1089; Ausschnitt und Licht weichen ab.
- A: Unterarm taucht bei Treffern bis 2,6 cm in den Boden. Starker Ghul und Status-Effekte am Körper sind nicht eigens geprüft.
- Der Probecode hat keine Unit-Tests.

## Geprüft

- `messung/messen.py` an den Netzpunkten, beide Fassungen, vier Stoßrichtungen, Ruhe und vier Kriechphasen, je Tick: A 2,6 cm / B 0,7 cm zusätzlich unter Boden, tragende Krallen gleiten 0,0 / 1,7 cm, größter Sprung je Tick außer im Treffertick 12 / 8 cm. Drei Treffer: die Pose ändert sich weiter.
- Einzelbilder der Szenen in Blättern angesehen.

## Nachstellen

```
dotnet build src/SilverAndAsh.Game
sh design/proben/animation/treffer-reaktion-1022/film.sh tmp/film
sh design/proben/animation/treffer-reaktion-1022/film.sh tmp/film treffer-fledermaus "a-seite a-hinten b-seite b-hinten"
sh design/proben/animation/treffer-reaktion-1022/vergleich.sh tmp/film design/proben/animation/treffer-reaktion-1022/ergebnis tmp/taumeln_b.mp4
dotnet run --project design/proben/animation/treffer-reaktion-1022/messung -- tmp/frames.csv
python design/proben/animation/treffer-reaktion-1022/messung/messen.py tmp/frames.csv assets/models/ghoul.glb
```
