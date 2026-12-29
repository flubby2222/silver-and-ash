using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The handle and the pommel of the club, the axe and the whip stay inside the closed cuff (issue #637); those of the blade lie free in the
/// fist (issue #1583). The cuff hangs unturned on
/// the grip (pivot 0, as WeaponView draws it), so whatever lies inside it is hidden in every pose. Before, the pommel
/// reached past the end of the cuff, which is offset to the side; at rest the forearm still hid it, but in the full swing
/// the forearm turns towards the shoulder and a silver (or wooden) knob stood at the lower left of the picture.
/// Checked on the checked-in models.
/// </summary>
public class MeleeHandleInCuffTests
{
    [Fact]
    public void Grip_and_pommel_of_the_blade_lie_free_in_the_fist_and_nowhere_in_the_cuff()
    {
        // Issue #1583: the forearm comes from the side, so the accepted hand shows grip and pommel. The whole blade (without the hand)
        // says which corners of the model in the fist are the weapon.
        var files = WeaponPose.MeleeModel(WeaponKind.SilverBlade)!;
        var held = WeaponPoseTests.Triangles(files.Weapon).Single(part => part.Name == files.Parts[0].Name).Corners;
        var whole = WeaponPoseTests.Triangles("blade_whole.glb").SelectMany(part => part.Corners.Select(corner => corner + part.Pivot)).Distinct().ToList();
        var cuff = CuffTriangles(files.Hand);

        Assert.True(whole.Min(corner => corner.Z) < -0.09f, "The blade has no pommel.");
        Assert.All(whole, corner => Assert.True(held.Any(other => Vector3.Distance(corner, other) < 0.0002f), $"The blade in the fist lacks the corner {corner}."));
        Assert.All(whole, corner => Assert.False(ClubBendTests.Inside(corner, cuff), $"The corner {corner} of the blade is in the cuff."));
    }

    [Theory]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.HuntersAxe)]
    [InlineData(WeaponKind.Whip)]
    public void Every_corner_of_the_weapon_behind_the_cuffs_mouth_lies_inside_the_cuff(WeaponKind kind)
    {
        var files = WeaponPose.MeleeModel(kind)!;
        var weapon = WeaponPoseTests.Triangles(files.Weapon).Single(part => part.Name == files.Parts[0].Name);
        var cuff = CuffTriangles(files.Hand);
        var mouth = MouthZ(cuff);

        // As drawn: the weapon scaled around the grip by its entry's Scale (the axe, the whip), the cuff unscaled.
        var behind = weapon.Corners.Select(corner => corner * files.Scale).Where(corner => corner.Z < mouth).Distinct().ToList();
        var outside = behind.Where(corner => !ClubBendTests.Inside(corner, cuff)).ToList();

        // The handle really reaches behind the mouth (the check has something to check).
        Assert.True(behind.Count > 8, $"{files.Weapon}: only {behind.Count} corners behind the cuff's mouth at z {mouth:0.0000}.");
        Assert.True(outside.Count == 0, $"{files.Weapon}: {outside.Count} corners behind the cuff's mouth stick out of the cuff: {string.Join(", ", outside)} (file space).");
    }

    // The cuff's triangles in file space, around its pivot as drawn.
    private static Vector3[][] CuffTriangles(string handFile)
    {
        var (_, pivot, corners, triangles) = WeaponPoseTests.Triangles(handFile).Single(part => part.Name == WeaponPose.Cuff);
        return Enumerable.Range(0, triangles.Length / 3)
            .Select(first => new[]
            {
                corners[triangles[3 * first]] + pivot,
                corners[triangles[(3 * first) + 1]] + pivot,
                corners[triangles[(3 * first) + 2]] + pivot,
            })
            .ToArray();
    }

    // The cuff's mouth: its front ring (the lowest corner of its front centimetre), where the weapon comes out.
    private static float MouthZ(Vector3[][] cuff)
    {
        var corners = cuff.SelectMany(triangle => triangle).ToArray();
        var front = corners.Max(corner => corner.Z);
        return corners.Where(corner => corner.Z > front - 0.01f).Min(corner => corner.Z);
    }
}
