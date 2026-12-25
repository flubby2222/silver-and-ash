# Alte Ausrüstungsseite (Kästen und Textliste)

**Woher:** `src/SilverAndAsh.Core/Presentation/RetiredEquipmentPage.cs` und sechs Tests aus `MenuLayoutTests` und
`InventoryItemsTests` (Auszüge, Wortlaut unverändert).

**Warum nicht mehr aktiv:** Seit dem Inventar „Schrein“ (#1632) zeichnet das Spiel weder die Waffenkästen noch die
Textliste der Gegenstände; die sechs Tests haben an der neuen Seite kein Gegenstück. Der Mensch hat am 25.12. zugestimmt:
„Bitte nichts löschen. nur archivieren“. Hier wird nichts kompiliert.

**Letzter Commit, in dem alles lief:** `c98d7079` (Zweig `feat/inventar-schrein-1632`).

**Zurückholen:** `git checkout c98d7079 -- src/SilverAndAsh.Core/Presentation/RetiredEquipmentPage.cs`; die Tests aus den
Auszügen wieder in ihre Testklassen kopieren. Die Konstante `TileGap` steht inzwischen in `ShrineLayout.cs` und muss dann
aus der zurückgeholten Datei entfallen. `SplitName` steht ebenfalls in `ShrineLayout.cs`.
