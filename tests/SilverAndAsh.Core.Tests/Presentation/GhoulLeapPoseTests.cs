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

        private void Frame()
        {
            const float seconds = SimulationClock.SecondsPerTick;
            _gait = GhoulGait.Advance(_gait.Phase, _gait.Crawl, GhoulGait.SpeedOf(Ghoul.Velocity), GhoulGait.SecondsOf(Ghoul, seconds));
            _gait.Phase = GhoulGait.InStep(_gait.Phase, Ghoul.Leap, seconds);
            var posture = _strikes.Show(Ghoul, new GhoulMotion(Ghoul.WindUpProgress, 0f, _gait.Phase, _gait.Crawl), seconds);
            Place = Matrix4x4.CreateScale(Ghoul.SizeScale) * Matrix4x4.CreateRotationY(MathF.Atan2(Ghoul.Facing.X, Ghoul.Facing.Z))
                * Matrix4x4.CreateTranslation(Ghoul.ShownPosition);
            var (turns, frames) = (new Matrix4x4[GhoulPose.Parts.Count], new Matrix4x4[GhoulPose.Parts.Count]);
            posture.Turns(turns);
            _steps?.Hold(Ghoul, posture, Place, Body.Pivots, turns, seconds);
            new Rig(GhoulPose.Parts, Body.Pivots).Pose(turns, posture.Figure(0f, 0f), frames);
            Jump = Figure is null ? 0f : Enumerable.Range(0, frames.Length)
                .Max(part => Body.Corners[part].Max(corner => Vector3.Distance(Vector3.Transform(corner, Figure[part]), Vector3.Transform(corner, frames[part]))));
            Figure = frames;
        }
    }

    private static Shown Play(int seed = 1, bool holds = true)
    {
        var (world, ghoul) = Arena(seed: seed);
        return new Shown(world, ghoul, holds);
    }

    // How far the hands and feet that carry slide in one leap, at most in one tick.
    private static float Slide(Shown shown)
    {
        shown.RunTo(0);
        var most = 0f;
        for (var tick = 1; tick <= GhoulLeapMotion.EndsAt; tick++)
        {
            var before = Enumerable.Range(0, 4).Select(shown.Contact).ToArray();
            shown.Tick();
            for (var limb = 0; limb < 4; limb++)
            {
                var twin = shown.Ghoul.Leap!.IsMirrored ? limb ^ 1 : limb;
                if (GhoulLeapTable.Stands[twin].Any(stand => stand.From < tick && tick <= stand.To))
                {
                    var way = shown.Contact(limb) - before[limb];
                    most = MathF.Max(most, (way with { Y = 0f }).Length());
                }
            }
        }

        return most;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void What_carries_stands_still_in_the_whole_leap(int seed) => Assert.InRange(Slide(Play(seed)), 0f, Still);

    [Fact]
    public void Without_holding_them_hands_and_feet_would_slide() =>
        Assert.True(Enumerable.Range(1, 4).Max(seed => Slide(Play(seed, holds: false))) > Still);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Before_the_strike_no_hand_is_in_front_of_the_face(int seed)
    {
        var shown = Play(seed);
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
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void From_the_crawl_through_the_leap_into_the_crawl_nothing_jumps_and_nothing_sinks_into_the_floor(int seed)
    {
        var shown = Play(seed);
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
