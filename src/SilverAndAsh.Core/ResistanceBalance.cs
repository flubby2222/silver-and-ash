namespace SilverAndAsh.Core;

/// <summary>
/// Which state acts on which kind of enemy (issue #1036): one row per kind, read in one place
/// (<c>Gameplay.Resistances</c>). As shipped every state acts on every kind as it did before the table. The special
/// values of a state for Gorm stay where they are (<see cref="StunBalance.GormSlow"/>,
/// <see cref="GraveChillBalance.GormSlow"/>, <see cref="StaggerBalance.Boss"/>); his row applies on top of them.
/// </summary>
public sealed record ResistancesBalance
{
    public ResistanceBalance Ghoul { get; init; } = new();

    /// <summary>The stronger ghoul (<c>variants.ghoul</c>).</summary>
    public ResistanceBalance VariantGhoul { get; init; } = new();

    public ResistanceBalance Bat { get; init; } = new();

    public ResistanceBalance CrossbowSkeleton { get; init; } = new();

    public ResistanceBalance CryptWarden { get; init; } = new();

    public ResistanceBalance Gorm { get; init; } = new();
}

/// <summary>
/// What one kind of enemy takes of every state (issue #1036). A share is 0 (the state does not act on it at all) to 1 (in
/// full).
/// </summary>
public sealed record ResistanceBalance
{
    /// <summary>
    /// Share of the stagger time of its weight class that a charged blow keeps it standing. A counter is not in the table:
    /// it always lets the enemy stand for the full time.
    /// </summary>
    public float Stagger { get; init; } = 1f;

    /// <summary>
    /// Share of the stun time: how long it stands stunned (Gorm: how long he walks slower). The time of grace after a stun
    /// stays as long.
    /// </summary>
    public float Stun { get; init; } = 1f;

    /// <summary>Share of the slow of a grave chill; the chill lasts as long as ever.</summary>
    public float GraveChill { get; init; } = 1f;

    /// <summary>Whether a Cleansing Flame catches it.</summary>
    public bool CleansingFlame { get; init; } = true;

    /// <summary>Whether it can be marked.</summary>
    public bool Marked { get; init; } = true;

    /// <summary>
    /// Whether a hit on it heals by the weapon effect Leech. The item of the same name is not in the table.
    /// </summary>
    public bool Leech { get; init; } = true;
}
