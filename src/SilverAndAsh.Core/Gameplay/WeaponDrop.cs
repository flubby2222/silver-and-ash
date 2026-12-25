using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// A weapon lying in the level - left there by a swap (issue #1576), from a chest or Gorm (#318), or
/// put there by the showroom. A player takes it up again with F (#317); it keeps its magazine and what was left of its
/// wait, which does not run down on the floor (issue #1146).
/// </summary>
public sealed class WeaponDrop : EquipmentDrop
{
    /// <summary>Creates <paramref name="kind"/> lying at <paramref name="position"/> (the bottom of its body; it falls from there); a ranged one as <paramref name="ranged"/>, with its magazine, a melee one with its <paramref name="wait"/>.</summary>
    public WeaponDrop(int id, WeaponKind kind, Vector3 position, RangedWeapon? ranged = null, Cooldown? wait = null)
        : base(id, position)
    {
        if (ranged is not null && ranged.Kind != kind)
        {
            throw new ArgumentException($"The weapon {ranged.Kind} is no {kind}.", nameof(ranged));
        }

        Piece = Equipment.Of(kind);
        Ranged = ranged;
        Wait = wait;
        Kind = kind;
    }

    public WeaponKind Kind { get; }

    /// <summary>A ranged weapon as it was dropped, with its magazine (null for a melee weapon or a new one).</summary>
    public RangedWeapon? Ranged { get; }

    /// <summary>What was left of the wait of a melee weapon when it was laid down (null for a ranged or a new one).</summary>
    public Cooldown? Wait { get; }

    /// <summary>Its name, hand and tier.</summary>
    public WeaponInfo Info => Weapons.Info(Kind);

    public override Equipment Piece { get; }
}
