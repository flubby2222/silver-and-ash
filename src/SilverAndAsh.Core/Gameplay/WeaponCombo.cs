using System.Collections.Immutable;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The combo of both hands (issue #1016): a player who hits a target with one hand - melee or ranged - and then, within
/// <see cref="ComboBalance.Window"/>, with the other, deals a critical hit with that second one
/// (<see cref="ComboBonus"/>). The bonus hit uses the mark up: the next bonus needs a fresh hit and then the other hand
/// again. Marks are kept per target and per player (decision record 0003), in the state of the world, not static.
/// <para>
/// One swing, shot or knife counts as one hit on each target it strikes: all its pellets get the same answer
/// (<see cref="Completes"/> changes nothing), and it leaves or uses up the mark once (<see cref="Record"/>).
/// </para>
/// </summary>
internal sealed class WeaponCombo(ComboBalance values)
{
    // Which hand each weapon of the damage rules belongs to. The pulses of a Cleansing Flame come from neither.
    private static readonly ImmutableDictionary<Weapon, WeaponHand> Hands =
        Enum.GetValues<WeaponKind>().ToImmutableDictionary(Weapons.ForDamage, kind => Weapons.Info(kind).Hand);

    private readonly int _windowTicks = SimulationClock.SecondsToTicks(values.Window);

    // The open mark of a player on a target: the hand of the player's last hit on it and the tick it landed.
    private readonly Dictionary<(int TargetId, int PlayerId), (WeaponHand Hand, long Tick)> _marks = [];

    /// <summary>
    /// Would a hit with <paramref name="weapon"/> in <paramref name="tick"/> be the second hit of a combo? The player
    /// marked the target with the other hand, at most the window ago.
    /// </summary>
    public bool Completes(int targetId, int playerId, Weapon weapon, long tick) =>
        Hands.TryGetValue(weapon, out var hand)
        && _marks.TryGetValue((targetId, playerId), out var mark)
        && mark.Hand != hand
        && tick - mark.Tick <= _windowTicks;

    /// <summary>
    /// A swing, shot or knife with <paramref name="weapon"/> struck the target in <paramref name="tick"/>: one that
    /// completed a combo uses the mark up, any other leaves a new one. A flame's pulse leaves everything as it is.
    /// </summary>
    public void Record(int targetId, int playerId, Weapon weapon, long tick)
    {
        if (!Hands.TryGetValue(weapon, out var hand))
        {
            return;
        }

        if (Completes(targetId, playerId, weapon, tick))
        {
            _marks.Remove((targetId, playerId));
        }
        else
        {
            _marks[(targetId, playerId)] = (hand, tick);
        }
    }
}
