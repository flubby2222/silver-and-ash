# Gerufene Ghule tauchen weit weg auf

**Woher:** der Ruf des Gruftwächters (#1567) in der ersten Fassung: Die Ghule erscheinen irgendwo im Raum, rund 15 m von
jedem Spieler entfernt (Regel aus #987), auf ganzen Zellen.

- `GameWorld.Summons.cs`: die Platzwahl.
- `CryptWardenSummonTests.cs`: die Tests dazu, darunter die vier, die an den 15 m hingen.
- `CryptWardenSummonScenes.cs`: die Filmszenen, darunter das Auftauchen mit versetzter Kamera.

Nichts davon wird kompiliert.

**Warum weg:** Urteil des Menschen vom 27.12. zu Vorlage 37: „Sie sollten um ihn herum spawnen.“

**Abgeschrieben aus Commit:** `f382ec11` (Zweig `feat/waechter-ruft-ghule-1567`).

**Beim Wiederverwenden zu beachten:** `ReachWhileEmerging()` steht weiter in `GameWorld.Rooms.cs`.
