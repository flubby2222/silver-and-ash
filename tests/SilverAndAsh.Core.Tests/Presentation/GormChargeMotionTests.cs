using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1241 part 2: the motion of Gorm's charge (the warning, the run, the end). Every test takes the poses from the
/// states the world really produces tick by tick - the first charge with its warning, a later one without, a hit, a
/// crash at a wall, a death on the way - and checks each tick against floor, ceiling, his own body and the jump from one
/// tick to the next.
/// </summary>
public class GormChargeMotionTests
{
    private static readonly GormBalance Values = Balance.Default.Gorm;
    private static readonly Balance OnlyCharge = Tough with { Gorm = Tough.Gorm with { NearRange = 0f, FarRange = 0f, ChargeCooldown = 0f } };
    private static readonly PlayerInput Back = PlayerInput.None with { Move = new Vector2(0f, -1f) };

    private sealed class Run
    {
        public Run(float distance, Level? level = null, int playerRow = 40, int depth = 70)
        {
            Level = level ?? Hall(depth, playerRow);
            Player = new Player(Level, new Random(0), balance: OnlyCharge);
            Gorm = new Gorm(9, Player.Position + new Vector3(0f, 0f, distance), new Random(1), -Vector3.UnitZ, OnlyCharge);
        }

        public Level Level { get; }

        public Player Player { get; }

        public Gorm Gorm { get; }

        public List<GormMotion> Motions { get; } = [];

        public List<GameEvent> Events { get; } = [];

        public void Tick(PlayerInput? input = null)
        {
            Player.Tick(input ?? PlayerInput.None);
            var events = new List<GameEvent>();
            Gorm.Act(Level, [Player], [Player.Body], events);
            Events.AddRange(events);
            Motions.Add(GormMotion.Of(Gorm, Motions.Count * 0.3f, Gorm.State == GormState.Walking ? 1f : 0f));
        }

        public void Until(Func<bool> done, int ticks = 1500, PlayerInput? input = null)
        {
            for (var tick = 0; tick < ticks && !done(); tick++)
            {
                Tick(input);
            }

            Assert.True(done());
        }

        public void IntoPhase2()
        {
            Gorm.TakeDamage(OnlyCharge.Gorm.MaxHealth / 2, Events);
            Gorm.BeginPhase2(Events);
        }

        public void Ticks(int count, PlayerInput? input = null)
        {
            for (var tick = 0; tick < count; tick++)
            {
                Tick(input);
            }
        }
    }

    private static Level Hall(int depth, int row, int width = 15)
    {
        var rows = Enumerable.Range(0, depth).Select(z => new string(Enumerable.Range(0, width).Select(x => (x, z) == (width / 2, row) ? 'P' : '.').ToArray()));
        return LevelParser.Parse(string.Join('\n', rows));
    }

    // The first charge: the roar, the warning, the run, the end; a later one: from the walk, no warning.
    private static Run FirstCharge(Func<Run, bool> stop)
    {
        var run = new Run(25f);
        run.IntoPhase2();
        run.Until(() => stop(run));
        return run;
    }

    [Fact]
    public void The_first_charge_warns_over_the_whole_wind_up_time_with_a_pose_of_its_own()
    {
        var run = FirstCharge(r => r.Gorm.State == GormState.Charging);
        var warning = run.Motions.Where(m => m is { State: GormState.WindingUp, Attack: GormAttack.Charge }).ToList();

        Assert.Equal(SimulationClock.SecondsToTicks(Values.ChargeWindUp), warning.Count);
        var poses = warning.Select(Joints).ToList();
        var moving = Enumerable.Range(1, poses.Count - 1).Count(i => !poses[i].SequenceEqual(poses[i - 1]));
        Assert.True(moving >= poses.Count - 3, $"He moves in {moving} of {poses.Count} ticks.");
        var torso = GormPose.IndexOf(GormPose.Torso);
        Assert.True(poses[^1][torso].Lift < -40f, $"Loaded, bowed far forward: {poses[^1][torso].Lift}.");
    }

    [Fact]
    public void No_tick_of_the_first_charge_jumps_from_the_one_before()
    {
        var run = FirstCharge(r => r.Gorm.State == GormState.Recovering && r.Gorm.ChargeEnding != null && r.Motions.Count > 0);
        AssertSmooth(run.Motions, 0, run.Motions.Count);
    }

    [Fact]
    public void A_later_charge_without_warning_comes_out_of_the_walk_without_a_jump_in_the_start_tick()
    {
        var run = FirstCharge(r => r.Gorm.State == GormState.Recovering);
        run.Until(() => run.Gorm.State == GormState.Walking);
        run.Until(() => run.Gorm.State == GormState.Charging, 3000, Back);
        Assert.False(run.Gorm.ChargeWarned);
        run.Ticks(60, Back);
        var start = run.Motions.FindLastIndex(m => m.State == GormState.Charging && m.ChargeTicks == 1);
        Assert.True(start > 0);
        Assert.NotEqual(GormState.WindingUp, run.Motions[start - 1].State);
        AssertSmooth(run.Motions, start - 3, run.Motions.Count);
    }

    [Fact]
    public void Every_tick_of_every_end_keeps_boots_on_the_floor_and_arms_out_of_the_body()
    {
        var vertices = GormVertices();
        var file = GormFile();
        var boxes = new[] { GormPose.Torso, GormPose.Head }.ToDictionary(name => name, name => Box(file.Single(part => part.Name == name)));
        var rest = Penetration(vertices, Frames(Motion(GormState.Walking, null, 0f)), boxes);
        var restLow = Parts(vertices, Frames(Motion(GormState.Walking, null, 0f)), 0f).Min(point => point.Y);

        foreach (var motion in AllEnds())
        {
            var lift = GormPose.FigureLift(GormRig(), motion);
            var frames = Frames(motion);
            var all = Parts(vertices, frames, lift);
            var tag = $"{motion.State} {motion.ChargeEnding} {motion.ChargeTicks} {motion.Progress:0.00}";

            Assert.True(all.Min(point => point.Y) >= restLow - 0.03f, $"{tag}: reaches {all.Min(point => point.Y):0.000} m, into the floor.");
            Assert.True(all.Max(point => point.Y) <= RoomTemplate.RoomCeilingHeight - 0.5f, $"{tag}: into the ceiling.");
            Assert.True(WorldVerticesOf(vertices, frames, GormPose.Club, lift).Min(point => point.Y) >= -0.02f, $"{tag}: the club sinks into the floor.");
            Assert.True(Penetration(vertices, frames, boxes) <= rest + 0.04f, $"{tag}: an arm sinks into his body.");
            Assert.True(all.Max(point => MathF.Abs(point.X)) <= 3.0f, $"{tag}: too wide.");
        }
    }

    [Fact]
    public void In_the_run_a_foot_lands_every_step_and_the_hips_rise_in_between()
    {
        var landing = GormCharge.HopAt(0);
        Assert.Equal(0f, landing);
        var flight = Enumerable.Range(0, GormCharge.StepTicks).Select(GormCharge.HopAt).Max();
        Assert.InRange(flight, 0.08f, 0.14f);
        Assert.True(GormCharge.SagAt(2) > GormCharge.SagAt(GormCharge.StepTicks - 1), "He sags at the landing and rises again.");
        Assert.Equal(GormCharge.HopAt(0), GormCharge.HopAt(GormCharge.StepTicks));
    }

    [Fact]
    public void The_thighs_the_designer_holds_in_the_world_stand_where_the_vector_says()
    {
        var torso = new GormJoint(-49f, 0f, 47f);
        var held = GormCharge.Held(67f, 8f, -1f, torso);
        var local = Rig.Lift(held.Lift) * Matrix4x4.CreateRotationZ(held.Spread * MathF.PI / 180f * -1f) * Matrix4x4.CreateRotationY(held.Turn * MathF.PI / 180f);
        var inWorld = local * Rig.Lift(torso.Lift) * Matrix4x4.CreateRotationY(torso.Turn * MathF.PI / 180f);
        var wanted = Rig.Lift(67f) * Matrix4x4.CreateRotationZ(-8f * MathF.PI / 180f);

        foreach (var (a, b) in new[] { (inWorld.M12, wanted.M12), (inWorld.M22, wanted.M22), (inWorld.M32, wanted.M32) })
        {
            Assert.Equal(b, a, 3);
        }
    }

    [Fact]
    public void A_hit_and_a_crash_end_in_different_poses_and_both_end_in_his_rest_over_the_recover_time()
    {
        var hit = new Run(25f);
        hit.IntoPhase2();
        hit.Until(() => hit.Gorm.State == GormState.Recovering);
        // The player stands still: the charge hits.
        Assert.Equal(GormChargeEnding.Hit, hit.Gorm.ChargeEnding);
        hit.Until(() => hit.Gorm.State == GormState.Walking);
        var ending = hit.Motions.Where(m => m is { State: GormState.Recovering, ChargeEnding: not null }).ToList();
        Assert.Equal(SimulationClock.SecondsToTicks(Values.ChargeRecoverTime), ending.Count);

        var crash = new Run(25f);
        crash.IntoPhase2();
        crash.Until(() => crash.Gorm.State == GormState.Charging);
        crash.Until(() => crash.Gorm.State == GormState.Recovering, 600, PlayerInput.None with { Move = new Vector2(1f, 0f) });
        Assert.NotEqual(GormChargeEnding.Hit, crash.Gorm.ChargeEnding);
        var inHit = Joints(ending[ending.Count / 5]);
        var inMiss = Joints(crash.Motions[^1] with { Progress = 0.2f });
        Assert.False(inHit.SequenceEqual(inMiss));

        var last = Joints(ending[^1] with { Progress = 1f });
        var rest = Joints(Motion(GormState.Walking, null, 0f, phase2: true));
        for (var i = 0; i < rest.Length; i++)
        {
            Assert.Equal(rest[i].Lift, last[i].Lift, 1);
            Assert.Equal(rest[i].Turn, last[i].Turn, 1);
        }
    }

    [Fact]
    public void Dying_on_the_run_the_dead_pose_is_the_one_he_always_has()
    {
        var run = new Run(25f);
        run.IntoPhase2();
        run.Until(() => run.Gorm.State == GormState.Charging);
        run.Ticks(20);
        run.Gorm.TakeDamage(OnlyCharge.Gorm.MaxHealth * 4, run.Events);
        run.Tick();
        Assert.True(run.Gorm.IsDead);
        var dead = run.Motions[^1] with { State = GormState.Recovering, Attack = null, SwingAngle = null, Stride = 0f };
        Assert.False(GormCharge.Handles(dead));
        Assert.Equal(0f, GormCharge.FigureLift(GormRig(), dead));
    }

    [Fact]
    public void A_charge_the_whole_run_keeps_the_flight_and_sag_within_the_designers_measure()
    {
        var run = FirstCharge(r => r.Gorm.State == GormState.Recovering);
        var lifts = run.Motions.Where(m => m.State == GormState.Charging && m.ChargeTicks > GormCharge.RampTicks + GormCharge.StrideTicks)
            .Select(m => GormPose.FigureLift(GormRig(), m)).ToList();
        Assert.NotEmpty(lifts);
        Assert.InRange(lifts.Max() - lifts.Min(), 0.10f, 0.40f);
    }

    private static void AssertSmooth(List<GormMotion> motions, int from, int to)
    {
        var rig = GormRig();
        for (var i = Math.Max(1, from); i < to; i++)
        {
            var a = Joints(motions[i - 1]);
            var b = Joints(motions[i]);
            var worst = Enumerable.Range(0, a.Length).Max(j => MathF.Max(MathF.Abs(a[j].Lift - b[j].Lift), MathF.Max(MathF.Abs(a[j].Spread - b[j].Spread), MathF.Abs(a[j].Turn - b[j].Turn))));
            var lift = MathF.Abs(GormPose.FigureLift(rig, motions[i - 1]) - GormPose.FigureLift(rig, motions[i]));
            Assert.True(worst <= 30f, $"Tick {i} ({motions[i - 1].State}->{motions[i].State}): a joint jumps {worst:0.0} degrees.");
            Assert.True(lift <= 0.12f, $"Tick {i} ({motions[i - 1].State}->{motions[i].State}): the figure jumps {lift:0.000} m.");
        }
    }

    private static IEnumerable<GormMotion> AllEnds()
    {
        var fall = SimulationClock.SecondsToTicks(Values.ChargeRecoverTime);
        var warn = SimulationClock.SecondsToTicks(Values.ChargeWindUp);
        for (var t = 0; t <= warn; t++)
        {
            yield return new(GormState.WindingUp, GormAttack.Charge, t / (float)warn, true, 0f, 0f, null);
        }

        for (var t = 0; t < 120; t++)
        {
            yield return new(GormState.Charging, GormAttack.Charge, 0f, true, 0f, 1f, null, t, true);
            yield return new(GormState.Charging, GormAttack.Charge, 0f, true, 0f, 1f, null, t, false);
        }

        foreach (var ending in new[] { GormChargeEnding.Hit, GormChargeEnding.Crashed, GormChargeEnding.RanOut })
        {
            for (var steps = 0; steps < GormCharge.StrideTicks; steps += 5)
            {
                for (var t = 0; t <= fall; t++)
                {
                    yield return new(GormState.Recovering, GormAttack.Charge, t / (float)fall, true, 0f, 0f, null, 60 + steps, true, ending);
                }
            }
        }
    }

    private static GormMotion Motion(GormState state, GormAttack? attack, float progress, bool phase2 = true) =>
        new(state, attack, progress, phase2, 0f, 0f, null);

    private static GormJoint[] Joints(GormMotion motion)
    {
        var joints = new GormJoint[GormPose.Parts.Count];
        GormPose.Joints(motion, joints);
        return joints;
    }

    private static Rig GormRig()
    {
        var file = GormFile();
        return new Rig(GormPose.Parts, [.. GormPose.Parts.Select(part => file.Single(p => p.Name == part.Name).Pivot)]);
    }

    private static Matrix4x4[] Frames(GormMotion motion)
    {
        var rig = GormRig();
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

    private static IEnumerable<Vector3> WorldVerticesOf(IReadOnlyDictionary<string, Vector3[]> vertices, Matrix4x4[] frames, string name, float lift) =>
        vertices[name].Select(corner => Vector3.Transform(corner, frames[GormPose.IndexOf(name)]) + new Vector3(0f, lift, 0f));

    private static List<Vector3> Parts(IReadOnlyDictionary<string, Vector3[]> vertices, Matrix4x4[] frames, float lift) =>
        [.. GormPose.Parts.Take(GormPose.BodyPartCount).SelectMany(part => WorldVerticesOf(vertices, frames, part.Name, lift))];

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
            var world = WorldVerticesOf(vertices, frames, arm, 0f).ToList();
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
}
