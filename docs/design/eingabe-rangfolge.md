# Rangfolge der Eingaben – was bricht was ab

Stand: Issue #1025 (Dezember 2026). Maßstab: [Kampf-Pfeiler](kampf-pfeiler.md) (Pfeiler 4: *Ausweichen ist die beste Verteidigung*), [Trefferzustände](trefferzustaende.md), Eingabepuffer aus #1024.

**Grundsatz: Verteidigung vor Angriff.** Wer ausweicht, wird nicht von einer laufenden Erholung oder einem Nachladen festgehalten. Ein Angriff bricht dagegen nie ein Ausweichen ab.

## Die Regel (eine Tabelle im Code)

Die Regel steht an einer Stelle: [`ActionPriority`](../../src/SilverAndAsh.Core/Gameplay/ActionPriority.cs). Ein neuer Fall ist ein neuer Tabelleneintrag; ein Test prüft, dass jedes Paar einen Eintrag hat.

| startet ↓ / läuft → | Schlag-Erholung (`MeleeRecovery`) | Schuss-Erholung (`ShotRecovery`) | Nachladen (`Reload`) |
|---|---|---|---|
| **Ausweichen am Boden** (`Dodge`) | bricht ab | läuft weiter | bricht ab |
| **Dash in der Luft** (`Dash`) | bricht ab | läuft weiter | bricht ab |
| **Waffenwechsel** (`WeaponSwitch`) | läuft weiter | läuft weiter | bricht ab (seit #800) |

**Was „bricht ab“ heißt:**

- **Erholung:** Sie endet spätestens mit dem Ausweichen (`Cooldown.EndWithin`). Die Waffe ist im ersten Tick *nach* dem Dash bzw. Ausweichen bereit, nie mitten darin. Ein vorgemerkter Druck (Puffer aus #1024) startet dann genau einmal das Aufladen. Eine Erholung, die ohnehin früher endet, wird nicht verlängert. Beispiel mit `Balance.Default`: Die Klinge erholt sich 24 Ticks, das Ausweichen dauert 24 Ticks – dort ändert sich nichts; Axt (48), Keule (33) und Peitsche (42) sind nach dem Ausweichen bereit, der Dash (9 Ticks) kürzt jede Erholung.
- **Nachladen:** Es hört auf (`ReloadCancelled`, der Ladeklang endet), die Patronen bleiben, wie sie waren. Das nächste Nachladen beginnt **von vorn, ohne Teilfortschritt** – wie beim Waffenwechsel seit #800. Ein Teilfortschritt würde verlangen, dass sich jede Waffe merkt, wie weit sie war; das passt nicht zur Handbewegung, die immer von vorn beginnt.

**Nur was schon läuft, wird abgebrochen.** Was im selben Tick *nach* dem Ausweichen beginnt, ist eine neue Entscheidung und läuft normal: Ein Schlag, der im Tick des Ausweichens losgelassen wird, trifft und hat seine volle Erholung; R im Tick des Ausweichens lädt nach. Die Reihenfolge im Tick (erst Bewegung mit Ausweichen, dann Angriff) macht das ohne Sonderfall.

**Was nicht abbrechbar ist:**

- **Der Treffer-Tick eines Schlags.** Es gibt keinen Anlauf: Der Schlag trifft im Tick des Loslassens (`GameWorld`, `MeleeStrike.Hits`). Deshalb gibt es auch nichts, was „verfallen“ könnte.
- **Gorms Kette (die einzige Treffer-Reaktion eines Spielers).** Während ein Spieler gezogen wird, sind Gehen, Springen und Ausweichen gesperrt, ein laufender Dash oder ein Ausweichen endet (`Player.LimitInput`).

**Bewusst nicht geändert:**

- **Aufladen läuft durch ein Ausweichen weiter** (#413, Tests in `PlayerMeleeChargeTests`/`PlayerMeleeChargeStallTests`). Aufladen ist kein Anlauf, sondern eine Entscheidung des Spielers; wer beim Ausweichen die Ladung verlöre, würde nicht mehr ausweichen – genau das schließt Pfeiler 4 aus.
- **Schuss-Erholung:** bleibt; der Puffer für Fernkampf ist eine eigene Sache.
- **Schießen und Schlagen während eines Ausweichens** bleiben erlaubt, sobald die Waffe bereit ist.

## Bestandsaufnahme vor #1025 (main bei fc89870f)

Wer unterbrach wen, mit Code-Stelle. Zeilen beziehen sich auf `src/SilverAndAsh.Core/Gameplay/Player.cs` auf main, wenn nicht anders genannt.

| Läuft | Startet | Vor #1025 | Beleg |
|---|---|---|---|
| Schlag – Anlauf | – | gibt es nicht: Drücken startet Aufladen, Loslassen schlägt, Treffer im selben Tick | `UseBlade` (Z. 1061), `GameWorld.Combat.cs` (`StrikeWithMelee`, Aufruf von `MeleeStrike.Hits`) |
| Schlag – Treffer-Tick | alles | nicht abbrechbar (ein Tick) | wie oben |
| Schlag – Erholung | Ausweichen / Dash | **lief weiter**, Waffe erst nach voller Erholung bereit | `TryStartDodge` (Z. 1227) / `TryStartDash` (Z. 1190) fassen `MeleeCooldown` nicht an |
| Schlag – Erholung | Sprung | läuft weiter | `TryJump` (Z. 854) |
| Schlag – Erholung | Waffenwechsel Fernkampf | läuft weiter | `SwitchRanged` (Z. 1152) |
| Schlag – Erholung | Nahkampfwaffe anlegen | neue Waffe kommt mit eigener Erholung, Puffer geleert | `EquipMelee` (Z. 502) |
| Aufladen | Ausweichen / Dash | läuft weiter (#413) | `TryStartDodge`/`TryStartDash`; `MeleeCharge` |
| Aufladen | Tod | verworfen ohne Schlag, Puffer geleert | `Attack` (Z. 1027) |
| Schuss – Erholung | Ausweichen / Dash / Wechsel | läuft weiter (die Erholung gehört zur Waffe) | `TickWeaponTimers` (Z. 683) |
| Nachladen | Ausweichen / Dash | **lief weiter** | `TryStartDodge`/`TryStartDash` |
| Nachladen | Waffenwechsel | bricht ab, `ReloadCancelled`, Neustart von vorn (#800) | `SwitchRanged` (Z. 1179), `Magazine.CancelReload` |
| Nachladen | Weglegen in die Tasche / Fallenlassen | bricht ab (#800) | `Inventory.cs` Z. 215 und 229 |
| Nachladen | Schuss | Schuss geht nicht (Magazin gesperrt) | `UseRanged` (Z. 1125) |
| Dash / Ausweichen | Schlag, Schuss, Nachladen | laufen nebenher, brechen nichts ab | `Attack` (Z. 1027) |
| Dash / Ausweichen | Sprung | gesperrt; Druck am Ende wird zum perfekten Sprung | `RegisterJumpPress` (Z. 772), `TryJump` (Z. 854) |
| Dash / Ausweichen | Gorms Kette | bricht ab, sperrt neues Ausweichen | `LimitInput` (Z. 664) |
| Sprung | Ausweichen | Dash in der Luft startet | `StartEvade` (Z. 810) |
| Treffer-Reaktion (Kette) | Gehen, Springen, Ausweichen | gesperrt; Blick und Kampf gehen weiter | `LimitInput` (Z. 664) |

## Tests

- `ActionPriorityTests`: jede Zelle der Tabelle, jedes Paar hat einen Eintrag, ein unbekanntes Paar wird abgelehnt.
- `PlayerActionPriorityTests`: tickweise mit `Balance.Default` – Dash während der Klingen-Erholung, Ausweichen während der Axt-Erholung, keine Verlängerung, Schlag im Ausweich-Tick, Ausweichen ohne Ausdauer bricht nichts ab, Nachladen abgebrochen und danach von vorn, R im Ausweich-Tick, Schuss-Erholung unverändert, Puffer (genau ein Start, nie mitten im Dash), zwei Spieler.
- `CooldownTests`: `EndWithin` samt Fehlerzweig.
