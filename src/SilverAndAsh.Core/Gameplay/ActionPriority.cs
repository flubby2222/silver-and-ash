using System.Collections.Frozen;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// An action of a player that runs over several ticks and that a newly started action may break off (issue #1025).
/// What "broken off" means is fixed per action: see <see cref="ActionPriority"/>.
/// </summary>
public enum RunningAction
{
    /// <summary>The wait of the melee weapon after a swing (<see cref="Player.MeleeCooldown"/>).</summary>
    MeleeRecovery,

    /// <summary>The wait of the ranged weapon in the hand after a shot (<see cref="RangedWeapon.Cooldown"/>).</summary>
    ShotRecovery,

    /// <summary>Reloading the ranged weapon in the hand (<see cref="Magazine.IsReloading"/>).</summary>
    Reload,
}

/// <summary>An action of a player that, in the tick it starts, may break off what is running (issue #1025).</summary>
public enum StartingAction
{
    /// <summary>The evade on the ground (Shift standing).</summary>
    Dodge,

    /// <summary>The evade in the air (Shift jumping).</summary>
    Dash,

    /// <summary>Another ranged weapon into the hand (1 / 2 / 3 or the mouse wheel).</summary>
    WeaponSwitch,
}

/// <summary>
/// Which action of a player breaks off which (issue #1025, <c>docs/design/eingabe-rangfolge.md</c>): defence goes before
/// attack. A dodge or dash breaks off a reload and the recovery of a swing; an attack never breaks off an evade.
/// <para>
/// The rule is this one table: a new case is a new entry, not another condition in <see cref="Player"/>. Only what is
/// running when the new action starts is broken off; what starts in the same tick after it (a swing let go, a reload
/// pressed) is a new decision and runs. What "broken off" does is fixed per running action:
/// </para>
/// <list type="bullet">
///   <item><see cref="RunningAction.MeleeRecovery"/> and <see cref="RunningAction.ShotRecovery"/>: the wait ends with
///     the new action at the latest - the weapon is ready the tick after the evade is over, never in the middle of it,
///     and a remembered press (<see cref="InputBuffer"/>) starts then, once.</item>
///   <item><see cref="RunningAction.Reload"/>: the reload stops, the rounds stay as they were; the next reload starts
///     from the beginning (no progress is kept).</item>
/// </list>
/// Nothing here may break off the tick a swing hits, nor Gorm's chain pulling a player (it stops a dash or dodge and
/// lets none start, <see cref="Player.IsPulled"/>). Charging a melee weapon runs on through an evade (issue #413).
/// </summary>
public static class ActionPriority
{
    // Every pair has an entry, so a new action cannot be forgotten (a test checks it). Read-only: no changing state.
    private static readonly FrozenDictionary<(RunningAction Running, StartingAction Starting), bool> BreaksOffTable =
        new Dictionary<(RunningAction, StartingAction), bool>
        {
            [(RunningAction.MeleeRecovery, StartingAction.Dodge)] = true,
            [(RunningAction.MeleeRecovery, StartingAction.Dash)] = true,
            [(RunningAction.MeleeRecovery, StartingAction.WeaponSwitch)] = false,

            // Ranged recovery stays as it is: the ranged buffer is a matter of its own (not issue #1025).
            [(RunningAction.ShotRecovery, StartingAction.Dodge)] = false,
            [(RunningAction.ShotRecovery, StartingAction.Dash)] = false,
            [(RunningAction.ShotRecovery, StartingAction.WeaponSwitch)] = false,

            [(RunningAction.Reload, StartingAction.Dodge)] = true,
            [(RunningAction.Reload, StartingAction.Dash)] = true,
            [(RunningAction.Reload, StartingAction.WeaponSwitch)] = true,   // as since issue #800
        }.ToFrozenDictionary();

    /// <summary>True if <paramref name="starting"/>, in the tick it starts, breaks off <paramref name="running"/>.</summary>
    public static bool BreaksOff(StartingAction starting, RunningAction running) =>
        BreaksOffTable.TryGetValue((running, starting), out var breaks)
            ? breaks
            : throw new ArgumentOutOfRangeException(nameof(running), $"No rule for {starting} against {running}.");
}
