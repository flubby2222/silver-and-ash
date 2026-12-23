# Einbau: drei Tode des Ghuls (#1264)

Für die Code-Sitzung. Der Löser (`GhoulDeathFall`, `GhoulDeathPlan`, `GhoulDeathAstra`) kommt **nicht** ins Spiel: Er hat die Fälle vorab gerechnet, das Spiel liest eine Tabelle.
Der Probe-Einbau auf `chore/ghul-tod-probe-1264` (Commits „NICHT FÜR MAIN“) zeigt alles laufend, ist aber nicht zum Übernehmen gedacht: Er liest eine Umgebungsvariable und bindet den Löser ein. Neuer Branch von `main`.

## Voraussetzung

Die **überholten Ghul-Modelle** (`origin/chore/ghule-ueberholung-248`, Stand 6ddf327a: `ghoul.glb/.png`, `ghoul_strong.glb/.png`, `models.sha256`) müssen auf `main` sein. Tabelle und `GhoulDeathBody` sind mit ihren Drehpunkten und Hüllen gerechnet. Ändert sich danach ein Drehpunkt oder die Länge eines Teils, muss die Tabelle neu gerechnet werden (unten).

## Dateien

| Von (`design/proben/animation/ghul-tod-1264/`) | Nach | Inhalt |
|---|---|---|
| `runde4/einbau/*.cs` (7 Dateien, 654 Zeilen) | `src/SilverAndAsh.Core/Presentation/` | siehe nächste Tabelle; baut ohne Löser gegen `Core`, ohne Raylib |
| `runde3/ghoul_deaths.bin` | `assets/models/ghoul_deaths.bin` | die Tabelle, 1.202.779 Byte, unverändert |

| Datei | Aufgabe |
|---|---|
| `GhoulDeathStyle` | `A`, `B`, `Astra`. **Reihenfolge nicht ändern**, die Zahl steht in der Tabelle |
| `GhoulDeathTable` | liest die Tabelle, einmal beim Start (rund 30 ms) |
| `GhoulDeathPlay` | spielt einen Fall ab der gezeigten Haltung im Augenblick des Todes |
| `GhoulDeathBody` | Drehpunkte und Hüllpunkte beider Modelle (erzeugt von `koerperdaten.py`) |
| `GhoulDeathWay` | verschiebt den fallenden Körper: gleitet aus, wenn er schneller war als der Fall beginnt, und bleibt aus dem Stein |
| `GhoulDeathRoom` | rechnet dafür den Weg aus Wänden, Säulen und Wendeltreppe |
| `GhoulDeathChoice` | wählt die Fassung aus dem Seed, nie dreimal dieselbe in Folge |

## Format der Tabelle

Kleinste Stelle zuerst (`BinaryReader`), kein Kopf, keine Versionsnummer:

- 1 Byte: Zahl der Sätze (6 = 3 Fassungen × 2 Ghule).
- Je Satz 3 Byte: Fassung, stark (0/1), Zahl der Schlüssel. Ein Schlüssel ist eine Starthaltung, 257 zusammen.
- Je Schlüssel 65 Bilder (Tick 0 bis 64, danach bewegt sich nichts) zu 72 Byte: Ort des Rumpfs 3 × `int16` in 0,1 mm, dann 11 Drehungen zu 3 × `int16` in der Reihenfolge von `GhoulPose.Parts`, jede relativ zu dem Teil, an dem sie hängt. Die größte der vier Zahlen einer Drehung fehlt; welche, steht im untersten Bit der ersten beiden.

Rechnung: 1 + 6 × 3 + 257 × 65 × 72 = 1.202.779 Byte.

## Stellen im Code

1. **`src/SilverAndAsh.Core/SeedStreams.cs`**: neuer Eintrag `DeathLooks` („nur Bild, keine Spielregel“) mit `(seed * 7351) ^ 0x0DEA_D126`; in `GhoulDeathChoice` `_chance = SeedStreams.Start(SeedStream.DeathLooks, seed)`.
2. **`src/SilverAndAsh.Game/RunAssets.cs`** (Laden der Ghul-Modelle, um Z. 36): Tabelle lesen, bei fehlender oder kaputter Datei eine Warnung ins Log und `null`. Die Ansicht braucht je Lauf den Seed: `NewGhoulView` zu `Func<int, IGhoulView>` machen (Aufrufe: `RunSession.cs` 54/55/96/253, `PhotoRunner.cs` 264, `RunAssets.cs` 44/45), wie `SoundCues` mit `GameWorld.Seed`.
3. **`src/SilverAndAsh.Game/Rendering/GhoulViews.cs`**, `ModelGhoulView`:
   - `OnEvent`, `GhoulDied`: hier `_choice.Next()` ziehen und je Ghul merken. **Nicht erst beim Zeichnen** wie die Probe: Die Reihenfolge der Ereignisse ist auf jedem Rechner gleich, die des Zeichnens muss es nicht sein.
   - `Draw`, solange er lebt: nach `model.Rig.Pose(...)` die Rahmen in Figurenmaßen merken (`_frames[i] * Invert(place)`) und dazu `ghoul.Velocity / 60`. `place` = Größe × Blick × Ort, **ohne** Zucken, Schlagschritt und Fall.
   - `Draw`, tot: beim ersten Bild `GhoulDeathPlay` und `GhoulDeathWay` anlegen, danach je Bild `Step()` nach der verstrichenen Zeit (`state.Seconds * 60`, also mit der Treffer-Pause), höchstens bis `GhoulDeathTable.Samples - 1`, dann `Frames(_frames)`, jeden Rahmen mal `place` mal Verschiebung `way.At(fall.Ticks)`.
   - Die alte Rolle (`collapse`: 75 Grad, 0,2 m tiefer) nur noch ohne Tabelle, oder wenn der Ghul nie lebend gezeichnet wurde.
   - Beim Aufräumen eines Ghuls (`IsGone`) die gemerkten Werte verwerfen.
4. **Level für die Ansicht:** `GhoulDeathWay` braucht `GameWorld.Level`. Die Probe setzt es in `WorldPainter.cs` (vor der Schleife über `Ghouls`) als Eigenschaft; sauberer ist ein Parameter von `IGhoulView.Draw`.
5. **`tools/models/checksums.py`** und `ModelChecksums`: decken nur `.glb` und `.png` ab. Entweder `.bin` aufnehmen oder das im PR begründen. In `.gitattributes` `*.bin binary` ergänzen.
6. **`assets/HERKUNFT.md`**: Zeile für `models/ghoul_deaths.bin` (Skript: `design/proben/animation/ghul-tod-1264/messung`, 2026-12-23). `CHANGELOG.md`, `docs/spieltest-liste.md` und `docs/modelle.md` ergänzen.

`PlaceholderGhoulView` bleibt, wie sie ist. Spielregeln, `balance.json` und die Liegezeit (`corpseTime` 2 s, der Fall dauert 1,1 s) bleiben unberührt.

## Reihenfolge

1. Modelle der Überholung auf `main`.
2. `SeedStream`, Core-Dateien und Tests. Noch nichts sichtbar.
3. Tabelle, Laden, Ansicht, Doku.
4. Clip-Szene, falls gewünscht: höchstens eine, von der Seite. Die 13 Probe-Szenen nicht übernehmen; an ihnen scheitern auf dem Probe-Branch 15 Prüfungen von `MotionSceneTests` (feste Clip-Liste, feste Bildzahl).

## Tests, die umziehen

Aus `messung/Program.cs`, `Wand.cs` und `Echt.cs`; Haltungen aus `GhoulPose` wie im Spiel, nicht erfunden.

| Test | Prüfung | Heutiger Wert |
|---|---|---|
| Hauptläufe, 8 Starthaltungen × 2 × 3 | kein Punkt tiefer als 5 mm im Boden; aufgesetzte Hand oder Fuß rutscht höchstens 8 mm je Tick; kein Teil ruckt über 45 mm; am Ende schwebt nichts über 20 mm; Gelenke in ihrem Bereich | 48 von 48 |
| Zwischenhaltungen, vor allem `zwischen-15`, `-26`, `-32` | dieselben Grenzen; sichert die zwei Korrekturen in `Bent` und `Stand` | 263 von 264 |
| Erstes Bild | Tick 0 ist genau die Haltung, die zuletzt lebend gezeigt wurde | gleich |
| Wand, Innenecke, Säule, Wendeltreppe | am Ende höchstens 1 mm im Stein | 0 mm |
| Außenecke | am Ende höchstens 70 mm (bekannter Rest) | 67 mm |
| Freier Raum | Weg ist null, wenn der letzte Schritt so groß war, wie der Fall beginnt | null |
| Tempo | Rumpf springt im ersten Tick höchstens 25 mm, auch wenn der Ghul gerade anläuft | 22 mm |
| Wahl | gleicher Seed gleiche Folge; nie dreimal dasselbe; alle drei kommen vor | erfüllt |
| Tabelle | 6 Sätze, 257 Schlüssel, keine Restbytes; eine abgeschnittene Datei führt zum alten Fall statt zum Absturz | der zweite Teil ist noch nicht gebaut |
| Drehpunkte | `GhoulDeathBody` gleich den Drehpunkten in `ghoul.glb` und `ghoul_strong.glb` | bisher nur beim Erzeugen gelesen |

Gegenprobe: in `GhoulDeathPlay.Bent` die Seite des Knies weglassen → `zwischen-15` und `-26` rot; `way.At` weglassen → Wand-Test rot.
`SeedStreamsTests` prüft alle Einträge von selbst mit. `GhoulPoseTests` bleibt unverändert.

## Entscheidungen

- **Schub statt Auswahl nach Platz.** Die Auswahl nach freiem Platz habe ich erprobt (`GhoulDeathChoice.Next(table, …)` in der Probe). Allein lässt sie 22 von 1399 Toden im Stein statt 34, der Schub allein keinen. Zusammen sparen beide kaum Weg (Verschiebung über 100 mm bei 117 statt 126 Toden). Deshalb ist sie in `runde4/einbau/` nicht enthalten.
- **Online-Coop:** Die Fassung folgt nur aus Seed und Reihenfolge der Tode. Der Weg folgt aus Level, Ort, Blick, letztem Schritt und der gezeigten Haltung. Er ist reine Darstellung; der Ort des Ghuls in `Core` ändert sich nicht. Die Haltung hängt an der Bildrate, zwei Rechner können deshalb um Millimeter abweichen.
- **Rechenzeit** je Tod rund 0,4 ms (99 % unter 1,4 ms), je Bild 0,005 ms, in Release auf freiem Rechner.

## Offen

- **Stufen:** Glieder stecken bis 253 mm in einer Stufe von 0,25 m. Heute gibt es keine; kommen Räume mit Höhen, braucht `GhoulDeathRoom.OutOf` die Bodenhöhe.
- **Portalsteine und Kisten** kennt der Schub nicht, auch keine anderen Leichen und keinen Spieler.
- **Außenecke:** Rest bis 67 mm (A stark), wenn die Ecke zwischen zwei Hüllpunkte fällt.
- **Mitrutschen:** Während Schub (18 Ticks) und Ausgleiten (9 Ticks) rutschen Hände und Füße mit. Bei 126 von 1399 Toden sind es über 100 mm.
- **Beute** (Schlüssel) schwebt weiter am Ort des Todes; an der Wand liegt der Körper dann daneben.

## Tabelle neu rechnen

```
dotnet run -c Release --project design/proben/animation/ghul-tod-1264/messung -- --tabelle <Datei>
```

Rechnet mit dem Löser alle 257 Schlüssel, das dauert lange. Vorher `koerperdaten.py` laufen lassen, danach `--abspielen <Datei>` ohne und mit `--dazwischen` prüfen.
