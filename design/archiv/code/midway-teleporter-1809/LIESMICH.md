# Mittlerer Teleporter im am weitesten entfernten Raum

**Woher:** `src/SilverAndAsh.Core/World/TeleporterPlacement.cs` und
`tests/SilverAndAsh.Core.Tests/World/TeleporterSpotsTests.cs`, jeweils die ganze Datei im Stand vor dem Umbau.

- `TeleporterPlacement.cs`: `PlaceMidway` wählte den Kampf- oder Schatzraum, der zu Fuß vom Start und vom Bosstor am weitesten weg
  ist (größtes `Math.Min(fromStart, fromGate)`, dann größte Summe).
- `tests/TeleporterSpotsTests.cs`: darin
  `The_midway_teleporter_stands_in_the_room_farthest_by_walking_from_the_other_two`, der diese Regel prüfte.

Nichts davon wird kompiliert.

**Warum weg:** Der Raum, der von beiden am weitesten weg ist, ist meist das Ende eines Arms: in 668 von 1000 Levels eine Sackgasse
(Issue #1809). Der Mensch: „Midway Teleporter ist nicht mid way sondern meist am ende eines toten armes“. Neu ist der Raum auf halbem
Weg vom Start zum Bosstor (vorläufige Entscheidung der Leitung).

**Abgeschrieben aus Commit:** `d9bccda4f` (`main`).

**Beim Wiederverwenden zu beachten:** Die Läufertests von #1611, #1655 und #1681 brauchen den alten Platz weiterhin; er wird in
`tests/SilverAndAsh.Core.Tests/Gameplay/FarthestMidway.cs` nachgebaut.
