# Archiv: der große Stern vor den Augen (#1087, Runde 2)

Unverändert vom Stand `3d21a593` (nie auf `main`): Zeitverlauf (`CounterStar.cs`), Zeichnung (`CounterStarView.cs`) und die
drei Ansichten, die ihn zeichneten. Ein Stern je Gegner in der Mitte zwischen den Augen, ab 3 m Abstand immer gleich groß im
Bild (Reichweite 5,5 % des Abstands, 19 Bildpunkte bei 480 Zeilen), er schrumpfte bis zum Ende des Fensters.

Urteil des Menschen vom 26.12.2026: „der Stern sollte eher ein blitzeffekt in den augen sein. auffällig aber nicht so groß,
dass das gesamte gesicht bedeckt wird. In beiden augen des Ghouls“. Seitdem blitzt es in jedem Auge einzeln
(`CounterStarShape.cs`, `EnemyEyes.cs`).
