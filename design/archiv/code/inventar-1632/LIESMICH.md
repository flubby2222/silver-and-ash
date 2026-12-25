# Alte Ausrüstungsseite (Kästen und Textliste)

**Woher:** `src/SilverAndAsh.Core/Presentation/RetiredEquipmentPage.cs` und sechs Tests aus `MenuLayoutTests` und
`InventoryItemsTests` (Auszüge, Wortlaut unverändert).

**Stand:** Noch nicht verschoben. Der Mensch hat am 25.12. zugestimmt („Bitte nichts löschen. nur archivieren“), der Hook
gegen das Entfernen von Tests hält die sechs aber in den aktiven Dateien zurück. Sie laufen dort weiter, und
`RetiredEquipmentPage.cs` bleibt in `src/`, weil sie sie brauchen. Hier liegen bisher nur die Abschriften; nichts davon
wird kompiliert.

**Warum sie weg sollen:** Seit dem Inventar „Schrein“ (#1632) zeichnet das Spiel weder die Waffenkästen noch die Textliste
der Gegenstände; die sechs Tests haben an der neuen Seite kein Gegenstück.

**Abgeschrieben aus Commit:** `2358da19` (Zweig `feat/inventar-schrein-1632`).

**Beim Verschieben zu beachten:** Ein aktiver Test (`No_text_of_a_weapon_box_touches_the_tile_or_leaves_the_box`) nutzt
`MenuLayout.TileGap` aus der alten Seite; die Konstante (2) muss dann nach `ShrineLayout.cs`.

## InventoryCards.cs und GearCards.PerShot

`InventoryCards.cs` (Karte des Stücks unter dem Zeiger, früher `src/SilverAndAsh.Core/Presentation/`) ist die unveränderte
Abschrift aus `main`: Seit dem Schrein zeigt das Fenster in der Mitte das Stück, die Karte braucht niemand mehr. Sie wurde in
Commit `ee8cad54` entfernt; zurück mit `git checkout ee8cad54~1 -- src/SilverAndAsh.Core/Presentation/InventoryCards.cs`.

`GearCards-PerShot.cs`: die Methode `PerShot` aus `GearCards.cs`, ohne Aufrufer, seit dieselbe in `WeaponComparison` steht.

