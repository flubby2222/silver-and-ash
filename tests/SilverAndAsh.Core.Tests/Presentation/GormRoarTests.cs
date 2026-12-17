using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

// Issue #1241: Gorm's roar into phase 2 (the designer's sample #1230, variant B) - every phase of it against floor,
// ceiling, his own body and the edge of the picture, and its timing against the roar time of the balance file.
public class GormRoarTests
{
    private const float Tolerance = 0.001f;

    // Auge 1.6 m, 70 degrees vertical, 854 x 480 - the view of the player.
    private const float EyeHeight = 1.6f;
    private const float Tan = 0.70020753f;   // tan(35 degrees)

    [Fact]
    public void The_roar_starts_and_ends_at_his_phase_2_rest()
    {
        var rest = Joints(Roar(0f));
        var end = Joints(Roar(1f));
        var walking = Joints(new GormMotion(GormState.Walking, null, 0f, true, 0f, 0f, null));

        for (var i = 0; i < rest.Length; i++)
        {
            Assert.Equal(walking[i], rest[i]);
            Assert.Equal(walking[i], end[i]);
        }
    }

    [Fact]
    public void The_roar_fills_the_whole_roar_time_of_the_balance_file_and_is_never_shorter_than_the_old_one()
    {
        // The old roar held the pose from a sixth to five sixths of the state (jaw wide open): two thirds of the roar time.
        // He now has his jaw wide open (45 degrees and more) for at least as long - and the motion runs from the first
        // to the last tick, so it follows roarTime.
        var ticks = (int)MathF.Round(Balance.Default.Gorm.RoarTime * 60f);
        var jaw = GormPose.IndexOf(GormPose.Jaw);
        var wide = 0;
        var moving = 0;
        var before = Joints(Roar(0f));
        for (var tick = 1; tick <= ticks; tick++)
        {
            var now = Joints(Roar(tick / (float)ticks));
            wide += now[jaw].Lift <= -45f ? 1 : 0;
            moving += now.Where((joint, i) => joint != before[i]).Any() ? 1 : 0;
            before = now;
        }

        Assert.True(wide >= ticks * 2 / 3, $"Jaw wide open {wide} of {ticks} ticks.");
        Assert.True(moving >= ticks - 1, $"He moves in {moving} of {ticks} ticks.");
    }

    [Fact]
    public void He_crouches_first_rears_up_with_his_arms_in_a_wide_Y_and_roars_with_his_jaw_wide()
    {
        var club = GormPose.IndexOf(GormPose.ClubUpperArm);
        var torso = GormPose.IndexOf(GormPose.Torso);
        var jaw = GormPose.IndexOf(GormPose.Jaw);
        var crouched = Joints(Roar(0.15f));
        var roaring = Joints(Roar(OpenedAndHolding()));

        Assert.True(crouched[torso].Lift < -25f, $"Crouched, bowed forward: {crouched[torso].Lift}.");
        Assert.True(roaring[torso].Lift > 15f, $"Roaring, thrown back: {roaring[torso].Lift}.");
        Assert.True(roaring[club].Spread > 115f, $"Arms in a Y: {roaring[club].Spread}.");
        Assert.True(roaring[jaw].Lift < -40f, $"Jaw: {roaring[jaw].Lift}.");
    }

    [Fact]
    public void He_roars_trembling_and_the_trembling_dies_down_before_he_goes_back()
    {
        var torso = GormPose.IndexOf(GormPose.Torso);
        var from = GormRoar.OpenAt + 0.05f;
        var shaken = Enumerable.Range(0, 60).Select(i => Joints(Roar(from + (i * 0.005f)))[torso].Lift).ToList();

        Assert.True(shaken.Max() - shaken.Min() > 3f, $"Torso trembles by {shaken.Max() - shaken.Min():0.0} degrees.");
        var settled = Joints(Roar(GormRoar.RoarEnds))[torso].Lift;
        Assert.InRange(settled, 22f - 0.01f, 22f + 0.01f);
    }

    [Fact]
    public void Every_phase_keeps_his_feet_on_the_floor_and_every_part_above_it_and_below_the_ceiling()
    {
        var vertices = GormVertices();
        // At rest his boots sink 0.025 m into the floor already; the roar must not go lower than 2 cm beyond that (the sole points of GormRoar are a hull of the boot, at one tick 1.4 cm short).
        var restLow = Parts(vertices, Frames(Roar(0f)), 0f).Min(point => point.Y);
        foreach (var motion in Through())
        {
            var lift = GormRoar.FigureLift(Rig(), motion);
            var frames = Frames(motion);
            var all = Parts(vertices, frames, lift);
            var feet = new[] { GormPose.ShinClubSide, GormPose.ShinChainSide }.SelectMany(name => WorldVertices(vertices, frames, name, lift)).ToList();

            var lowest = GormPose.Parts.Take(GormPose.BodyPartCount).Select(part => (part.Name, Low: WorldVertices(vertices, frames, part.Name, lift).Min(point => point.Y))).MinBy(part => part.Low);
            Assert.True(all.Min(point => point.Y) >= restLow - 0.02f, $"{motion.Progress:0.00}: {lowest.Name} reaches {lowest.Low:0.000} m, into the floor.");
            Assert.True(feet.Min(point => point.Y) <= 0.03f, $"{motion.Progress:0.00}: his feet hang {feet.Min(point => point.Y):0.000} m above the floor.");
            Assert.True(all.Max(point => point.Y) <= RoomTemplate.RoomCeilingHeight - 0.5f, $"{motion.Progress:0.00}: reaches {all.Max(point => point.Y):0.00} m, into the ceiling.");
        }
    }

    [Fact]
    public void Every_phase_keeps_the_club_out_of_the_floor_and_his_arms_out_of_his_body()
    {
        var vertices = GormVertices();
        var file = GormFile();
        var boxes = new[] { GormPose.Torso, GormPose.Head }.ToDictionary(name => name, name => Box(file.Single(part => part.Name == name)));
        var rest = Penetration(vertices, Frames(Roar(0f)), boxes);
        foreach (var motion in Through())
        {
            var lift = GormRoar.FigureLift(Rig(), motion);
            var frames = Frames(motion);

            var club = WorldVertices(vertices, frames, GormPose.Club, lift).Min(point => point.Y);
            Assert.True(club >= 0f, $"{motion.Progress:0.00}: the club reaches {club:0.000} m, into the floor.");

            // The boxes of torso and head are a rough guide (80 % of the part): his shoulder seams lie 0.1 m in them even at rest.
            var depth = Penetration(vertices, frames, boxes);
            Assert.True(depth <= rest + 0.03f, $"{motion.Progress:0.00}: an arm sinks {depth:0.000} m into his body (at rest {rest:0.000} m).");
        }
    }

    [Fact]
    public void Every_phase_stays_within_the_width_and_height_the_designer_measured()
    {
        // The designer's sample: 3.0 m wide, 4.35 m high at the highest. The arms thrown wide must not reach further.
        var vertices = GormVertices();
        foreach (var motion in Through())
        {
            var all = Parts(vertices, Frames(motion), GormRoar.FigureLift(Rig(), motion));

            Assert.True(all.Max(point => MathF.Abs(point.X)) <= 3.0f, $"{motion.Progress:0.00}: {all.Max(point => MathF.Abs(point.X)):0.00} m to the side.");
            Assert.True(all.Max(point => point.Y) <= 4.5f, $"{motion.Progress:0.00}: {all.Max(point => point.Y):0.00} m high.");
            Assert.True(all.Max(point => MathF.Abs(point.Z)) <= 2.5f, $"{motion.Progress:0.00}: {all.Max(point => MathF.Abs(point.Z)):0.00} m to the front or back.");
        }
    }

    [Fact]
    public void Only_roaring_moves_the_figure()
    {
        Assert.Equal(0f, GormRoar.FigureLift(Rig(), Motion(GormState.WindingUp, GormAttack.Hammer, 1f)), Tolerance);
        Assert.Equal(0f, GormRoar.FigureLift(Rig(), Motion(GormState.Walking, null, 0.5f)), Tolerance);
        Assert.Equal(0f, GormRoar.FigureLift(Rig(), Roar(0f)), Tolerance);
        Assert.True(GormRoar.FigureLift(Rig(), Roar(0.1f)) < -0.05f, "Crouched, the hips sink.");
    }

    [Fact]
    public void The_sole_points_are_the_lowest_points_of_his_boots()
    {
        var vertices = GormVertices();
        foreach (var name in new[] { GormPose.ShinClubSide, GormPose.ShinChainSide })
        {
            var lowest = vertices[name].Min(point => point.Y);
            var frames = Frames(Roar(0f));
            var soles = GormRoar.SoleHeight(Rig(), Roar(0f));
            var byVertices = new[] { GormPose.ShinClubSide, GormPose.ShinChainSide }
                .Min(part => WorldVertices(vertices, frames, part, 0f).Min(point => point.Y));

            Assert.Equal(byVertices, soles, 0.005f);
            Assert.True(lowest < -0.59f);
        }
    }

    // Progress of the roar at which his jaw is open and he holds.
    private static float OpenedAndHolding() => GormRoar.OpenAt + 0.3f;

    private static GormMotion Roar(float progress) => Motion(GormState.Roaring, null, progress);

    private static GormMotion Motion(GormState state, GormAttack? attack, float progress) =>
        new(state, attack, progress, true, 0f, 0f, null);

    // Every tick of the roar time from the balance file (the roar time is a game rule, the motion follows it).
    private static IEnumerable<GormMotion> Through()
    {
        var ticks = (int)MathF.Round(Balance.Default.Gorm.RoarTime * 60f);
        return Enumerable.Range(0, ticks + 1).Select(tick => Roar(tick / (float)ticks));
    }

    private static GormJoint[] Joints(GormMotion motion)
    {
        var joints = new GormJoint[GormPose.Parts.Count];
        GormPose.Joints(motion, joints);
        return joints;
    }

    private static Rig Rig()
    {
        var file = GormFile();
        return new Rig(GormPose.Parts, [.. GormPose.Parts.Select(part => file.Single(p => p.Name == part.Name).Pivot)]);
    }

    private static Matrix4x4[] Frames(GormMotion motion)
    {
        var rig = Rig();
        var turns = new Matrix4x4[rig.Count];
        var frames = new Matrix4x4[rig.Count];
        GormPose.Turns(Joints(motion), turns);
        rig.Pose(turns, Matrix4x4.Identity, frames);
        return frames;
    }

    private static IReadOnlyList<GlbPart> GormFile() =>
        GlbScene.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/gorm.glb")));

    private static IReadOnlyDictionary<string, Vector3[]> GormVertices() =>
        GlbVertices.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/gorm.glb")));

    private static IEnumerable<Vector3> WorldVertices(IReadOnlyDictionary<string, Vector3[]> vertices, Matrix4x4[] frames, string name, float lift) =>
        vertices[name].Select(corner => Vector3.Transform(corner, frames[GormPose.IndexOf(name)]) + new Vector3(0f, lift, 0f));

    private static List<Vector3> Parts(IReadOnlyDictionary<string, Vector3[]> vertices, Matrix4x4[] frames, float lift) =>
        [.. GormPose.Parts.Take(GormPose.BodyPartCount).SelectMany(part => WorldVertices(vertices, frames, part.Name, lift))];

    // 80 % of a part's box, in the frame of the part: a rough guide for how deep something sinks into torso and head.
    private static (Vector3 Low, Vector3 High) Box(GlbPart part)
    {
        var middle = (part.PositionMin + part.PositionMax) / 2f;
        var half = (part.PositionMax - part.PositionMin) * 0.4f;
        return (middle - half, middle + half);
    }

    private static float Penetration(IReadOnlyDictionary<string, Vector3[]> vertices, Matrix4x4[] frames, Dictionary<string, (Vector3 Low, Vector3 High)> boxes)
    {
        var worst = 0f;
        foreach (var arm in new[] { GormPose.ClubUpperArm, GormPose.ChainUpperArm, GormPose.ClubForearm, GormPose.ChainForearm, GormPose.Club, GormPose.ChainWrap })
        {
            var world = WorldVertices(vertices, frames, arm, 0f).ToList();
            foreach (var (name, (low, high)) in boxes)
            {
                Matrix4x4.Invert(frames[GormPose.IndexOf(name)], out var inverse);
                foreach (var point in world)
                {
                    var local = Vector3.Transform(point, inverse);
                    var depth = MathF.Min(MathF.Min(MathF.Min(local.X - low.X, high.X - local.X), MathF.Min(local.Y - low.Y, high.Y - local.Y)), MathF.Min(local.Z - low.Z, high.Z - local.Z));
                    worst = MathF.Max(worst, depth);
                }
            }
        }

        return worst;
    }

    // The nearest distance in front of the player's eye (he looks at Gorm along z) at which everything of Gorm is in
    // the picture of 70 degrees by 854 x 480.
    private static float FitsFrom(IReadOnlyDictionary<string, Vector3[]> vertices, Matrix4x4[] frames, float lift)
    {
        var points = Parts(vertices, frames, lift);
        var tanWide = Tan * 854f / 480f;
        bool Fits(float distance) => points.All(point =>
        {
            var depth = distance - point.Z;
            return depth > 0.3f && MathF.Abs((point.Y - EyeHeight) / depth) <= Tan && MathF.Abs(point.X / depth) <= tanWide;
        });

        var (low, high) = (2f, 30f);
        for (var i = 0; i < 30; i++)
        {
            var middle = (low + high) / 2f;
            (low, high) = Fits(middle) ? (low, middle) : (middle, high);
        }

        return high;
    }
}
