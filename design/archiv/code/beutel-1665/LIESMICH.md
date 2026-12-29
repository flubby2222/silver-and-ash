# Beutel (Tasche) im Inventar

**Woher:** `Core` (`Inventory`, `GameWorld`, `ShrineLayout`, `ShrineDetail`, `RetiredEquipmentPage`, `WeaponComparison`,
Fotoszenen, `--give`, Showroom), `Game` (`InventoryWindow`, Klick-Eingabe) und die Tests, die ausschließlich den Beutel
prüfen.

- Ganze Dateien (`*.cs` ohne Zusatz): der Stand vor dem Umbau.
- `Code-Auszuege.cs`: die entfallenen Teile aus Dateien, die weiterleben.
- `*-Auszug.cs`: die Tests (und ihre Hilfsmethoden), die nur den Beutel oder den Vergleich im Fenster prüfen.

Nichts davon wird kompiliert.

**Warum weg:** Auftrag des Menschen vom 25.12. (#1665): „Zudem können wir den Bag komplett abschaffen. Waffen sollten
nicht mehr gedropt werden können nur noch geswapped.“ Zu den Tests: „Die tests können weg“ und „Bitte nichts löschen.
nur archivieren“. Mit dem Beutel entfiel auch der Vergleich im Fenster (Unterschied zur getragenen Waffe), weil es ihn
nur für Waffen aus dem Beutel gab.

**Abgeschrieben aus Commit:** `1fbb2f82`, `ShrineTests-Vergleich-Auszug.cs` aus `3c46a079` (beide Zweig
`feat/inventar-schrein-1632`).

**Beim Wiederverwenden zu beachten:** Die Tests rechnen mit `InventoryClick`, `Player.Bag` und `GameWorld.Wield`; die gibt
es im aktiven Code nicht mehr.
