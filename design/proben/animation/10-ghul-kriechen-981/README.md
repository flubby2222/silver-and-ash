# Ghul: Kriechen überarbeiten (Issue #981, Probestück, nicht im Spiel)

Urteil vom 2026-12-19: Der Ghul bleibt ein Kriecher; erst das Kriechen wird überarbeitet, die Treffer-Reaktion (#1022) wird danach auf der neuen Grundbewegung neu gezeigt.
Das Stück ist ein **Entwurf außerhalb des Spiels**: kein Spielcode, `balance.json` und Modell unberührt. Alles ist per Skript erzeugt (`kriech_haltung.py` = Bewegung in reinem numpy, `ghul_kriechen.py` = Blender-Aufnahme und Messung, `bauen.sh` = Blätter und GIFs mit ffmpeg).

## Bilder (Ordner `ergebnis/`)

Je Ansicht ein Blatt (`blatt_<ansicht>.png`, Zeilen: heute, A, B, C) und zwei GIFs (`kriechen_<ansicht>_echt.gif` in Echtzeit, `..._langsam.gif` 4-fach langsam; Ticknummer steht im Bild, alle unter 1 MB; Boden = Raster 0,25 m, orange Querbänder alle 0,5 m, so sieht man Rutschen der Hände).

| Ansicht | Datei | Zweck |
|---|---|---|
| Seite, Kamera fährt mit | `*_seite_folgt` | Gang, Rumpf, Hände auf dem Raster (Ticks 24..150) |
| Seite, Kamera steht | `*_seite_fest` | die Figur läuft sichtbar durchs Bild (Ticks 24..90, nur die Strecke, die ins Bild passt) |
| Von vorn | `*_vorn` | Schulter-/Hüftgegenlauf, Kopf, Ankündigung (Kamera 1,5 m hoch) |
| Spielersicht | `*_spieler` | Auge 1,5 m, Ghul läuft von 8 m schräg heran (Ticks 64..150 im GIF) |

Zahlen: `ergebnis/zahlen.txt` (lesbar), `ergebnis/messung.json` (alles).

## Warum das Kriechen heute steif ist

Gemessen am Code (`GhoulPose.Angles`, `GhoulAnimations.Advance`) und an den Aufnahmen:

- Bewegt sich nur: Oberarm ±20°, Unterarm ∓10°, Oberschenkel ±12° (alles Neigung um die Quer-Achse, ein Sinus, Arme und Beine im Gegentakt). **Starr:** Rumpf, Kopf, Unterschenkel (Kiefer fest -12°). Keine Gewichtsverlagerung, keine Drehung von Schultern und Hüfte, kein Heben und Setzen.
- Zyklus: 4,5 Zyklen je Sekunde = 13,3 Ticks. Das Kriechen schaltet bei Tempo 5 m/s sofort von 0 auf 1 (`Ghoul.Move` setzt die Geschwindigkeit direkt), es gibt weder Anlauf noch Auslauf noch Lauern im Stand.
- Schrittweite je Zyklus 1,11 m, die Hand pendelt aber nur ±0,17 m: Die Hände rutschen. Gemessen über die 90 Kriech-Ticks (7,5 m Weg): **Rutschen der aufgesetzten Handpunkte 56 bis 63 cm je Zyklus, der Zehenpunkte 78 cm je Zyklus**, die Hände gleiten, ohne je abgehoben zu werden.
- Der linke Unterarm taucht bei Tick 59 bis **-0,092 m unter den Boden** (Ruhehaltung selbst: -0,02 m, Knie und Hand). Das ist ein Befund an der heutigen Haltung.
- Der Wechsel Stand → Kriechen ist hart (Tick 30: Armwinkel springen von 0 auf ±20°).

## Gemeinsame Grundlagen der drei Entwürfe

- **Hände und Zehen werden in der Welt verankert** (2-Glied-IK in der Längsebene): in der Stützphase stehen sie fest auf dem Boden, in der Schwungphase heben sie in einem Bogen ab und setzen weiter vorn. Das verhindert das Rutschen am Entwurf selbst.
- **Diagonaler Gang** (linke Hand mit rechtem Fuß), Schritt je Weg statt je Zeit: Der Zyklus bleibt an der Strecke (5 m/s) gebunden.
- Rumpf: Rollen, Gieren und Nicken um den Hüft-Drehpunkt, Schultern und Hüfte gegenläufig; **Kopf bleibt mit Verzögerung auf dem Ziel** (gegen die Rumpfdrehung gedreht), Kiefer zuckt mit dem Schritt.
- **Stand/Lauern** (Ticks 0..29): Atmen im Rumpf, Kopf sucht, Kiefer zuckt, Hände unbewegt. **Anlauf/Auslauf** je 8 Ticks (Gewicht verlagert sich, danach löst sich das Raster der Hände wieder).
- **Ankündigung (WindUp) unverändert:** Ab Tick 120 laufen die Entwürfe in genau die Haltung von heute (`GhoulPose` bei WindUp=1), die Augen glühen weiter nach `GhoulEyes` (Drittel, rot nur in den Augen). Gemessen: Abweichung bei WindUp=1 von heute **0,000 Grad** in allen Teilen für A, B, C. Das Bild t134/t150 in den Blättern zeigt es. Der Clip läuft deshalb bis Tick 150, weil WindUp erst dann 1 erreicht (nicht Tick 149).

## Die Entwürfe (Zeit in Ticks, 60 je Sekunde; alle Winkel in Grad)

| | heute | **A Pirsch** | B Zerren | C Echse |
|---|---|---|---|---|
| Zyklus | 13,3 (4,5/s) | **18** (3,3/s) | 14 (4,3/s) | 24 (2,5/s) |
| Schritt, Hand vor/zurück zum Rumpf | ±0,17 m | +0,34 / -0,30 m | +0,42 / -0,18 m | +0,40 / -0,36 m |
| Handhub in der Schwungphase | 0 | 0,13 m | 0,20 m | 0,10 m |
| Verlauf der Hand | Sinus | Sinus, gleichmäßig | **schnappt** (kurz, beschleunigt, 35 % Standzeit) | gleichmäßig |
| Rumpf Rollen / Gieren / Nicken | 0 / 0 / 0 | 5 / 6 / 2,5 | 3 / 9 / 5 | 7 / 11 / 1,5 |
| Kopf gegen den Rumpf, Verzögerung | 0 | 90 %, 3 Ticks | 60 %, 1,5 Ticks | 35 %, 4 Ticks |
| Heben des Rumpfes (nur nach oben) | 0 | 2 cm | 3 cm, dazu Ruck vor/zurück ±4 cm | 1,2 cm |
| Spreizung der Arme | 0 | 0 | 0 | 14 |
| Beine: Schritt, Hub, Nachlauf | ±12°, 0 | 0,20/-0,20 m, 6 cm, 0,12 Zyklus | 0,16/-0,26 m, 11 cm, 0,3 Zyklus | 0,24/-0,24 m, 5 cm, 0,08 Zyklus |
| Kiefer-Zucken | 0 | 4 | 9 | 3 |
| Charakter | gleichmäßig pendelnd | schleichend, lauernd, gewichtig | ruckartig, zerrend, aggressiv | tief, breit, eidechsenhaft |

## Messungen (90 Kriech-Ticks, Ticks 30..119, 7,5 m Weg)

| | heute | A | B | C |
|---|---|---|---|---|
| Zyklen im Kriechen | 6,75 | 5,0 | 6,4 | 3,75 |
| Rutschen Hand, cm je Zyklus (Punkt unter 3 cm) | 56 / 63 | **18 / 23** | 33 / 33 | 27 / 29 |
| ... nur aufgesetzt (unter 1,2 cm Höhe) | 51 / 58 | 8 / 9 | 13 / 17 | 9 / 19 |
| Rutschen Zehe, cm je Zyklus | 78 / 78 | 21 / 24 | **6 / 8** | 54 / 61 |
| tiefster Punkt (Ruhehaltung -0,02) | **-0,092** (Tick 59, Unterarm) | -0,023 | -0,025 | -0,022 |
| Breite im Kriechen (Trefferfläche: Radius 0,4) | ±0,36 | ±0,43 | ±0,43 | **±0,68** |
| größter Abstand vom Mittelpunkt | 0,86 | 0,93 | 0,95 | 0,99 |
| Höhe | 0,93 | 0,96 | 0,98 | 0,95 |
| größter Sprung eines Gelenks je Tick | 20° | 51° (Unterarm) | 66° (Unterarm) | 50° |
| WindUp 1 gegen heute | 0 | 0,000 | 0,000 | 0,000 |

(Je Wert links nx = Seite -x, rechts px; Rest in `zahlen.txt`.) Das verbleibende Rutschen stammt vor allem aus dem Absetzen und Abheben und den Anlauf-Ticks; unter 1,2 cm Höhe rutscht die Hand bei A um knapp 1 cm je Zyklus.
**Tiefster Punkt:** Alle drei bleiben auf dem Niveau der Ruhehaltung (-0,02 m, Hüll-Knie), kein neues Durchstechen. **Gegen die Trefferfläche:** Körper 0,4 m Radius, Torso 0,42; die Hände reichen in A und B bis 0,43 seitlich und bis 0,9 m vor und zurück (heute 0,36 / 0,81 / -0,53): Nur C ist mit 0,68 m deutlich breiter als sein Treffer-Radius.

## Empfehlung: A „Pirsch“

Grund: A ist die einzige Variante, die in allen vier Ansichten gleichzeitig **lesbar, bedrohlich und sauber** ist. Der Gang ist ein schleichender, gewichtiger Diagonalschritt mit sichtbarer Gewichtsverlagerung, der Kopf bleibt mit Verzögerung auf dem Spieler (in der Spielersicht der wichtigste Eindruck), die Hände stehen fest auf dem Raster (Rutschen von 56 auf 18 cm je Zyklus; nur noch Absetzen und Abheben), nichts sticht durch den Boden, und die Breite bleibt nahe am Treffer-Radius. B wirkt auf Einzelbildern am wildesten, die Handschläge (bis 66° je Tick) sind aber bei 5 m/s in der Spielersicht kaum noch zu unterscheiden und kosten Ruhe in der Mitte, die die Ankündigung braucht. C ist eindrucksvoll in Seite und von vorn, aber zu breit (0,68 m gegen Treffer-Radius 0,4: Spieler würden den Körper an der falschen Stelle zu treffen glauben) und mit 3,75 Zyklen zu langsam für 5 m/s; die Zehen rutschen am meisten.
Ein Gedanke für eine zweite Runde: aus B nur die schnappende Handbahn und das Kopfnicken übernehmen, als Zuschlag auf A.

## Für den Einbau (nur Hinweise, nichts davon ist umgesetzt)

- **Nur Darstellung (`Game`, `GhoulViews`)**: Hand- und Fußziele und die 2-Glied-IK; sie brauchen nur Phase, Tempo und die Modellmaße. Die Bahnen sind in `kriech_haltung.py` reine Formeln ohne Zustand außer der Phase.
- **`Core` (`GhoulPose`, `GhoulAnimations`)**: Rollen und Gieren von Rumpf und Kopf brauchen mehr als die heutige reine Neigung (`GhoulViews._turns` ist schon `Matrix4x4[]`, `GhoulPose.Angles` liefert nur Grad um eine Achse). Der Anlauf/Auslauf (8 Ticks) und der Stand-Takt (Atmen, Kopf, Kiefer) gehören in `GhoulAnimations`, ebenso `CrawlCyclesPerMetre` (A: 0,67 statt 0,9 Zyklen je Meter, also 1,5 m je Zyklus). Der harte Wechsel 0→1 in `Ghoul.Move` ist die Ursache für den harten Übergang; die Glättung kann in der Darstellung entstehen, ohne `Move` zu ändern.
- Die Ankündigung bleibt, wie sie ist: Ab Tick 120 laufen A, B, C mit dem WindUp-Fortschritt in die heutige Haltung (Lauern und Kriechbewegung blenden dabei aus); bei WindUp=1 ist sie identisch.

## Offen

- Die Bahnen sind für gerade Läufe berechnet; beim Kurvenlauf und bei Geschwindigkeitswechseln (Stocken, Rückstoß) ist die Verankerung der Hände nicht geprüft.
- Die Sprünge der Hände je Tick (bis 51° in A) sind die Schwungphase bei 18-Ticks-Zyklus; im Film in Ordnung, im Spiel mit 60 Hz zu prüfen, ob es flimmert.
- Nur der Ghul in der Aufnahme; keine Mehrfach-Ghule (Phasenversatz je Ghul nötig, damit nicht alle im Takt kriechen).
- Rutschen und Tiefe wurden am Gitternetz des Modells gemessen (Punktkontakt Hand/Zehenspitze), nicht gegen Wände; Türen/Wandabstände wurden nicht geprüft.
- Kamera in `seite_fest` ist fest; die Figur ist dort klein. Aussagekraft haben `seite_folgt` und `vorn`.
