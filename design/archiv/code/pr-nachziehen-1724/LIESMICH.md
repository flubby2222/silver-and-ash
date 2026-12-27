# Freigaben nachziehen: Umgebung per Textregeln vergleichen (PR 1725, vor dem Zusammenführen entfallen)

**Woher:** `tools/pr-nachziehen.lib.ps1` und `tools/pr-nachziehen.tests.ps1`, Stand `802c0eee`. Wird nicht ausgeführt.

- `pr-nachziehen.lib-Auszug.ps1`: `Test-SameOwnChanges` samt `Test-SameFileChange`, `Get-LineScope`, `Test-ReframingLine`,
  `Test-JumpAbove`. Brauchte außerdem `OldId`/`NewId` aus `Get-ChangedPaths`.
- `pr-nachziehen.tests-Auszug.ps1`: die Fälle O, D, L, M und S dazu.

**Warum weg:** Die Regel sollte in allen Dateien geänderte Nachbarzeilen zulassen und an Einrückung, Klammern und
Sprüngen erkennen, ob die eigenen Zeilen noch dasselbe bedeuten. Die Review fand drei Fälle, in denen eine Freigabe
trotzdem zu Unrecht mitging (PR 1725). Entscheidung der Leitung vom 27.12. (#1724, vorläufig): keine weiteren
Textregeln; geänderte Nachbarzeilen gelten nur in `.md`-Dateien.

**Beim Wiederverwenden zu beachten:** Die Regeln sind kein Parser. Ein neuer Versuch bräuchte den Syntaxbaum der
jeweiligen Sprache.
