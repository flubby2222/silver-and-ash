# Einbauvorschlag (#1264: Skelett und Gruftwächter)

Der Probe-Code (Commit „NICHT FÜR MAIN“) liest die Tabelle aus einer Umgebungsvariable und ist nicht zum Übernehmen gedacht.

## Gruftwächter: Fassung B, Stand Runde 2 (`runde2/`)

Vom Menschen gewählt: B. Am Modell ist nichts nötig.

**Ablauf** (Ticks ab dem Tod, 60 je Sekunde; `runde2/tabellen/waechter_B2.tod`, 113 Ticks, danach steht die letzte Haltung):

| Tick | was | Klang (Zeitmarke für den Audiodesigner) |
|---|---|---|
| 0–8 | Treffer, Oberkörper weicht zurück | – |
| 8–26 | Stab wird gehoben, vorgesetzt und aufgestützt | **26: Stab setzt auf Stein** |
| 8–32 | Knie brechen, fällt beschleunigt | **32: Knie auf Stein** (schwer, mit Rüstung) |
| 38–52 | Beute fällt vom Gürtel (vorne links), er fängt sich am Stab | – (Beute hat eigenen Klang) |
| 52–74 | sinkt, Kopf fällt nach vorn | – |
| 87 | letzter Nachruck, der linke Arm schwingt aus | **87: kurzer Ruck, Metall** |
| 103 | völlige Ruhe (kein Atmen) | – |
| 100–117 | Laterne flackert: halb 100–103, aus 104–106, an 107–109, aus 110–112, halb 113–116, **aus ab 117** | **100: Flackern beginnt, 117: aus** (Verlöschen) |
| 124–150 | löst sich im Punktraster auf: Körper 124–144, Stab und Laterne 130–150 | – |
| 150 | `IsGone` | – |

**Code** (Muster in `TodProbe.cs`, `TodEffekte`; alles in `Core/Presentation` ohne Raylib, gezeichnet in `Game`):

- **Tabelle** nach `assets/models/`, Format in `gemeinsam.py` (je Tick und Teil Ort und Quaternion).
- **Zeichnen** (`CryptWardenViews`): tote Wächter bis `IsGone` weiter zeichnen (heute gefiltert: er verschwindet im Todestick). Start aus der zuletzt gezeigten Haltung samt Treffer-Zucken, Unterschied über 12 Ticks ausblenden. Tod bei `CryptWardenDied` merken, nicht erst beim Zeichnen.
- **Laterne und Auge aus:** zwei Bilder `runde2/texturen/warden_r6_glimm.png` und `_aus.png` (erzeugt von `runde2/bilder.py`, nur die warmen Glasfelder und die Augenscheibe dunkel). Der Grafikdesigner übernimmt das in `tools/models/`, damit die Bilder mit Prüfsumme neben dem Modell liegen wie `warden_r6_announce.png`; die Teile `lantern` und `eyes` bekommen je nach Tick das Bild.
- **Auflösen statt Verschwinden:** `level.fs` bekommt `dissolve` (Anteil der Punkte im vorhandenen 4x4-Raster, die wegfallen). Für die Ghule gibt es seit #1480 nichts Entsprechendes, sie verschwinden heute schlagartig; derselbe Weg passt für alle Gegner.
- **Beute:** Spielregel in `Core`, nicht Darstellung. Heute legt `DropWardensLoot` alles im Todestick auf die Stelle des Wächters – also in den knienden Körper. Vorschlag für die Code-Sitzung: Beute erst 38 Ticks nach dem Tod erscheinen lassen (nicht vorher einsammelbar) und auf Plätze vorne links legen, im Figurraum (x, z) = (-1,25, 0,8), (-1,3, 0,55), (-1,15, 1,45), (-1,35, 1,1), (-1,0, 0,45); ist ein Platz in Wand oder Säule, gespiegelt. Die Probe verschiebt nur das Bild, eingesammelt wird dort noch an der alten Stelle.
- **Lichtring:** Die Laterne beleuchtet im Spiel nichts; der einzige Ring am Boden ist die Ansage des Ringangriffs (`CryptWardenRingMarker`). Stirbt der Wächter während der Ansage, flackert er in 21 Ticks aus, statt zu verschwinden (nur Bild, der Angriff findet nicht statt).
- **Wand und Säule:** beim Tod einmal `GhoulDeathRoom.WayOut` mit den Eckpunkten aus den Ticks 16–112 rechnen und über `GhoulDeathRoom.Share` anwenden. In der Probe danach 0 mm im Stein (ohne Schieben 297 mm an der Wand, 496 mm an der Säule).
- **Klang:** `CryptWardenDied` hat heute keinen Eintrag in `SoundCues`; Zeitmarken oben.
- **Liegezeit:** `corpseTime` 2,5 s bleibt; Auflösen endet genau mit ihr. Wird sie geändert, hängt der Beginn des Auflösens an `IsGone` minus 26 Ticks.

## Armbrust-Skelett: Modell braucht Knochen als Knoten

`tools/models/crossbow_skeleton.py` legt alle Teile mit Drehpunkt (0,0,0) an; `skelett` ist ein Netz aus 39 losen Stücken. Die Probe fasst sie über zusammenhängende Flächen zu 22 Körpern zusammen (`skelett.py`, `KNOCHEN`) – das bricht, sobald sich das Netz ändert.

- **Grafikdesigner:** je Körper der Liste einen eigenen Knoten mit Drehpunkt exportieren (Schädel, Kiefer, Brust, Becken, je Arm drei, je Bein drei, Armbrust mit Sehne, Köcher, Schulterstück, Schurz, zwei Lappen). Die Knoten braucht #334 (Gehen, Anlegen) ohnehin. Danach Tabelle neu rechnen.
- **Spiel:** Das Skelett ist noch kein Gegner (#334): kein `IsDead`, kein Ereignis. Einbau erst zusammen damit; die Liegezeit wird dort festgelegt.
- **Raum:** A bleibt in 1,15 m Umkreis, B wirft Oberkörper und Schädel 1,8 m nach hinten – an einer Wand im Rücken A nehmen.

## Tests, die mit umziehen

Aus `messung.py` und `runde2/messung2.py`: Rock und Oberschenkel schneiden sich höchstens 5 mm; Beuteplätze frei vom Körper und nicht in Wand oder Säule; Flackern endet vor dem Auflösen, Auflösen endet vor `IsGone`; Tick 0 gleich gezeigter Haltung; kein Punkt tiefer als 5 mm; Aufliegepunkte rutschen höchstens 8 mm je Tick und 60 mm in Summe; am Ende schwebt nichts über 20 mm; Knie und Ellbogen beugen richtig herum; Wahl aus dem Seed, nie dreimal dieselbe.

## Tabelle neu rechnen

```
<Blender-Python> design/proben/animation/tode-skelett-waechter-1264/waechter.py <Repository> <Zielordner>
<Blender-Python> design/proben/animation/tode-skelett-waechter-1264/skelett.py  <Repository> <Zielordner>
<Blender-Python> design/proben/animation/tode-skelett-waechter-1264/messung.py  <Repository> <Zielordner>
# Runde 2 (Waechter B):
<Blender-Python> design/proben/animation/tode-skelett-waechter-1264/runde2/waechter2.py <Repository> <Zielordner>
<Blender-Python> design/proben/animation/tode-skelett-waechter-1264/runde2/bilder.py    <Repository> <Zielordner>
<Blender-Python> design/proben/animation/tode-skelett-waechter-1264/runde2/messung2.py  <Repository> <Tabelle B Runde 1> <Tabelle B neu>
```
