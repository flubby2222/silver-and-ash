using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using Xunit.Abstractions;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1097: the hunter's axe is turned and raised at rest (<see cref="WeaponPose.RestTurn"/>); its sleeve turns with it
/// (<see cref="WeaponPose.MeleeSleeve"/>, <see cref="MeleeModelFiles.SleeveFollowsBend"/>), so the cuff's mouth stays at the
/// end of the haft - the axe's grip, the origin of its file - at rest and through the whole swing. The axe itself is drawn
/// as before. The other melee weapons keep their sleeve on the grip. Checked on the checked-in models, with the swing
/// values the game passes on (<see cref="WeaponPose.SwingCurve"/>).
/// </summary>
public class AxeSleeveFollowsTests(ITestOutputHelper output)
{
    // How far the middle of the cuff's mouth may lie from the axe's grip as drawn (metres; issue #1097, provisional).
    private const float MaxMouthToGrip = 0.020f;

    [Fact]
    public void The_cuffs_mouth_stays_at_the_axes_grip_at_rest_half_way_and_at_the_height_of_the_swing()
    {
        var mouth = MouthMiddle(WeaponPose.MeleeModel(WeaponKind.HuntersAxe)!.Hand);
        foreach (var swing in (float[])[0f, 0.5f, 1f])
        {
            var gap = MouthToGrip(mouth, swing, 0f, 0f);
            output.WriteLine($"swing {swing:0.0}: mouth to grip {gap * 1000f:0.0} mm");
            Assert.True(gap <= MaxMouthToGrip, $"swing {swing}: the cuff's mouth lies {gap * 1000f:0.0} mm from the axe's grip.");
        }
    }

    [Fact]
    public void Through_every_swing_and_wind_up_the_game_draws_the_cuffs_mouth_stays_at_the_axes_grip()
    {
        // The swing as WeaponView passes it on: SwingCurve in steps of 1 %, with its overshoot past 1 and its dip below 0.
        var mouth = MouthMiddle(WeaponPose.MeleeModel(WeaponKind.HuntersAxe)!.Hand);
        var worst = 0f;
        foreach (var swing in Fractions(100).Select(WeaponPose.SwingCurve))
        {
            foreach (var windUp in Fractions(4))
            {
                foreach (var tremble in (float[])[-0.0012f, 0f, 0.0012f])
                {
                    var gap = MouthToGrip(mouth, swing, windUp, tremble);
                    worst = MathF.Max(worst, gap);
                    Assert.True(gap <= MaxMouthToGrip, $"swing {swing}, wind-up {windUp}, tremble {tremble}: the cuff's mouth lies {gap * 1000f:0.0} mm from the axe's grip.");
                }
            }
        }

        output.WriteLine($"farthest: {worst * 1000f:0.0} mm");
    }

    [Fact]
    public void The_haft_leaves_the_cuff_along_its_axis_in_every_pose_of_the_swing()
    {
        // The cuff turns with the axe's bend and rest turn, so the haft (the file's z axis, scaled around the grip) runs
        // along the cuff's axis instead of out of its side.
        foreach (var swing in Fractions(100).Select(WeaponPose.SwingCurve))
        {
            var haft = Vector3.TransformNormal(Vector3.UnitZ, WeaponPose.MeleeBend(WeaponKind.HuntersAxe, swing, 0f) * WeaponPose.MeleeGrip(WeaponKind.HuntersAxe, swing, 0f, 0f));
            var cuff = Vector3.TransformNormal(Vector3.UnitZ, WeaponPose.MeleeSleeve(WeaponKind.HuntersAxe, swing, 0f, 0f));
            Assert.True(Degrees(haft, cuff) < 0.1f, $"swing {swing}: the haft leaves the cuff {Degrees(haft, cuff):0.00} degrees off its axis.");
        }
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.Whip)]
    public void The_sleeve_of_the_other_melee_weapons_stays_on_the_grip(WeaponKind kind)
    {
        foreach (var swing in Fractions(10).Select(WeaponPose.SwingCurve))
        {
            foreach (var windUp in Fractions(4))
            {
                Assert.Equal(WeaponPose.MeleeGrip(kind, swing, windUp, 0.001f), WeaponPose.MeleeSleeve(kind, swing, windUp, 0.001f));
            }
        }
    }

    [Fact]
    public void At_the_height_of_the_swing_the_axes_sleeve_is_where_it_was_on_the_grip()
    {
        // The bend and the rest turn have faded out: the sleeve is on the grip, as before issue #1097.
        var onGrip = WeaponPose.MeleeGrip(WeaponKind.HuntersAxe, 1f, 0f, 0f);
        var sleeve = WeaponPose.MeleeSleeve(WeaponKind.HuntersAxe, 1f, 0f, 0f);
        foreach (var corner in (Vector3[])[Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ])
        {
            Assert.True(Vector3.Distance(Vector3.Transform(corner, onGrip), Vector3.Transform(corner, sleeve)) < 1e-5f, $"{corner}: the sleeve is off the grip.");
        }
    }

    private static IEnumerable<float> Fractions(int steps) => Enumerable.Range(0, steps + 1).Select(step => step / (float)steps);

    // The cuff's mouth as drawn: the middle of the corners of its front ring (the front 1 cm, as in MeleeHandleInCuffTests).
    private static Vector3 MouthMiddle(string handFile)
    {
        var (_, pivot, corners, _) = WeaponPoseTests.Triangles(handFile).Single(part => part.Name == WeaponPose.Cuff);
        var placed = corners.Select(corner => corner + pivot).Distinct().ToArray();
        var front = placed.Max(corner => corner.Z);
        var ring = placed.Where(corner => corner.Z > front - 0.01f).ToArray();
        return ring.Aggregate(Vector3.Zero, (sum, corner) => sum + corner) / ring.Length;
    }

    // From the cuff's mouth (on the sleeve) to the axe's grip (the file's origin on the drawn axe), camera space.
    private static float MouthToGrip(Vector3 mouth, float swing, float windUp, float tremble)
    {
        var axe = WeaponPose.MeleeBend(WeaponKind.HuntersAxe, swing, windUp) * WeaponPose.MeleeGrip(WeaponKind.HuntersAxe, swing, windUp, tremble);
        var sleeve = WeaponPose.MeleeSleeve(WeaponKind.HuntersAxe, swing, windUp, tremble);
        return Vector3.Distance(Vector3.Transform(mouth, sleeve), Vector3.Transform(Vector3.Zero, axe));
    }

    private static float Degrees(Vector3 a, Vector3 b) =>
        MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(a), Vector3.Normalize(b)), -1f, 1f)) * 180f / MathF.PI;
}
