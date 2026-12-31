# Minimap: Ausweichen am Rand durch Ausprobieren

**Woher:** `src/SilverAndAsh.Core/Presentation/MinimapSigns.cs`, die ganze Datei im Stand vor dem Umbau.

- `Covers`, `OnFreeRim`: Ein Randzeichen nahm den ersten freien Platz links oder rechts von seiner Richtung.
- `ClearOfNorth` (Schleife, so auch auf `main`): rückte ein Zeichen Pixel für Pixel zur Mitte, bis das „N“ frei war.

Nichts davon wird kompiliert.

**Warum weg:** Die Zeichen sprangen beim Drehen und Laufen hin und her, und unter 48 Pixel Fensterhöhe endete die Suche nicht
(Tester und Review an PR #1842, 2026-12-30). Jetzt verteilt `MinimapRim` die Zeichen am Rand nach ihren wahren Richtungen.

**Abgeschrieben aus Commit:** `e3af2a3e6` (`feat/minimap-massstab-1806`).
