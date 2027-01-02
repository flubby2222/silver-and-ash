namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// How fast Gorm walks while something slows him (issue #1594): a stun and a grave chill take a share of their own off his
/// walking, and both at once take only the larger one. Nothing stops him; wind-ups, attacks and the charge never ask.
/// A new slowing effect is one more row of the table.
/// </summary>
public static class GormPace
{
    private static readonly (StatusKind Kind, Func<StatusEffectsBalance, float> Slow)[] Slows =
    [
        (StatusKind.Stun, values => values.Stun.GormSlow),
        (StatusKind.GraveChill, values => values.GraveChill.GormSlow),
    ];

    /// <summary>
    /// The factor on his walking speed: 1 without a slowing effect, else 1 minus the strongest slow on him, each by the
    /// share of it that he takes (<see cref="StatusEffect.Strength"/>, issue #1036).
    /// </summary>
    public static float Of(StatusEffects status, StatusEffectsBalance values)
    {
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(values);
        return 1f - Slows.Select(row => status.Get(row.Kind) is { } effect ? row.Slow(values) * effect.Strength : 0f).Max();
    }
}
