# Alte Ausrüstungsseite (Kästen und Textliste)

**Woher:** `src/SilverAndAsh.Core/Presentation/RetiredEquipmentPage.cs` und sechs Tests aus `MenuLayoutTests` und
`InventoryItemsTests` (Auszüge, Wortlaut unverändert).

**Stand:** Verschoben mit #1651 nach Zustimmung des Menschen vom 25.12. („ja weg.“, „Bitte nichts löschen. nur
archivieren“). `RetiredEquipmentPage.cs` liegt hier ganz und unverändert (Stand `e1ae2c9f3`); nichts davon wird kompiliert.
`MenuLayoutTests-Auszug.cs` gilt weiter wörtlich. `InventoryItemsTests-Auszug-2027.cs` ist der letzte Wortlaut der drei
Tests; `InventoryItemsTests-Auszug.cs` ist die ältere Fassung mit anderer Signatur.

**Warum sie weg sollen:** Seit dem Inventar „Schrein“ (#1632) zeichnet das Spiel weder die Waffenkästen noch die Textliste
der Gegenstände; die sechs Tests haben an der neuen Seite kein Gegenstück.

**Abgeschrieben aus Commit:** `2358da19` (Zweig `feat/inventar-schrein-1632`).

**Beim Wiederverwenden zu beachten:** `MenuLayout.TileGap` steht seither in `ShrineLayout.cs`, weil ein aktiver Test es
nutzt; beim Zurückholen der alten Seite dort eines der beiden streichen.

## InventoryCards.cs und GearCards.PerShot

`InventoryCards.cs` (Karte des Stücks unter dem Zeiger, früher `src/SilverAndAsh.Core/Presentation/`) ist die unveränderte
Abschrift aus `main`: Seit dem Schrein zeigt das Fenster in der Mitte das Stück, die Karte braucht niemand mehr. Sie wurde in
Commit `ee8cad54` entfernt; zurück mit `git checkout ee8cad54~1 -- src/SilverAndAsh.Core/Presentation/InventoryCards.cs`.

`GearCards-PerShot.cs`: die Methode `PerShot` aus `GearCards.cs`, ohne Aufrufer, seit dieselbe in `WeaponComparison` steht.

