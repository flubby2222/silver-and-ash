namespace SilverAndAsh.Core.Gameplay;

/// <summary>What a <see cref="Projectile"/> is - they all fly and hit alike, but do not look alike.</summary>
public enum ProjectileKind
{
    /// <summary>A bat's spat blood bolt.</summary>
    BloodBolt,

    /// <summary>The bolt of a crossbow skeleton (issue #334).</summary>
    CrossbowBolt,
}
