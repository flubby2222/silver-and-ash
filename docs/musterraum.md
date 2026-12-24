# Musterraum

Der Musterraum (auch „Schauraum“, englisch *showroom*, Issue #283; Begriffe im [Glossar](glossar.md)) zeigt alle Bauteile des Spiels nebeneinander – unter Spielbedingungen, mit Licht, Nebel, Bild-Variante, Musik und Geräuschen. Er ist für Grafikdesigner, die ein neues Modell in allen Wandvarianten und Raumhöhen sehen wollen, und für Code-Sitzungen, die etwas an Türen, Kisten oder Gegnern ändern.

## Starten

```powershell
dotnet run --project src/SilverAndAsh.Game -- --showroom
```

Nach dem Titelbildschirm stehst du am Anfang des Rundgangs. Dazu passt nur `--look <1-4>`; `--level`, `--seed`, `--give`, `--photo`, `--bench` und `--clip` lehnt der Schalter mit einer Meldung ab.

**Nur in der Debug-Version** (`dotnet run` baut Debug). Wie `--give` und `--photo` ist der Musterraum ein Werkzeug für die Entwicklung: Wer dort steht, kann nicht sterben und hat alle Waffen. Das gehört nicht in die Version, die Spieler bekommen. Die Release-Version meldet „works only in the debug version“.

| Taste | Wirkung |
|---|---|
| **L** | Schilder aus- und einblenden |
| **K** | Klangpaket wechseln (wie im Spiel) |
| **N** | Ton und Musik stumm |
| **1 / 2 / 3**, Mausrad | Pistole, Gewehr, Donnerbüchse; die Keule liegt im Inventar (**G**) |
| **F** | Türen und Kisten öffnen; die verschlossene Tür braucht den Schlüssel, der vor ihr liegt |

## Was zu sehen ist

Der Rundgang ist eine Schleife aus **drei Abschnitten**, einer je Wandvariante **A, B, C** (Wände, Boden und Decke in derselben Variante). Jeder Abschnitt hat zwei Teile nebeneinander: zuerst einen schmalen Gang in **Ganghöhe (3,5 m)**, dann einen breiteren Raum in **Raumhöhe (6 m)**. Gänge in Ganghöhe (Variante A) verbinden die Abschnitte, so dass man im Kreis gehen kann.

- **Einmal je Wandvariante** stehen in der Nordwand alle Wandstücke: Holztür, verschlossene Tür (Schlüssel davor am Boden), Eisentür ohne Schloss (Issue #1009), Bosstor und rissige Wand. Hinter jeder steht eine kleine Kammer, so dass sie sich öffnen bzw. zerschlagen lässt (die rissige Wand mit einem voll aufgeladenen Nahkampfschlag). Jede Tür ist so breit und so hoch wie im Spiel: `DoorFrameLook.CellsWide` Zellen (die weiteren als `LevelDoor.MoreCells`, wie `LevelGenerator` die Bosstür verbreitert) unter der Decke einer Türzelle ihrer Art (`LevelGenerator.DoorCell`). Sie steht im ersten Teil, dessen Decke sie fasst (`ShowroomLayout.PartOf`).
  - **Holztür, verschlossene Tür, Eisentür ohne Schloss, rissige Wand im Gang:** Im Spiel haben ihre Zellen Ganghöhe (3,5 m). So sieht man jede dieser Türen, wie sie im Spiel steht.
  - **Bosstor im Raumteil:** Im Spiel ist die Bosstür seit #566 und #568 zwei Zellen breit und 6 m hoch. Die 3,5-m-Decke des Gangs würde das Portal abschneiden, darum steht sie (seit Issue #599) in der Nordwand des Raumteils, in der zehnten und elften Spalte des Raums, als Portal über zwei Zellen; Zellen und Kammer haben 6 m Decke.
  - **Warum schmal:** Der Gang ist drei Zellen breit. Wer in der Mitte geht, ist höchstens zwei Zellen von jeder Tür im Gang entfernt. Die Laterne ist das einzige Licht, also liegt keine dieser Türen im Dunkeln. **Ausnahme:** Bosstor und Fallgitter stehen im breiteren Raumteil, drei Zellen von dessen mittlerer Reihe; sie brauchen die 6 m Decke, und wer an sie herantritt, hat sie im Licht.
- **Einmal**, verteilt auf die drei Raum-Teile, mit mindestens 6 m Abstand: die beiden Kisten, eine ohne und eine mit Schloss (es gibt nur eine Kistenart, Issue #1306; die verschlossene braucht einen Schlüssel), die Wendeltreppe (steht, ist aber kein Ausgang), Ghul, Fledermaus und Gorm, das Armbrust-Skelett in Ruhe und beim Ankündigen (nur als Figur, ohne Körper und ohne Schuss; Issue #497), die Waffen und vier Gegenstände (je einer jeder Stufe) in ihrer Stufenfarbe, Silber, Blutphiole und Weihmunition.
- **Wandpfeiler** (Issue #536) stehen vor der Nordwand jedes Teils, in dessen Wandvariante und Höhe: im Gang ein flacher Pfeiler (3,5 m) zwischen je zwei Türen, im Raum ein tieferer (6 m) alle 8 m. Vor oder neben einer Türzelle steht keiner: Im Raumteil fällt deshalb der Pfeiler neben der Bosstür weg (Issue #599). Sie stehen in der Mitte einer Zellenwand, so dass ihre Fugen mit der Wand weiterlaufen. Reiner Schmuck: keine Kollision, kein Einfluss auf Schritte und Schüsse. Die Zuordnung Wandvariante + Deckenhöhe → Modell steht in `WallPillarLook`; in echten Räumen stehen noch keine (Issue #284).
- **Deckenbögen** (Issue #537): Jeder Abschnitt hat südlich des Gangteils einen Stichgang, eine Zelle (2 m) breit und 3,5 m hoch, der im Westen blind endet und in die Südwest-Ecke des Raumteils mündet. Darin spannen drei Gurtbögen im Abstand von 4 m quer über den Gang, jeder auf zwei tragenden Wandpfeilern, in der Wandvariante des Abschnitts. Reiner Schmuck wie die Pfeiler: Ein Test läuft Tick für Tick durch den Stichgang (Mitte und dicht an beiden Wänden) und zeigt, dass der Weg mit und ohne Bögen gleich ist. Wo ein Bogen stehen darf (nur quer über einen 2 m breiten Gang unter 3,5 m Decke) und welches Modell er trägt, steht in `CeilingArchLook`; in echten Gängen stehen noch keine (Issue #284).
- **Wandnischen** (Issue #538) sitzen an der Südwand jedes Teils, in dessen Wandvariante: im Gang die flache (3,5 m, steht 1/8 m vor), im Raum die tiefere (6 m, 1/4 m). Sie sitzen in denselben Spalten wie die Raumpfeiler, alle 4 m und mit einer Zelle glatter Wand an beiden Enden, also gegenüber von Türen und Pfeilern der Nordwand. Wo eine Nische sitzen darf, prüft `WallNicheLook.Place`: offene Zelle mit einer lichten Höhe (Decke minus Boden), für die es eine Größe gibt; Wand dahinter; beide Nachbarn entlang der Wand offen, auf gleicher Bodenhöhe und mit Wand dahinter (der Rahmen reicht 1/4 m in sie hinein). Reiner Schmuck: Ein Test läuft Tick für Tick auf jede Nische zu und kommt bis an die Wand. In echten Räumen sitzen noch keine (Issue #284).
- **Fallgitter** (Issue #540, Teil 1) stehen in der Nordwand jedes Raumteils, in der fünften Spalte des Raums: eine Türzelle (3,5 m) mit dem Rahmen einer normalen Tür, dem Führungsring und dem eisernen Gitter, dahinter eine Kammer aus 3 × 2 Zellen. Das Gitter fällt und hebt sich in einer Schleife (90 Ticks offen, Fall, 90 Ticks zu, Heben; `ShowroomGrateCycle`), angetrieben von den Ticks der Welt, die in der Pause stillstehen. Wie hoch es hängt, rechnet `GratePose.Height` aus; die Dauern stehen in `balance.json` unter `grates`. Noch sperrt es nichts: Die Zelle bleibt begehbar, ein Test läuft durch sie in die Kammer. Sperren und Schieben folgen in Teil 2.
- **Tiefe Wandnischen** (Issue #553) sitzen in jeder Lücke zwischen zwei flachen Nischen (`ShowroomLayout.DeepNicheColumns`), im Wechsel ohne und mit Steinbord, in beiden Teilen gleich (ein Modell für beide Höhen, `WallNicheLook.FileName(form, size, variant)`). Jede lässt in der Wandfläche ihrer Zelle ein Loch von 2 m × 3 m (`WallNicheLook.Cutout`, `Level.WithWallCutouts`); `LevelGeometry` zeichnet nur die Wand darum, das Wandstück des Modells mit der 0,3 m tiefen Tasche füllt das Loch. Die Zelle dahinter bleibt fest: Kollision, Sicht und Schüsse ändern sich nicht.
- **Füllungen der tiefen Nischen** (Issue #553): Welche tiefe Nische was enthält, steht als Tabelle in `ShowroomLayout.DeepNicheFilling` (je Teil von West nach Ost; im Gang leer, Kerzen, Flaschen, Schädel, leer; im Raum leer, Flaschen, Flaschen, leer, leer). So liegen Flaschen ohne und mit Bord darüber, Kerzen und Schädel stehen auf dem Bord. Was wohin passt und wo es steht, regelt `WallNicheFillingLook` (Flaschen auf der Sohlbank, Kerzen und Schädel nur auf einem Bord, alles an der Rückwand der Tasche); ein Test prüft an den echten Modellen, dass nichts über den Rahmen in den Gang ragt, auch auf angehobenem Boden. Reiner Schmuck, keine Kollision. Fehlt das Modell einer tiefen Nische, zeichnet das Spiel die Wand ohne ihr Loch (`WallNicheLook.WithoutHolesOfUndrawn`); fehlt nur das Modell der Füllung, bleibt die Tasche leer.
- **Säulenhalle** (Issue #539, Teil 1): Südlich des Durchgangs am unteren Rand liegt eine Halle von 10 × 5 Zellen, offen zum Durchgang, die westliche Hälfte unter 3,5 m, die östliche unter 6 m Decke. In der Mitte jeder Hälfte steht eine freistehende Säule (`Level.Columns`, Halbmesser `Column.Radius`), die Kollision, Schüsse und Sicht aufhält. Wo eine Säule stehen darf, prüft `ColumnPlacement.Check` (Abstand zu Wand, Kante, Tür und anderer Säule mindestens die breiteste Figur plus `columns.play`); beide Säulen der Halle halten die Regel ein. Gezeichnet wird vorerst ein grauer Zwölfkant (`ColumnView`).
- **Zerbrechende Säule** (Issue #601): In der 6-m-Hälfte der Säulenhalle stehen entlang der hinteren Reihe die vier Stufen als Bild – „Intact“ (Z0), „1 blow“ (Z1), „2 blows“ (Z2) und „Broken“ (Z3), die Schlagseite zum Durchgang –, in der vorderen Reihe eine Säule „Breaking“, die in einer Schleife zerbricht, nach Osten in freie Zellen fällt, staubt und wieder steht (`ShowroomColumnCycle`). Reine Bilder (`ShowroomExhibits.Columns`): Kollision und Deckung hat nur die echte Säule in der Mitte der Hälfte. Welches Modell eine echte Säule zeigt, sagt `ColumnLooks` aus den Ereignissen `ColumnHit` und `ColumnBroke`.
- Über jedem Stück steht sein englischer Name, an jedem Teil „Wall A - corridor 3.5 m“ usw., über dem ersten Pfeiler eines Teils „Pillar 3.5 m“ bzw. „Pillar 6 m“, vor der ersten Nische eines Teils „Niche 3.5 m“ bzw. „Niche 6 m“, vor der ersten tiefen Nische jeder Fassung eines Teils „Deep niche“ bzw. „Deep niche, shelf“, vor jeder gefüllten tiefen Nische „Bottles“, „Candles“ oder „Skulls“, an der Mündung jedes Stichgangs „Ceiling arch“, über jedem Fallgitter „Portcullis“, vor jeder Säule „Column 3.5 m“ bzw. „Column 6 m“. Schilder hinter Wänden, weiter als 16 m entfernt oder nicht ganz im Bild werden nicht gezeichnet.

**Gegner sind Ausstellungsstücke:** Sie bewegen sich nicht, greifen nicht an und nehmen keinen Schaden. Es gibt keine Arenen, keine Siegel, keinen Bosskampf und keinen Ebenenwechsel. Silber, Schlüssel, Phiole und Munition nimmst du wie im Spiel beim Darüberlaufen auf – dann fehlen sie bis zum nächsten Start.

**Ausrüstung nimmst du mit F** (Issue #317): Waffen und Gegenstände nimmst du wie im Spiel mit F, nicht beim Darüberlaufen. Danach zeigt links eine Karte Name und Wirkung.

**Stufenfarben:** Alle Stufen mit Ausrüstung zeigen die Gegenstände: Hunter's Boots (*Common*), Silver Rosary (*Rare*), Hunter's Eye (*Epic*) und Leech (*Vampiric*). *Legendary* hat noch keine Ausrüstung und fehlt deshalb (Issue #1305). Sie sind Platzhalter: ein Würfel in der Stufenfarbe, noch ohne eigenes Modell und ohne Wirkung.

## Ein Stück ergänzen

Alle Stücke stehen in **einer Liste**: `ShowroomPieces.All` in [src/SilverAndAsh.Core/Showroom/ShowroomPiece.cs](../src/SilverAndAsh.Core/Showroom/ShowroomPiece.cs). Ein neues Modell einer vorhandenen Art ist **ein Eintrag mehr**, sonst nichts:

```csharp
new ChestPiece("Open chest", IsLocked: false),     // eine Kiste mehr, mit oder ohne Schloss
new WallPiece("Iron gate", DoorKind.IronGate),      // eine neue Türart: in A, B und C, im Teil, dessen Decke sie fasst
new WeaponPiece("Crossbow (Epic)", WeaponKind.Crossbow),
```

Der Aufbau (`ShowroomLayout.Build`) rechnet die Länge der Teile aus der Liste aus und verteilt die Stücke selbst; die Tests prüfen, dass jedes Stück vorkommt, erreichbar ist und keines auf einem anderen steht. Nur eine **neue Art** von Stück (z. B. eine Falle) braucht eine neue Unterklasse von `ShowroomPiece` und einen Eintrag in der Tabelle `ShowroomLayout.Placers`, der sie in die Welt setzt und ihr Schild gibt (Issue #588); fehlt der Eintrag, lehnt `Build` das Stück mit seinem Namen ab. Ein neuer **Baustein** neben den Stücken (wie Wandpfeiler, Nischen oder Säulen) ist ein Eintrag in der Tabelle `ShowroomLayout.Fixtures`; deren Reihenfolge ist die Reihenfolge der Schilder und Ausstellungsstücke. Die Aufnahme [showroom-layout.txt](../tests/SilverAndAsh.Core.Tests/Showroom/showroom-layout.txt) hält alles fest, was `Build` erzeugt: Neue Zeilen für das Neue gehören in denselben Pull Request, eine geänderte Zeile von etwas anderem ist ein Warnzeichen.

Einschränkung: Es gibt nur einen Gorm je Welt; ein zweiter `EnemyPiece` mit `ShowroomEnemy.Gorm` wird abgelehnt.

## Fotos

Je Teil gibt es eine Foto-Szene mit genau diesem Aufbau (siehe [foto-skript.md](foto-skript.md)):

```powershell
dotnet run --project src/SilverAndAsh.Game -- --photo showroom-a-corridor --out tmp\fotos\lauf-1
```

Der Ordner von `--out` muss leer oder neu sein; jeder weitere Lauf bekommt einen neuen Ordner (`lauf-2` …), unter `tmp\` im eigenen Arbeitsordner; nie committen.

Szenen: `showroom-a-corridor`, `showroom-a-room`, `showroom-b-corridor`, `showroom-b-room`, `showroom-c-corridor`, `showroom-c-room`. Der Blick geht vom Westende des südlichen Laufwegs schräg auf die Nordwand; weit entfernte Stücke liegen – wie im Spiel – im Dunkeln. Die Bosstür von Abschnitt A zeigt `showroom-boss-door` (aus 4,5 m vor der Mitte ihrer beiden Zellen). Das Armbrust-Skelett hat eigene Szenen von vorn: `crossbow-skeleton-rest-4m`, `crossbow-skeleton-announce-4m` und `crossbow-skeleton-announce-2m`. Die Wandpfeiler zeigen `wall-pillar-a-corridor` bis `wall-pillar-c-room` (je Wandvariante und Höhe), die Deckenbögen `ceiling-arch-a` bis `ceiling-arch-c` (je Wandvariante, von der Mündung auf den nächsten Bogen) und `ceiling-arch-sequence` (die Folge der drei Bögen in Variante A), die Wandnischen `wall-niche-a-corridor` bis `wall-niche-c-room` (je Wandvariante und Größe, aus 3 m vor der zweiten Nische des Teils), die tiefen Nischen `wall-niche-deep-a-corridor` bis `wall-niche-deep-c-room` und mit Bord `wall-niche-shelf-a-corridor` bis `wall-niche-shelf-c-room` (aus 3 m vor der ersten tiefen Nische ihrer Fassung), die Füllungen in Wandvariante A `wall-niche-bottles`, `wall-niche-bottles-shelf`, `wall-niche-candles` und `wall-niche-skulls` (aus 2 m von vorn) sowie jede mit `-askew` (schräg aus 0,9 m vor und 1,4 m neben der Nische, zeigt die Tiefe der Tasche), das Fallgitter von Abschnitt A `portcullis-closed-room` bis `portcullis-open-far` (zu, halb gehoben und offen; aus 3 m im Raum, aus der Kammer und aus 6 m), die Säulen `column-corridor` und `column-room` (aus 4 m vor der Säule, leicht seitlich), die Stufen der zerbrechenden Säule `column-intact-6m` bis `column-broken-10m` (aus 6 m bzw. 10 m). Für ein bestimmtes Stück aus der Nähe baut `ShowroomLayout.NewWorldAt(x, z, blickziel)` eine Welt mit dem Spieler an einer Zelle.

## Wie es funktioniert

- **Aufbau in `Core`, ohne Raylib:** [ShowroomLayout.cs](../src/SilverAndAsh.Core/Showroom/ShowroomLayout.cs) baut aus der Liste Zellen, Türen, Kisten, Oberflächen-Varianten, Ausstellungsstücke und Schilder – immer gleich, ohne Zufall. Tests: [tests/SilverAndAsh.Core.Tests/Showroom/](../tests/SilverAndAsh.Core.Tests/Showroom/).
- **Harmlose Gegner:** Eine `GameWorld` mit `Showroom` (den Ausstellungsstücken) ist ein Musterraum: Gegner handeln nicht, `Damage` wirkt nicht, die Treppe ist kein Ausgang. Eine normale Welt hat nie Ausstellungsstücke – Spiel, Generator und Balancing bleiben unberührt (der Balance-Report ist vorher und nachher gleich).
- **Schilder im `Game`:** [ShowroomLabelView.cs](../src/SilverAndAsh.Game/Rendering/ShowroomLabelView.cs) rechnet die Schild-Positionen aus dem kleinen 3D-Bild auf den Bildschirm um und zeichnet sie scharf darüber; `ShowroomLabelSight` in `Core` entscheidet, ob ein Schild zu sehen ist.
