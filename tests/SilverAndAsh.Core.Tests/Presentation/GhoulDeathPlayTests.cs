using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The falls of the ghoul (issue #1480), tick by tick with all corners of both models: from every pose it can die in, nothing sinks into
/// the floor, slides, jumps, floats or bends the wrong way. The limits are those the deaths were accepted with (#1264). What the fall
/// carries over from the speed of the living ghoul is tested with the way it takes (<see cref="GhoulDeathWayTests"/>).
/// </summary>
public class GhoulDeathPlayTests
{
    // The first ticks still close what the pose at death brought along.
    private const int Settled = 15;

    public static TheoryData<GhoulDeathStyle, bool> Deaths => DyingGhoul.Deaths();

    [Theory]
    [MemberData(nameof(Deaths))]
    public void It_begins_with_the_pose_the_ghoul_was_last_seen_in(GhoulDeathStyle style, bool strong)
    {
        var body = DyingGhoul.Of(strong);

        Assert.All(DyingGhoul.MainPoses.Concat(DyingGhoul.PosesBetween), pose =>
        {
            var start = body.Pose(pose.Motion);
            var first = DyingGhoul.Fall(style, strong, start)[0];
            for (var part = 0; part < start.Length; part++)
            {
                var jump = Farthest(body, part, start[part], first[part]);
                Assert.True(jump < 1f, $"{pose.Name}: {GhoulPose.Parts[part].Name} jumps by {jump:0.0} mm.");
            }
        });
    }

    [Theory]
    [MemberData(nameof(Deaths))]
    public void From_the_poses_of_the_table_it_falls_cleanly(GhoulDeathStyle style, bool strong) =>
        Assert.Empty(DyingGhoul.MainPoses.SelectMany(pose => Faults(style, strong, pose)));

    [Theory]
    [MemberData(nameof(Deaths))]
    public void From_poses_between_those_of_the_table_it_falls_cleanly_too(GhoulDeathStyle style, bool strong) =>
        Assert.Empty(DyingGhoul.PosesBetween.SelectMany(pose => Faults(style, strong, pose)));

    [Fact]
    public void The_body_the_falls_reckon_with_is_the_one_of_the_models()
    {
        // Moved pivots or longer limbs would need a new table (tools and commit: assets/HERKUNFT.md).
        foreach (var strong in new[] { false, true })
        {
            var body = DyingGhoul.Of(strong);
            var (pivots, points) = strong
                ? (GhoulDeathBody.StrongPivots, GhoulDeathBody.StrongPoints)
                : (GhoulDeathBody.OrdinaryPivots, GhoulDeathBody.OrdinaryPoints);
            for (var part = 0; part < pivots.Length; part++)
            {
                Assert.True(Vector3.Distance(pivots[part], body.Pivots[part]) < 0.0001f, $"{GhoulPose.Parts[part].Name} turns elsewhere.");
                Assert.All(points[part], point => Assert.True(
                    body.Corners[part].Min(corner => Vector3.Distance(corner, point)) < 0.0002f, $"{GhoulPose.Parts[part].Name} has no corner {point}."));
            }
        }
    }

    // Everything that is wrong with the fall from this pose; empty when it is clean.
    private static List<string> Faults(GhoulDeathStyle style, bool strong, (string Name, GhoulMotion Motion) pose)
    {
        var body = DyingGhoul.Of(strong);
        var start = body.Pose(pose.Motion);
        var fall = DyingGhoul.Fall(style, strong, start);
        var corners = fall.Select(frames => frames.Select((frame, part) => body.CornersAt(part, frame)).ToArray()).ToList();
        var faults = new List<string>();
        var lastStep = LastLivingStep(body, pose.Motion, start, strong);
        var slid = new float[4];
        for (var tick = 1; tick < fall.Count; tick++)
        {
            for (var limb = 0; limb < slid.Length; limb++)
            {
                var part = 4 + (2 * limb);
                var slip = Slip(corners[tick - 1][part], corners[tick][part]);
                slid[limb] += slip;
                Check(slip <= 8f, $"{GhoulPose.Parts[part].Name} slides {slip:0} mm");
                Check(slid[limb] <= 60f, $"{GhoulPose.Parts[part].Name} slid {slid[limb]:0} mm in all");
            }

            var step = Enumerable.Range(0, start.Length).Max(part => Farthest(body, part, fall[tick - 1][part], fall[tick][part]));
            Check(step - lastStep <= 45f, $"jumps: {lastStep:0} mm, then {step:0} mm");
            lastStep = step;
            if (tick >= Settled)
            {
                var lowest = corners[tick].Min(part => part.Min(corner => corner.Y)) * 1000f;
                Check(lowest >= -5f, $"{-lowest:0.0} mm in the floor");
                GhoulJoints.Check(body, fall[tick], Check);
            }

            void Check(bool fine, string fault)
            {
                if (!fine)
                {
                    faults.Add($"{pose.Name}, tick {tick}: {fault}");
                }
            }
        }

        // The dead hold nothing up: trunk, head, hands and feet lie on the floor or on another part.
        foreach (var part in new[] { 0, 1, 4, 6, 8, 10 })
        {
            var air = Air(body, fall[^1], corners[^1], part);
            if (air > 20f)
            {
                faults.Add($"{pose.Name}: {GhoulPose.Parts[part].Name} lies {air:0} mm above the floor.");
            }
        }

        return faults;
    }

    // How far the fastest corner of the living ghoul went in its last tick, in millimetres.
    private static float LastLivingStep(DyingGhoul body, GhoulMotion motion, Matrix4x4[] start, bool strong)
    {
        if (motion.Crawl <= 0f)
        {
            return 0f;
        }

        var speed = Balance.Default.Ghoul.Speed;
        var back = Matrix4x4.CreateTranslation(0f, 0f, -speed * SimulationClock.SecondsPerTick / (strong ? 1.3f : 1f) * motion.Crawl);
        var phase = motion.CrawlPhase - GhoulGait.Advance(0f, 1f, speed, SimulationClock.SecondsPerTick).Phase;
        var before = body.Pose(motion with { CrawlPhase = phase });
        return Enumerable.Range(0, start.Length).Max(part => Farthest(body, part, before[part] * back, start[part]));
    }

    // The farthest way of a corner of the part between two frames, in millimetres.
    private static float Farthest(DyingGhoul body, int part, Matrix4x4 from, Matrix4x4 to) =>
        body.Corners[part].Max(corner => Vector3.Distance(Vector3.Transform(corner, from), Vector3.Transform(corner, to))) * 1000f;

    // The smallest flat way of a corner that lies on the floor in both ticks: rolling, one corner always stands still.
    private static float Slip(Vector3[] before, Vector3[] now)
    {
        var least = float.MaxValue;
        for (var i = 0; i < now.Length; i++)
        {
            if (now[i].Y < 0.002f && before[i].Y < 0.002f)
            {
                least = MathF.Min(least, ((now[i] - before[i]) with { Y = 0f }).Length() * 1000f);
            }
        }

        return least == float.MaxValue ? 0f : least;
    }

    // Millimetres between the part and the floor or the next part below it; of a hand or foot only its far third counts.
    private static float Air(DyingGhoul body, Matrix4x4[] frames, Vector3[][] corners, int part)
    {
        var own = Enumerable.Range(0, corners[part].Length);
        if (part > 1)
        {
            own = own.OrderByDescending(i => body.Corners[part][i].Length()).Take(corners[part].Length / 3);
        }

        // The jaw belongs to the head.
        var others = Enumerable.Range(0, frames.Length).Where(other => other != part && (part, other) is not (1, 2))
            .Select(other => body.Triangles[other].Select(corner => Vector3.Transform(corner, frames[other])).ToArray()).ToList();
        return own.Min(i => corners[part][i].Y - others.Select(triangles => HighestBelow(triangles, corners[part][i])).Append(0f).Max()) * 1000f;
    }

    private static float HighestBelow(Vector3[] triangles, Vector3 point)
    {
        var highest = 0f;
        for (var i = 0; i < triangles.Length; i += 3)
        {
            var (a, b, c) = (triangles[i], triangles[i + 1], triangles[i + 2]);
            var area = ((b.X - a.X) * (c.Z - a.Z)) - ((c.X - a.X) * (b.Z - a.Z));
            if (MathF.Abs(area) < 1e-9f)
            {
                continue;
            }

            var s = (((point.X - a.X) * (c.Z - a.Z)) - ((c.X - a.X) * (point.Z - a.Z))) / area;
            var t = (((b.X - a.X) * (point.Z - a.Z)) - ((point.X - a.X) * (b.Z - a.Z))) / area;
            var y = a.Y + (s * (b.Y - a.Y)) + (t * (c.Y - a.Y));
            if (s >= 0f && t >= 0f && s + t <= 1f && y <= point.Y + 0.003f)
            {
                highest = MathF.Max(highest, y);
            }
        }

        return highest;
    }
}
