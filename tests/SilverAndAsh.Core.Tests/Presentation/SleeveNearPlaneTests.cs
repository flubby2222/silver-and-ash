using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #624: in the lower left of the picture a piece of the sleeve was missing - the near plane cut the back end of the
/// cuff open, and through the cut one looked into the tube, whose inside is not drawn. Here both parts of every sleeve,
/// cuff and forearm, in every pose of its weapon: no point of their surface within the picture lies nearer to the eyes
/// than <see cref="WeaponPose.NearPlane"/>. What lies there would be cut off and leave a hole. Picture edges and the
/// margin for bob and sway as in <see cref="WeaponPoseTests"/>; poses as drawn (forearm turned towards the shoulder,
/// shrunk towards the eye).
/// </summary>
public class SleeveNearPlaneTests
{
    private static readonly float[] Trembles = [-0.0012f, 0f, 0.0012f];

    [Theory]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.Whip)]
    public void No_part_of_the_clubs_and_the_whips_sleeve_comes_nearer_than_the_near_plane_within_the_picture(WeaponKind kind)
    {
        // Issue #1379: both are held in the fist of the axe (FistGrip) with the sleeve their entry names and strike by their own
        // tables (ClubStrike, WhipStrike); every pose of the wind-up and of the strikes out of it, with the fist as well.
        var sleeve = WeaponPose.MeleeModel(kind)!.Hand;
        foreach (var windUp in Fractions(4))
        {
            foreach (var (pose, at) in DrawnStrike.Poses(kind, windUp, 100).Concat(DrawnStrike.WindUps(kind, 100)).Select((pose, at) => (pose, at)))
            {
                foreach (var tremble in Trembles)
                {
                    var arm = FistGrip.Hold(pose, tremble);
                    var label = $"{kind}, step {at}, wind-up {windUp}, tremble {tremble}";
                    AssertBeyondTheNearPlane(sleeve, arm.Sleeve, arm.Forearm, label);
                    AssertBeyondTheNearPlane(FistGrip.HandFile, FistGrip.FistInSleeve * arm.Unit, Matrix4x4.Identity, label);
                }
            }
        }
    }

    [Theory]
    [InlineData("blade_hand.glb")]
    public void No_part_of_a_melee_sleeve_comes_nearer_than_the_near_plane_within_the_picture(string file)
    {
        // The swing as WeaponView passes it on: SwingCurve in steps of 1 %, with its overshoot past 1 and its dip below 0.
        var pivot = ForearmPivot(file);
        var kind = WeaponKind.SilverBlade;
        foreach (var swing in Fractions(100).Select(WeaponPose.SwingCurve).Concat(Fractions(20)))
        {
            foreach (var windUp in Fractions(4))
            {
                foreach (var tremble in Trembles)
                {
                    AssertBeyondTheNearPlane(
                        file,
                        WeaponPose.MeleeGrip(kind, swing, windUp, tremble),
                        WeaponPose.BladeForearm(swing, windUp, tremble, pivot),
                        $"swing {swing}, wind-up {windUp}, tremble {tremble}");
                }
            }
        }
    }

    [Fact]
    public void No_part_of_the_axes_sleeve_comes_nearer_than_the_near_plane_within_the_picture()
    {
        // Issue #1541: the axe is held in the fist with a sleeve of its own (FistGrip) and strikes by its own table
        // (AxeStrike), so every pose of the blow that lands and of the one that misses is measured, with the fist as well.
        var pivot = ForearmPivot(FistGrip.SleeveFile);
        foreach (var windUp in Fractions(4))
        {
            foreach (var lands in (bool[])[false, true])
            {
                var strike = DrawnAxe.Begun(windUp, lands);
                foreach (var swing in Fractions(100))
                {
                    strike.Step(swing, windUp);
                    foreach (var tremble in Trembles)
                    {
                        var arm = FistGrip.Hold(strike.Pose, AxeStrike.Rest, tremble, pivot);
                        var label = $"axe, swing {swing}, wind-up {windUp}, tremble {tremble}, lands {lands}";
                        AssertBeyondTheNearPlane(FistGrip.SleeveFile, arm.Sleeve, arm.Forearm, label);
                        AssertBeyondTheNearPlane(FistGrip.HandFile, FistGrip.FistInSleeve * arm.Unit, Matrix4x4.Identity, label);
                    }
                }
            }
        }
    }

    [Fact]
    public void No_part_of_the_pistol_sleeve_comes_nearer_than_the_near_plane_within_the_picture()
    {
        // The reload in steps of 1 %: the hammer click near its end pushes the hand back towards the eyes.
        var pivot = ForearmPivot("pistol_hand.glb");
        foreach (var kick in Fractions(10))
        {
            foreach (var reload in Fractions(100))
            {
                foreach (var weight in Fractions(10))
                {
                    AssertBeyondTheNearPlane(
                        "pistol_hand.glb",
                        WeaponPose.Pistol(kick, reload, weight),
                        WeaponPose.PistolForearm(kick, reload, weight, pivot),
                        $"kick {kick}, reload {reload}, weight {weight}");
                }
            }
        }
    }

    [Fact]
    public void No_part_of_the_pistol_sleeve_comes_nearer_than_the_near_plane_between_two_shots()
    {
        // Issue #1146: the motion between the shots on every tick of the wait, on top of the recoil and while a reload
        // blends it out, as the game draws it (ShotGapMotion.PistolInHand).
        var pivot = ForearmPivot("pistol_hand.glb");
        foreach (var wait in Fractions(ShotGapMotion.PistolTicks))
        {
            foreach (var kick in Fractions(10))
            {
                foreach (var weight in Fractions(4))
                {
                    var drawn = ShotGapMotion.PistolInHand(kick, weight, weight, wait, pivot);
                    AssertBeyondTheNearPlane(
                        "pistol_hand.glb", drawn.Pose, drawn.Forearm, $"wait {wait}, kick {kick}, reload and weight {weight}");
                }
            }
        }
    }

    private static IEnumerable<float> Fractions(int steps) => Enumerable.Range(0, steps + 1).Select(step => step / (float)steps);

    private static Vector3 ForearmPivot(string file) =>
        WeaponPoseTests.Triangles(file).Single(part => part.Name == WeaponPose.Forearm).Pivot;

    // Every triangle of cuff and forearm as drawn, clipped to the picture (widened by the margin) and to what lies in
    // front of the eyes. The piece left is flat, so its nearest point is one of its corners.
    private static void AssertBeyondTheNearPlane(string file, Matrix4x4 pose, Matrix4x4 forearmTurn, string label)
    {
        var shrink = Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye);
        foreach (var (name, pivot, corners, triangles) in WeaponPoseTests.Triangles(file))
        {
            var turn = name == WeaponPose.Forearm ? forearmTurn : Matrix4x4.Identity;
            var frame = turn * Matrix4x4.CreateTranslation(pivot) * pose * shrink;
            var placed = corners.Select(corner => Vector3.Transform(corner, frame)).ToArray();
            for (var first = 0; first < triangles.Length; first += 3)
            {
                Vector3[] piece = [placed[triangles[first]], placed[triangles[first + 1]], placed[triangles[first + 2]]];
                piece = Clip(piece, point => point.Z);
                piece = Clip(piece, point => (point.Z * WeaponPoseTests.HalfHeight) + WeaponPoseTests.EdgeMargin - point.Y);
                piece = Clip(piece, point => (point.Z * WeaponPoseTests.HalfHeight) + WeaponPoseTests.EdgeMargin + point.Y);
                piece = Clip(piece, point => (point.Z * WeaponPoseTests.HalfWidth) + WeaponPoseTests.EdgeMargin - point.X);
                piece = Clip(piece, point => (point.Z * WeaponPoseTests.HalfWidth) + WeaponPoseTests.EdgeMargin + point.X);
                foreach (var point in piece)
                {
                    Assert.True(
                        point.Z > WeaponPose.NearPlane,
                        $"{file}, {name}, {label}: a point within the picture lies {point.Z:0.0000} m ahead of the eyes, " +
                        $"nearer than the near plane ({WeaponPose.NearPlane} m) - cut open there: {point}.");
                }
            }
        }
    }

    // Keeps the part of a convex polygon where inside(point) >= 0 (Sutherland-Hodgman); inside must be linear.
    private static Vector3[] Clip(Vector3[] polygon, Func<Vector3, float> inside)
    {
        // Wholly inside, as most are: the same polygon, without building a list (issue #1620).
        if (Array.TrueForAll(polygon, point => inside(point) >= 0f))
        {
            return polygon;
        }

        var kept = new List<Vector3>();
        for (var i = 0; i < polygon.Length; i++)
        {
            var from = polygon[i];
            var to = polygon[(i + 1) % polygon.Length];
            var (a, b) = (inside(from), inside(to));
            if (a >= 0f)
            {
                kept.Add(from);
            }

            if (a * b < 0f)
            {
                kept.Add(Vector3.Lerp(from, to, a / (a - b)));
            }
        }

        return [.. kept];
    }
}
