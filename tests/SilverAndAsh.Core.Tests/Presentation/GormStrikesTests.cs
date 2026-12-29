using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1513: hammer, chain swing and hook throw as the human accepted them (sample #982, round 1), measured tick by
/// tick on a real Gorm (<see cref="GormStrikeRun"/>), in both phases of the fight.
/// </summary>
public class GormStrikesTests
{
    private static readonly GormBalance Values = Balance.Default.Gorm;

    // A wave too short to reach the player at 3 m: nobody is hit, the club sticks.
    private static readonly Balance NobodyHit = Tough with { Gorm = Tough.Gorm with { ShockwaveRadius = 1f } };

    // A hook that is there in a few ticks: he ends his follow-through early.
    private static readonly Balance QuickHook = Tough with { Gorm = Tough.Gorm with { HookSpeed = 200f } };

    // The farthest a pivot, the grip or the club's head may move in one tick (metres). Measured: hammer 0.82 (phase 2:
    // 1.13), swing 1.06 (1.08), throw 0.76 (1.03); the movement before issue #1513: 4.6, 3.1 and 2.3.
    [Theory]
    [InlineData(GormAttack.Hammer, false, "hit", 0.9f)]
    [InlineData(GormAttack.Hammer, true, "hit", 1.2f)]
    [InlineData(GormAttack.Hammer, false, "stuck", 0.9f)]
    [InlineData(GormAttack.Hammer, true, "stuck", 1.2f)]
    [InlineData(GormAttack.Swing, false, "hit", 1.15f)]
    [InlineData(GormAttack.Swing, true, "hit", 1.15f)]
    [InlineData(GormAttack.Throw, false, "hit", 0.85f)]
    [InlineData(GormAttack.Throw, true, "hit", 1.1f)]
    [InlineData(GormAttack.Throw, false, "early", 0.85f)]
    [InlineData(GormAttack.Throw, true, "early", 1.1f)]
    public void From_the_wind_up_back_to_his_walk_nothing_jumps(GormAttack attack, bool phase2, string how, float limit)
    {
        var samples = Run(attack, phase2, how).Samples;

        for (var i = 1; i < samples.Count; i++)
        {
            var jump = samples[i].Jump(samples[i - 1]);
            Assert.True(jump <= limit, $"Tick {i} ({samples[i].State}): {jump:0.00} m in one tick.");
        }
    }

    // Club and forearms go at most 2 cm into torso, head, thighs or shins - every tick.
    [Theory]
    [InlineData(GormAttack.Hammer, false, "hit")]
    [InlineData(GormAttack.Hammer, true, "hit")]
    [InlineData(GormAttack.Hammer, false, "stuck")]
    [InlineData(GormAttack.Hammer, true, "stuck")]
    [InlineData(GormAttack.Swing, false, "hit")]
    [InlineData(GormAttack.Swing, true, "hit")]
    [InlineData(GormAttack.Throw, false, "hit")]
    [InlineData(GormAttack.Throw, true, "hit")]
    public void Club_and_forearms_stay_out_of_his_body(GormAttack attack, bool phase2, string how)
    {
        var samples = Run(attack, phase2, how).Samples;

        for (var i = 0; i < samples.Count; i++)
        {
            var (depth, where) = Penetration.Deepest(samples[i]);
            Assert.True(depth <= 0.02f, $"Tick {i} ({samples[i].State}): {where} {depth:0.000} m deep.");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_downstroke_of_the_hammer_ends_in_the_tick_the_shock_wave_starts(bool phase2)
    {
        var samples = Run(GormAttack.Hammer, phase2, "hit").Samples;
        var slam = samples.FindIndex(sample => sample.State == GormState.Slamming);

        var highest = samples.Take(slam).Max(sample => sample.ClubHead.Y);
        Assert.True(highest > BodySizes.Gorm.Height + 1f, $"Raised to {highest:0.00} m.");
        Assert.True(samples[slam].ClubHead.Y < 1.5f, $"Club at {samples[slam].ClubHead.Y:0.00} m.");
        Assert.True(samples[slam].Jump(samples[slam - 1]) > 0.6f, "Still at full speed into the tick of the wave.");
        Assert.True(samples[slam + 1].Jump(samples[slam]) < 0.35f, "After it the blow has stopped.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_chain_is_at_the_height_it_hits_from_the_first_tick_of_the_sweep_to_the_last(bool phase2)
    {
        var samples = Run(GormAttack.Swing, phase2, "hit").Samples;
        var first = samples.FindIndex(sample => sample.State == GormState.Swinging);
        var sweep = samples.Skip(first - 1).Take(1).Concat(samples.Where(sample => sample.State == GormState.Swinging)).ToList();

        Assert.True(sweep.Count > 20, $"{sweep.Count} ticks of sweep.");
        Assert.All(sweep, sample => Assert.InRange(sample.Fist.Y, Values.SwingLow, Values.SwingHigh));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void His_arm_is_thrown_forward_in_the_tick_the_hook_leaves(bool phase2)
    {
        var samples = Run(GormAttack.Throw, phase2, "hit").Samples;
        var thrown = samples.FindIndex(sample => sample.State == GormState.Throwing);

        var back = samples.Take(thrown).Min(sample => sample.Fist.Z);
        Assert.True(back < -0.8f, $"Drawn back to {back:0.00} m.");
        Assert.True(samples[thrown].Fist.Z > 2.4f, $"Fist {samples[thrown].Fist.Z:0.00} m in front of him.");
        Assert.NotNull(samples[thrown].Hook);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void After_a_hook_that_stops_at_once_he_hauls_from_where_he_is(bool phase2)
    {
        var samples = Run(GormAttack.Throw, phase2, "early").Samples;
        var rest = samples.FindIndex(sample => sample.State == GormState.Recovering);

        var jump = samples[rest].Jump(samples[rest - 1]);
        Assert.True(jump < 0.2f, $"{jump:0.00} m from the follow-through into the rest.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void After_the_stuck_club_he_wrenches_it_free_from_where_it_stuck(bool phase2)
    {
        var samples = Run(GormAttack.Hammer, phase2, "stuck").Samples;
        var rest = samples.FindIndex(sample => sample.State == GormState.Recovering);

        var jump = samples[rest].Jump(samples[rest - 1]);
        Assert.True(jump < 0.2f, $"{jump:0.00} m from the stuck club into the rest.");
    }

    // Core's shot body round his bent head (issue #1249) stays where it is; the drawn head's middle must still lie in it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void While_the_club_sticks_the_middle_of_his_head_lies_in_the_head_Core_puts_there(bool phase2)
    {
        var head = Penetration.HeadMiddle;
        var stuckTicks = 0;

        GormStrikeRun.Record(GormAttack.Hammer, phase2, balance: NobodyHit, during: run =>
        {
            var gorm = run.Gorm;
            if (gorm.State != GormState.Stuck)
            {
                return;
            }

            stuckTicks++;
            var middle = run.Samples[^1].At(GormPose.Head, head);

            // Core's head in the figure's frame: it is drawn at the origin facing +Z.
            var core = gorm.ShotBodies[1];
            var offset = core.Position - gorm.Position;
            var there = new Vector2(Vector3.Dot(offset, new Vector3(gorm.Facing.Z, 0f, -gorm.Facing.X)), Vector3.Dot(offset, gorm.Facing));
            Assert.True(
                Vector2.Distance(new(middle.X, middle.Z), there) <= core.Radius,
                $"Head {middle}: too far from Core's at {there}.");
            Assert.InRange(middle.Y, offset.Y, offset.Y + core.Height);
        });

        Assert.True(stuckTicks > 0, "The club never stuck.");
    }

    [Theory]
    [InlineData(GormAttack.Hammer, GormState.WindingUp, 0.6f)]
    [InlineData(GormAttack.Hammer, GormState.Stuck, 0.5f)]
    [InlineData(GormAttack.Swing, GormState.WindingUp, 0.6f)]
    [InlineData(GormAttack.Swing, GormState.Swinging, 0.5f)]
    [InlineData(GormAttack.Throw, GormState.WindingUp, 0.7f)]
    [InlineData(GormAttack.Throw, GormState.Recovering, 0.3f)]
    public void A_roar_that_breaks_a_blow_off_takes_him_over_without_a_jump(GormAttack attack, GormState state, float progress) =>
        AssertTakenOver(attack, state, progress, gorm =>
        {
            gorm.TakeDamage((gorm.MaxHealth / 2) + 1, new List<GameEvent>());
            gorm.BeginPhase2(new List<GameEvent>());
        });

    [Theory]
    [InlineData(GormAttack.Hammer, GormState.WindingUp, 0.6f)]
    [InlineData(GormAttack.Hammer, GormState.Stuck, 0.5f)]
    [InlineData(GormAttack.Swing, GormState.WindingUp, 0.6f)]
    [InlineData(GormAttack.Swing, GormState.Swinging, 0.5f)]
    [InlineData(GormAttack.Throw, GormState.WindingUp, 0.7f)]
    public void Dying_in_a_blow_he_comes_to_rest_without_a_jump(GormAttack attack, GormState state, float progress) =>
        AssertTakenOver(attack, state, progress, gorm => gorm.TakeDamage(gorm.MaxHealth, new List<GameEvent>()));

    // Breaks the attack off at `progress` of `state`: while he comes out of it no tick may jump (0.6 m is about half the
    // largest step of the blows themselves) and club and forearms stay out of his body, and once he is over it the pose is
    // exactly the one of the roar or of his rest - those stay as they were.
    private static void AssertTakenOver(GormAttack attack, GormState state, float progress, Action<Gorm> breakOff)
    {
        var broken = -1;
        var run = GormStrikeRun.Record(
            attack, phase2: false, attack == GormAttack.Throw ? 20f : 3f, state == GormState.Stuck ? NobodyHit : null,
            during: during =>
            {
                if (broken < 0 && during.Gorm.State == state && during.Gorm.StateProgress >= progress)
                {
                    broken = during.Samples.Count - 1;
                    breakOff(during.Gorm);
                }
            },
            after: GormAnimator.FadeTicks + 10);

        var samples = run.Samples;
        Assert.True(broken > 0, $"Never {progress} into {state}.");
        for (var i = broken + 1; i <= broken + GormAnimator.FadeTicks + 1; i++)
        {
            var jump = samples[i].Jump(samples[i - 1]);
            Assert.True(jump <= 0.6f, $"{i - broken} ticks after the break: {jump:0.00} m in one tick.");

            var (depth, where) = Penetration.Deepest(samples[i]);
            Assert.True(depth <= 0.02f, $"{i - broken} ticks after the break: {where} {depth:0.000} m deep.");
        }

        var settled = samples[broken + GormAnimator.FadeTicks + 2];
        Assert.Equal(GormStrikeRun.FramesOf(settled.Motion), settled.Frames);
    }

    // What the view reads to draw the chain overhead (issue #1768), over every tick of a real swing.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_chain_is_whirled_overhead_from_the_raised_arm_until_it_comes_down_where_the_sweep_begins(bool phase2)
    {
        const float Left = -MathF.PI / 2f;   // from his facing towards his right: straight out to his left
        var whole = GormStrikes.WhirlTurns * 2f * MathF.PI;
        var samples = Run(GormAttack.Swing, phase2, "hit").Samples;
        var angles = samples.Select(sample => GormStrikes.WhirlAngle(sample.Motion)).ToList();

        for (var i = 0; i < samples.Count; i++)
        {
            var raised = samples[i].State == GormState.WindingUp && samples[i].Motion.Progress >= GormPose.SwingArmRaised;
            Assert.True(raised == angles[i] is not null, $"Tick {i} ({samples[i].State}, {samples[i].Motion.Progress:0.00}): {angles[i]}.");
        }

        var whirled = angles.OfType<float>().ToList();
        var steps = whirled.Zip(whirled.Skip(1), (before, after) => after - before).ToList();
        var fastest = steps.Max();
        Assert.All(steps, step => Assert.True(step >= 0f, $"Turned back by {-step:0.00}."));
        Assert.InRange(whirled[0], Left - whole, Left - whole + fastest);
        Assert.Equal(Left, whirled[^1], 0.0001f);

        // It turns evenly; only the step onto the end is shorter. Then it waits there while the arm draws it down.
        var turning = steps.TakeWhile(step => step > fastest - 0.001f).Count();
        Assert.True(turning > 5, $"{turning} even steps.");
        var waiting = whirled.Count(angle => angle > Left - 0.0001f);
        Assert.InRange(waiting, 9, 10);
        Assert.All(steps.Skip(turning + 1), step => Assert.Equal(0f, step, 0.0001f));

        // The sweep takes over where the whirl ended.
        var sweep = samples.First(sample => sample.State == GormState.Swinging).Motion.SwingAngle;
        Assert.NotNull(sweep);
        Assert.InRange(sweep.Value, Left - 0.0001f, Left + 0.2f);
    }

    [Theory]
    [InlineData(GormAttack.Hammer, false)]
    [InlineData(GormAttack.Hammer, true)]
    [InlineData(GormAttack.Throw, false)]
    [InlineData(GormAttack.Throw, true)]
    public void No_other_blow_whirls_the_chain(GormAttack attack, bool phase2)
    {
        var samples = Run(attack, phase2, "hit").Samples;

        Assert.Contains(samples, sample => sample.State == GormState.WindingUp && sample.Motion.Progress >= GormPose.SwingArmRaised);
        Assert.All(samples, sample => Assert.Null(GormStrikes.WhirlAngle(sample.Motion)));
    }

    private static GormStrikeRun Run(GormAttack attack, bool phase2, string how) => GormStrikeRun.Record(
        attack,
        phase2,
        attack == GormAttack.Throw ? 20f : 3f,
        how switch { "stuck" => NobodyHit, "early" => QuickHook, _ => null });

    // How deep club and forearms are inside the parts they could run into, measured on the triangles of the model.
    private static class Penetration
    {
        private static readonly string[] Movers = [GormPose.Club, GormPose.ClubForearm, GormPose.ChainForearm];

        private static readonly string[] Solids =
            [GormPose.Torso, GormPose.Head, GormPose.ThighClubSide, GormPose.ShinClubSide, GormPose.ThighChainSide, GormPose.ShinChainSide];

        private static readonly IReadOnlyDictionary<string, Vector3[]> Mesh =
            GlbVertices.TrianglesOfParts(File.ReadAllBytes(RepositoryFiles.Find("assets/models/gorm.glb")));

        // Corners, edge middles and triangle middles of the movers.
        private static readonly Dictionary<string, Vector3[]> Points = Movers.ToDictionary(mover => mover, mover => Spread(Mesh[mover]));

        /// <summary>The middle of the head with its iron mask, around the head's pivot.</summary>
        public static Vector3 HeadMiddle { get; } =
            (Mesh[GormPose.Head].Aggregate(Vector3.Min) + Mesh[GormPose.Head].Aggregate(Vector3.Max)) / 2f;

        public static (float Depth, string Where) Deepest(GormStrikeRun.Sample sample)
        {
            var deepest = (Depth: 0f, Where: "nothing");
            foreach (var solid in Solids)
            {
                Matrix4x4.Invert(sample.Frames[GormPose.IndexOf(solid)], out var into);
                var body = Mesh[solid];
                var min = body.Aggregate(Vector3.Min);
                var max = body.Aggregate(Vector3.Max);
                foreach (var mover in Movers)
                {
                    var frame = sample.Frames[GormPose.IndexOf(mover)] * into;
                    foreach (var point in Points[mover])
                    {
                        var local = Vector3.Transform(point, frame);
                        if (local.X < min.X || local.Y < min.Y || local.Z < min.Z || local.X > max.X || local.Y > max.Y || local.Z > max.Z
                            || !Inside(body, local))
                        {
                            continue;
                        }

                        var depth = Distance(body, local);
                        if (depth > deepest.Depth)
                        {
                            deepest = (depth, $"{mover} in {solid}");
                        }
                    }
                }
            }

            return deepest;
        }

        private static Vector3[] Spread(Vector3[] mesh) => Enumerable.Range(0, mesh.Length / 3).SelectMany(i =>
        {
            var (a, b, c) = (mesh[i * 3], mesh[(i * 3) + 1], mesh[(i * 3) + 2]);
            return new[] { a, b, c, (a + b) / 2f, (b + c) / 2f, (c + a) / 2f, (a + b + c) / 3f };
        }).Distinct().ToArray();

        // Two out of three rays cross the surface an odd number of times (the parts are not all watertight).
        private static bool Inside(Vector3[] mesh, Vector3 point)
        {
            var votes = 0;
            foreach (var direction in new[]
            {
                Vector3.Normalize(new(1f, 0.013f, 0.007f)), Vector3.Normalize(new(0.011f, 1f, 0.017f)), Vector3.Normalize(new(0.009f, 0.015f, 1f)),
            })
            {
                var hits = 0;
                for (var i = 0; i < mesh.Length; i += 3)
                {
                    var e1 = mesh[i + 1] - mesh[i];
                    var e2 = mesh[i + 2] - mesh[i];
                    var p = Vector3.Cross(direction, e2);
                    var det = Vector3.Dot(e1, p);
                    if (MathF.Abs(det) < 1e-9f)
                    {
                        continue;
                    }

                    var t = point - mesh[i];
                    var u = Vector3.Dot(t, p) / det;
                    var q = Vector3.Cross(t, e1);
                    var v = Vector3.Dot(direction, q) / det;
                    if (u >= 0f && v >= 0f && u + v <= 1f && Vector3.Dot(e2, q) / det > 0f)
                    {
                        hits++;
                    }
                }

                votes += hits % 2;
            }

            return votes >= 2;
        }

        // Distance to the nearest point of the surface.
        private static float Distance(Vector3[] mesh, Vector3 point)
        {
            var best = float.MaxValue;
            for (var i = 0; i < mesh.Length; i += 3)
            {
                best = MathF.Min(best, Vector3.DistanceSquared(point, Closest(point, mesh[i], mesh[i + 1], mesh[i + 2])));
            }

            return MathF.Sqrt(best);
        }

        private static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            var ab = b - a;
            var ac = c - a;
            var n = Vector3.Cross(ab, ac);
            var area = n.LengthSquared();
            if (area > 1e-12f)
            {
                var projected = p - (n * (Vector3.Dot(p - a, n) / area));
                var v = Vector3.Dot(Vector3.Cross(projected - a, ac), n) / area;
                var w = Vector3.Dot(Vector3.Cross(ab, projected - a), n) / area;
                if (v >= 0f && w >= 0f && v + w <= 1f)
                {
                    return projected;
                }
            }

            Vector3 OnEdge(Vector3 from, Vector3 to)
            {
                var line = to - from;
                return from + (line * Math.Clamp(Vector3.Dot(p - from, line) / MathF.Max(line.LengthSquared(), 1e-12f), 0f, 1f));
            }

            var best = OnEdge(a, b);
            foreach (var other in new[] { OnEdge(b, c), OnEdge(c, a) })
            {
                if (Vector3.DistanceSquared(p, other) < Vector3.DistanceSquared(p, best))
                {
                    best = other;
                }
            }

            return best;
        }
    }
}
