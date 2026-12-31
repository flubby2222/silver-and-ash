namespace SilverAndAsh.Core;

/// <summary>
/// Balancing values of the leap of the stronger ghoul (issue #1581; provisional). How long it announces the leap and how long it flies is not
/// here: that is one with its movement (<see cref="Gameplay.GhoulLeapMotion"/>).
/// </summary>
public sealed record GhoulLeapBalance
{
    /// <summary>It leaps at a player no closer than this (metres, on the ground plane, when it announces the leap) ...</summary>
    public float MinDistance { get; init; } = 4f;

    /// <summary>... and no farther away than this.</summary>
    public float MaxDistance { get; init; } = 7f;

    /// <summary>
    /// How likely it leaps each time it could (0 = never). It could with every half stride (0.15 s at full speed) in which the player is that
    /// far away and nothing is in the way.
    /// </summary>
    public float Chance { get; init; } = 0.25f;

    /// <summary>Seconds at least from one announcement to the next of the same ghoul.</summary>
    public float Cooldown { get; init; } = 8f;

    /// <summary>Damage of the leap. The variant's <see cref="VariantBalance.DamageFactor"/> does not come on top.</summary>
    public int Damage { get; init; } = 38;

    /// <summary>It hits a player this close (metres, on the ground plane) to the point it leaps at - where the player stood when it took off.</summary>
    public float HitRadius { get; init; } = 1.25f;

    /// <summary>Its shortest flight (metres), a shorter one would hang in the air: past a player who has come a little closer it flies this far, nearer still it breaks the leap off.</summary>
    public float MinFlight { get; init; } = 1.5f;

    /// <summary>The farthest it flies (metres): before a player who has run farther away than this it falls short and hits nobody.</summary>
    public float MaxFlight { get; init; } = 5.5f;
}
