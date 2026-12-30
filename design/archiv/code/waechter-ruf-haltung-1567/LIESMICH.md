# Geliehene Ruf-Haltung des Gruftwächters (bis Issue #1567, eigene Ruf-Haltung)

Bis zur eigenen Haltung (Urteil vom 2026-12-28: „Für den ruf Hebt er beide arme.“) lieh sich der Ruf die Haltung des
Hiebs: `CryptWardenSwing.TickOf` gab in `WindingUpSummon` `CallTick(SummonProgress)` zurück.

```csharp
public static float CallTick(float progress) => progress < CallSweep
    ? WidestTick * Math.Min(1f, progress / CallRaised)
    : WidestTick + ((HitTick - WidestTick) * (progress - CallSweep) / (1f - CallSweep));

private const float CallRaised = 0.6f;
private const float CallSweep = 0.9f;
```

Dazu der Test `The_borrowed_pose_goes_up_stays_and_ends_where_the_recovery_begins` in `CryptWardenSummonTests.cs`:

```csharp
[Fact]
public void The_borrowed_pose_goes_up_stays_and_ends_where_the_recovery_begins()
{
    Assert.Equal(0f, CryptWardenSwing.CallTick(0f));
    Assert.Equal(CryptWardenSwing.WidestTick, CryptWardenSwing.CallTick(0.75f), 3);
    Assert.Equal(CryptWardenSwing.HitTick, CryptWardenSwing.CallTick(1f), 3);
    for (var progress = 0.01f; progress <= 1f; progress += 0.01f)
    {
        Assert.True(CryptWardenSwing.CallTick(progress) >= CryptWardenSwing.CallTick(progress - 0.01f) - 0.001f);
    }
}
```
