# Mehr Blut und Gore: Probestück (Issue #1267)

Wortlaut des Menschen: „Bisschen mehr gore/blut“. Gemeint ist eine Steigerung gegenüber heute, kein Splatter-Spiel. Grenze setzt #960 (Altersfreigabe, Steam-Fragebogen). Probe außerhalb des Spiels, nichts eingebaut.

## Ist-Stand (aus dem Code gelesen)

Das Spiel hat **kein Blut**. Ghul-Treffer: Aufblitzen der Figur (warmes Weiß 0,15 s, bei Kopftreffer Rot 0,35 s), Zucken 0,2 s, Treffer-Stopp; Tod: 0,4 s Zusammensinken mit Wurf zur Seite (`GhoulAnimations`). Spalte „HEUTE“ im Blatt zeigt genau das (Blitz und Zusammensinken wie im Spiel; das Kippen ist hier nur genähert).

## Dateien

| Datei | Inhalt |
|---|---|
| `blut-blatt.png` | Vergleichsblatt: Spalten HEUTE, A, B, C; Zeilenpaare Nahkampf, Schuss auf den Kopf, Tod; je 8 Ticks (133 ms) und 200 Ticks (3,3 s) nach dem Treffer |
| `blut-heute-streifen.png`, `blut-a-streifen.png`, `blut-b-streifen.png`, `blut-c-streifen.png` | je Stufe 11 Bilder × 3 Auftritte, Ticks 0, 2, 4, 7, 11, 16, 26, 45, 150, 330, 420 |
| `blut-heute.gif`, `blut-a.gif`, `blut-b.gif`, `blut-c.gif` | je Stufe ein Clip, drei Auftritte nebeneinander; erste Sekunde in Echtzeit (alle 2 Ticks), danach Zeitraffer (alle 30 Ticks) |
| `blut.py`, `glb_figuren.py` | erzeugen alles neu (Blenders Python mit NumPy: `"<Blender>/5.3/python/bin/python.exe" -I design/proben/effekte/blut-1267/blut.py`, rund 6 min) |
| `messwerte.json` | alle Zahlen unten |

Die Clips sind stumm. Ansicht 854 × 480 aus Spielersicht (70 Grad, Augenhöhe 1,6 m), echtes Ghul-Modell, Gang mit Spiel-Textur, Nebel, Laterne, Körnung wie im 3D-Bild.

## Die Stufen (jede baut auf der vorigen auf)

- **A dezent:** Spritzer-Wolke am Treffpunkt (5 große Quadrate, 7–9 Ticks) und 22 Tropfen (Schuss 14) in Schlagrichtung (Hieb von links nach rechts, Schuss nach hinten). Tropfen verschwinden am Boden. Nichts bleibt liegen.
- **B mittel:** A, dazu Tropfen hinterlassen Flecken auf Boden und Wand (Zellen 4 cm), dunkle Wunde auf dem Ghul, zwei Nachtropfen. Flecken liegen 240 Ticks (4 s), dunkeln in drei Stufen nach und lösen sich dann Zelle für Zelle in 180 Ticks (3 s) auf.
- **C deutlich:** B, dazu ein Schwall bei Kopftreffer (Fontäne 14 Ticks, 3 Tropfen je Tick) und beim Tod (Fontäne aus dem Rumpf, Blutlache wächst in 60 Ticks auf 0,34 m Radius). Der Nahkampf-Rumpftreffer bleibt wie in B.

## Messwerte (messwerte.json, im Bild nachgezählt)

| Auftritt, Stufe | Tropfen gesamt | Spitze gleichzeitig lebend | Teilchen in Bildpunkten (min / Median / max) | Spitze Blutpixel gegenüber HEUTE | Flecken-Zellen Spitze (zu Vierecken zusammengefasst) | Spritzer endet | Flecken weg |
|---|---|---|---|---|---|---|---|
| Nahkampf A | 22 | 27 | 3 / 5 / 16 | 624 (0,15 %) | – | Tick 46 | – |
| Nahkampf B/C | 24 | 27 | 3 / 5 / 16 | 1452 (0,35 %) | 141 (62) | Tick 60 | nach Tick 480 |
| Schuss A | 14 | 19 | 3 / 4 / 10 | 208 (0,05 %) | – | Tick 40 | – |
| Schuss B | 16 | 19 | 3 / 4 / 10 | 259 (0,06 %) | 110 (47) | Tick 60 | nach Tick 480 |
| Schuss C | 58 | 57 | 3 / 3 / 10 | 657 (0,16 %) | 324 (148) | Tick 60 | nach Tick 480 |
| Tod A | 22 | 27 | 3 / 5 / 16 | 950 (0,23 %) | – | Tick 44 | – |
| Tod B | 24 | 27 | 3 / 5 / 16 | 950 (0,23 %) | 129 (54) | Tick 60 | Tick 462 |
| Tod C | 66 | 63 | 3 / 6 / 16 | 8552 (2,09 %) | 558 (203) | Tick 60 | nach Tick 480 |

Mindestgröße 3 Bildpunkte (Art Bible: 2–3 px bei 2–4 m). Farben nur die Zeile „Blutrot“ der Hauptpalette, Teilchen mit Faktor 0,82 gedämpft und eingenebelt. Der größte Auftritt (Tod C) deckt gut 2 % des Bildes; die Lache ist der Hauptanteil.

## Was ich im Bild gesehen habe (ehrlich)

- Der Spritzer (A) liest sich im Nahkampf klar, beim Schuss auf 4 m ist er klein (Median 4 px, 0,05 % Bild). Ein Kopfschuss in A fällt neben dem roten Blitz kaum auf, erst der Schwall in C trägt ihn.
- Die Flecken (B) sind im Zeitraffer gut zu lesen, im Spiel aber leicht zu übersehen: auf dem Boden in der Nähe des Ghuls wenige kleine Placken. Wirkung in Bewegung beurteilt der Mensch.
- C beim Tod ist die einzige Stufe, die „Gore“ ist (Lache, Fontäne). Die Lache wirkt flächig und sauber; Rand ist grob gezackt (Zellen), passt zum PS1-Stil.
- Unsicher: das Zusammensinken im Probebild ist eine Näherung (Kippen um die Blickachse), echte Lage der Wunde im Spiel folgt der Pose. Treffpunkte (Rumpf, Kopf) sind aus der Modellhöhe geschätzt, nicht aus einem Ereignis.

## Empfehlung

**Stufe B als Grundstufe, C als Einstellung „viel“.** A allein ist ein Tropfenstoß ohne Nachwirkung, der im Spiel zwischen Blitz und Zucken untergeht; B gibt dem Treffer Dauer (Flecken) und ist mit 0,35 % Bildfläche und höchstens 27 gleichzeitigen Tropfen zurückhaltend. „Bisschen mehr“ trifft B. C geht mit 2 % Bildfläche beim Tod deutlich weiter und sollte vom Altersfreigabe-Urteil (#960) abhängen.

## Für den Einbau

**Genügt schon aus `Core`:** `GhoulHit` (Schaden, Kopf-/Kritisch-Kennzeichen `Critical`), `GhoulDied`, `BatHit`, `MeleeSwung` und `ShotFired` (Ursprung, Richtung), `BulletImpact` (Wand, Punkt, Normale). Daraus lässt sich ein Spritzer in Schlagrichtung bauen (Richtung = von Spieler zu `Place`).

**Fehlt:** (1) Treffpunkt auf dem Körper (heute nur `Place` = Körperposition); (2) Kopftreffer-Kennzeichen mit Position (es gibt nur `Critical`); (3) Tötungsrichtung beim Tod; (4) Fleckenprojektion auf Boden und Wand braucht Zellenhöhe der Umgebung aus dem Level (Darstellung kann sie aus der Karte lesen, kein `Core`-Ereignis nötig). Punkt 1–3 ein Issue für eine Code-Sitzung.

**Werte (nicht im Code):** In `GameSettings` (wie die Kamerawackel-Stärke aus #1021) eine Einstellung „Blut“: 0 aus, 1 nur Spritzer (A), 2 mit Flecken (B), 3 voll (C). Das ist für die Altersfreigabe der wichtige Schalter. In `assets/balance.json` nur Darstellungswerte, falls gewünscht: Fleckendauer 240 Ticks, Auflösen 180 Ticks, Tropfenzahl je Treffer 22, Schwall 14 Ticks × 3 Tropfen, Lache bis 0,34 m in 60 Ticks.

**Kosten:** höchstens 63 Teilchen gleichzeitig (Spitze), bis 558 Flecken-Zellen, zu waagerechten Läufen zusammengefasst 203 Vierecke; ein Ghul-Kampf bis etwa 60 Vierecke. Für Raylib ein paar hundert Würfel oder Quads je Bild, vernachlässigbar. Offen: Flecken über viele Gegner (Obergrenze nötig, etwa 600 Zellen im Bild; älteste lösen sich zuerst auf), und die Gorm-Kämpfe wurden nicht gemessen.

## Regeln der Art Bible

Rot als Blut ist erlaubt (Treffer, Gefahr); kein rotes Signal an Gegnern: Die Wunde ist dunkel (Blutrot 2) und klein. Harte Quadrate, Hauptpalette, mitgekörnt, kein weiches Glühen.
