# Wurfmesser: der Fächer aus dem Ärmel

**Woher:** `Core/Presentation` (`ThrowingKnivesPose`, `ShotGapMotion`, `HandsMotion`), `Core/Photos` (`ThrowingKnivesScenes`),
`Game/Rendering` (`WeaponViews`, `WeaponModels`), `tools/models`, `tools/hud` und die Tests dazu, jeweils die ganze Datei im Stand
vor dem Umbau.

- `ThrowingKnivesPose.cs`: der Fächer aus drei abgeschnittenen Messern in der Manschette (`InSleeve`, `InHand`, `Shows`), Wurf B
  „Durchzug“ mit eigener Uhr über 40 Ticks (`Throw`, `KnifeThrowClock`) und das Nachladen mit dem aufgehenden Fächer (`Reload`).
- `ShotGapMotion.cs`: der Griff nach dem nächsten Messer in der Wartezeit (`KnifeRow`).
- `HandsMotion.cs`, `WeaponViews.cs`, `WeaponModels.cs`, `ThrowingKnivesScenes.cs`: wie Uhr, Fächer und Ärmel gezeichnet wurden.
- `throwing_knives.py`, `hud_wurfmesser.py`: Messer und HUD-Zeichen vor der Waffenpalette (#1476), mit rotem Band; das Skript baut
  auch das abgeschnittene Messer `throwing_knife_hand.glb`.
- `tests/`: die Tests, die Fächer, Uhr und Ärmel beschrieben.

Nichts davon wird kompiliert.

**Warum weg:** Der Mensch hat die Haltung ohne Hand abgelehnt und aus der Probe #1452 die Hand gewählt, die das Messer an der Klinge
hält: „B ist es.“ (2026-12-23, Einbau #1459).

**Abgeschrieben aus Commit:** `6becf6d8` (`main`).

**Beim Wiederverwenden zu beachten:** Die Modelle dazu liegen unter `design/archiv/modelle/wurfmesser-vor-1459/`. Der alte Ärmel
`old_pistol_hand.glb` ist weiter im Spiel (Armbrust, Gewehr, Donnerbüchse). Flug und Steckenbleiben (`Flying`, `Stuck`) sind
unverändert im aktiven Code.
