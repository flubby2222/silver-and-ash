# #1591 Bossmusik: Percussion-Abschnitt ohne Pumpe (Runde 3, 2026-12-25)

**Frage:** Klingt Phase 1 so richtig, mit dem Wechsel zwischen 3a (langsames Arpeggio) und 3b (schnelles Arpeggio, ohne Pumpe)?

**Film:** `D:\Game\vorlagen\offen\1591-bossmusik-r3\bossmusik-1591-r3.mp4` (84 s; im Bild, welcher Abschnitt und welche Klänge gerade spielen).

| Zeit | Abschnitt |
|---|---|
| 0:00 | Phase 1 (3a) |
| 0:16 | Percussion (3b, ohne Pumpe), neu |
| 0:32 | Phase-1-Schleife (3a) |
| 0:44 | Riser mit Chor, Einleitung Phase 2 |
| 1:00 | Phase 2: Drop (ab hier die Pumpe) |
| 1:16 | Phase 2: Schleife |

**Messwerte** (`messwerte.json` im Filmordner)
- Pumpe in Phase 1, im fertigen Film gemessen: 0,005 von der Stärke in Phase 2 (-46 dB); in Phase 2: 0,99. In den Quellspuren der Phase 1: exakt 0.
- Chor-Riser in Phase 1: höchstens 0,04 von der Stärke im Riser (-28 dB), das ist die Messgrenze (Kodier-Rauschen); im Riser: 0,99. In den Quellspuren: exakt 0.
- Lautheit: neuer Abschnitt -20,9 LUFS, Takte 3-8 -21,2 LUFS (+0,3 dB). Mit Pumpe waren es -19,3 LUFS (+1,9 dB).
- Nähte: 5 von 5 ohne Knackser und ohne Lücke.
- Takte 1-33 sample-genau wie die eingebaute Datei; nur im letzten Takt (34, Ausklang) weicht der Rand um höchstens 0,004 ab, weil dahinter jetzt Ton folgt.
- Die Spuren aus dem Originalrezept ergeben die eingebaute Datei sample-genau.

**Schwächen**
- Die Glocke schlägt im neuen Abschnitt im 1. und 5. Takt (wie in den Takten 25-32).
- Der Nachhall des Arpeggios am Anfang des Abschnitts stammt, wie im Original, vom Takt davor im Stück (hohes Arpeggio 3c), nicht von 3a.
- Der Film ist aus den Takten in der Reihenfolge des Spiels zusammengesetzt, kein Mitschnitt aus dem Spiel; die Lautstärke-Regler des Spiels wirken nicht.

**Stand:** Film abgenommen am 2026-12-25; eingebaut mit PR #1663 (`feat/bossmusik-phase1-1591`), Abnahme im Spiel offen.
