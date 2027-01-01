// Written by tools/well-poses.cs - do not edit by hand, run the tool.
using System.Collections.Frozen;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

public static partial class WellPoses
{
    private static readonly FrozenDictionary<Equipment, WellPose> Table =
        new Dictionary<Equipment, WellPose>
        {
            [Equipment.Of(WeaponKind.SilverBlade)] = new(2, 0, 0),
            [Equipment.Of(WeaponKind.Pistol)] = new(0, 0, 0),
            [Equipment.Of(WeaponKind.Club)] = new(3, 1, 2),
            [Equipment.Of(WeaponKind.Rifle)] = new(2, 0, 0),
            [Equipment.Of(WeaponKind.Blunderbuss)] = new(0, 0, 0),
            [Equipment.Of(WeaponKind.HuntersAxe)] = new(3, 0, 1),
            [Equipment.Of(WeaponKind.Whip)] = new(1, -4, 2),
            [Equipment.Of(WeaponKind.StakeCrossbow)] = new(6, -1, 15),
            [Equipment.Of(WeaponKind.ThrowingKnives)] = new(-1, 2, 15),
            [Equipment.Of(ItemKind.HuntersBoots)] = new(-7, -6, 16),
            [Equipment.Of(ItemKind.IronFlask)] = new(0, 0, 0),
            [Equipment.Of(ItemKind.SilverRosary)] = new(0, 0, 0),
            [Equipment.Of(ItemKind.QuickdrawHolster)] = new(0, 0, 0),
            [Equipment.Of(ItemKind.BladeParry)] = new(-1, 0, 2),
            [Equipment.Of(ItemKind.HuntersEye)] = new(0, 0, 0),
            [Equipment.Of(ItemKind.Leech)] = new(0, 0, 0),
            [Equipment.Of(ItemKind.AshenHeart)] = new(0, 1, 2),
            [Equipment.Of(ItemKind.RedThread)] = new(0, 0, 0),
        }.ToFrozenDictionary();
}
