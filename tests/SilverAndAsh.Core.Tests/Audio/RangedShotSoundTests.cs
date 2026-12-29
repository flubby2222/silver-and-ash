using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>Issue #1565: no ranged weapon shoots silently - the rifle and the blunderbuss did until 0.14.0.</summary>
public class RangedShotSoundTests
{
    [Fact]
    public void Every_ranged_weapon_has_a_shot_sound_of_its_own_with_a_file()
    {
        var ranged = Enum.GetValues<WeaponKind>().Where(weapon => Weapons.Info(weapon).Hand == WeaponHand.Ranged).ToList();
        var kinds = ranged.Select(weapon => SoundBoard.KindFor(new ShotFired(0, Vector3.Zero, Vector3.UnitZ, Weapon: weapon))).ToList();

        Assert.NotEmpty(ranged);
        Assert.All(kinds, kind => Assert.NotEmpty(SoundPack.Default.Variants(Assert.NotNull(kind))));
        Assert.Equal(ranged.Count, kinds.Distinct().Count());
    }
}
