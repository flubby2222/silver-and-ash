using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using Xunit.Abstractions;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1530: Gorm's death in Astra's version. The pose he dies in is taken from what the world really does tick by
/// tick - walking, every blow, the hook, the charge, the roar - and from every one of those ticks he has to get into his
/// fall without a jump and without anything sinking into the floor.
/// </summary>
public class GormDeathTests(ITestOutputHelper output)
{
    // The farthest a pivot, the grip or the club's head may move in one tick of a death (metres): about half of what his
    // blows themselves do (hammer 0.82 to 1.13, swing 1.08 - GormStrikesTests).
    private const float LargestStep = 0.6f;

    private static readonly Balance NobodyHit = Tough with { Gorm = Tough.Gorm with { ShockwaveRadius = 1f } };

    private static readonly Balance QuickHook = Tough with { Gorm = Tough.Gorm with { HookSpeed = 200f } };

    // One tick of a life as drawn: what he did, and his body parts in his own space.
    private sealed record Moment(string What, Matrix4x4[] Frames);

    [Fact]
    public void The_last_pose_is_the_one_of_the_sample()
    {
        var (min, max) = Box(Fallen(GormDeath.LastTick));

        // design/proben/animation/todesanimation-astra-1264/pruefung_gorm.txt (commit 3b0518f9), "Endlage".
        AssertNear(new Vector3(-2.452f, 0f, 0.313f), min, 0.03f);
        AssertNear(new Vector3(3.217f, 1.295f, 3.066f), max, 0.03f);
    }

    [Fact]
    public void The_points_of_the_fall_are_those_of_the_model()
    {
        var rig = GormStrikeRun.Rig;
        Assert.Equal(GormPose.BodyPartCount, GormDeathBody.Pivots.Length);
        for (var part = 0; part < GormPose.BodyPartCount; part++)
        {
            AssertNear(rig.Pivots[part], GormDeathBody.Pivots[part], 0.001f);
        }

        var model = GlbVertices.TrianglesOfParts(File.ReadAllBytes(RepositoryFiles.Find("assets/models/gorm.glb")));
        for (var part = 0; part < GormPose.BodyPartCount; part++)
        {
            var corners = model[GormPose.Parts[part].Name];
            foreach (var axis in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitX, -Vector3.UnitY, -Vector3.UnitZ })
            {
                Assert.Equal(corners.Max(p => Vector3.Dot(p, axis)), GormDeathBody.Points[part].Max(p => Vector3.Dot(p, axis)), 0.002f);
            }
        }
    }

    [Fact]
    public void In_no_tick_of_the_fall_anything_is_in_the_floor_or_jumps()
    {
        var before = Fallen(0);
        for (var tick = 1; tick <= GormDeath.LastTick; tick++)
        {
            var now = Fallen(tick);
            Assert.True(Lowest(now) >= -0.005f, $"Tick {tick}: {Lowest(now):0.000} m.");
            Assert.True(Step(before, now) <= 0.3f, $"Tick {tick}: {Step(before, now):0.00} m in one tick.");
            before = now;
        }

        // Lying, he lies on the floor: knees, forearms, head and club all touch it.
        foreach (var part in new[] { GormPose.ShinClubSide, GormPose.Head, GormPose.ClubForearm, GormPose.ChainForearm, GormPose.Club })
        {
            var index = GormPose.IndexOf(part);
            Assert.Equal(0f, GormDeath.Low(index, before[index]), 0.01f);
        }
    }

    [Fact]
    public void Knees_and_trunk_come_down_and_the_club_leaves_his_hand()
    {
        var head = GormPose.IndexOf(GormPose.Head);
        var club = GormPose.IndexOf(GormPose.Club);
        var hand = GormPose.IndexOf(GormPose.ClubForearm);
        float Grip(Matrix4x4[] frames) => Vector3.Distance(
            frames[club].Translation,
            Vector3.Transform(GormDeathBody.Pivots[club] - GormDeathBody.Pivots[hand], frames[hand]));

        Assert.Equal(0f, Grip(Fallen(GormDeath.ReleaseTick)), 0.001f);
        Assert.True(Grip(Fallen(GormDeath.ReleaseTick + 12)) > 0.5f);
        Assert.True(Fallen(0)[head].Translation.Y > 2.4f);
        Assert.True(Fallen(GormDeath.LastTick)[head].Translation.Y < 1f);
        Assert.Equal(Fallen(GormDeath.LastTick), Fallen(GormDeath.LastTick + 500));
    }

    [Theory]
    [InlineData(GormAttack.Hammer, false, 3f, "")]
    [InlineData(GormAttack.Hammer, true, 3f, "")]
    [InlineData(GormAttack.Hammer, false, 3f, "stuck")]
    [InlineData(GormAttack.Hammer, true, 3f, "stuck")]
    [InlineData(GormAttack.Swing, false, 3f, "")]
    [InlineData(GormAttack.Swing, true, 3f, "")]
    [InlineData(GormAttack.Throw, false, 20f, "")]
    [InlineData(GormAttack.Throw, true, 20f, "")]
    [InlineData(GormAttack.Throw, false, 20f, "quick")]
    public void Dying_in_any_tick_of_an_attack_he_falls_without_a_jump(GormAttack attack, bool phase2, float distance, string how)
    {
        var balance = how switch { "stuck" => NobodyHit, "quick" => QuickHook, _ => null };
        var run = GormStrikeRun.Record(attack, phase2, distance, balance, after: 20);

        AssertEveryDeath([.. run.Samples.Select(sample => new Moment($"{sample.State} {sample.Motion.Attack}", sample.Frames))]);
    }

    /// <summary>Standing, walking, the roar with its crouch and the charge, from a real fight.</summary>
    [Fact]
    public void Dying_as_he_walks_roars_or_charges_he_falls_without_a_jump()
    {
        var moments = Fight();

        foreach (var state in new[] { GormState.Walking, GormState.Roaring, GormState.WindingUp, GormState.Charging, GormState.Recovering })
        {
            Assert.Contains(moments, moment => moment.What.StartsWith(state.ToString(), StringComparison.Ordinal));
        }

        AssertEveryDeath(moments);
    }

    private void AssertEveryDeath(IReadOnlyList<Moment> moments)
    {
        var worst = new Dictionary<string, float>();
        var play = new Matrix4x4[GormPose.BodyPartCount];
        foreach (var moment in moments)
        {
            var death = new GormDeathPlay(moment.Frames.AsSpan(0, GormPose.BodyPartCount));
            var allowed = MathF.Min(0f, Lowest(moment.Frames));
            var before = moment.Frames[..GormPose.BodyPartCount];
            for (var tick = 0; tick <= GormDeath.LastTick; tick++)
            {
                death.FramesAt(tick, play);
                var step = Step(before, play);
                worst[moment.What] = MathF.Max(worst.GetValueOrDefault(moment.What), step);

                // Tick 0 is the pose he died in.
                Assert.True(tick > 0 || step <= 0.001f, $"{moment.What}: {step:0.000} m in the tick he dies.");
                Assert.True(step <= LargestStep, $"{moment.What}, {tick} ticks after death: {step:0.00} m in one tick.");
                Assert.True(Lowest(play) >= allowed - 0.005f, $"{moment.What}, {tick} ticks after death: {Lowest(play):0.000} m.");
                before = [.. play];
            }

            Assert.Equal(Fallen(GormDeath.LastTick), play);
        }

        foreach (var (what, step) in worst.OrderByDescending(pair => pair.Value))
        {
            output.WriteLine($"{what}: largest step {step:0.00} m");
        }
    }

    // A fight as the game ticks it: he walks and attacks, roars at half health and charges a player who backs away.
    private static List<Moment> Fight()
    {
        var balance = Tough with { Gorm = Tough.Gorm with { ChargeCooldown = 0f } };
        var rows = Enumerable.Range(0, 70).Select(z => new string(Enumerable.Range(0, 15).Select(x => (x, z) == (7, 40) ? 'P' : '.').ToArray()));
        var level = LevelParser.Parse(string.Join('\n', rows));
        var player = new Player(level, new Random(0), balance: balance);
        var gorm = new Gorm(9, player.Position + new Vector3(0f, 0f, 24f), new Random(1), -Vector3.UnitZ, balance);
        var animator = new GormAnimator();
        var moments = new List<Moment>();
        var phase = 0f;
        for (var tick = 0; tick < 3000; tick++)
        {
            if (tick == 240)
            {
                gorm.TakeDamage((gorm.MaxHealth / 2) + 1, []);
                gorm.BeginPhase2([]);
            }

            var backwards = tick % 600 > 450;
            player.Tick(backwards ? PlayerInput.None with { Move = new Vector2(0f, -1f) } : PlayerInput.None);
            gorm.Act(level, [player], [player.Body], []);
            animator.Tick(gorm);
            var speed = new Vector2(gorm.Velocity.X, gorm.Velocity.Z).Length();
            phase += speed * SimulationClock.SecondsPerTick * 1.6f * MathF.PI;
            var motion = animator.Timed(GormMotion.Of(gorm, phase, MathF.Min(1f, speed)));
            var turns = new Matrix4x4[GormStrikeRun.Rig.Count];
            var frames = new Matrix4x4[GormStrikeRun.Rig.Count];
            var lift = animator.Turns(GormStrikeRun.Rig, motion, turns);
            GormStrikeRun.Rig.Pose(turns, Matrix4x4.CreateTranslation(0f, lift, 0f), frames);
            moments.Add(new Moment($"{gorm.State} {gorm.Attack}", frames[..GormPose.BodyPartCount]));
        }

        return moments;
    }

    private static Matrix4x4[] Fallen(int tick)
    {
        var frames = new Matrix4x4[GormPose.BodyPartCount];
        GormDeath.Frames(tick, frames);
        return frames;
    }

    private static (Vector3 Min, Vector3 Max) Box(Matrix4x4[] frames)
    {
        var (min, max) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
        for (var part = 0; part < GormPose.BodyPartCount; part++)
        {
            foreach (var corner in GormDeathBody.Points[part])
            {
                var point = Vector3.Transform(corner, frames[part]);
                (min, max) = (Vector3.Min(min, point), Vector3.Max(max, point));
            }
        }

        return (min, max);
    }

    private static float Lowest(Matrix4x4[] frames) => Box(frames).Min.Y;

    // The farthest a pivot, the grip of the chain or the club's head moved (metres).
    private static float Step(Matrix4x4[] before, Matrix4x4[] now)
    {
        var (fist, club) = (GormPose.IndexOf(GormPose.ChainForearm), GormPose.IndexOf(GormPose.Club));
        var head = new Vector3(0.04f, -0.25f, 0.95f);
        var farthest = MathF.Max(
            Vector3.Distance(Vector3.Transform(GormPose.Fist, before[fist]), Vector3.Transform(GormPose.Fist, now[fist])),
            Vector3.Distance(Vector3.Transform(head, before[club]), Vector3.Transform(head, now[club])));
        for (var part = 0; part < GormPose.BodyPartCount; part++)
        {
            farthest = MathF.Max(farthest, Vector3.Distance(before[part].Translation, now[part].Translation));
        }

        return farthest;
    }

    private static void AssertNear(Vector3 wanted, Vector3 actual, float within) =>
        Assert.True(Vector3.Distance(wanted, actual) <= within, $"Wanted {wanted}, got {actual}.");
}
