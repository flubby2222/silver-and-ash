using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The "cloak" before a spit (issue #1482). The fights are the game's: the world ticks, every tick's events go to
/// <see cref="BatMotion.OnEvent"/> and then <see cref="BatMotion.Tick"/> - the order of the game loop - and the figure
/// is the model of the game posed with what <see cref="BatMotion.Posture"/> says.
/// </summary>
public class BatCloakTests
{
    // The cloak counts as open when the figure is this much wider than at the shot, as shut while it is not.
    private const float OpenRatio = 1.3f;

    // The widest the seam of the skin may open in the cloak (metres): the worst of the design (issue #1482).
    private const float SeamLimit = 0.028f;

    private static readonly Level Hall = LevelParser.Parse(string.Join('\n',
        "#######", "#..P..#", "#.....#", "#.....#", "#.....#", "#.....#", "#.....#", "#..B..#", "#######"));

    private static readonly Model Bat3d = Model.Load();

    private static Balance WindUp(float seconds) =>
        Balance.Default with { Bat = Balance.Default.Bat with { SpitWindUpTime = seconds } };

    [Theory]
    [InlineData(0.4f)]
    [InlineData(0.65f)]
    public void The_cloak_stays_shut_until_the_shot_and_rips_open_with_it(float windUpSeconds)
    {
        var fight = new Fight(WindUp(windUpSeconds));
        var warned = fight.RunTo<BatSpitWindUp>();
        var widths = new List<float> { Width(fight.Posture()) };
        while (!fight.Step().OfType<BatSpat>().Any())
        {
            widths.Add(Width(fight.Posture()));
        }

        var shot = fight.Tick;
        widths.Add(Width(fight.Posture()));
        Assert.Equal(SimulationClock.SecondsToTicks(windUpSeconds), shot - warned);

        // Shut: from the middle of the warning on it is far narrower than the flying bat, up to and with the shot.
        var closed = widths[^1];
        var flying = Width(BatPose.Posture(BatStance.Hovering, 0f));
        Assert.True(closed < 0.6f * flying, $"At the shot it is {closed} m wide, flying {flying} m: not shut.");
        Assert.All(widths.Skip((widths.Count / 2) + 1), width => Assert.True(width < closed * OpenRatio, $"{width} m before the shot: open too early."));

        // Open: the very next tick.
        fight.Step();
        var opened = Width(fight.Posture());
        Assert.True(opened > closed * OpenRatio, $"One tick after the shot it is {opened} m wide, at the shot {closed} m.");
    }

    [Fact]
    public void After_the_shot_it_is_back_in_its_wing_beat_after_twelve_ticks()
    {
        var fight = new Fight(Balance.Default);
        fight.RunTo<BatSpat>();

        for (var tick = 1; tick < BatCloakPose.EndTick - BatCloakPose.ShotTick; tick++)
        {
            fight.Step();
        }

        Assert.NotEqual(fight.Beat(), fight.Posture());
        fight.Step();
        Assert.Equal(fight.Beat(), fight.Posture());
    }

    // The values of the design (design/proben/animation/ausholposen-1026/runde2/fledermaus.py, Entwurf B) at its keys.
    // Body, head, jaw, inner up, outer up, inner back, skin twist, split, rise, forward.
    [Theory]
    [InlineData(3f, 20f, -14f, -25f, 42f, 12f, 0f, 25f, 0f, 0.06f, 0f)]
    [InlineData(9f, -25f, 35f, -65f, -62f, -20f, -70f, 20f, 14f, -0.02f, 0f)]
    [InlineData(24f, -30f, 46f, -70f, -60f, -14f, -66f, 20f, 14f, 0.05f, -0.06f)]
    [InlineData(27f, 48f, -40f, -70f, -20f, -18f, 0f, 40f, 0f, 0.02f, 0.10f)]
    public void The_shape_follows_the_design_at_its_keys(
        float tick, float body, float head, float jaw, float innerUp, float outerUp, float innerBack, float twist,
        float split, float rise, float forward)
    {
        var posture = BatCloakPose.At(tick, 0f, tick * BatCloakPose.BeatPerTick);

        var expected = new BatAngles(body, head, jaw, innerUp, outerUp, innerBack, 0f, twist, split);
        var actual = new[]
        {
            posture.Angles.Body, posture.Angles.Head, posture.Angles.Jaw, posture.Angles.InnerUp, posture.Angles.OuterUp,
            posture.Angles.InnerBack, posture.Angles.OuterBack, posture.Angles.InnerTwist, posture.Angles.Split,
            posture.Rise, posture.Forward,
        };
        float[] wanted =
        [
            expected.Body, expected.Head, expected.Jaw, expected.InnerUp, expected.OuterUp, expected.InnerBack,
            expected.OuterBack, expected.InnerTwist, expected.Split, rise, forward,
        ];
        Assert.All(actual.Zip(wanted), pair => Assert.Equal(pair.Second, pair.First, 0.001f));
    }

    [Fact]
    public void The_skin_never_opens_more_at_the_seam_than_in_the_design()
    {
        var widest = 0f;
        for (var phase = 0; phase < 8; phase++)
        {
            var start = phase * 2f * MathF.PI / 8f;
            for (var tick = 0; tick <= BatCloakPose.EndTick; tick++)
            {
                var posture = BatCloakPose.At(tick, start, start + (tick * BatCloakPose.BeatPerTick));
                Assert.Equal(0f, posture.Angles.OuterBack);
                widest = MathF.Max(widest, Bat3d.SeamGap(posture));
            }
        }

        Assert.True(widest <= SeamLimit, $"The seam opens {widest * 100f:0.0} cm.");
    }

    [Fact]
    public void The_right_wing_lies_in_front_of_the_left_one_in_the_closed_cloak()
    {
        var closed = BatCloakPose.At(BatCloakPose.ShotTick, 0f, 0f);
        var frames = Bat3d.Frames(closed);

        var left = Bat3d.Corners(BatPose.OuterWingLeft, frames).Average(corner => corner.Z);
        var right = Bat3d.Corners(BatPose.OuterWingRight, frames).Average(corner => corner.Z);

        Assert.True(right > left + 0.01f, $"Right wing at z {right}, left at {left}.");
    }

    [Fact]
    public void A_stun_in_the_warning_fades_into_the_wing_beat_without_a_jump()
    {
        var fight = HalfWarned(Balance.Default);
        var shut = fight.Posture();
        fight.World.ApplyStatus(fight.Bat, StatusKind.Stun, fight.World.Player);

        AssertFadesInto(fight, shut, () => fight.Beat());
        Assert.Equal(0f, fight.Bat.SpitWindUpProgress);
    }

    [Fact]
    public void A_stun_just_after_the_shot_fades_into_the_wing_beat_without_a_jump()
    {
        var fight = new Fight(Balance.Default);
        fight.RunTo<BatSpat>();
        fight.Step();
        fight.Step();
        var open = fight.Posture();
        fight.World.ApplyStatus(fight.Bat, StatusKind.Stun, fight.World.Player);

        AssertFadesInto(fight, open, () => fight.Beat());
    }

    [Fact]
    public void Dying_in_the_warning_fades_into_the_folded_wings_and_does_not_stay_in_the_cloak()
    {
        var fight = HalfWarned(Balance.Default);
        var shut = fight.Posture();
        fight.Bat.TakeDamage(fight.Bat.Health, []);

        AssertFadesInto(fight, shut, () => BatPose.Posture(BatStance.Diving, 0f));

        // The core keeps the warning of a dead bat; the figure must not.
        Assert.True(fight.Bat.SpitWindUpProgress > 0f);
    }

    [Fact]
    public void The_death_of_its_prey_in_the_warning_fades_into_the_wing_beat()
    {
        var fight = HalfWarned(Balance.Default);
        var shut = fight.Posture();
        fight.World.Player.TakeDamage(fight.World.Player.Health, []);

        AssertFadesInto(fight, shut, () => fight.Beat());
    }

    [Fact]
    public void A_screech_due_in_the_same_tick_as_the_shot_takes_over_after_the_shot_without_a_jump()
    {
        var bat = Balance.Default.Bat;
        var fight = new Fight(Balance.Default with { Bat = bat with { DiveInterval = bat.SpitInterval - (bat.SpitWindUpTime / 2f) } });
        fight.RunTo<BatSpat>();
        Assert.Equal(BatState.Screeching, fight.Bat.State);

        // The shot is still the closed cloak.
        var shot = fight.Posture();
        Assert.Equal(-66f, shot.Angles.InnerBack, 0.001f);
        AssertFadesInto(fight, shot, () => BatPose.Posture(BatStance.Screeching, 0f));
    }

    [Fact]
    public void A_hit_without_a_stun_leaves_the_warning_as_it_is()
    {
        var calm = HalfWarned(Balance.Default);
        var hit = HalfWarned(Balance.Default);
        hit.Bat.TakeDamage(1, []);

        for (var tick = 0; tick < BatCloakPose.EndTick; tick++)
        {
            calm.Step();
            hit.Step();
            Assert.Equal(calm.Posture().Angles, hit.Posture().Angles);
        }
    }

    [Fact]
    public void A_heavy_blow_holds_the_cloak_while_it_flies_and_the_shot_still_opens_it()
    {
        var fight = HalfWarned(Balance.Default);
        var shut = fight.Posture().Angles;
        fight.Bat.Knockback.Start(Vector3.UnitZ, 1f, 0.2f);

        while (fight.Bat.Knockback.IsActive)
        {
            fight.Step();
            Assert.Equal(shut.InnerBack, fight.Posture().Angles.InnerBack, 0.001f);
            Assert.Equal(shut.Body, fight.Posture().Angles.Body, 0.001f);
        }

        fight.RunTo<BatSpat>();
        var closed = Width(fight.Posture());
        fight.Step();
        Assert.True(Width(fight.Posture()) > closed * OpenRatio);
    }

    private static Fight HalfWarned(Balance balance)
    {
        var fight = new Fight(balance);
        while (fight.Bat.SpitWindUpProgress < 0.5f)
        {
            fight.Step();
        }

        return fight;
    }

    // The posture leaves `from` for the new stance in steps: no tick moves the figure further than the new stance moves
    // by itself in that tick (the hovering bat beats on) plus 45 % of the way between the two, and after FadeTicks it is
    // the new stance.
    private static void AssertFadesInto(Fight fight, BatPosture from, Func<BatPosture> target)
    {
        var start = Bat3d.Figure(from);
        var shown = start;
        var aim = Bat3d.Figure(target());
        for (var tick = 0; tick <= BatMotion.FadeTicks; tick++)
        {
            fight.Step();
            var now = Bat3d.Figure(fight.Posture());
            var nextAim = Bat3d.Figure(target());
            var whole = Distance(start, nextAim);
            var step = Distance(shown, now);
            var own = Distance(aim, nextAim);
            Assert.True(tick > 0 || whole > 0.3f, $"The new stance is only {whole} m away: the test would see no jump.");
            Assert.True(step < own + (0.45f * whole), $"Tick {tick} jumps {step} m; the way is {whole} m, the stance moves {own} m.");
            (shown, aim) = (now, nextAim);
        }

        Assert.Equal(target().Angles, fight.Posture().Angles);
    }

    private static float Distance(Vector3[] a, Vector3[] b) => a.Zip(b, Vector3.Distance).Max();

    private static float Width(BatPosture posture)
    {
        var xs = Bat3d.Figure(posture).Select(corner => corner.X).ToList();
        return xs.Max() - xs.Min();
    }

    private sealed class Fight
    {
        private readonly BatMotion _motion = new();

        public Fight(Balance balance)
        {
            World = new GameWorld(Hall, seed: 3, balance: balance);
            Bat = World.Bats[0];
        }

        public GameWorld World { get; }

        public Bat Bat { get; }

        public int Tick { get; private set; }

        private float Seconds => Tick * SimulationClock.SecondsPerTick;

        public IReadOnlyList<GameEvent> Step()
        {
            Tick++;
            World.Tick(PlayerInput.None);
            foreach (var gameEvent in World.Events)
            {
                _motion.OnEvent(gameEvent);
            }

            _motion.Tick(World.Bats, Seconds);
            return [.. World.Events];
        }

        public int RunTo<T>()
            where T : GameEvent
        {
            for (var tick = 0; tick < 20 * SimulationClock.TicksPerSecond; tick++)
            {
                if (Step().OfType<T>().Any())
                {
                    return Tick;
                }
            }

            throw new InvalidOperationException($"No {typeof(T).Name} in 20 s.");
        }

        public BatPosture Posture() => _motion.Posture(Bat, Seconds);

        public BatPosture Beat() => BatPose.Posture(BatStance.Hovering, BatMotion.BeatPhase(Bat.Id, Seconds));
    }

    // The bat model posed as the game poses it, without the yaw and place of the bat.
    private sealed class Model
    {
        private readonly Rig _rig;
        private readonly Vector3[][] _corners;
        private readonly (int Part, int Outer, List<(int Inner, int Out)> Pairs)[] _seams;

        private Model(Rig rig, Vector3[][] corners, (int, int, List<(int, int)>)[] seams)
        {
            _rig = rig;
            _corners = corners;
            _seams = seams;
        }

        public static Model Load()
        {
            var file = File.ReadAllBytes(RepositoryFiles.Find("assets/models/bat.glb"));
            var parts = GlbScene.Read(file);
            var meshes = GlbMeshes.Read(file);
            var pivots = BatPose.Parts.Select(part => parts.Single(glb => glb.Name == part.Name).Pivot).ToArray();
            var rig = new Rig(BatPose.Parts, pivots);
            var corners = BatPose.Parts.Select((part, i) => meshes[part.Name].Corners.Select(c => c - pivots[i]).ToArray()).ToArray();

            // The seam: corners of the inner and the outer wing that lie on each other in the file.
            var seams = new[] { (BatPose.InnerWingLeft, BatPose.OuterWingLeft), (BatPose.InnerWingRight, BatPose.OuterWingRight) }
                .Select(wing =>
                {
                    var inner = rig.Names.ToList().IndexOf(wing.Item1);
                    var outer = rig.Names.ToList().IndexOf(wing.Item2);
                    var a = meshes[wing.Item1].Corners;
                    var b = meshes[wing.Item2].Corners;
                    var pairs = Enumerable.Range(0, a.Count)
                        .Select(i => (Inner: i, Out: Enumerable.Range(0, b.Count).MinBy(j => Vector3.Distance(a[i], b[j]))))
                        .Where(pair => Vector3.Distance(a[pair.Inner], b[pair.Out]) < 0.006f)
                        .ToList();
                    Assert.NotEmpty(pairs);
                    return (inner, outer, pairs);
                })
                .ToArray();
            return new Model(rig, corners, seams);
        }

        public Matrix4x4[] Frames(BatPosture posture)
        {
            var turns = new Matrix4x4[_rig.Count];
            var frames = new Matrix4x4[_rig.Count];
            BatPose.Turns(posture.Angles, turns);
            _rig.Pose(turns, Matrix4x4.CreateTranslation(posture.Side, posture.Rise, posture.Forward), frames);
            return frames;
        }

        public IEnumerable<Vector3> Corners(string part, Matrix4x4[] frames)
        {
            var index = _rig.Names.ToList().IndexOf(part);
            return _corners[index].Select(corner => Vector3.Transform(corner, frames[index]));
        }

        public Vector3[] Figure(BatPosture posture)
        {
            var frames = Frames(posture);
            return _corners.SelectMany((part, i) => part.Select(corner => Vector3.Transform(corner, frames[i]))).ToArray();
        }

        public float SeamGap(BatPosture posture)
        {
            var frames = Frames(posture);
            return _seams.Max(seam => seam.Pairs.Max(pair => Vector3.Distance(
                Vector3.Transform(_corners[seam.Part][pair.Inner], frames[seam.Part]),
                Vector3.Transform(_corners[seam.Outer][pair.Out], frames[seam.Outer]))));
        }
    }
}
