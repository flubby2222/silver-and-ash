# Gorm: Sturmangriff Runde 2 (Astras Haltungen, feste Füße, Tempo als Parameter)

Stand 2026-12-17. Grundlage ist Astras Runde 1 (Haltungen `ready` bis `skid`, Laufkurve `run`, Zeitplan, Treffer- und Fehlschlag-Ausgang), unverändert aus seiner `sturm.py` gelesen. Neu: Fußplan mit IK, Lauf als Funktion des Tempos, Anlauframpe, zwei Ankündigungen A/B und weicher Übergang Warnung → Lauf. Startpose ist die Schlusspose des Brüllens (`S0`, meine Fassung).

## Dateien

| Datei | Inhalt |
|---|---|
| `uebersicht.png` | Spielersicht 6 m, 12 m mit Nebel, Seite: Ankündigung A und B, Astras Runde 1 als Vorher, Lauf bei 16 m/s |
| `sturm-treffer.gif`, `sturm-leer.gif` | 16 m/s, Spielersicht, Start 14 m vor dem Spieler (Treffer / ins Leere) |
| `sturm-10ms.gif` | gleiches bei 10 m/s (Treffer) |
| `sturm-seite-16ms.gif` | mitlaufende Seitenkamera, 16 m/s, 24 m Anlaufstrecke: zeigt die Füße |
| `messtabelle.json`, `messtabelle.md` | Messung je Fall (16/10/6 m/s, Warnung 48/60 Ticks, A/B, Treffer/Leer) |
| `sturm_r2.py` | Entwurf und Messung (lädt `../5-gorm-sturm-1231/gorm_sturm.py` und Astras `sturm.py`) |
| `sturm-gif.ps1`, `uebersicht-blatt.ps1` | Beschriftung, GIF und Blatt (Windows PowerShell 5.1, ffmpeg) |

Aufruf: `blender -b --python sturm_r2.py -- --teil probe|mess|stills|gif --v 16 --wn 48 --ank A --sz treffer|leer [--d0 24] [--seite] --aus <absoluter Pfad>`.

## Kamera, damit der Ablauf im Bild bleibt

Spieler-GIFs: Gorm startet 14 m vor dem Spieler (`--d0 11`: 11 m Laufstrecke bis zum Kontakt bei 3 m), die Kamera dreht dem Kurs nach; Abstand steht im Bild. Bei 27 m Start (Standard-`--d0 24`) verschwindet Gorm im Nebel, deshalb nur für Messung und Seiten-GIF. Das Seiten-GIF folgt Gorm (Orthokamera, 1 Strich = 1 m), die ganze Strecke bis zum Stillstand ist im Bild.

## Fußrutschen

Mit dem Messverfahren des Vergleichs (Kontakt = tiefster Schienbeinpunkt höchstens 2 cm über dem Boden, mindestens 4 Ticks; Versatz der Sohle von Aufsetzen bis Abheben):

| | Vorher (Astra R1) Treffer / Fehlschlag | Nachher 16 m/s Treffer / Leer |
|---|---|---|
| Rutschen je Kontakt, größter Wert | 1,40 m / 2,68 m | 0,21 m / 0,21 m |
| Rutschen je Kontakt, Mittel | 0,59 m / 0,62 m | 0,11 m / 0,08 m |

Ziel (höchstens etwa 0,3 m) erreicht, auch bei 10 m/s (0,25 m) und 6 m/s (0,21 m). Mechanik: Stützfuß hat einen festen Weltpunkt, Schwung per Hermite-Kurve im Rumpfrahmen mit Hubbogen, Hüfte und Knie je Tick per Zwei-Gelenk-IK; Astras Arme, Rumpf, Kopf, Bank und Zeitplan bleiben. Grenze: Beim Landen im vollen Lauf fehlt der IK an einem Tick bis 0,35 m Reichweite (Treffer-Fall Tick 134 bis 136, bei 10 m/s 0,17 m); sichtbar als kurzes Nachziehen des Fußes (unter 0,06 s).

## Lauf als Funktion des Tempos

Doppelschrittlänge nach der Schrittformel von Alexander (Beinlänge 1,4 m, Schrittlänge je Beinlänge = 2,3 mal Froude-Zahl hoch 0,3), Phase aus dem Tempo, Standanteil durch die Standstrecke (≈ 0,9 m) begrenzt:

| Tempo | Doppelschritt | Zyklus | Bodenkontakt je Fuß | Zeit in der Luft |
|---|---|---|---|---|
| 6 m/s | 4,3 m | 43 Ticks | 8,6 Ticks (0,14 s) | 63 % |
| 10 m/s | 5,9 m | 35 Ticks | 4,9 Ticks (0,08 s) | 72 % |
| 16 m/s | 7,8 m | 29 Ticks | 3,1 Ticks (0,05 s) | 83 % |

Ehrliche Grenze: Bis etwa 10 bis 12 m/s (Froude-Zahl bis etwa 8) sieht der Lauf für eine 2,8-m-Figur nach Lauf aus. 16 m/s (Froude 18) ist nur noch ein stilisierter Sprung-Galopp mit sehr kurzem Bodenkontakt und 7,8 m Weite je Doppelschritt, fast drei Körperlängen; er funktioniert als Stoß, nicht als Rennen. Für das Balancing: je schneller, desto weniger Schritte im Blickfeld des Spielers (bei 16 m/s und 11 m Strecke nur etwa zwei Schritte). Astras 3 m Doppelschritt bei 6 m/s war kürzer als die Formel (4,3 m) und wirkt stampfend, bleibt aber im Rahmen. Der Rumpf hebt sich in Flugphasen stilisiert um bis zu 10 cm (physikalisch nur etwa 3 cm); das ist meine Abweichung von Astras Hop-Phase.

## Anlauframpe (für den Einbau)

Während der Warnung steht Gorm (Tempo 0). Am Ende der Warnung steigt das Tempo mit Smoothstep (`V * io(t/36)`) in 36 Ticks (0,6 s) auf V; in derselben Zeit wird die Haltung von `load` zum Lauf überblendet; die ersten Schritte starten nach 0,25 m Weg. Das passt in die 0,8-s- wie in die 1,0-s-Warnung, weil die Rampe hinter der Warnung liegt, nicht in ihr; sie verlängert den Weg bis zur Höchstgeschwindigkeit um V * 0,3 s (bei 16 m/s 4,8 m). Setzt der Code das Tempo schon zum Start der Warnung, rutscht Gorm und der Fußplan stimmt nicht.

## Ankündigung A und B (Warnung 48 Ticks, bei 60 Ticks gestreckt)

Beide Fassungen: Start `S0`, Zittern im Halt (stärker bis zum Start), Ende `load`, ohne Sprung in den Lauf. Silhouette gegen Stand/Lauf (Messung `messen`, Höhe / Breite, Meter):

| | Höhe | Breite |
|---|---|---|
| Stand (Start) | 2,1 | 2,2 |
| Astras Ankündigung R1 (`ready`, `sight`, `load`) | 2,1 bis 2,8 | 2,2 bis 2,4 |
| Lauf | 2,5 bis 2,7 | 2,1 bis 2,5 |
| **A, Aufbäumen** | **3,7 bis 4,2** | 1,2 |
| **B, Breite Hocke** | 2,1 | **3,0** |

- **A, Aufbäumen (Höhe):** kurz ducken, dann Rumpf nach hinten, Kopf in den Nacken, beide Arme über den Kopf, Keule hinten oben; hält mit Zittern, stürzt dann beschleunigt in `load`. Alle anderen Phasen sind niedrig und breit; nur A ist hoch und schmal.
- **B, Breite (Spannweite):** tiefe Hocke, beide Arme weit auseinander, Kette und Keule zeigen nach außen; danach Arme einwärts in `load`. Von vorn aus 12 m gut lesbar (breiter Balken), aber niedrig, also näher an Astras Ausgangshaltung.

Empfehlung A: aus 12 m im Nebel sticht die Höhe (Umriss weit über dem Lauf, Keule über dem Kopf) stärker als die Breite; B bleibt in der Höhe im Bereich von Astras Ankündigung. Preis: A braucht rund 4,3 m Raumhöhe; in niedrigeren Räumen auf B ausweichen (oder Arme nur halb heben).

## Messtabelle Vorher/Nachher (16 m/s, Warnung 48 Ticks)

| Größe | Vorher R1 Treffer / Fehlschlag | A Treffer / Leer | B Treffer / Leer |
|---|---|---|---|
| Fußrutschen max je Kontakt | 1,40 / 2,68 m | 0,21 / 0,21 m | 0,21 / 0,21 m |
| Fußrutschen Mittel | 0,59 / 0,62 m | 0,11 / 0,08 m | 0,09 / 0,05 m |
| Höchster Punkt gesamt | 3,00 m | 4,19 m | 2,78 m |
| Höchster Punkt im Lauf | 2,79 m | etwa 2,7 m | etwa 2,7 m |
| Keule tiefster Punkt | 0,36 / 0,19 m | 0,02 / 0,02 m | 0,01 / 0,01 m |
| Boden (tiefster Teil) | 0,00 | -0,02 m | -0,02 m |
| Durchdringung Arm/Rumpf | 0,095 / 0,094 m | 0,10 / 0,10 m | 0,10 / 0,10 m |
| Kurswinkel / Lenkrate | 0° / 13° (26°/s) | 4° / 12° (30°/s) | 4° / 12° (30°/s) |
| Bildrand-Abstand | – | 4,8 m | 4,6 m |
| angreifbar nach Stillstand | 1,13 / 1,32 s | 1,18 / 0,95 s | 1,18 / 0,95 s |

Die Durchdringung (Oberarm im Rumpf, etwa 10 cm) stammt aus Astras Armhaltungen und ist unverändert; der tiefste Keulenpunkt liegt in meiner Startpose (Schlusspose des Brüllens) mit etwa 2 cm am Boden, bei Astra in R1 lag er höher (0,36 m); der Unterschied kommt aus der Startpose, nicht aus Ankündigung oder Lauf. Den Wert „Lauf im Spiel“ bestimmt der Code (Warnung 0,8 s, Lenken höchstens 30°/s, Erholung 2 s); Lauf bis 40 m ist mit `--d0 40` rechenbar.

## Was ein Einbau braucht

- `GormPose`-Zusatzkanäle: Rumpfhöhe (`ab`), Bank, Beinwinkel Hüfte/Knie je Seite (die Beine kommen aus dem Fußplan, nicht aus Schlüsselhaltungen), Oberschenkel-Ausrichtung zur Laufrichtung.
- Laufzyklus als Funktion `phase += tempo / doppelschritt(tempo) * dt`; Standanteil und Hubhöhe aus dem Tempo (Formeln in `sturm_r2.py`: `doppelschritt`, `beta`, `hub`).
- Fußplan braucht die Wurzelbahn des Spiels (Position, Kurs je Tick); Stützfüße sind Weltpunkte, also Gorms Position vor Posenberechnung.
- Anlauframpe 36 Ticks nach der Warnung (siehe oben), Auslauf wie Astra (Treffer 10 Ticks bis Stopp, Fehlschlag mit Bremskurve über 54 Ticks).
- Alle Tick-Zeiten gelten für 60 Ticks/s; Spielregeln (Zeitpunkt des Treffers, Reichweiten) sind unverändert.
