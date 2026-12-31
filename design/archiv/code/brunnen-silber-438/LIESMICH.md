# Brunnen: der vorläufige Wurf

**Woher:** `Core` (`WellOfSirius`, `GameWorld.Interaction`, `WellBalance.LuckChance`) und `WellOfSiriusTests`.

- `WellOfSirius.cs`: die ganze Datei im Stand vor #438.
- `Code-Auszuege.cs`: `UseWell`, der Wurf ohne Preis und ohne Stück.
- `WellOfSiriusTests-Auszug.cs`: der Test, der „nichts bezahlt, nichts ausgeteilt“ festhielt.

Nichts davon wird kompiliert.

**Warum weg:** Die Regel des Brunnens ist entschieden (#438): Ein Wurf kostet Silber und kann ein Ausrüstungsstück geben,
höchstens drei Würfe. Bis dahin kostete ein Wurf nichts, verbrauchte den Brunnen und hatte mit `well.luckChance`
(Stand: 0,5) nur ein hörbares Glück.

**Abgeschrieben aus Commit:** `33a6ce881` (`main`).
