# Archiv: Kamera beim Konter, Fassungen „Wackeln“ und „Zoom hinaus“ (#1087, Runde 3)

Unverändert vom Stand `57e2adc9` (nie auf `main`): drei Fassungen samt Umschalter für die Aufnahme-Szenen
(`CounterCamera` in `CounterCamera.cs`, `ShakesOnCounters` in `HitShake.cs`, `AnswerCounters` in `RunSession.cs`,
`CounterCamera` in `PhotoSetup.cs`), die Szenen `counter-camera-0` bis `-3` (`CounterScenes.cs`) und ihre Tests.

- **1 Wackeln:** 0,05 rad, 0,34 s, gut doppelt so stark wie bei einem schweren Treffer.
- **2 Zoom hinein:** Bild 12 % größer, 0,05 s auf, 0,07 s halten, 0,28 s zurück. **Im Spiel** (`CounterZoom.cs`).
- **3 Zoom hinaus:** Bild 11 % kleiner, gleicher Verlauf.

Urteil des Menschen vom 26.12.2026 auf die Frage, welche der drei der Konter bekommen soll: „2 Zoom hinein“.
