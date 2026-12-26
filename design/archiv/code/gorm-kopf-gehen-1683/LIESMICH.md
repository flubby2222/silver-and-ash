# Gorms Kopfzone oben vorn am runden Körper

**Woher:** `src/SilverAndAsh.Core/Gameplay/Gorm.Head.cs` und die Tests `GormCrouchHitTests.cs`, `GormHeadTests.cs`,
`GormChargeHeadTests.cs` (unter `tests/SilverAndAsh.Core.Tests/`), unveränderte Abschriften aus Commit `277f0410`
(Branch von #1562). Nichts davon wird kompiliert.

**Warum ersetzt (#1683):** Ging oder stand Gorm, zählte als Kopf der obere vordere Teil seines runden Körpers. Der
gezeichnete Kopf ragt darüber hinaus, Schüsse darauf flogen aus der Nähe oft vorbei. Jetzt hat er immer einen eigenen
Kopf-Körper dort, wo der Kopf gezeichnet ist.

- `Gorm.Head.cs`: Der Zweig in `ZoneAt` für den Kopf oben vorn und die Fälle „kein eigener Kopf“ entfallen.
- Die Tests hielten die alte Regel fest: im Gehen nur ein Körper (`Standing_up_he_has_only_his_round_body` und
  `Assert.Single(…ShotBodies)`), und ein Messer im Kopf verschwindet, sobald er wieder geht.

## Messer in einem verschwundenen Trefferkörper (`ThrownKnife.cs`)

Unveränderte Abschrift aus Commit `6e065a27`. `StuckKnife.LostItsBody` und der Schutz in `Anchor` entfernten Messer,
deren Trefferkörper wegfiel (Gorms Kopf beim Aufstehen, #1249). Seit #1683 verliert kein Ziel mehr einen Körper.
