# Bildplan: Screenshots für die Steam-Seite (Issue #957, Runde 1)

Stand 2026-12-23. Entwurf als Vorlage für das Marketing-Gespräch am 25.12. Alle Bilder sind echte Spielbilder aus dem
Fotomodus, nichts hineinmontiert. Übersicht: [uebersicht.png](uebersicht.png) (Zeilenweise 01 bis 08).

## Vorgaben von Steam (gelesen am 2026-12-23)

Quellen: <https://partner.steamgames.com/doc/store/assets/standard> und
<https://partner.steamgames.com/doc/store/review_process>.

- Mindestens **5 Screenshots**, mindestens **1920 × 1080**, Seitenverhältnis **16:9**. Ein Dateiformat nennt die Doku nicht.
- Nur Spielgeschehen: keine Concept-Art, keine vorgerenderten Standbilder, keine Auszeichnungen, keine Werbe- oder
  Beschreibungstexte. Die Spieloberfläche darf zu sehen sein, Menüs nur, wenn sie etwas Eigenes zeigen.
- Mindestens **5** als „gameplay“ markieren; die ersten fünf davon nutzt Steam auch an anderen Stellen im Store.
- Mindestens **4** als „für alle Altersgruppen geeignet“ markieren (kein Gore, keine Gewalt). Ohne Markierung zeigt Steam
  die Bilder an manchen Stellen nicht, etwa beim Überfahren mit der Maus auf der Startseite.
- Keine leeren, kaputten oder doppelten Bilder. Die Prüfung vergleicht die Bilder mit dem Spiel.
- Ohne eigenen Seitenhintergrund erzeugt Steam ihn aus dem letzten Screenshot.

## Empfehlung: sechs Bilder in dieser Reihenfolge

| Platz | Bild | Zeigt | Alle Altersgruppen | Warum hier |
|---|---|---|---|---|
| 1 | `01-kampf-klinge-pistole` | Stoß mit der Silberklinge und Mündungsfeuer im selben Bild, fünf Ghule | nein | Kern des Spiels: Nah- und Fernkampf |
| 2 | `02-boss-gorm-kette` | Gorm schwingt die Kette, Lebensleiste mit Namen | nein | Es gibt Bosse |
| 3 | `03-beute-truhe` | Truhe öffnet sich, rote Strahlen, Ashen Heart (Vampiric) steigt auf | ja | Beute, einziges kräftiges Farbbild |
| 4 | `04-kampf-horde-gewehr` | Klinge und Gewehr, drei Ghule, Fledermaus | nein | zweite Fernwaffe |
| 5 | `05-raum-bossportal` | Offenes gotisches Portal, Gorm dahinter | ja | Ort und Stil |
| 6 | `06-hud-stufenaufstieg` | Stufenaufstieg mit drei Segen und Werten | ja (Kampf dahinter abgedunkelt) | Roguelike-Fortschritt |
| Reserve | `07-raum-brunnen` | Raum mit Brunnen | ja | vierte sichere Alters-Markierung |
| Reserve | `08-boss-gorm-hammer` | Gorm nah, Arm erhoben | nein | Ersatz für 2 |

Beim Hochladen alle sechs plus `07` nehmen: Dann gibt es vier Bilder für alle Altersgruppen (03, 05, 06, 07).

Verworfen: Axt mit Pistole (der Ärmel verdeckt ein Drittel des Bildes, der getroffene Ghul ist vom Trefferblitz weiß),
Peitsche mit Pistole (Ärmel verdeckt den Gegner, Fledermäuse angeschnitten), Fledermaus-Sturzflug (der Jäger stirbt, bevor
das Bild steht), Vorraum mit Teleporter (leere Wand). Die Szenen der Axt und der Peitsche bleiben für neue Modelle.

## Befehl je Bild

Alle acht auf einmal, aus dem Wurzelordner, nach `dotnet build -c Debug src/SilverAndAsh.Game`:

```
python tools/steam/screenshots.py design/proben/steam/screenshots-957 --liste design/proben/steam/screenshots-957/bilder.txt
```

Ein einzelnes Bild: `python tools/steam/screenshots.py <ordner> <bildname>=<szene>`. Die Szenen mit `steam-` gibt es nur
auf dem Branch `chore/steam-screenshots-957` (Commit „nicht für main“), `well-ready` auch auf `main`. Die Aufnahmen
laufen verborgen (`--photo`, `--hidden`, `--out`), ohne Fenster und ohne Ton. Ein zweiter Lauf von 01 ergab am 23.12.
dieselbe Datei Byte für Byte.

| Bild | Szene | Was die Szene vorgibt |
|---|---|---|
| 01 | `steam-combo` | Seed 4, Klinge und Pistole, Schuss 8 Ticks nach dem Stoß am vordersten Ghul vorbei |
| 02 | `steam-gorm-swing` | Bossraum, Aufnahme im Kettenschwung |
| 03 | `steam-treasure` | Schatzraum, Truhe mit Ashen Heart, Ende der Öffnung |
| 04 | `steam-horde` | Seed 8, Klinge und Gewehr, der ferne Ghul mit reinigender Flamme (im Bild kaum zu sehen) |
| 05 | `steam-boss-door` | Portal offen, Gorm im Durchgang |
| 06 | `steam-levelup` | wie 04, dazu ein Stufenaufstieg mit offenem Fenster |
| 07 | `well-ready` | Brunnen aus 4 m |
| 08 | `steam-gorm-hammer` | Bossraum, Gorm holt aus |

## Was die Bilder überholt

Nach jedem dieser Einbauten mit demselben Befehl neu aufnehmen und **jedes Bild wieder ansehen**: Die Szenen suchen
Standort und Gegner selbst, ein geänderter Level-Aufbau kann die Komposition verschieben.

| Bild | Überholt durch |
|---|---|
| alle | Minimap mit Kompass (#1463), Katakomben-Texturen (#1413), Raumlicht (#1409) |
| 01, 04, 06 | überholte Ghule (#1456), Gewölbe und Emporen (#1454), Kerzen (#1446) |
| 04, 06 | Gewehr: Texturen (#1378), ggf. neues Modell (#1380) |
| 02, 08 | Gewölbe (#1454); Phase 2 (#1230) wäre ein zusätzliches Motiv |
| 03 | Kisten-Rework (#1268), Entriegeln (#1336), Props (#1443), Kerzen (#1446) |
| 05 | Gewölbe (#1454), Kerzen (#1446), Wasser und Ruß (#1414) |
| 07 | überarbeiteter Brunnen (#1423) |

Klinge und Pistole gelten als fertige Vorlagen (#1378); die Hand an allen Waffen (#1102) kann sie noch ändern.

## Schwächen dieser Runde

- Alle Räume haben dieselben grau-violetten Ziegel, ohne Requisiten und Lichtquellen. 01, 04 und die Reserve wirken
  ähnlich; das beheben erst die Einbauten oben.
- Die Bilder sind dunkel und kontrastarm, als kleines Vorschaubild dürften nur 01, 03 und 05 sofort lesbar sein (Einschätzung, nicht in Steams Vorschaugröße nachgestellt).
- Das HUD zeigt überall den Spielanfang (Stufe 0, 0 Münzen, 0 Schlüssel, leere Plätze).
- Lebensbalken der Gegner zeichnen über Wände und Hände; die Lebenszahl im HUD klebt am oberen Rand der Leiste.
- Das Mündungsfeuer ist ein gelber Klotz.
- 03: Der Fund selbst ist klein und dunkel, man erkennt ihn erst im großen Bild.
- 02: Gorm ist klein und dunkel. 08: der erhobene Arm verschwindet hinter der Boss-Leiste.
- Kein Bild zeigt eine Fledermaus im Angriff und keinen zweiten Spielort.
