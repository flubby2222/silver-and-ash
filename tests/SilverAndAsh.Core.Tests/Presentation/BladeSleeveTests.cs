using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The arm behind the thrusting silver blade (issue #1661): the hand turns in the cuff, the sleeve has a pose of its own
/// (<see cref="HandsMotion.ThrustSleeve"/>). In every tick of a quick, a partly and a fully drawn thrust nothing of hand or blade may
/// come through the sleeve, the end of the wrist stays hidden, the wrist bends no farther than a wrist does and nothing jumps.
/// Every run is the game's: a world, its events, its hands, one frame per tick.
/// </summary>
public class BladeSleeveTests
{
    // How far the wrist may bend between hand and forearm (degrees): a wrist gives about 70 to either side.
    private const float MostBend = 65f;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    // In the space of blade_fist.glb: the wrist, and the way from the elbow side of it into the hand.
    private static readonly Vector3 Wrist = new(-0.052f, 0.043f, -0.084f);

    private static readonly Vector3 IntoHand = Vector3.Normalize(new Vector3(0.6912f, -0.0995f, 0.7158f));

    // In the space of the sleeve's file: the way along the arm, elbow to hand.
    private static readonly Vector3 Along = Vector3.Normalize(new Vector3(0.6912109f, -0.0995037f, 0.7157699f));

    private static readonly Vector3[] Hand = Corners(WeaponPose.MeleeModel(WeaponKind.SilverBlade)!.Weapon);
    private static readonly Vector3[] Sleeve = Corners(WeaponPose.MeleeModel(WeaponKind.SilverBlade)!.Hand);

    // The flat end of the hand's wrist, open to the arm: only the sleeve hides it.
    private static readonly Vector3[] Stump =
    [
        .. Hand.Chunk(3)
            .Where(corners => corners.All(corner => Vector3.Dot(corner - Wrist, IntoHand) < -0.02f)
                && MathF.Abs(Vector3.Dot(Vector3.Normalize(Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0])), IntoHand)) > 0.9f)
            .SelectMany(corners => corners)
            .Distinct(),
    ];

    public static TheoryData<string> Thrusts => ["tapped", "half", "three quarters", "full"];

    private static Vector3[] Corners(string file) =>
        [.. WeaponPoseTests.Triangles(file).SelectMany(part => part.Triangles.Select(index => part.Corners[index] + part.Pivot))];

    // Hand and sleeve as drawn after every tick, without the shrinking to the eyes (it leaves the picture and every cut as they are).
    private static List<(Matrix4x4 Hand, Matrix4x4 Sleeve, bool Swinging)> Play(string thrust)
    {
        var world = new PhotoStudio(Templates, Balance.Default).Arena('D', 10);
        var full = world.Player.MeleeCharge.FullTicks;
        var held = thrust switch
        {
            "tapped" => 1,
            "half" => full / 2,
            "three quarters" => full * 3 / 4,
            _ => full + 5,
        };
        var hands = new HandsMotion(world.Player.Id);
        var run = new List<(Matrix4x4, Matrix4x4, bool)>();
        for (var tick = 0; tick < held + 40; tick++)
        {
            world.Tick(PlayerInput.None with { Melee = tick >= 2 && tick < 2 + held });
            foreach (var gameEvent in world.Events)
            {
                hands.OnEvent(gameEvent);
            }

            hands.Step(SimulationClock.SecondsPerTick, world.Player);
            run.Add((hands.Thrust, hands.ThrustSleeve, hands.Swing < 1f));
        }

        Assert.Contains(run, sample => sample.Item3);
        Assert.False(run[^1].Item3);
        return run;
    }

    private static Vector3[] Placed(Vector3[] corners, Matrix4x4 pose) => [.. corners.Select(corner => Vector3.Transform(corner, pose))];

    [Theory]
    [MemberData(nameof(Thrusts))]
    public void Nothing_comes_through_the_sleeve_in_any_tick(string thrust)
    {
        var run = Play(thrust);
        for (var tick = 0; tick < run.Count; tick++)
        {
            var cuts = Cuts(Placed(Sleeve, run[tick].Sleeve), Placed(Hand, run[tick].Hand));
            Assert.True(cuts == 0, $"{thrust}, tick {tick}: {cuts} edges of hand or blade and sleeve cross.");
        }
    }

    [Theory]
    [MemberData(nameof(Thrusts))]
    public void The_end_of_the_wrist_stays_hidden_in_every_tick(string thrust)
    {
        Assert.NotEmpty(Stump);
        var run = Play(thrust);
        for (var tick = 0; tick < run.Count; tick++)
        {
            Vector3[] all = [.. Placed(Sleeve, run[tick].Sleeve), .. Placed(Hand, run[tick].Hand)];
            var open = Placed(Stump, run[tick].Hand).Count(point => InPicture(point) && !Hidden(point, all));
            Assert.True(open == 0, $"{thrust}, tick {tick}: {open} corners of the wrist's end lie open.");
        }
    }

    [Theory]
    [MemberData(nameof(Thrusts))]
    public void The_wrist_bends_like_a_wrist_and_the_arm_never_jumps(string thrust)
    {
        var run = Play(thrust);
        Vector3? before = null;
        for (var tick = 0; tick < run.Count; tick++)
        {
            var arm = Vector3.TransformNormal(Along, run[tick].Sleeve);
            var bend = Angle(arm, Vector3.TransformNormal(IntoHand, run[tick].Hand));
            Assert.True(bend < MostBend, $"{thrust}, tick {tick}: the wrist bends by {bend:0.0} degrees.");

            // The thrust itself takes the arm along by up to 10 degrees a tick, as in v0.14.0.
            var turned = before is { } last ? Angle(arm, last) : 0f;
            Assert.True(turned < 12f, $"{thrust}, tick {tick}: the arm jumps by {turned:0.0} degrees.");
            before = arm;
        }
    }

    [Fact]
    public void At_the_impact_of_a_quick_thrust_the_arm_runs_as_it_did_in_v0_14_0()
    {
        // Measured on v0.14.0 at the same moment: 9.3 degrees to the right, 22.0 up. 9 whole ticks after the swing, 9.17 is the impact.
        var run = Play("tapped");
        var swing = run.FindIndex(sample => sample.Swinging);
        var arm = Vector3.TransformNormal(Along, run[swing + 9].Sleeve);
        var (yaw, pitch) = (9.3f * MathF.PI / 180f, 22f * MathF.PI / 180f);

        Assert.InRange(Angle(arm, new(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch))), 0f, 2f);
    }

    [Fact]
    public void A_hand_pushed_out_of_the_cuffs_middle_is_found()
    {
        // The counter-check of both measures: 3 cm to the side the hand comes through the cuff, 8 cm forward its end lies open.
        var (hand, sleeve, _) = Play("tapped")[0];

        Assert.NotEqual(0, Cuts(Placed(Sleeve, sleeve), Placed(Hand, hand * Matrix4x4.CreateTranslation(0.03f, 0f, 0f))));

        var forward = hand * Matrix4x4.CreateTranslation(0.08f * Vector3.TransformNormal(IntoHand, hand));
        Vector3[] all = [.. Placed(Sleeve, sleeve), .. Placed(Hand, forward)];
        Assert.Contains(Placed(Stump, forward), point => InPicture(point) && !Hidden(point, all));
    }

    private static float Angle(Vector3 a, Vector3 b) =>
        MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(a), Vector3.Normalize(b)), -1f, 1f)) * 180f / MathF.PI;

    private static bool InPicture(Vector3 point) =>
        point.Z > WeaponPose.NearPlane
        && MathF.Abs(point.X) < point.Z * WeaponPoseTests.HalfWidth
        && MathF.Abs(point.Y) < point.Z * WeaponPoseTests.HalfHeight;

    // Whether a triangle lies between the eye (the origin) and the point; a little short of the point, so its own faces do not count.
    private static bool Hidden(Vector3 point, Vector3[] triangles)
    {
        var way = point * 0.985f;
        for (var i = 0; i < triangles.Length; i += 3)
        {
            if (Crosses(Vector3.Zero, way, triangles[i], triangles[i + 1], triangles[i + 2], out var share)
                && share * way.Z > WeaponPose.NearPlane)
            {
                return true;
            }
        }

        return false;
    }

    // How many edges of one body go through a triangle of the other.
    private static int Cuts(Vector3[] a, Vector3[] b)
    {
        var (low, high) = (a.Aggregate(Vector3.Min), a.Aggregate(Vector3.Max));
        var near = b.Chunk(3).Where(corners => Touches(corners, low, high)).ToArray();
        var cuts = 0;
        foreach (var first in a.Chunk(3))
        {
            var (from, to) = (first.Aggregate(Vector3.Min), first.Aggregate(Vector3.Max));
            foreach (var second in near)
            {
                if (!Touches(second, from, to))
                {
                    continue;
                }

                for (var i = 0; i < 3; i++)
                {
                    cuts += Crosses(first[i], first[(i + 1) % 3], second[0], second[1], second[2], out _) ? 1 : 0;
                    cuts += Crosses(second[i], second[(i + 1) % 3], first[0], first[1], first[2], out _) ? 1 : 0;
                }
            }
        }

        return cuts;
    }

    private static bool Touches(Vector3[] corners, Vector3 low, Vector3 high)
    {
        var (from, to) = (corners.Aggregate(Vector3.Min), corners.Aggregate(Vector3.Max));
        return from.X <= high.X && to.X >= low.X && from.Y <= high.Y && to.Y >= low.Y && from.Z <= high.Z && to.Z >= low.Z;
    }

    // Where the way from one point to another goes through a triangle (share of the way), after Moeller and Trumbore.
    private static bool Crosses(Vector3 from, Vector3 to, Vector3 a, Vector3 b, Vector3 c, out float share)
    {
        var way = to - from;
        var (ab, ac) = (b - a, c - a);
        var across = Vector3.Cross(way, ac);
        var det = Vector3.Dot(ab, across);
        share = 0f;
        if (MathF.Abs(det) < 1e-14f)
        {
            return false;
        }

        var start = from - a;
        var u = Vector3.Dot(start, across) / det;
        var side = Vector3.Cross(start, ab);
        var v = Vector3.Dot(way, side) / det;
        share = Vector3.Dot(ac, side) / det;
        return u >= 0f && v >= 0f && u + v <= 1f && share > 0f && share < 1f;
    }
}
