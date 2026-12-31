using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.GhoulLeapTests;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The leap of the stronger ghoul as the game shows it (issue #1581): the world is played tick by tick and drawn once per tick as the view does
/// it - crawl in step, pose, hands and feet held. "Jump" is the longest way any corner of the model goes from one frame to the next, measured on
/// the figure itself.
/// </summary>
public class GhoulLeapPoseTests
{
    // The blow of the ghoul moves a corner 62 cm in a tick (GhoulStrikesTests); the leap stays below that, wherever it is broken off.
    private const float FastestJump = 0.6f;

    // A hand or foot that carries stays on its spot up to this much (metres).
    private const float Still = 0.03f;

    private sealed class Shown
    {
        private readonly GhoulStrikes _strikes = new();
        private readonly GhoulLeapSteps? _steps;
        private (float Phase, float Crawl) _gait;
        private GhoulPosture _posture = null!;

        public Shown(GameWorld world, Ghoul ghoul, bool holds = true)
        {
            (World, Ghoul, _steps) = (world, ghoul, holds ? new GhoulLeapSteps() : null);
            Frame();
        }

        public GameWorld World { get; }

        public Ghoul Ghoul { get; }

        public DyingGhoul Body { get; } = DyingGhoul.Of(strong: true);

        public Matrix4x4[] Figure { get; private set; } = null!;

        public Matrix4x4 Place { get; private set; }

        public float Jump { get; private set; }

        /// <summary>Whether a hand or foot is shown elsewhere than its pose says, and how far each one is (metres, in the world).</summary>
        public bool Holds { get; private set; }

        public Vector3[] Off { get; private set; } = [];

        public bool Carries(int limb) =>
            Ghoul is { IsDead: false, State: GhoulState.Leaping, Leap: { Phase: not GhoulLeapPhase.TurningBack } leap }
            && GhoulLeapTable.Stands[leap.IsMirrored ? limb ^ 1 : limb].Any(stand => leap.Ticks >= stand.From && leap.Ticks <= stand.To);

        public void Tick(Vector2 move = default)
        {
            Gameplay.GhoulLeapTests.Tick(World, Ghoul, move);
            Frame();
        }

        public void RunTo(int tick, Vector2 move = default)
        {
            for (var i = 0; i < 1200; i++)
            {
                Tick(move);
                if (Ghoul.State == GhoulState.Leaping && Ghoul.Leap!.Ticks == tick)
                {
                    return;
                }
            }

            Assert.Fail("It never came to that tick of a leap.");
        }

        /// <summary>Where hand or foot <paramref name="limb"/> touches the floor, in the world.</summary>
        public Vector3 Contact(int limb) => Vector3.Transform(GhoulLimbs.Contact(limb), Figure[GhoulLimbs.All[limb].Lower] * Place);

        public Vector3[] Corners(int part) => [.. Body.CornersAt(part, Figure[part])];

        public float Lowest() => Enumerable.Range(0, Figure.Length).Min(part => Body.CornersAt(part, Figure[part] * Place).Min(corner => corner.Y));

        /// <summary>Whether hands and feet are lifted if the figure is drawn half a metre deeper than it is.</summary>
        public bool LiftsWhatIsTooDeep()
        {
            var turns = new Matrix4x4[GhoulPose.Parts.Count];
            _posture.Turns(turns);
            var before = turns.ToArray();
            var holds = _steps!.Hold(Ghoul, _posture, Place * Matrix4x4.CreateTranslation(0f, -0.5f, 0f), Body.Pivots, turns, SimulationClock.SecondsPerTick);
            Assert.Equal(!holds, turns.SequenceEqual(before));
            return holds;
        }

        private void Frame()
        {
            const float seconds = SimulationClock.SecondsPerTick;
            _gait = GhoulGait.Advance(_gait.Phase, _gait.Crawl, GhoulGait.SpeedOf(Ghoul.Velocity), GhoulGait.SecondsOf(Ghoul, seconds));
            _gait.Phase = GhoulGait.InStep(_gait.Phase, Ghoul.Leap, seconds);
            var posture = _strikes.Show(Ghoul, new GhoulMotion(Ghoul.WindUpProgress, 0f, _gait.Phase, _gait.Crawl), seconds);
            _posture = posture;
            Place = Matrix4x4.CreateScale(Ghoul.SizeScale) * Matrix4x4.CreateRotationY(MathF.Atan2(Ghoul.Facing.X, Ghoul.Facing.Z))
                * Matrix4x4.CreateTranslation(Ghoul.ShownPosition);
            var (turns, frames) = (new Matrix4x4[GhoulPose.Parts.Count], new Matrix4x4[GhoulPose.Parts.Count]);
            posture.Turns(turns);
            var plain = new Matrix4x4[GhoulPose.Parts.Count];
            new Rig(GhoulPose.Parts, Body.Pivots).Pose(turns, posture.Figure(0f, 0f), plain);
            Holds = _steps?.Hold(Ghoul, posture, Place, Body.Pivots, turns, seconds) == true;
            new Rig(GhoulPose.Parts, Body.Pivots).Pose(turns, posture.Figure(0f, 0f), frames);
            Jump = Figure is null ? 0f : Enumerable.Range(0, frames.Length)
                .Max(part => Body.Corners[part].Max(corner => Vector3.Distance(Vector3.Transform(corner, Figure[part]), Vector3.Transform(corner, frames[part]))));
            Figure = frames;
            Off = [.. Enumerable.Range(0, 4).Select(limb => Contact(limb) - Vector3.Transform(GhoulLimbs.Contact(limb), plain[GhoulLimbs.All[limb].Lower] * Place))];
        }
    }

    /// <param name="holds">Whether hands and feet are held.</param>
    /// <param name="from">It announces the leap from this distance (metres).</param>
    private static Shown Play(bool holds = true, float from = 7f)
    {
        var (world, ghoul) = Arena(Leaping with { GhoulLeap = Leaping.GhoulLeap with { MaxDistance = from } });
        return new Shown(world, ghoul, holds);
    }

    // Once the leap has faded out of its hands and feet they are the crawl's alone again, whatever that does with them.
    [Fact]
    public void After_the_leap_it_lets_go_of_hands_and_feet()
    {
        var shown = Play();
        shown.RunTo(20);
        Assert.True(shown.LiftsWhatIsTooDeep(), "In the leap it holds them out of the floor.");
        for (var i = 0; shown.Ghoul.State == GhoulState.Leaping || shown.Holds; i++)
        {
            Assert.True(i < 300, "It never let go of them.");
            shown.Tick();
        }

        Assert.False(shown.LiftsWhatIsTooDeep());
    }

    // How far the hands and feet that carry slide in one leap, at most in one tick.
    private static float Slide(Shown shown, Vector2 move = default)
    {
        shown.RunTo(0);
        var most = 0f;
        for (var tick = 1; tick <= GhoulLeapMotion.EndsAt; tick++)
        {
            var before = Enumerable.Range(0, 4).Select(shown.Contact).ToArray();
            shown.Tick(move);
            for (var limb = 0; limb < 4; limb++)
            {
                var twin = shown.Ghoul.Leap!.IsMirrored ? limb ^ 1 : limb;
                if (GhoulLeapTable.Stands[twin].Any(stand => stand.From < tick && tick <= stand.To))
                {
                    // A foot that pushes off lifts from the floor as soon as its leg is at full stretch: from then on it no longer stands.
                    var way = shown.Contact(limb) - before[limb];
                    most = MathF.Max(most, way.Y > 0.03f ? 0f : (way with { Y = 0f }).Length());
                }
            }
        }

        return most;
    }

    [Theory]
    [InlineData(7f, 0f)]
    [InlineData(5.5f, 0f)]
    [InlineData(4.7f, 0f)]
    [InlineData(7f, 1f)]
    [InlineData(4.7f, -1f)]
    public void What_carries_stands_still_in_the_whole_leap(float from, float walksAside) =>
        Assert.InRange(Slide(Play(from: from), new Vector2(walksAside, 0f)), 0f, Still);

    [Fact]
    public void Without_holding_them_hands_and_feet_would_slide() =>
        Assert.True(Slide(Play(holds: false, from: 5f)) > Still);

    // The spot has a height, too: from the bow into the crouch the carrying hand is 7 cm off its pose upwards.
    [Theory]
    [InlineData(5.5f, 0f)]
    [InlineData(4.7f, 0f)]
    [InlineData(5.5f, 1f)]
    public void What_carries_stays_as_high_as_it_was_set_down(float from, float walksAside)
    {
        var shown = Play(from: from);
        shown.RunTo(0);
        var (height, carried) = (new float?[4], 0);
        for (var tick = 1; tick <= GhoulLeapMotion.EndsAt; tick++)
        {
            shown.Tick(new Vector2(walksAside, 0f));
            for (var limb = 0; limb < 4; limb++)
            {
                if (!shown.Carries(limb))
                {
                    height[limb] = null;
                    continue;
                }

                height[limb] ??= shown.Contact(limb).Y;
                Assert.Equal(height[limb]!.Value, shown.Contact(limb).Y, 0.01f);
                carried += MathF.Abs(shown.Off[limb].Y) > 0.05f ? 1 : 0;
            }
        }

        Assert.True(carried > 0, "None was off its pose in height: nothing was tested.");
    }

    [Theory]
    [InlineData(7f)]
    [InlineData(5.5f)]
    [InlineData(4.7f)]
    public void A_hand_or_foot_is_back_in_its_pose_before_it_is_set_down_again(float from)
    {
        var shown = Play(from: from);
        shown.RunTo(0);
        var (setDown, wasOff) = (0, new bool[4]);
        for (var tick = 1; tick <= GhoulLeapMotion.EndsAt; tick++)
        {
            var before = Enumerable.Range(0, 4).Select(limb => (Carries: shown.Carries(limb), Off: shown.Off[limb].Length())).ToArray();
            shown.Tick();
            for (var limb = 0; limb < 4; limb++)
            {
                wasOff[limb] |= before[limb].Off > 0.01f;
                if (shown.Carries(limb) && !before[limb].Carries)
                {
                    Assert.True(before[limb].Off < 0.005f, $"{limb}: still {before[limb].Off:0.000} m off when it is set down in tick {tick}.");
                    setDown += wasOff[limb] ? 1 : 0;
                }
            }
        }

        Assert.True(setDown > 1, "None was off its pose before: nothing was tested.");
    }

    // Bowing after a player who walks aside, the elbow of the carrying arm comes down low: it must not be thrown to the other side.
    [Theory]
    [InlineData(7f)]
    [InlineData(5.5f)]
    [InlineData(4.7f)]
    public void While_it_crouches_after_a_player_who_walks_aside_no_elbow_is_thrown_over(float from)
    {
        var shown = Play(from: from);
        shown.RunTo(0, Vector2.UnitX);
        for (var tick = 1; tick < GhoulLeapMotion.TakesOffAt; tick++)
        {
            shown.Tick(Vector2.UnitX);
            Assert.True(shown.Jump < 0.4f, $"{shown.Jump:0.000} m in tick {tick}.");
        }
    }

    [Theory]
    [InlineData(7f)]
    [InlineData(4.7f)]
    public void What_a_lifted_hand_or_foot_was_off_its_pose_fades_out_in_six_ticks(float from)
    {
        var shown = Play(from: from);
        var (lifted, off, faded) = (new int[4], new float[4], 0);
        for (var i = 0; i < 600 && !(shown.Ghoul.Leap!.Phase == GhoulLeapPhase.None && faded > 0); i++)
        {
            shown.Tick();
            if (!shown.Holds)
            {
                Assert.All(shown.Off, way => Assert.Equal(0f, way.Length(), 0.0001f));
            }

            for (var limb = 0; limb < 4; limb++)
            {
                if (shown.Carries(limb))
                {
                    (lifted[limb], off[limb]) = (0, shown.Off[limb].Length());
                    continue;
                }

                var left = MathF.Max(0f, 1f - (++lifted[limb] / 6f));
                left = left * left * (3f - (2f * left));
                if (shown.Contact(limb).Y > shown.Ghoul.Position.Y)   // deeper, it is also kept from hanging below the figure
                {
                    Assert.True(shown.Off[limb].Length() < (off[limb] * left) + 0.03f, $"{limb}: {shown.Off[limb]}, {off[limb]} m, tick {shown.Ghoul.Leap!.Ticks}, {lifted[limb]}, {shown.Contact(limb).Y}");
                }

                if (off[limb] > 0.08f && lifted[limb] == 2)
                {
                    Assert.True(shown.Off[limb].Length() > off[limb] * 0.4f, "It was gone at once.");
                    faded++;
                }
            }
        }

        Assert.True(faded > 0, "None was off its pose: nothing was tested.");
        Assert.False(shown.Holds);
    }

    [Theory]
    [InlineData(25)]
    [InlineData(41)]
    [InlineData(72)]
    [InlineData(85)]
    public void Stopped_on_the_floor_no_hand_or_foot_gets_under_it(int tick)
    {
        var shown = Play();
        shown.RunTo(tick);
        shown.Ghoul.Stagger.Start(Reeling, 0);
        for (var i = 0; i < 60; i++)
        {
            shown.Tick();
            Assert.All(Enumerable.Range(0, 4), limb => Assert.True(!shown.Holds || shown.Contact(limb).Y > -0.03f, $"{limb}: {shown.Contact(limb).Y:0.000} m, {i} ticks after."));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Falling_out_of_the_air_it_only_loses_what_it_was_off_its_pose(bool dies)
    {
        var shown = Play(from: 5f);
        shown.RunTo(GhoulLeapMotion.TakesOffAt + 4);
        if (dies)
        {
            shown.Ghoul.TakeDamage(10_000_000, []);
        }
        else
        {
            shown.World.ApplyStatus(shown.Ghoul, StatusKind.Stun, shown.World.Player);
        }

        for (var i = 0; i < 40 && (dies || i == 0 || shown.Ghoul.Leap!.IsFalling); i++)
        {
            var before = shown.Off.Select(way => way.Length()).ToArray();
            shown.Tick();
            Assert.All(Enumerable.Range(0, 4), limb => Assert.InRange(shown.Off[limb].Length(), 0f, before[limb] + 0.002f));
        }
    }

    // In the flight its feet are kept from hanging below it, for the landing. Torn out of it they hang as its pose has them.
    [Theory]
    [InlineData(56, false)]
    [InlineData(60, false)]
    [InlineData(64, false)]
    [InlineData(60, true)]
    public void Torn_out_of_the_air_its_feet_hang_down_as_in_its_pose(int tick, bool dies)
    {
        var shown = Play(from: 4.7f);
        shown.RunTo(tick);
        Assert.True(shown.Off.Max(way => way.Length()) > 0.02f, "Its feet are not kept up: nothing is tested.");
        if (dies)
        {
            shown.Ghoul.TakeDamage(10_000_000, []);
        }
        else
        {
            shown.World.ApplyStatus(shown.Ghoul, StatusKind.Stun, shown.World.Player);
        }

        var falls = 0;
        for (shown.Tick(); shown.Ghoul.Leap!.IsFalling && falls < 60; shown.Tick())
        {
            falls++;
            Assert.False(shown.Holds, $"Held {falls} ticks after.");
        }

        Assert.InRange(falls, 3, 59);
    }

    [Fact]
    public void Stopped_it_does_not_lose_at_once_what_it_was_off_its_pose()
    {
        var shown = Play(from: 4.7f);
        var most = 0;
        for (var i = 0; shown.Off[most].Length() < 0.05f || shown.Ghoul.Leap!.Phase != GhoulLeapPhase.Announcing; i++)
        {
            Assert.True(i < 1200, "No hand or foot was off its pose: nothing was tested.");
            shown.Tick();
            most = Enumerable.Range(0, 4).MaxBy(limb => shown.Off[limb].Length());
        }

        var before = shown.Off[most].Length();
        shown.Ghoul.Stagger.Start(Reeling, 0);
        for (var tick = 1; tick <= 3; tick++)
        {
            shown.Tick();
            Assert.True(shown.Off[most].Length() > before * 0.3f, $"{shown.Off[most].Length():0.000} of {before:0.000} m left after {tick} ticks.");
        }
    }

    [Fact]
    public void Pushed_far_off_its_spot_a_hand_is_set_down_anew()
    {
        var shown = Play();
        shown.RunTo(15);
        shown.Ghoul.Knockback.Start(shown.Ghoul.Position - shown.World.Player.Position, 1.5f, 0.2f);
        for (var i = 0; i < 12; i++)
        {
            shown.Tick();
            Assert.All(shown.Off, way => Assert.InRange(way.Length(), 0f, 0.36f * shown.Ghoul.SizeScale));
        }
    }

    [Fact]
    public void As_long_as_it_only_crawls_nothing_is_held()
    {
        var (world, ghoul) = Arena(Leaping with { GhoulLeap = Leaping.GhoulLeap with { Chance = 0f } });
        var shown = new Shown(world, ghoul);
        for (var i = 0; i < 120; i++)
        {
            shown.Tick();
            Assert.False(shown.Holds);
        }
    }

    // What neither changes sides nor turns to one in a mirrored leap: the trunk, the neck, how deep it crouches.
    private static readonly int[] Middle = [0, 1, 2, 13, 19];

    private static void AssertMiddle(Func<int, float> expected, Ghoul ghoul)
    {
        var values = GhoulLeapPose.Posture(ghoul.Leap!, default).CopyValues();
        Assert.All(Middle, place => Assert.Equal(expected(place), values[place], 0.01f));
    }

    [Theory]
    [InlineData(7f)]
    [InlineData(5.5f)]
    [InlineData(4.7f)]
    public void It_crouches_as_was_designed_for_the_distance_from_which_it_leaps(float from)
    {
        var shown = Play(from: from);
        shown.RunTo(20);
        var (near, middle, far) = (GhoulLeapTable.FromNear[20], GhoulLeapTable.Miss[20], GhoulLeapTable.FromFar[20]);
        var way = (from - GhoulLeapMotion.Near) / (GhoulLeapMotion.Far - GhoulLeapMotion.Near);
        Assert.Equal(way, shown.Ghoul.Leap!.Far, 0.1f);

        way = shown.Ghoul.Leap.Far;
        AssertMiddle(
            place => way < 0.5f ? float.Lerp(near[place], middle[place], way / 0.5f) : float.Lerp(middle[place], far[place], (way - 0.5f) / 0.5f),
            shown.Ghoul);
    }

    // A leap announced from `distance`, `ticks` ticks old, out of the stride in which the one or the other arm is free.
    private static GhoulLeap Leap(bool mirrored, float distance, int ticks)
    {
        var leap = new GhoulLeap(Leaping.GhoulLeap, 1);
        for (var i = 0; leap.WouldBeMirrored != mirrored; i++)
        {
            Assert.True(i < 1000, "It never sets down the other hand.");
            leap.Moves(1f);
        }

        leap.Announce(distance, 0f);
        for (var tick = 0; tick < ticks; tick++)
        {
            leap.Step();
        }

        return leap;
    }

    private static void AssertPose(Func<int, float> expected, GhoulPosture posture) =>
        Assert.All(posture.CopyValues().Select((value, place) => (value, place)), part => Assert.Equal(expected(part.place), part.value, 0.001f));

    [Theory]
    [InlineData(0f)]
    [InlineData(0.2f)]
    [InlineData(0.5f)]
    [InlineData(0.8f)]
    [InlineData(1f)]
    public void Every_part_is_where_the_design_has_it_for_that_distance(float far)
    {
        for (var tick = 0; tick < GhoulLeapTable.FromNear.Length; tick++)
        {
            var (near, middle, wide) = (GhoulLeapTable.FromNear[tick], GhoulLeapTable.Miss[tick], GhoulLeapTable.FromFar[tick]);
            AssertPose(
                place => far < 0.5f ? float.Lerp(near[place], middle[place], far * 2f) : float.Lerp(middle[place], wide[place], (far * 2f) - 1f),
                GhoulLeapPose.Posture(Leap(false, float.Lerp(GhoulLeapMotion.Near, GhoulLeapMotion.Far, far), tick), default));
        }
    }

    [Fact]
    public void After_the_landing_what_is_left_of_the_leap_lies_on_top_of_the_crawl()
    {
        var motion = new GhoulMotion(0f, 0f, 0.4f, 1f);
        var crawl = GhoulPosture.Of(motion).CopyValues();
        for (var tick = GhoulLeapMotion.LandsAt; tick <= GhoulLeapMotion.EndsAt; tick++)
        {
            var leap = Leap(false, 5.5f, tick);
            leap.Land();
            AssertPose(place => GhoulLeapTable.Miss[tick][place] + (tick > GhoulLeapMotion.LandsAt ? crawl[place] : 0f), GhoulLeapPose.Posture(leap, motion));
        }

        var bows = Leap(false, 5.5f, GhoulLeapMotion.EndsAt - 5);
        bows.TurnBack();
        AssertPose(place => crawl[place], GhoulLeapPose.Posture(bows, motion));
    }

    // Seen in a mirror, but for the few centimetres by which the model itself is not alike on both sides.
    [Theory]
    [InlineData(20)]
    [InlineData(56)]
    [InlineData(-1)]
    public void Out_of_the_other_stride_everything_is_mirrored(int tick)
    {
        var pivots = DyingGhoul.Of(strong: true).Pivots;
        Vector3[] Hands(bool mirrored)
        {
            var leap = Leap(mirrored, 5.5f, Math.Max(0, tick));
            var posture = tick < 0 ? GhoulLeapPose.Falling(leap) : GhoulLeapPose.Posture(leap, default);
            var (turns, frames) = (new Matrix4x4[GhoulPose.Parts.Count], new Matrix4x4[GhoulPose.Parts.Count]);
            posture.Turns(turns);
            new Rig(GhoulPose.Parts, pivots).Pose(turns, posture.Figure(0f, 0f), frames);
            return [.. Enumerable.Range(0, 4).Select(limb => Vector3.Transform(GhoulLimbs.Contact(limb), frames[GhoulLimbs.All[limb].Lower]))];
        }

        var (one, other) = (Hands(false), Hands(true));
        Assert.All(Enumerable.Range(0, 4), limb =>
        {
            var twin = other[limb ^ 1];
            Assert.True(Vector3.Distance(one[limb], twin with { X = -twin.X }) < 0.07f, $"{limb}: {one[limb]} and {twin}");
        });
        Assert.True(Vector3.Distance(one[0], other[1] with { X = -other[1].X }) * 2f < Vector3.Distance(one[0], other[0] with { X = one[0].X }), "Both sides are alike: nothing was tested.");
    }

    // Torn out of the air it is drawn in: trunk up, head back, arms and legs under it.
    [Fact]
    public void Falling_it_throws_its_trunk_up_and_draws_in_its_limbs()
    {
        var falling = GhoulLeapPose.Falling(Leap(false, 5.5f, 56)).CopyValues();
        var flying = GhoulLeapPose.Posture(Leap(false, 5.5f, 56), default).CopyValues();
        Assert.True(falling[0] > 0f && falling[2] < 0f && falling[13] > 0f, "The trunk is not up or the head not back.");
        foreach (var (upper, lower) in new[] { (3, 4), (5, 6), (7, 8), (9, 10) })
        {
            Assert.True(falling[upper] * falling[lower] < 0f, "An arm or a leg is not bent.");
            Assert.True(MathF.Abs(falling[upper] - flying[upper]) + MathF.Abs(falling[lower] - flying[lower]) > 5f, "It stays as in the flight.");
        }

        Assert.True(falling[15] < 0f && falling[18] < 0f, "It does not turn away.");
    }

    [Theory]
    [InlineData(0f, true)]
    [InlineData(1f, false)]
    public void With_the_strike_it_goes_over_into_the_pose_of_a_hit_only_if_it_hits(float walksAside, bool hits)
    {
        var shown = Play();
        shown.RunTo(GhoulLeapMotion.StrikesAt - 1, new Vector2(walksAside, 0f));
        AssertMiddle(place => GhoulLeapTable.Miss[GhoulLeapMotion.StrikesAt - 1][place], shown.Ghoul);
        for (var tick = GhoulLeapMotion.StrikesAt; tick <= GhoulLeapMotion.LandsAt; tick++)
        {
            shown.Tick(new Vector2(walksAside, 0f));
            Assert.Equal(hits, shown.Ghoul.Leap!.HasHit);
            var done = hits ? MathF.Min((tick - GhoulLeapMotion.StrikesAt + 1) / 4f, 1f) : 0f;
            AssertMiddle(
                place => float.Lerp(GhoulLeapTable.Miss[tick][place], GhoulLeapTable.Hit[tick - GhoulLeapTable.HitFrom][place], done), shown.Ghoul);
        }
    }

    [Theory]
    [InlineData(7f)]
    [InlineData(5.5f)]
    [InlineData(4.7f)]
    public void Before_the_strike_no_hand_is_in_front_of_the_face(float from)
    {
        var shown = Play(from: from);
        shown.RunTo(12);   // before that a hand of the crawl may still be on its way back
        while (shown.Ghoul.Leap!.Ticks < GhoulLeapTable.HitFrom)
        {
            var head = shown.Corners(GhoulBody.Head);
            var (chin, face) = (head.Min(corner => corner.Y), head.Max(corner => corner.Z));
            foreach (var arm in new[] { GhoulBody.ForearmLeft, GhoulBody.ForearmRight })
            {
                Assert.DoesNotContain(
                    shown.Corners(arm), corner => corner.Y > chin && corner.Z > face && MathF.Abs(corner.X) < 0.12f);
            }

            shown.Tick();
        }
    }

    [Theory]
    [InlineData(7f)]
    [InlineData(5.5f)]
    [InlineData(4.7f)]
    public void From_the_crawl_through_the_leap_into_the_crawl_nothing_jumps_and_nothing_sinks_into_the_floor(float from)
    {
        var shown = Play(from: from);
        shown.RunTo(0);
        Assert.InRange(shown.Jump, 0f, FastestJump);
        for (var i = 0; i < 180; i++)
        {
            shown.Tick(new Vector2(0f, -1f));
            Assert.True(shown.Jump < FastestJump, $"A corner jumped {shown.Jump:0.00} m, tick {shown.Ghoul.Leap!.Ticks} ({shown.Ghoul.State}).");
            Assert.True(shown.Lowest() > -0.12f, $"{shown.Lowest():0.00} m under the floor, tick {shown.Ghoul.Leap!.Ticks} ({shown.Ghoul.State}).");
        }
    }

    [Theory]
    [MemberData(nameof(Breaks))]
    public void Stopped_in_any_phase_it_goes_over_into_the_next_pose_without_a_jump(int tick, bool stuns)
    {
        var shown = Play();
        shown.RunTo(tick);
        if (stuns)
        {
            shown.World.ApplyStatus(shown.Ghoul, StatusKind.Stun, shown.World.Player);
        }
        else
        {
            shown.Ghoul.Stagger.Start(Reeling, 0);
        }

        for (var i = 0; i < 60; i++)
        {
            shown.Tick();
            Assert.True(shown.Jump < FastestJump, $"A corner jumped {shown.Jump:0.00} m, {i} ticks after it was stopped ({shown.Ghoul.State}).");
        }
    }

    public static TheoryData<int, bool> Breaks()
    {
        var data = new TheoryData<int, bool>();
        foreach (var tick in new[] { 5, 25, 41, 45, 55, 65, 69, 72, 85 })
        {
            data.Add(tick, true);
            data.Add(tick, false);
        }

        return data;
    }
}
