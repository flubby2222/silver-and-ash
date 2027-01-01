using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core;

/// <summary>
/// How wide the shots of the players are, weapon by weapon (issue #1028; provisional). What an exact line hits stays as it is:
/// the width only adds enemies the line just misses, and those are never a head or weak spot hit.
/// </summary>
public sealed record ShotWidthsBalance
{
    /// <summary>The pistol's bullet.</summary>
    public ShotWidthBalance Pistol { get; init; } = new() { Enemies = 0.02f };

    /// <summary>The rifle's bullet.</summary>
    public ShotWidthBalance Rifle { get; init; } = new() { Enemies = 0.02f };

    /// <summary>Each pellet of the blunderbuss: none, its cone is wide enough.</summary>
    public ShotWidthBalance Blunderbuss { get; init; } = new();

    /// <summary>The stake.</summary>
    public ShotWidthBalance StakeCrossbow { get; init; } = new() { Enemies = 0.05f };

    /// <summary>A throwing knife.</summary>
    public ShotWidthBalance ThrowingKnives { get; init; } = new() { Enemies = 0.05f };

    /// <summary>The width of a shot of ranged weapon <paramref name="kind"/>.</summary>
    public ShotWidthBalance Of(WeaponKind kind) => kind switch
    {
        WeaponKind.Rifle => Rifle,
        WeaponKind.Blunderbuss => Blunderbuss,
        WeaponKind.StakeCrossbow => StakeCrossbow,
        WeaponKind.ThrowingKnives => ThrowingKnives,
        _ => Pistol,
    };
}

/// <summary>The two radii of a shot in metres (issue #1028). 0 = a line without width.</summary>
public sealed record ShotWidthBalance
{
    /// <summary>It hits an enemy its line passes this close.</summary>
    public float Enemies { get; init; }

    /// <summary>It ends in stone its line passes this close: never more than <see cref="Enemies"/>.</summary>
    public float World { get; init; }
}
