# QC-Verlauf: Kennzahlen je Runde

Jede QC-Runde trägt hier eine Zeile ein ([ADR 0014](../entscheidungen/0014-risikoklassen-und-qc-nach-kalender.md)). Die Tabelle zeigt, ob die Qualität über die Runden steigt. Die Zahlen sind Zeiger, keine Ziele.

Die Zeilen bis 2026-12-01 stammen aus den Köpfen der CRAP-Berichte und aus der Stryker-Messung in der [README](README.md); „–“ heißt: in dieser Runde nicht gemessen.

| Runde | Art | Zeilen Core | Zweige Core | Methoden | CRAP über 30 | Mutation Score (Teillauf) | Modelle außerhalb eines Richtwerts | Umgesetzte Verbesserung aus der Vorrunde |
|---|---|--:|--:|--:|--:|---|--:|---|
| 2026-11-18 | nur CRAP-Bericht | 97,8 % | 92,9 % | 871 | 17 | – | – | – |
| 2026-11-19 | nur CRAP-Bericht | 97,8 % | 92,8 % | 1135 | 16 | – | – | – |
| 2026-11-24 | nur CRAP-Bericht | 98,2 % | 94,1 % | 1630 | 13 | – | – | – |
| 2026-11-30 | groß | 98,5 % | 94,5 % | 2257 | 14 | 68,1 % (`LineOfSight.cs`, `ColumnDetour.cs`) | – | – |
| 2026-12-01 | nur CRAP-Bericht | 98,6 % | 94,8 % | 2387 | 14 | – | – | – |
| 2026-12-14 | leicht | 98,5 % | 94,8 % | 2635 | 10 | – | 75 | erste Runde nach Kalender, keine Vorrunde; CRAP-Bericht in der Runde gescheitert, nach Behebung (#1157) nachgefahren ([Protokoll](qc-2026-12-14.md)) |
| 2026-12-28 | leicht | 98,5 % | 94,7 % | 5246 | 22 | – | 195 (von 214; 106 Kategorie unbekannt) | #1155 / PR 1156 (Datensicherung als erster Schritt); erster Anlauf an einem gleichzeitig geöffneten PR gescheitert ([Protokoll](qc-2026-12-28.md)) |

## Wie die Zeile entsteht

- **Zeilen, Zweige, Methoden, CRAP über 30:** Kopf des CRAP-Berichts der Runde.
- **Mutation Score:** nur in der großen Runde; Dateien in Klammern, weil Teilläufe über verschiedene Dateien nicht vergleichbar sind.
- **Modelle außerhalb eines Richtwerts:** Ausgabe des Bestandsprüfers für Modelle (#1118), sobald er gemergt ist.
- **Umgesetzte Verbesserung:** Issue oder PR, mit dem die Verbesserung aus der Vorrunde umgesetzt wurde; „keine“ ist ein Befund.
