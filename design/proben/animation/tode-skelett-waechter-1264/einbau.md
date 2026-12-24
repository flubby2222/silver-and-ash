# Einbauvorschlag (#1264: Skelett und Gruftwächter)

Der Probe-Code (Commit „NICHT FÜR MAIN“) liest die Tabelle aus einer Umgebungsvariable und ist nicht zum Übernehmen gedacht.

## Gruftwächter: am Modell nichts nötig

- **Tabelle** `tabellen/waechter_A.tod` / `_B.tod` (je 55 KB) nach `assets/models/`, Format in `gemeinsam.py`: je Tick und Teil Ort und Quaternion. Lesen wie in `TodProbe.cs`; in `Core/Presentation` ohne Raylib.
- **Zeichnen** (`CryptWardenViews`): tote Wächter bis `IsGone` weiter zeichnen (heute gefiltert: er verschwindet im Todestick). Start aus der zuletzt gezeigten Haltung samt Treffer-Zucken, Unterschied über 12 Ticks ausblenden. Tod bei `CryptWardenDied` merken, nicht erst beim Zeichnen.
- **Klang:** `CryptWardenDied` hat heute keinen Eintrag in `SoundCues`. Auftrag an den Audiodesigner; Zeitpunkte: Knie ~Tick 31, Aufprall und Stab (A) Tick 68–82.
- **Raum:** A reicht 2,2 m nach vorn und mit dem Stab 3,1 m zur Seite, B 1,5 m und 1,1 m. An Wänden schieben wie `GhoulDeathRoom`; steht der Spieler näher als 2 m, B nehmen (A kommt bei 1,5 m Abstand bis 8 cm ans Auge).
- **Stoff:** Der starre Wappenrock schneidet im Knien in die Oberschenkel (bis 66 mm). Sauber wird das nur mit einem geteilten Rock (vorn/hinten, je eigener Drehpunkt) – Auftrag an den Grafikdesigner, nicht Voraussetzung.

## Armbrust-Skelett: Modell braucht Knochen als Knoten

`tools/models/crossbow_skeleton.py` legt alle Teile mit Drehpunkt (0,0,0) an; `skelett` ist ein Netz aus 39 losen Stücken. Die Probe fasst sie über zusammenhängende Flächen zu 22 Körpern zusammen (`skelett.py`, `KNOCHEN`) – das bricht, sobald sich das Netz ändert.

- **Grafikdesigner:** je Körper der Liste einen eigenen Knoten mit Drehpunkt exportieren (Schädel, Kiefer, Brust, Becken, je Arm drei, je Bein drei, Armbrust mit Sehne, Köcher, Schulterstück, Schurz, zwei Lappen). Die Knoten braucht #334 (Gehen, Anlegen) ohnehin. Danach Tabelle neu rechnen.
- **Spiel:** Das Skelett ist noch kein Gegner (#334): kein `IsDead`, kein Ereignis. Einbau erst zusammen damit; die Liegezeit wird dort festgelegt.
- **Raum:** A bleibt in 1,15 m Umkreis, B wirft Oberkörper und Schädel 1,8 m nach hinten – an einer Wand im Rücken A nehmen.

## Tests, die mit umziehen

Aus `messung.py`: Tick 0 gleich gezeigter Haltung; kein Punkt tiefer als 5 mm; Aufliegepunkte rutschen höchstens 8 mm je Tick und 60 mm in Summe; am Ende schwebt nichts über 20 mm; Knie und Ellbogen beugen richtig herum; Wahl aus dem Seed, nie dreimal dieselbe.

## Tabelle neu rechnen

```
<Blender-Python> design/proben/animation/tode-skelett-waechter-1264/waechter.py <Repository> <Zielordner>
<Blender-Python> design/proben/animation/tode-skelett-waechter-1264/skelett.py  <Repository> <Zielordner>
<Blender-Python> design/proben/animation/tode-skelett-waechter-1264/messung.py  <Repository> <Zielordner>
```
