using System.Numerics;
using SilverAndAsh.Core.Presentation.Coat;
using SilverAndAsh.Core.Showroom;

namespace SilverAndAsh.Core.Tests.Presentation.Coat;

/// <summary>What one tick does to the coat's links (issue #1135, mutation testing of #1374).</summary>
public class CoatSwayStepTests(HunterCoat coat) : IClassFixture<HunterCoat>
{
    [Fact]
    public void While_the_hunter_moves_every_link_follows_spring_damping_and_the_air_on_its_broad_side()
    {
        // Round a whole loop of the showroom: each tick in which the hunter moves, after a tick in which the hunter moved,
        // is worked out again from the two ticks before (the probe's simuliere), then limited, and compared link by link.
        var rig = coat.Rig;
        var sway = coat.AtLoopStart();
        var length = ShowroomHunterCycle.Length(HunterCoat.Player);
        var poses = new List<HunterPose> { Pose(0) };
        var links = new List<Point3d[]> { Links(sway) };
        var moving = 0;
        for (var t = 1; t <= length; t++)
        {
            poses.Add(Pose(t));
            sway.Step(poses[t].Position, poses[t].Yaw);
            links.Add(Links(sway));
            if (t < 2 || Stands(poses[t - 1], poses[t]) || Stands(poses[t - 2], poses[t - 1]))
            {
                continue;
            }

            var expected = new Point3d[CoatRig.Points];
            for (var p = 0; p < CoatRig.Points; p++)
            {
                if (p % CoatRig.PerLane == 0)
                {
                    expected[p] = rig.RestPoints[p];
                    continue;
                }

                var now = World(poses[t - 1], links[t - 1][p]);
                var moved = now - World(poses[t - 2], links[t - 2][p]);
                var goal = World(poses[t], rig.RestPoints[p]);
                var air = Point3d.Zero - (moved / CoatSway.TickSeconds);
                var normal = Turn(poses[t].Yaw, rig.LaneNormals[p / CoatRig.PerLane]);
                var broadSide = Math.Abs(Point3d.Dot(air / Math.Max(air.Length, 1e-9), normal));
                var drag = rig.Values.AirDrag * (0.35 + (0.65 * broadSide)) * air;
                var spring = -(rig.Omega[p] * rig.Omega[p]) * (now - goal);
                var relative = moved - (goal - World(poses[t - 1], rig.RestPoints[p]));
                var next = now + moved - (rig.Damp[p] * relative) + ((spring + drag) * (CoatSway.TickSeconds * CoatSway.TickSeconds));
                expected[p] = Turn(-poses[t].Yaw, next - Point3d.From(poses[t].Position));
            }

            CoatLimits.Apply(rig, expected);
            moving++;
            for (var p = 0; p < CoatRig.Points; p++)
            {
                Assert.True((expected[p] - links[t][p]).MaxAbs < 1e-9, $"tick {t}, link {p}: {links[t][p]} instead of {expected[p]}");
            }
        }

        Assert.True(moving > 60, $"the hunter moved in {moving} ticks");
    }

    [Fact]
    public void A_coat_at_rest_is_left_alone_while_the_hunter_stands()
    {
        // A shift of 2/100 mm moves the links without ending the rest; standing there, nothing moves them any further.
        var sway = new CoatSway(coat.Rig);
        var at = new Vector3(2e-5f, 0f, 0f);
        sway.Step(at, 0f);
        var shifted = Links(sway);

        sway.Step(at, 0f);
        sway.Step(at, 0f);

        Assert.True(sway.AtRest);
        Assert.Contains(Enumerable.Range(0, CoatRig.Points), p => shifted[p] != coat.Rig.RestPoints[p]);
        Assert.Equal(shifted, Links(sway));
    }

    private static HunterPose Pose(long tick) => ShowroomHunterCycle.Pose(tick, HunterCoat.Hunter, HunterCoat.Player);

    private static bool Stands(HunterPose before, HunterPose after) => before.Position == after.Position && before.Yaw == after.Yaw;

    private static Point3d[] Links(CoatSway sway) => [.. Enumerable.Range(0, CoatRig.Points).Select(sway.Link)];

    // The hunter's front +z turns to (sin yaw, 0, cos yaw).
    private static Point3d Turn(double yaw, Point3d p) =>
        new((Math.Cos(yaw) * p.X) + (Math.Sin(yaw) * p.Z), p.Y, (-Math.Sin(yaw) * p.X) + (Math.Cos(yaw) * p.Z));

    private static Point3d World(HunterPose pose, Point3d body) => Turn(pose.Yaw, body) + Point3d.From(pose.Position);
}
