# Gorms Sturmangriff (Probestück #1231, Rework #982) – Entwurf des Animationsdesigners

Zweite Vergleichsrunde gegen Astra. Eine Fassung. Alles per Skript aus den Haltungen von Brüllen B gebaut (`../4-gorm-bruellen-1230/`), gleiche Gliederung der Figur (Rumpf, Kopf, Kiefer, Arme je Ober-/Unterarm, Oberschenkel/Schienbein), nichts im Modell geändert.

## Dateien

- `uebersicht.png`: alle Schlüsselhaltungen der vier Abschnitte, Spielersicht 6 m, 12 m (Nebel) und Seitenansicht, mit Zeitangaben und Messwerten je Bild.
- `sturm-treffer.gif`: Ankündigung, Lauf, Treffer, Erholung, Echtzeit (30 Bilder/s, 5,0 s), Spielersicht.
- `sturm-leer.gif`: Ankündigung, Lauf, Auslaufen ins Leere, Erholung, Echtzeit (6,15 s), Spielersicht (der Spieler springt spät 2,5 m zur Seite).
- `gorm_sturm.py` (Blender-Python, `blender -b --python gorm_sturm.py -- --modus messung|stills|gif ...`), `blatt.ps1`, `gif.ps1` (Windows PowerShell 5.1).
- `messung.json`, `stills.json`: Messwerte je 2 Ticks.

## Zeiten (120 BPM, 1 Schlag = 30 Ticks = 0,5 s)

| Abschnitt | Ticks | Schläge | Sekunden | Verlauf |
|---|---|---|---|---|
| 1a Ducken (Ausgangshaltung mit beiden Füßen am Boden, Schulter aufs Ziel, Kopf gedreht, Maul halb offen) | 0–30 | 1 | 0,5 | abgebremst/beschleunigt (io) |
| 1b Anspannen (zittert, tief, Keule zurück) | 30–60 | 1 | 0,5 | io, Zittern wächst |
| 2a Anlauf (Tempo 0 auf 7 m/s, Hüfte hebt sich, Oberkörper kippt vor) | 60–120 | 2 | 1,0 | beschleunigt |
| 2b Lauf, 7,0 m/s, 1 Zyklus = 1 Schlag = 2 Schritte | 120–tE | beliebig | – | gleichmäßig |
| 3a Treffer (tE = 180): Aufprall mit Schulter, Bremsen über 10 Ticks | 180–190 | 1/3 | 0,17 | linear bremsend |
| 3a Rückprall und Erholung (keucht, angreifbar) | 190–285 | 3 | 1,6 | io, Atmen 1 Schlag |
| 3a Aufrichten | 285–300 | 0,5 | 0,25 | io |
| 3b Auslaufen ins Leere (tE = 195): Bremsen | 219–249 | 1 | 0,9 | abgebremst (Potenz) |
| 3b Taumeln, Erholung, Suchen, Aufrichten | 249–369 | 4 | 2,0 | io |
| 4 Durchbruch durch eine Säule | – | – | – | eine Haltung im Lauf (Blend 6 Ticks ein/aus), Tempo unverändert |

Der Lauf ist wiederholbar: nur die Länge zwischen 2b und tE ändert sich (Treffer 60 Ticks = 2 Schläge nach dem Anlauf, Leer 75 Ticks). Der Spieler sieht ab Tick 0 das Ducken; bis das Tempo voll ist, vergehen 2 Sekunden (Tick 120). Gorm braucht ab Beginn des Duckens 1,0 s, bis er losläuft.

## Messungen (alle 2 Ticks über die ganze Szene, Gorm 1:1)

| Größe | Treffer | Leer |
|---|---|---|
| Boden (tiefster Punkt) | 0,0 m, nirgends darunter | 0,0 m |
| Keule über Boden (min) | 0,12 m | 0,12 m |
| Höchster Punkt | 2,79 m (aufgerichtet), im Lauf 2,40 m | 2,79 m, Lauf 2,40 m |
| Bildrand bei 5 m | Gorm voll im Bild ab 4,4 m (aufgerichtet), im Lauf ab 3,5 m; bei 5 m kein Anschnitt | ab 4,33 m, Lauf 3,32 m |
| Durchdringung (Körperteile gegeneinander) | max. 0,094 m (Schulterfuge, wie im Rig bei jeder Haltung) | 0,103 m |
| Schrittlänge je Zyklus (gleicher Fuß, Weltabstand) | 3,5 m (3,44 / 3,54) | 3,5 m |
| Tempo | 3,5 m / 0,5 s = 7,0 m/s | 7,0 m/s |
| Fußrutschen (Abweichung Stützfuß) | 0 (Weltpunkt fest); Fußziel-Fehler der Beine max. 0,10 m beim Aufprall (Tick 186) | max. 0,05 m |
| Breite max. | 2,43 m | 2,79 m |
| Lenken | max. 6,7 Grad Kurswinkel | max. 19,3 Grad (Grenze 28), Drehrate max. 0,4 Grad/Tick |

Tempo 7,0 m/s ist ein Vorschlag (Spieler läuft 6 m/s, Gorm geht 2,5 m/s; ein Kite-Konter muss schneller als der Spieler sein, aber ausweichbar bleiben).

## Was ich geändert habe gegenüber Brüllen B

Nur die Beine der Ausgangshaltung: beide Füße am Boden, kein Stolpern mehr (Hinweis der Leitung).

## Neu im Spiel zu bauen (Rig und Code)

- Hüft-Absenkung (Wurzel unter dem Rumpf, 0,2 bis 0,56 m) und Wippen im Schritt.
- Beine per Fußplan und Zwei-Knochen-IK (Stützfuß in der Welt fest); sonst rutschen die Füße. Alternativ feste Beinhaltungen je Schlagviertel, sieht gröber aus.
- Weltwurzel mit Kurs (Lenken zeigt sich als Rumpf- und Kopfdrehung, äußerer Arm schwingt aus). Ein Rumpf-Roll existiert im Rig nicht; er würde die Kurve deutlicher machen.
- Marker für andere (Staub, Trümmer, Beben, nicht von mir gebaut): Anspannen Tick 30–60 (Bodenbeben-Anlauf, Staub an den Füßen), Durchbruch am Schulterdrehpunkt `upper_arm_nx`, Aufprall an der Schulter bei tE, Staub je Fußaufsetzen im Lauf (alle 15 Ticks abwechselnd).

## Nicht geprüft

Säule selbst, Kollision mit Wänden und Säulen im Spiel, Zeiten gegen den Code und `balance.json`, Lenk-Parameter im Spiel, Zusammenspiel mit Kamera-Wackeln, Ton. Die Fußauflage auf unebenem Boden ist nicht berücksichtigt. Die Beine sind in der Spielersicht oft vom Rumpf verdeckt (Schulter voran), in der Seitenansicht gut zu lesen.

## Besser als beim letzten Stück / als Nächstes

Besser: Zeit und Boden gemessen statt nur gesehen (alle Phasen auf Boden, Bildrand und Durchdringung geprüft), Füße rutschen nicht, Schrittzyklus an den Schlag gebunden. Als Nächstes: den Rumpf-Roll in der Kurve und eine kürzere, schärfere Ankündigung (Sichtfenster für den Spieler) ausprobieren.
