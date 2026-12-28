# Ortsnamen fest neben der Marke (bis Issue #1606)

**Woher:** die beiden Methoden `Spot` aus `TravelLayout.cs` (Reisefenster) und `MapTravelLayout.cs` (Karte, #980),
Wortlaut aus Commit `67fd9825`. Nichts davon wird kompiliert.

**Was sie taten:** Der Name stand immer rechts neben der Marke (auf der Karte links, wenn er sonst den Kartenbereich
verließ).

**Warum ersetzt:** Lagen zwei Teleporter nah beieinander oder einer am rechten Rand, lagen Namen auf Marken, aufeinander
oder auf der Legende. Die Plätze sucht jetzt `TeleporterNames` für beide Ansichten.
