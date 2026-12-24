# Einbauvorschlag (eigenes Issue nach dem Urteil)

Reine Darstellung. `Core` behält Schaden, Tempo, Angriffe und `Facing`.

1. **`Core/Presentation`** (ohne Raylib, testbar), aus `Probe/` übernehmen und nur die gewählte Fassung behalten:
   - `HitRecoil` (Uhr mit zwei Kanälen, Hüllkurve, Ruck), `RecoilTurn` (Drehung zum Angreifer),
   - `GhoulRecoilPose` (Ausschlag plus geschlossen gelöste Arme und Beine), `BatRecoilPose`.
   - Die Zeiten als Werte an einer Stelle (Grilling 2026-12-14: „Effektzeiten sollten im Nachhinein anpassbar sein“).
2. **`Game`:** `RunEvents` reicht `TargetHitBy` mit Spielerposition und Vorlauf (`HitStop.SecondsToImpact`) an `ModelGhoulView` und `ModelBatView`, wie in der Probe. Für Coop nimmt man die Position des Spielers aus `PlayerId`, nicht des eigenen.
3. **Ersetzt:** `HitReaction.Flinch` bei Ghul und Fledermaus. Der Blitz bleibt. Der Gruftwächter nutzt `HitReaction` weiter.
4. **Tests** (vor dem Merge):
   - Pose beginnt im Treffertick (e = 1 bei Tick 0), bei Nahkampf beim Auftreffen.
   - Krallen und Zehen bleiben je Tick innerhalb 2 cm von ihrem Platz ohne Treffer, kein Netzpunkt unter dem Boden.
   - Kein Sprung zwischen zwei Ticks über einem Grenzwert außer im Treffertick; drei Treffer in 34 Ticks ändern die Pose in jedem Tick der Reaktion.
   - Ausholen und Kreischen bleiben ohne Reaktion; `CleansingFlame` löst nichts aus.
5. **Offen, beim Einbau zu entscheiden:**
   - Trefferzonen in `Core` folgen der Drehung und dem Versatz nicht (höchstens 0,3 s, 9 cm). Entweder hinnehmen oder die Darstellungs-Drehung weglassen.
   - Die Stärke-Effekte am Ghul (`GhoulBody`: Status-Stäbe, Flammen) sitzen auf der alten Haltung; beim Einbau dieselben Rahmen nehmen.
   - Der starke Ghul rechnet mit den Drehpunkten des normalen Ghuls; beim Einbau die eigenen Drehpunkte verwenden.
