using System.Collections.Frozen;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// How long the swing of a melee weapon takes and when it reaches its target. A rule since issue #1087: a countered enemy flies
/// when the weapon arrives (<see cref="GameWorld"/>). The picture reads the same numbers (hit-stop, held blows, poses of the
/// hands), so there is no second one. Whether a blow hits is still decided in the tick of the swing.
/// </summary>
public static class SwingTiming
{
    /// <summary>The strike takes this part of a swing (a quarter: 4 of 17 ticks); club and axe reach their target at its end ...</summary>
    public const float StrikeEnd = 0.25f;

    /// <summary>... the hold at the height until here; the lash of the whip lies straight only now, and reaches its target.</summary>
    public const float HoldEnd = 0.40f;

    /// <summary>How long a swing takes (seconds) unless it follows the cooldown or has a time of its own: the club's.</summary>
    public const float FixedSwingSeconds = 0.28f;

    /// <summary>How long the thrust of the silver blade takes (seconds; the human's verdict of 2026-12-21, "Langsamer (0,36 s)"; before 0.28 s).</summary>
    public const float BladeSeconds = 0.364f;

    /// <summary>Which share of the thrust is gone when the point of the blade arrives.</summary>
    public const float BladeImpact = 0.42f;

    // ShareOfCooldown: the swing takes this share of the weapon's cooldown; null: Seconds. Impact: the share of the swing that is
    // gone when the weapon meets its target.
    private readonly record struct Timing(float? ShareOfCooldown, float Seconds, float Impact);

    private static readonly Timing Usual = new(null, FixedSwingSeconds, StrikeEnd);

    private static readonly FrozenDictionary<WeaponKind, Timing> Timings = new Dictionary<WeaponKind, Timing>
    {
        [WeaponKind.SilverBlade] = new(null, BladeSeconds, BladeImpact),

        // The heavy weapon swings slower (issue #776).
        [WeaponKind.HuntersAxe] = Usual with { ShareOfCooldown = 0.7f },

        // Most of the cooldown: a whip is slower to roll out than a blade is to cut, and is ready again soon after it lies
        // still. Provisional (issue #786).
        [WeaponKind.Whip] = Usual with { ShareOfCooldown = 0.9f, Impact = HoldEnd },
    }.ToFrozenDictionary();

    /// <summary>
    /// How long a swing of <paramref name="weapon"/> takes (seconds): a share of <paramref name="cooldownSeconds"/>, the weapon's
    /// cooldown from balance.json, or a fixed time.
    /// </summary>
    public static float SwingSeconds(WeaponKind weapon, float cooldownSeconds) =>
        Of(weapon) is { ShareOfCooldown: { } share } ? share * cooldownSeconds : Of(weapon).Seconds;

    /// <summary>Which share of the swing is gone when the weapon meets its target.</summary>
    public static float ImpactShare(WeaponKind weapon) => Of(weapon).Impact;

    /// <summary>How long after the start of a swing the weapon reaches its target (seconds).</summary>
    public static float SecondsToImpact(WeaponKind weapon, float cooldownSeconds) =>
        ImpactShare(weapon) * SwingSeconds(weapon, cooldownSeconds);

    /// <summary>
    /// How many ticks after the swing a weapon arrives that needs <paramref name="secondsToImpact"/>. Rounded down: the tick whose
    /// picture reaches the impact.
    /// </summary>
    public static int TicksToImpact(float secondsToImpact) => (int)MathF.Floor((secondsToImpact * SimulationClock.TicksPerSecond) + 0.001f);

    private static Timing Of(WeaponKind weapon) => Timings.GetValueOrDefault(weapon, Usual);
}
