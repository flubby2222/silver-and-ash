# Einstellungen als blätternde Liste mit Zwischenüberschriften

**Woher:** `Core` (`MenuLayout.Settings`, `SettingsRows`) und `Game` (`SettingsMenu`, `MenuView`), dazu die Tests, die das
Blättern und die Überschriften prüfen.

- Ganze Dateien (`*.cs` ohne Zusatz): der Stand vor dem Umbau.
- `Code-Auszuege.cs`: die entfallenen Teile aus Dateien, die weiterleben.
- `*-Auszug.cs`: die beiden Testdateien vor der Umstellung auf die drei Seiten.

Nichts davon wird kompiliert.

**Warum weg:** Urteil des Menschen vom 30.12. zu PR 1819, wörtlich: „vllt. als eigene seiten mit auswahlmöglichkeit oben?“
(#1805). Statt einer langen Liste gibt es drei Seiten mit Reitern; jede passt ohne Blättern.

**Abgeschrieben aus Commit:** `1fc9278d1`, Zweig `feat/einstellungen-gruppen-1805`.
