# Effekt-Probestück: Gorm brüllt bei Phase 2 (Issue #1230)

Viertes Probestück des Effektdesigners (Rolle: #352). Gorm leitet Phase 2 ein: Er bäumt sich auf und brüllt, auf dem Drop der Bossmusik (120 BPM, Schlag = 0,5 s). Gezeigt wird der Effekt, nicht die Figur: Gorm ist nur eine Quader-Silhouette als Maßstab (Maße aus `GormView.BodyParts`, 3,2 m hoch, aufgebäumt 3,7 m); die Bewegung baut der Animationsdesigner. Zwei Varianten, zurückhaltend (A) und deutlich (B). Status: **zur Beurteilung durch den Menschen**, nichts im Spiel, nichts unter `src/` oder `assets/`.

## Dateien

| Datei | Inhalt |
|---|---|
| `gorm-bruellen-A-uebersicht.png` | Variante A, sechs Zeitpunkte nebeneinander (0,00 / 0,35 / 0,70 / 1,10 / 1,60 / 2,20 s), beschriftet |
| `gorm-bruellen-B-uebersicht.png` | Variante B, dieselben Zeitpunkte |
| `gorm-bruellen-A.gif`, `-B.gif` | die 2,4 s in Bewegung, Ausschnitt 640 × 480, 15 Bilder/s, endlos (2,4 und 3,1 MB) |
| `gorm_bruellen.py` | erzeugt alles oben (Laufzeit etwa 2,5 Minuten) |

Szene: große Halle (Seitenwände ±8 m, Decke 6 m, Rückwand 20 m, vier Säulen), Spieler am Ursprung, Gorm 8 m geradeaus, 854 × 480, 70°, Augenhöhe 1,6 m, Texturen `catacomb_*`, Laterne, Nebel und 15-Bit-Körnung wie im Spiel. Die Szene ist bei beiden gleich; es ändert sich nur der Effekt.

## Der Effekt

Drei Bausteine, alle aus harten Pixeln ohne Weichzeichner:

1. **Brüllringe (Druckwelle).** Vom Maul laufen Ringe als Kreise in der Bildebene nach außen. Im Ring ist das Bild um einige Bildpunkte nach außen verschoben (verzerrte Luft), davor liegt ein Schleier aus jedem zweiten Bildpunkt (Stein 9) und eine harte, helle Außenkante (Stein 13). Jeder Ring schrumpft und verliert Verschiebung in ganzen Stufen, bis er verschwindet. Nur was hinter dem Maul liegt, wird verzerrt (nahe Säulen und der Boden vor Gorm bleiben unberührt), deshalb ist der Ring unten am Boden angeschnitten.
2. **Beben.** Staub und Steinchen rieseln von der Decke und den Säulenköpfen (Staub: Stein 13, 12, 10, 8 nach Alter; Steinchen: Stein 14, 12, 10, prallen am Boden, liegen 0,23 s). In B zusätzlich ein Staubring am Boden, der von Gorms Füßen nach außen läuft.
3. **Kamerawackeln.** Bildverschiebung in ganzen Bildpunkten, gleiche Form wie `DamageFeedback.Jolt` (Sinus, Stärke mit der Wurzel der Restzeit): `Verschiebung = Radiant · 343 Bildpunkte je Radiant · sqrt(1 − Zeit/Dauer)`.

## Die zwei Varianten

| | A – zurückhaltend | B – deutlich |
|---|---|---|
| Ringe | 3, alle 0,4 s (Tick 18, 42, 66) | 5, alle 0,25 s (Tick 18, 33, 48, 63, 78) |
| Lebensdauer eines Rings | 1,0 s | 1,1 s |
| Ringdicke am Anfang (am Maul in 7,5 m) | 0,55 m = 25 Bildpunkte | 0,95 m = 43 Bildpunkte |
| Verschiebung im Ring | 4 Bildpunkte, fällt in Stufen auf 0 | 8 Bildpunkte, fällt in Stufen auf 0 |
| Kante | 3 Bildpunkte hell | 4 Bildpunkte hell, dazu 3 Bildpunkte dunkle Innenkante (Stein 1) |
| Schleier | 35 % der Ringdicke | 45 % der Ringdicke |
| Staub / Steinchen | 30 / 8 | 80 / 16 |
| Staubring am Boden | keiner | 2 Wellen mit je 30 Würfeln (Tick 18, 48) |
| Wackeln | 0,012 rad (4 Bildpunkte), 1,6 s | 0,030 rad (10 Bildpunkte), 2,2 s |

## Messwerte (8 m Abstand, Ausschnitt gemessen im Bild)

| | A | B |
|---|---|---|
| Dauer des Effekts (erster bis letzter Tick mit Ring) | Tick 18 bis 118 = 1,7 s | Tick 18 bis 139 = 2,0 s |
| Ringe gleichzeitig (Höchstwert) | 3 | 5 |
| Größte Verschiebung | 4 Bildpunkte | 8 Bildpunkte |
| Teilchen im Bild (Höchstwert) | 38 | 112 |
| Teilchengröße in Bildpunkten (kleinste / mittlere / größte, über alle Bahnen) | 4 / 8 / 31 | 3 / 10 / 37 |
| Größte Teilchenfläche in einem Bild | 1375 Bildpunkte | 3910 Bildpunkte |
| Größte Ringfläche in einem Bild | 31 288 Bildpunkte (7,6 % des Bildes) | 93 136 Bildpunkte (22,7 %) |
| Ringe auf Gorms Silhouette, 0,3 bis 1,8 s (Anteil der Silhouette, den ein Ringband berührt) | höchstens 33 % | höchstens 60 % |
| Ringe auf Gorm ab 1,8 s (Sturmangriff) | 0 % | 3 % |
| Teilchen, die Gorm verdecken (Anteil der Silhouette) | 0,0 % | höchstens 4,2 % |
| Kamerawackeln, größter Ausschlag | 4 Bildpunkte | 10 Bildpunkte |
| Letzter Tick mit Wackeln | 112 (1,9 s) | 143 (2,4 s, Ende des Clips) |
| Palettenfarben | Stein 1, 8, 9, 10, 12, 13, 14 | Stein 1, 6, 8, 9, 10, 12, 13, 14 |

Kein Rot, kein Gold, kein Bloom, keine Kantenglättung; alles ist nach der Rasterung mitgekörnt (Effekt wird vor der 15-Bit-Körnung gezeichnet). Bezug für das Wackeln: der vorhandene Jolt (0,035 rad, 0,25 s) und das Dauerbeben `Quake` (0,02 rad, 1,5 s) in `DamageFeedback.cs`.

## Vorschlag für das Kamerawackeln (Zahlen für Balance und Einstellung #1030, #1021)

- Beginn mit dem ersten Ring (Maul auf, 0,3 s nach dem Drop), Dauer 2,2 s, Abklingen mit `sqrt(Rest)`.
- Stärke 0,030 rad (Variante B) oder 0,012 rad (A); `Stärke = Grundwert · Einstellung` mit der Einstellung aus #1030 (0 = aus, 1 = voll), damit es sich abschwächen lässt. Bei Einstellung 0 bleiben Ringe, Staub und Steinchen unverändert, nur die Kamera steht still.
- Beides sind Radiantwerte wie die bestehenden `JoltRadians` und `QuakeRadians`.

## Lesbarkeit im Kampf

- Die Ringe laufen mit 6,5 bis 7 m/s nach außen und sind nach 1,0 bis 1,1 s weg. Ab 1,8 s, wenn der Sturmangriff beginnt, liegen sie nicht mehr auf Gorm (0 % / 3 %).
- Teilchen verdecken Gorm kaum (0 % / höchstens 4,2 %), weil sie von oben fallen und klein bleiben; der Staubring am Boden in B liegt auf seinen Füßen (vermutlich der Teil der 4,2 %, nicht einzeln gemessen).
- Während des Brüllens liegt in B mehr als die Hälfte der Silhouette unter einem Ringband (Schleier, Kante, Verschiebung). Der Umriss bleibt in den Bildern lesbar, weil der Schleier nur jeden zweiten Bildpunkt aufhellt; wo das im Spiel stört, ist die Dicke (0,95 m) der erste Regler.

## Empfehlung

**B**, mit der Dicke und dem Wackeln als Stellschrauben. Der Mensch wollte Phase 2 „auffälliger“ einleiten; A liest sich in den Bildern als dünne Linie vor einem dunklen Raum, B als Druckwelle, die man auch am Bildrand und im Augenwinkel sieht, und das größere Wackeln (10 Bildpunkte) ist noch kleiner als der Treffer-Jolt aus `DamageFeedback` (12 Bildpunkte). Die Kosten sind Gorms bedeckte Silhouette während des Brüllens (60 %), die ab dem Sturmangriff auf 3 % fällt.

## Baubar im Spiel (Bausteine, die es schon gibt)

- Ringe: ein Vollbild-Durchgang nach dem 3D-Bild (Verschiebung der Bildpunkte im Ring, Schleier und Kante), Ringmitte aus dem Maul per Projektion; dieselbe Stelle wie `DamageFeedback.Jolt`/Bildrand-Effekte, kein neues Modell. Alternativ als Scheiben-Modell ähnlich `ShockwaveView` (aber dort ist es ein Steinring am Boden, kein Luft-Effekt).
- Staub/Steinchen: `DustCloud`/`DustCloudView` (Staub, Säulenbruch) und die fallenden Decken-Steine aus Gorms Phase-2-Hammerschlag (`Gorm.cs`); Zufall mit Seed im Spielzustand.
- Staubring: `GormFloorEffects` (Bodenringe).
- Wackeln: `DamageFeedback.Jolt()` um einen dritten Anteil erweitern.
- Das Ereignis (Moment des Drops, Beginn und Dauer des Brüllens) kommt aus `Core` (`WorldMusic.PhaseChangeTick`, `GormRoared`); Dauer und Stärke gehören in `assets/balance.json`.

## Grenzen

- Gorm ist eine Silhouette; wie die echte Figur und ihr Maul sich bewegen, ist offen. Die Maulhöhe (2,8 m in Ruhe laut `BodyParts`, 3,3 m aufgebäumt) ist eine Annahme und im Skript als `MOUTH_REST` / `MOUTH_UP` einstellbar.
- Gemessen wurde im Probebild (Python-Strahlschnitt), nicht im Spiel; im Spiel ist das Bild schon durch den Shader gelaufen.
- Die Ringe verzerren nur, was hinter dem Maul liegt (Tiefentest); dass der Ring unten vom Boden angeschnitten wirkt, ist Absicht und im Bild sichtbar.
- Die Halle in der Probe hat vier Säulen an anderer Stelle als `great-hall.txt`; es zählt der Eindruck aus Spielersicht, nicht der Grundriss.
- Ton und Beben-Gefühl in Bewegung kann nur der Mensch im GIF beurteilen.

## Erzeugen

Werkzeug ist das Python, das Blender mitbringt (mit NumPy). Szene, PNG, GIF und Schrift kommen aus `../fackel/fackel.py` (als Modul geladen). Aufruf aus dem Repository-Wurzelverzeichnis:

```
"<Blender-Ordner>\5.3\python\bin\python.exe" design/proben/effekte/gorm-bruellen-1230/gorm_bruellen.py
```

Fester Seed (12301, 12302), jeder Lauf liefert dieselben Dateien.

## Eingebaut (Issue #1240)

Variante B ist vorläufig eingebaut (Entscheidung der Leitung). Takt, Dauer und Farben sind die von B (Ringe bei 0,30 / 0,55 / 0,80 / 1,05 / 1,30 s, 1,1 s Lebensdauer, Staub, Bodenringe, Beben).

**Erster Einbau abgelehnt (2026-12-17):** Die Ringe waren ein Vollbild-Durchgang über das fertige Bild (Shader). Urteil des Menschen, wörtlich: „Der Brüll effekt sollte 3dimensional von gorm ausgehen und nicht einfach ein effekt auf dem screen sein. Überdeckt ja sogar die Waffen...“ Der Durchgang und der Shader sind entfernt.

**Jetzt:** Die Welle ist Geometrie im Raum (`src/SilverAndAsh.Game/Rendering/Roar/RoarShell.cs`, gezeichnet in `RoarPass.cs`): ein Ring aus 28 Blöcken steht quer zum Weg der Welle, mittig auf dem Weg vom Maul zum Spieler, und weitet sich beim Laufen (Kegel, 0,6 m Radius je Meter Weg). Gewählt wurden Ringe statt Kugelschalen: Aus der Ich-Sicht sieht man den Ring von Gorm her größer werden und um sich herum durchgehen, und ein Ring ist mit 56 Blöcken je Ring billig. Dahinter liegen je Ring ein Schleier (jeder zweite Block, Stein 9) und ein Schatten (die anderen, Stein 1). Die Tiefe sortiert das Spiel: Säulen und Wände verdecken die Welle, die Waffe wird später gezeichnet und liegt darüber.

Aufnahmen aus dem Spiel (`--photo gorm-phase2`, Folge alle 5 Ticks, Fenster verdeckt): `ingame-gorm-phase2.png` (Ende des Brüllens), `ingame-saeule-verdeckt.png` (Säule vor dem Ring), `ingame-waffe-ueber-welle.png` (Waffen über dem Ring), `ingame-gorm-bruellen-3d-streifen.png` (sechs Zeitpunkte) und `ingame-gorm-bruellen-3d.gif` (12 Bilder/s, Ticks 5 bis 85). Variante A und B bleiben als Vergleich im Ordner.

**Zweiter Einbau, Urteil des Menschen (2026-12-17), wörtlich:** „Besser. vllt. etwas subtieler und in Grau-weiß.“ Die Bauart im Raum bleibt; geändert ist die Wirkung:
- Farbe: Reihe Werkstein der Hauptpalette (209,193,200 bis 171,159,164), die hellste neutrale Reihe; die Reihe Stein zieht ins Rosa-Braune, Eisen ins Blaue. Die Laterne dunkelt die Welle nicht mehr ab (`SetGlow(1)`), nur der Nebel in der Ferne.
- Subtiler: ein schmales Band (0,08 m statt 0,12 m) aus Strichen mit Lücken (Block 62 % des Abstands) statt eines geschlossenen Reifens; die dunklen Schatten-Klötze entfallen, hinter dem Band läuft nur ein dünner Schweif auf jedem zweiten Block; das Band wird mit dem Alter schmaler (bis auf die Hälfte) und dunkler, und nahe am Auge bis auf 40 % schmaler (Regler `RingNearMetres`, `RingNearShare`, `RingThinning`).
- Gemessen im Bild (480 Zeilen, 854 Pixel breit) an den senkrechten Teilen des Rings: helles Band allein 7 bis 8 Pixel breit bei Tick 30 und 6 bis 7 bei Tick 85; vorher 12 Pixel (Band mit Schleier, gleiche Stelle). Variante B hatte 4 Pixel bei 10 m.
- Bilder: `ingame-vorher-nachher.png` (links erster Einbau im Raum, rechts jetzt, Tick 45 und 85), `ingame-gorm-bruellen-3d-streifen.png` (Tick 20 bis 125) und `ingame-gorm-bruellen-3d.gif` (Tick 5 bis 155, also bis über das Ende der Welle bei etwa Tick 144; nach Tick 85 steht Gorm in der Fotoszene still, die Welle läuft weiter).

**Dritter Einbau, Urteil des Menschen (2026-12-17), wörtlich:** „Passt, prüfen lassen“ (Farbe und Zurückhaltung), dazu: „Wobei mach den mal als ein objekt. Sieht aus, als wär er aus vielen kacheln. Vllt. Lieber meherere Ringe“. Der Ring ist jetzt ein einziger geschlossener Reif statt Strichen:
- Bauart: ein Vieleck mit 28 Ecken als flaches Band (Vorder-, Rück-, Außen- und Innenfläche, `RoarShell.Band`), Flächen stoßen exakt an den Kanten zusammen, ein Farbwert für den ganzen Ring, ohne Rückseiten-Ausblendung gezeichnet. Der Schweif entfällt.
- Mehr Ringe: acht statt fünf (`RoarProfile.RingStarts`, alle 1/7 s von 0,30 bis 1,30 s), Gesamtdauer unverändert 2,4 s. Band 0,15 m (vorher 0,08 m bei Strichen, weil ein geschlossener Reif bei gleicher Breite schmaler wirkt); die Tiefe des Bandes nie größer als seine Breite.
- Gemessen im Bild (senkrechte Teile): ferne und mittlere Ringe 2 bis 4 Pixel breit, der Ring, der am Spieler vorbeiläuft, 12 bis 13 Pixel am Bildrand (vorher bei Strichen 20).
- Bilder: `ingame-vorher-nachher.png` (links gestrichelt, rechts geschlossen, Tick 45 und 85), `ingame-gorm-bruellen-3d-streifen.png`, `ingame-gorm-bruellen-3d.gif` (Tick 5 bis 155).

**Zusatz (2026-12-17), Urteil des Menschen: „Auf 2,0 s“** (das Brüllen wird 2,0 s lang; `gorm.roarTime` ändert PR 1243). Der Takt der Ringe hängt deshalb am Fortschritt des Brüllens, nicht an festen Sekunden: `RoarProfile.RingsFromShare` = 0,27 (Kiefer ganz offen) und `RingsToShare` = 0,865 (Brüllen endet), acht Ringe gleichmäßig dazwischen; `RoarProfile.ForRoarSeconds(roarTime)` rechnet Ringe, Schütteln, Staub und Bodenwellen auf die echte Dauer um (`RunSession.BeginRoar` liest `Balance.Gorm.RoarTime`). Bei 1,5 s: erster Ring 0,405 s, letzter 1,30 s; bei 2,0 s: 0,54 s und 1,73 s, jeweils vor dem Rückweg in die Ruhe. Die Bilder oben zeigen noch den Takt von 1,5 s mit Ringen ab 0,30 s.

**Nach dem Review (2026-12-17):** Das Abschalten der Rückseiten-Ausblendung wirkte nicht (Raylib zeichnet erst beim nächsten Leeren des Stapels), sichtbar waren nur Innen- und Außenwand: die Doppellinie, die der Mensch mit „Passt, prüfen lassen“ angenommen hat. Entscheidung der Leitung: Das Aussehen bleibt, wird aber bewusst gebaut. Das Band besteht nur noch aus Außen- und Innenwand, beide von beiden Seiten gezeichnet (Stapel wird vor dem Ausschalten und vor dem Einschalten der Ausblendung geleert). Beleg: `ingame-culling-vorher-nachher.png` (Sicht von vorn, Tick 30, 45, 60, links Stand vor dem Umbau, rechts danach). Unterschied: wenige Pixel; die Ringe starten jetzt an dem Ort, an dem sie das Maul verlassen haben (die Maulhöhe steigt beim Brüllen), statt dem steigenden Maul zu folgen. Ein Bild nach dem Vorbeilaufen eines Rings ist in dieser Fotoszene nicht möglich: der Spieler steht mit dem Rücken zu einer Wand. Alle anderen Bilder in diesem Ordner stammen vom Stand nach dem Umbau.

**Ende des Brüllens (zweite Review-Runde):** Das planmäßige Ende nach `gorm.roarTime` schneidet Beben und Staub nicht ab; sie laufen in voller Länge aus (Beben 2,2 s ab dem ersten Ring). Nur ein Stopp vor dem Ende (Gorm stirbt, Zustand endet vorzeitig) hört auf: keine neuen Ringe, Steinchen und Bodenwellen, das Beben klingt in 0,25 s ab, fliegende Ringe laufen aus.

**Dritte Runde:** Jeder Stopp des Brüllens gibt die Ringe nahe Gorm frei (sie verschwinden, damit sie ihn beim Losrennen nicht verdecken), auch am planmäßigen Ende. Nur ein vorzeitiger Stopp (mehr als 0,05 s vor dem Ende) schneidet zusätzlich Ringe, Steinchen und Beben ab; stirbt Gorm vor dem ersten Ring, erscheint vom Effekt nichts.

**Ringe am Maul (#1245, 2026-12-17):** Die neue Brüll-Haltung (#1241) hält den Kopf tiefer und weiter zurück; der Ursprung der Ringe lag etwa 0,9 m vor und 0,65 m über dem Maul. Gemessen an der Haltung (Kiefer-Spitze des Modells samt Anheben der Figur): Maul 2,62 bis 2,68 m hoch und -0,19 bis 0,01 m vor den Füßen, solange Ringe starten (Wanderung etwa 0,06 m in der Höhe, 0,2 m nach vorn). `RoarProfile.MouthRest` und `MouthUp` sind auf diese Werte gesetzt; `RoarMouthTests` prüft jeden Ringstart gegen die Haltung (höchstens 0,15 m, gemessen schlimmstenfalls 0,09 m, bei 1,5 s und 2,0 s). Bild: `ingame-ringe-am-maul-seite.png` (Ansicht von der Seite im Spiel, Tick 33, 36, 42, 51: der erste Ring entsteht am Kopf).
