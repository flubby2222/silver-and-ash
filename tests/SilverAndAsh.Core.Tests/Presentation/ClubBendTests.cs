using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The bend at the grip (issue #417), since issue #1379 only the reference hold of the whip's lash; and the club as it is drawn
/// now, one rigid piece with the fist: reach, near plane and piercing through its real strikes (<see cref="PlayedStrikes"/>).
/// </summary>
public class ClubBendTests
{
    private const float Tolerance = 0.0001f;

    [Fact]
    public void At_rest_the_club_is_bent_35_degrees_up_and_10_outward()
    {
        Assert.Equal((35f, 10f), WeaponPose.ClubBendDegrees(swing: 0f, windUp: 0f));
    }

    [Fact]
    public void At_the_height_of_a_swing_where_it_hits_the_club_is_straight()
    {
        var (pitch, outward) = WeaponPose.ClubBendDegrees(swing: 1f, windUp: 0f);

        Assert.Equal(0f, pitch, Tolerance);
        Assert.Equal(0f, outward, Tolerance);
        foreach (var point in ClubCorners)
        {
            Assert.True(Vector3.Distance(point, Vector3.Transform(point, WeaponPose.ClubBend(1f, 0f))) < Tolerance);
        }
    }

    [Fact]
    public void Fully_wound_up_the_club_is_bent_20_degrees_up_and_10_inward()
    {
        var (pitch, outward) = WeaponPose.ClubBendDegrees(swing: 0f, windUp: 1f);

        Assert.Equal(20f, pitch, Tolerance);
        Assert.Equal(-10f, outward, Tolerance);
    }

    [Fact]
    public void At_rest_the_bent_club_raises_its_head_and_turns_it_outward_to_the_left()
    {
        var head = new Vector3(0f, 0f, 0.24f);

        // Since issue #1379 only the reference hold of the whip's lash bends like this; the club sits rigid in the fist.
        var rest = WeaponPose.MeleeGrip(WeaponKind.Whip, 0f, 0f, 0f);
        var pivot = WeaponPose.ClubBendPivot;
        var pitchOnly = Matrix4x4.CreateTranslation(-pivot) * Matrix4x4.CreateRotationX(-35f * MathF.PI / 180f) * Matrix4x4.CreateTranslation(pivot);
        var straight = Vector3.Transform(head, rest);
        var raised = Vector3.Transform(head, pitchOnly * rest);
        var bent = Vector3.Transform(head, WeaponPose.ClubBend(0f, 0f) * rest);

        // Camera space: +x right, +y up. The pose rolls the club, so the turn outward is measured against the raise alone.
        Assert.True(raised.Y > straight.Y + 0.05f, $"The head should be raised: {straight} -> {raised}.");
        Assert.True(bent.X < raised.X - 0.01f, $"The head should turn outward, to the left: {raised} -> {bent}.");
    }

    [Fact]
    public void Only_the_reference_of_the_whips_lash_bends_the_blade_the_axe_and_the_club_do_not()
    {
        Assert.Equal(Matrix4x4.Identity, WeaponPose.MeleeBend(WeaponKind.SilverBlade, 0.3f, 0.5f));
        Assert.Equal(Matrix4x4.CreateScale(WhipPose.Scale) * WeaponPose.ClubBend(0.3f, 0.5f), WeaponPose.MeleeBend(WeaponKind.Whip, 0.3f, 0.5f));

        // Issue #1541 (the axe) and #1379 (the club): no longer bent in the cuff, but one rigid piece with the fist (FistGrip).
        foreach (var kind in (WeaponKind[])[WeaponKind.HuntersAxe, WeaponKind.Club])
        {
            Assert.Equal(Matrix4x4.Identity, WeaponPose.MeleeBend(kind, 0.3f, 0.5f));
            Assert.NotNull(WeaponPose.MeleeModel(kind)!.FistTurnDegrees);
        }
    }

    [Fact]
    public void The_club_bends_around_a_point_on_its_handle_inside_the_cuff()
    {
        // The handle runs along the z axis from its end to the grip; the pivot lies on it, behind the cuff's mouth.
        Assert.Equal(0f, WeaponPose.ClubBendPivot.X);
        Assert.Equal(0f, WeaponPose.ClubBendPivot.Y);
        Assert.InRange(WeaponPose.ClubBendPivot.Z, ClubCorners.Min(corner => corner.Z), CuffMouth);
        Assert.True(Inside(WeaponPose.ClubBendPivot, Cuff), "The pivot should lie inside the cuff.");
    }

    // The hunter's axe is no longer bent in the club's cuff (issue #1541): its reach and near plane are checked as it is drawn, in
    // the fist through its own strike (AxeInFistTests.Everything_drawn_of_the_axe_the_fist_and_the_sleeve_stays_within_reach...).
    // The club likewise since issue #1379: as it is drawn, through its own strikes in the real flow of play (PlayedStrikes).
    [Theory]
    [InlineData(WeaponKind.Club)]
    public void Everything_drawn_of_the_weapon_stays_within_reach_of_the_eyes(WeaponKind kind)
    {
        var drawn = new DrawnHands();
        foreach (var (hands, name) in PlayedStrikes.All(kind, framesPerTick: 4))
        {
            var farthest = drawn.Melee(hands).Weapon;
            Assert.True(farthest <= WeaponPose.Reach, $"{name}: a corner of the weapon or the fist lies {farthest:0.0000} m from the eyes.");
        }
    }

    [Fact]
    public void Everything_drawn_of_the_club_sleeve_stays_within_reach_of_the_eyes()
    {
        var drawn = new DrawnHands();
        foreach (var (hands, name) in PlayedStrikes.All(WeaponKind.Club, framesPerTick: 4))
        {
            var farthest = drawn.Melee(hands).Sleeve;
            Assert.True(farthest <= WeaponPose.Reach, $"{name}: a corner of the sleeve lies {farthest:0.0000} m from the eyes.");
        }
    }

    [Theory]
    [InlineData(WeaponKind.Club)]
    public void The_near_plane_cuts_the_weapon_open_nowhere_within_the_picture(WeaponKind kind)
    {
        // The end of the handle may come closer than the near plane, but only beside the picture, where nobody sees the
        // cut (as for the sleeves in WeaponPoseTests).
        var drawn = new DrawnHands();
        foreach (var (hands, name) in PlayedStrikes.All(kind))
        {
            drawn.Melee(hands);
            Assert.All(drawn.Held, part => PlayedStrikes.AssertNotCutOpenWithinThePicture(part, name));
            PlayedStrikes.AssertNotCutOpenWithinThePicture(drawn.Fist, $"{name}, fist");
        }
    }

    [Fact]
    public void Between_the_hit_and_the_full_wind_up_the_bend_changes_linearly()
    {
        Assert.Equal(17.5f, WeaponPose.ClubBendDegrees(swing: 0.5f, windUp: 0f).Pitch, Tolerance);
        Assert.Equal(5f, WeaponPose.ClubBendDegrees(swing: 0.5f, windUp: 0f).Outward, Tolerance);
        Assert.Equal(27.5f, WeaponPose.ClubBendDegrees(swing: 0f, windUp: 0.5f).Pitch, Tolerance);
        Assert.Equal(0f, WeaponPose.ClubBendDegrees(swing: 0f, windUp: 0.5f).Outward, Tolerance);

        // Swing and wind-up together: the swing scales the whole bend, so halfway out the half wound-up bend (27.5 / 0)
        // is halved.
        Assert.Equal(13.75f, WeaponPose.ClubBendDegrees(swing: 0.5f, windUp: 0.5f).Pitch, Tolerance);
        Assert.Equal(0f, WeaponPose.ClubBendDegrees(swing: 0.5f, windUp: 0.5f).Outward, Tolerance);
    }

    [Theory]
    [InlineData(60f)]
    [InlineData(144f)]
    public void A_released_charged_swing_hits_with_the_bend_gone(float framesPerSecond)
    {
        // Fully charged, then released - the swing starts at 0 and runs up in SwingSeconds, while the wind-up only eases off
        // towards 0 and is still far from it when the swing is at its height. Since issue #1379 it is the reference hold of the
        // whip's lash that bends; whether the club's handle stays out of the sleeve is measured in the next test, as drawn.
        var frameSeconds = 1f / framesPerSecond;
        var lowest = Enumerable.Range(0, 101).Min(step => WeaponPose.SwingCurve(step / 100f));
        var swing = 0f;
        var windUp = 1f;
        var hitWindUps = new List<float>();
        while (swing < 1f)
        {
            swing = MathF.Min(1f, swing + (frameSeconds / WeaponPose.SwingSeconds(WeaponKind.Club, Balance.Default.Club.Cooldown)));
            windUp = WeaponPose.WindUpStep(windUp, 0f, frameSeconds);
            var t = WeaponPose.SwingCurve(swing);
            var (pitch, outward) = WeaponPose.ClubBendDegrees(t, windUp);
            var name = $"{framesPerSecond} fps, swing {t:0.000}, wind-up {windUp:0.00}";

            // Never bent back past straight, not even in the overshoot (issue #637: before, about 2 degrees were allowed).
            Assert.True(pitch >= -Tolerance, $"{name}: bent back to {pitch:0.000} degrees.");
            Assert.True(MathF.Abs(outward) <= WeaponPose.ClubBendRestOutwardDegrees * (1f - lowest) + Tolerance, $"{name}: turned {outward:0.0} degrees.");

            if (t >= 1f)
            {
                hitWindUps.Add(windUp);
            }
        }

        // The hit itself: at swing 1 the club is straight, whatever is left of the wind-up.
        Assert.NotEmpty(hitWindUps);
        Assert.Contains(hitWindUps, value => value > 0.1f);
        foreach (var left in hitWindUps.Append(1f))
        {
            var (pitch, outward) = WeaponPose.ClubBendDegrees(1f, left);
            Assert.Equal(0f, pitch, Tolerance);
            Assert.Equal(0f, outward, Tolerance);
        }
    }

    [Fact]
    public void The_club_never_pierces_the_sleeve()
    {
        // Rule W7 of the art bible, stricter than the check of the bent club before issue #1379 (which allowed the knob the
        // straight club showed): in the fist no triangle of the club meets one of the cuff or the forearm, in any frame.
        var drawn = new DrawnHands();
        foreach (var (hands, name) in PlayedStrikes.All(WeaponKind.Club, framesPerTick: 2))
        {
            drawn.Melee(hands);
            var club = drawn.Held.Single();
            Assert.True(PiercingPairs(club, drawn.Arm.Cuff) == 0, $"{name}: the club pierces the cuff.");
            Assert.True(PiercingPairs(club, drawn.Arm.Forearm) == 0, $"{name}: the club pierces the forearm.");
        }
    }

    // How many pairs of triangles (three corners each) of the two meshes cut each other: an edge of one passes through the other.
    internal static int PiercingPairs(IReadOnlyList<Vector3> one, IReadOnlyList<Vector3> other)
    {
        if (one.Count == 0 || other.Count == 0)
        {
            return 0;
        }

        var (least, most) = (other.Aggregate(Vector3.Min), other.Aggregate(Vector3.Max));
        var near = Triples(one).Where(triangle => Overlap(triangle, least, most)).ToList();
        var others = near.Count == 0 ? [] : Triples(other).ToList();
        return near.Sum(a => others.Count(b =>
            Overlap(a, Vector3.Min(b[0], Vector3.Min(b[1], b[2])), Vector3.Max(b[0], Vector3.Max(b[1], b[2]))) && (EdgeThrough(a, b) || EdgeThrough(b, a))));

        static IEnumerable<Vector3[]> Triples(IReadOnlyList<Vector3> corners) =>
            Enumerable.Range(0, corners.Count / 3).Select(at => new[] { corners[3 * at], corners[(3 * at) + 1], corners[(3 * at) + 2] });

        static bool Overlap(Vector3[] triangle, Vector3 least, Vector3 most)
        {
            var low = Vector3.Min(triangle[0], Vector3.Min(triangle[1], triangle[2]));
            var high = Vector3.Max(triangle[0], Vector3.Max(triangle[1], triangle[2]));
            return low.X <= most.X && low.Y <= most.Y && low.Z <= most.Z && high.X >= least.X && high.Y >= least.Y && high.Z >= least.Z;
        }

        static bool EdgeThrough(Vector3[] edges, Vector3[] triangle) =>
            Enumerable.Range(0, 3).Any(at => Hit(edges[at], edges[(at + 1) % 3] - edges[at], triangle) is >= 0f and <= 1f);
    }

    private static readonly Vector3[] ClubCorners =
        WeaponPoseTests.Triangles("club.glb").Single(part => part.Name == WeaponPose.Club).Corners;

    // The cuff's triangles (it hangs on the grip unturned, its pivot at 0).
    private static readonly Vector3[][] Cuff = Triangles(WeaponPose.Cuff, Matrix4x4.Identity).ToArray();

    // The cuff's mouth: its front ring (the lowest corner of its front centimetre), where the club comes out.
    private static readonly float CuffMouth = CuffMouthZ();

    private static float CuffMouthZ()
    {
        var corners = Cuff.SelectMany(triangle => triangle).ToArray();
        var front = corners.Max(corner => corner.Z);
        return corners.Where(corner => corner.Z > front - 0.01f).Min(corner => corner.Z);
    }

    private static IEnumerable<Vector3[]> Triangles(string part, Matrix4x4 turn)
    {
        var (_, pivot, corners, triangles) = WeaponPoseTests.Triangles("club_hand.glb").Single(found => found.Name == part);
        var frame = turn * Matrix4x4.CreateTranslation(pivot);
        for (var first = 0; first < triangles.Length; first += 3)
        {
            yield return
            [
                Vector3.Transform(corners[triangles[first]], frame),
                Vector3.Transform(corners[triangles[first + 1]], frame),
                Vector3.Transform(corners[triangles[first + 2]], frame),
            ];
        }
    }

    // Inside a closed mesh: rays in several directions cross it an odd number of times (a majority, so that a ray
    // grazing an edge does not decide).
    internal static bool Inside(Vector3 point, Vector3[][] mesh)
    {
        Vector3[] directions = [new(0.31f, 0.17f, 0.93f), new(0.93f, 0.31f, 0.17f), new(-0.17f, 0.93f, 0.31f), new(-0.6f, -0.5f, 0.62f), new(0.2f, -0.95f, -0.2f)];
        var odd = directions.Count(direction => mesh.Count(triangle => Hit(point, direction, triangle) is > 0f) % 2 == 1);
        return odd > directions.Length / 2;
    }

    // Where the ray from `origin` along `direction` meets the triangle, in lengths of `direction` (Moeller-Trumbore).
    internal static float? Hit(Vector3 origin, Vector3 direction, Vector3[] triangle)
    {
        var ab = triangle[1] - triangle[0];
        var ac = triangle[2] - triangle[0];
        var p = Vector3.Cross(direction, ac);
        var determinant = Vector3.Dot(ab, p);
        if (MathF.Abs(determinant) < 1e-12f)
        {
            return null;
        }

        var toOrigin = origin - triangle[0];
        var u = Vector3.Dot(toOrigin, p) / determinant;
        var q = Vector3.Cross(toOrigin, ab);
        var v = Vector3.Dot(direction, q) / determinant;
        if (u < 0f || v < 0f || u + v > 1f)
        {
            return null;
        }

        return Vector3.Dot(ac, q) / determinant;
    }
}
