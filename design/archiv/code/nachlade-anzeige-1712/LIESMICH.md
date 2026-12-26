# Archiv: Nachlade-Schleier als Rechteck (vor #1712)

Stand `9a773b97`. Seit #1712 (Fassung A) hat der Schleier die Form der Nische. Hier liegen der alte Code und die
Tests, die dabei ersetzt wurden, unverändert. Nichts davon wird kompiliert.

- `HudLayout-Auszug.cs` – `ReloadVeil(HudRect, float)` und sein Aufruf.
- `HudView-Auszug.cs` – das Zeichnen als zwei Rechtecke (Kante und Fläche).
- `HudLayoutTests-Auszug.cs` – die Schleier-Tests zum Rechteck.

Aus demselben Issue, Stand `6e1f1474` (Spalten in Atlas-Bildpunkten, als Rechtecke gemalt; in kleinen Fenstern traf
eine Spalte manchmal keinen Bildpunkt):

- `HudLayout-Spalten-Atlas-Auszug.cs`, `HudAtlas-Within-Auszug.cs`, `HudView-Rechtecke-Auszug.cs`
- `HudLayoutTests-Spalten-Atlas-Auszug.cs` – die Tests dazu.
