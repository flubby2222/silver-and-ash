using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The crypt warden's call of the ghouls (issue #1567, verdict of 2026-12-28: "for the call it raises both arms"), played
/// tick by tick in a real world and posed as the game draws it: it sinks, heaves both arms up, strains, tears them down as
/// the ghouls rise and comes back to the guard - also when the call breaks off on the way.
/// </summary>
public class CryptWardenCallTests
{
    private static readonly string[] Names = [.. CryptWardenLook.Parts.Select(part => part.Name)];

    private static readonly IReadOnlyDictionary<string, Vector3[]> Triangles =
        GlbVertices.TrianglesOfParts(File.ReadAllBytes(CryptWardenLookTests.Model(CryptWardenLook.FileName)));

    private static int Part(string name) => Array.IndexOf(Names, name);

    private static Matrix4x4[] Frames(WardenFilm film)
    {
        var frames = new Matrix4x4[Names.Length];
        CryptWardenSwing.Pose(film, WardenRecoilPlay.Pivots, frames);
        return frames;
    }

    private static Matrix4x4[] Call(float tick) => Frames(new WardenFilm(0f, tick, 1f));

    private static IEnumerable<float> CallTicks() =>
        Enumerable.Range(0, (int)CryptWardenSwing.CallEndTick + 1).Select(tick => (float)tick);

    // The fastest any corner of the figure moves within one tick of the blow's film: the measure of what is no jump.
    private static float FastestOfTheBlow() =>
        Enumerable.Range(1, (int)CryptWardenSwing.EndTick)
            .Max(tick => WardenRecoilPlay.Farthest(Frames(new WardenFilm(tick - 1)), Frames(new WardenFilm(tick))));

    private sealed record Shot(WardenFilm Film, Matrix4x4[] Frames, CryptWardenState State, bool Rose);

    private static Shot Look(WardenRecoilPlay play)
    {
        var film = play.Reactions.FilmOf(play.Warden);
        return new Shot(film, Frames(film), play.Warden.State, play.World.Events.Any(e => e is CryptWardenSummoned));
    }

    // A warden that has just begun to call.
    private static (WardenRecoilPlay Play, List<Shot> Shots) Calling()
    {
        var play = new WardenRecoilPlay(calls: true);
        var shots = new List<Shot> { Look(play) };
        for (var tick = 0; tick < 2000 && play.Warden.State != CryptWardenState.WindingUpSummon; tick++)
        {
            play.Tick();
            shots.Add(Look(play));
        }

        Assert.Equal(CryptWardenState.WindingUpSummon, play.Warden.State);
        return (play, shots);
    }

    private static void Watch(WardenRecoilPlay play, List<Shot> shots, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            play.Tick();
            shots.Add(Look(play));
        }
    }

    private static void AssertNoJump(IReadOnlyList<Shot> shots, string where)
    {
        var fastest = FastestOfTheBlow();
        for (var i = 1; i < shots.Count; i++)
        {
            var way = WardenRecoilPlay.Farthest(shots[i - 1].Frames, shots[i].Frames);
            Assert.True(way <= fastest, $"{where}: a jump of {way:0.000} m at shot {i} (film {shots[i].Film}), the blow moves at most {fastest:0.000} m a tick.");
        }
    }

    [Fact]
    public void The_film_of_the_call_follows_the_announcement_and_the_recovery_tick_by_tick()
    {
        var (play, shots) = Calling();
        var began = shots.Count - 1;
        Watch(play, shots, (int)CryptWardenSwing.CallEndTick + 10);

        var rose = shots.FindIndex(shot => shot.Rose);
        Assert.Equal((int)CryptWardenSwing.CallTicks, rose - began);
        Assert.Equal(CryptWardenSwing.CallTicks, shots[rose].Film.CallTick);

        // One tick of the film each tick, from the start to the end of the recovery, all of it shown.
        for (var i = began + 1; i < began + (int)CryptWardenSwing.CallEndTick; i++)
        {
            Assert.Equal(1f, shots[i].Film.CallWeight);
            Assert.Equal(1f, shots[i].Film.CallTick - shots[i - 1].Film.CallTick, 0.01f);
        }

        // Then the guard again.
        Assert.Equal(0f, shots[^1].Film.CallWeight);
        Assert.Equal(0f, shots[^1].Film.SwingTick);
        AssertNoJump(shots, "the whole call");
    }

    [Fact]
    public void The_call_starts_and_ends_in_the_guard()
    {
        var guard = Frames(new WardenFilm(0f));

        Assert.True(WardenRecoilPlay.Farthest(guard, Call(0f)) < 0.002f);
        Assert.True(WardenRecoilPlay.Farthest(guard, Call(CryptWardenSwing.CallEndTick)) < 0.002f);
    }

    [Fact]
    public void Both_arms_stand_above_the_head_while_he_holds_the_call_and_never_so_in_the_blow()
    {
        for (var tick = CryptWardenSwing.CallArmsUpTick; tick <= CryptWardenSwing.CallTicks; tick++)
        {
            var frames = Call(tick);
            var head = frames[Part("head")].Translation.Y;
            Assert.True(frames[Part("hand_l")].Translation.Y > head + 0.15f, $"The left arm is not up at tick {tick}.");
            Assert.True(frames[Part("hand_r")].Translation.Y > head + 0.15f, $"The right arm is not up at tick {tick}.");

            // The lantern crowns him: all of it above his head.
            Assert.True(Lowest(frames, "lantern") > Highest(frames, "head"), $"The lantern is not above the head at tick {tick}.");
        }

        foreach (var tick in CryptWardenLookTests.AllTicks())
        {
            var frames = Frames(new WardenFilm(tick));
            var head = frames[Part("head")].Translation.Y;
            Assert.False(
                frames[Part("hand_l")].Translation.Y > head && frames[Part("hand_r")].Translation.Y > head,
                $"The blow raises both arms at tick {tick}: the call would read as a blow.");
        }
    }

    [Fact]
    public void The_arms_are_up_within_a_second_and_the_foot_of_the_staff_strikes_the_floor_just_after_the_ghouls_rise()
    {
        Assert.True(CryptWardenSwing.CallArmsUpTick <= 60f);
        Assert.InRange(CryptWardenSwing.CallSlamTick - CryptWardenSwing.CallTicks, 5f, 12f);

        static float Foot(float tick) => Vector3.Transform(WardenRecoilPose.StaffFoot, Call(tick)[Part("pole")]).Y;
        Assert.InRange(Foot(CryptWardenSwing.CallSlamTick), -0.002f, 0.04f);
        Assert.True(Foot(CryptWardenSwing.CallTicks) > 1.2f, "The staff is not raised when the ghouls rise.");
    }

    [Fact]
    public void Nothing_of_him_goes_through_the_ceiling_the_floor_or_out_of_his_view_sphere_in_the_whole_call()
    {
        var centre = new Vector3(0f, CryptWardenLook.Height / 2f, 0f);
        foreach (var tick in CallTicks())
        {
            var frames = Call(tick);
            for (var part = 0; part < Names.Length; part++)
            {
                foreach (var corner in WardenRecoilPlay.Corners[part])
                {
                    var at = Vector3.Transform(corner, frames[part]);
                    Assert.True(at.Y < Cell.DefaultCeilingHeight - 0.03f, $"{Names[part]} reaches {at.Y:0.00} m at tick {tick}.");
                    Assert.True(at.Y > -0.002f, $"{Names[part]} sinks to {at.Y:0.000} m at tick {tick}.");
                    Assert.True(Vector3.Distance(at, centre) < CryptWardenLook.BoundingRadius, $"{Names[part]} leaves the view sphere at tick {tick}.");
                }
            }
        }
    }

    [Fact]
    public void The_feet_stay_the_legs_reach_them_and_the_elbows_keep_their_way()
    {
        var rest = Frames(new WardenFilm(0f));
        var pivots = WardenRecoilPlay.Pivots;
        foreach (var tick in CallTicks())
        {
            var frames = Call(tick);
            foreach (var (shin, foot) in new[] { ("shin_l", "foot_l"), ("shin_r", "foot_r") })
            {
                Assert.True(Vector3.Distance(rest[Part(foot)].Translation, frames[Part(foot)].Translation) < 1e-3f, $"{foot} moved at {tick}.");
                var ankle = Vector3.Transform(pivots[Part(foot)] - pivots[Part(shin)], frames[Part(shin)]);
                Assert.True(Vector3.Distance(ankle, frames[Part(foot)].Translation) < 0.002f, $"{shin} misses its foot at {tick}.");
            }

            foreach (var side in new[] { "l", "r" })
            {
                var (upper, fore, hand) = (Part($"upper_arm_{side}"), Part($"forearm_{side}"), Part($"hand_{side}"));
                var bend = Vector3.Cross(
                    frames[fore].Translation - frames[upper].Translation, frames[hand].Translation - frames[fore].Translation);
                var asBuilt = Vector3.TransformNormal(
                    Vector3.Cross(pivots[fore] - pivots[upper], pivots[hand] - pivots[fore]), frames[upper]);
                Assert.True(Vector3.Dot(Vector3.Normalize(bend), Vector3.Normalize(asBuilt)) > 0.5f, $"The {side} elbow bends the wrong way at {tick}.");

                // The arm stays in one piece.
                var elbow = Vector3.Transform(pivots[fore] - pivots[upper], frames[upper]);
                Assert.True(Vector3.Distance(elbow, frames[fore].Translation) < 0.002f, $"The {side} elbow comes apart at {tick}.");
            }
        }
    }

    [Fact]
    public void Arms_staff_and_lantern_cut_neither_head_nor_trunk_in_the_whole_call()
    {
        foreach (var tick in CallTicks().Where(tick => tick % 2 == 0 || (tick >= 118 && tick <= 140)))
        {
            AssertNothingCuts(Call(tick), $"tick {tick}");
        }
    }

    [Theory]
    [InlineData(10)]
    [InlineData(45)]
    [InlineData(100)]
    [InlineData(119)]
    public void A_stun_breaks_the_call_and_the_arms_give_way_into_the_guard_without_a_jump(int after)
    {
        var (play, shots) = Calling();
        Watch(play, shots, after);
        play.World.ApplyStatus(play.Warden, StatusKind.Stun, play.World.Player);
        var from = shots.Count - 1;
        Watch(play, shots, (int)CryptWardenReactions.CallBreakTicks + 6);

        AssertNoJump(shots.Skip(from - 3).ToList(), $"stunned {after} ticks into the call");
        Assert.Equal(0f, shots[^1].Film.CallWeight);
        Assert.True(WardenRecoilPlay.Farthest(shots[^1].Frames, Frames(new WardenFilm(0f))) < 0.002f, "Not back in the guard.");
        foreach (var shot in shots.Skip(from))
        {
            AssertNothingCuts(shot.Frames, $"giving way, {shot.Film}");
            var lowest = WardenRecoilPlay.Lowest(shot.Frames);
            Assert.True(lowest > -0.002f, $"Something sinks to {lowest:0.000} m giving way, {shot.Film}.");
        }
    }

    [Theory]
    [InlineData(132)]
    [InlineData(175)]
    public void A_stun_after_the_ghouls_rose_holds_him_as_he_is_and_the_call_runs_on_without_a_jump(int after)
    {
        // The recovery goes on once the stun is over: the pose stands as long as the warden does.
        var (play, shots) = Calling();
        Watch(play, shots, after);
        play.World.ApplyStatus(play.Warden, StatusKind.Stun, play.World.Player);
        var from = shots.Count - 1;
        Watch(play, shots, 240);

        AssertNoJump(shots.Skip(from - 3).ToList(), $"stunned {after} ticks into the call");
        Assert.Equal(0f, shots[^1].Film.CallWeight);
        Assert.True(WardenRecoilPlay.Farthest(shots[^1].Frames, Frames(new WardenFilm(0f))) < 0.002f, "Not back in the guard.");
    }

    [Fact]
    public void A_broken_call_gives_way_tick_by_tick_and_the_next_one_begins_anew()
    {
        var (play, shots) = Calling();
        Watch(play, shots, 60);
        play.World.ApplyStatus(play.Warden, StatusKind.Stun, play.World.Player);
        var from = shots.Count;
        Watch(play, shots, 40);

        // The first frame still shows it whole; then its weight falls to nothing, and nothing of it is left.
        for (var tick = 0; tick < 40; tick++)
        {
            var share = tick / CryptWardenReactions.CallBreakTicks;
            var expected = share < 1f ? new WardenFilm(0f, 60f, 1f - (share * share * (3f - (2f * share)))) : new WardenFilm(0f);
            var film = shots[from + tick].Film;
            Assert.Equal(expected.SwingTick, film.SwingTick);
            Assert.Equal(expected.CallTick, film.CallTick, 0.001f);
            Assert.Equal(expected.CallWeight, film.CallWeight, 0.001f);
        }

        play.Until(CryptWardenState.WindingUpSummon);
        Assert.Equal(new WardenFilm(0f, 0f, 1f), play.Reactions.FilmOf(play.Warden));
    }

    [Fact]
    public void Once_the_call_is_over_nothing_of_it_is_left_in_his_blows()
    {
        // It comes on and strikes as in the game; its three ghouls live, so it does not call again.
        var play = new WardenRecoilPlay(blows: true, calls: true);
        play.Until(CryptWardenState.WindingUpSummon);
        while (play.Warden.State is CryptWardenState.WindingUpSummon or CryptWardenState.Recovering)
        {
            Assert.Equal(1f, play.Reactions.FilmOf(play.Warden).CallWeight);
            play.Tick();
        }

        Assert.Equal(3, play.World.Ghouls.Count);

        var blows = 0;
        for (var tick = 0; tick < 1200; tick++)
        {
            Assert.Equal(new WardenFilm(CryptWardenSwing.TickOf(play.Warden)), play.Reactions.FilmOf(play.Warden));
            play.Tick();
            blows += play.World.Events.Count(e => e is CryptWardenStruck);
        }

        Assert.True(blows >= 2, $"Only {blows} blows - the test proves nothing.");
    }

    [Fact]
    public void Without_a_warden_there_is_neither_a_film_nor_a_circle()
    {
        var reactions = new CryptWardenReactions();

        Assert.Throws<ArgumentNullException>(() => reactions.FilmOf(null!));
        Assert.Throws<ArgumentNullException>(() => reactions.ShowsCallCircle(null!));
    }

    [Fact]
    public void Without_anyone_left_to_go_after_he_lets_the_call_sink()
    {
        var (play, shots) = Calling();
        Watch(play, shots, 80);
        play.World.Player.TakeDamage(play.World.Player.MaxHealth, []);
        var from = shots.Count - 1;
        Watch(play, shots, (int)CryptWardenReactions.CallBreakTicks + 6);

        AssertNoJump(shots.Skip(from - 3).ToList(), "the player died");
        Assert.Equal(CryptWardenState.Lurking, play.Warden.State);
        Assert.Equal(0f, shots[^1].Film.CallWeight);
    }

    [Fact]
    public void A_warden_that_dies_calling_keeps_his_arms_where_they_were()
    {
        var (play, shots) = Calling();
        Watch(play, shots, 90);
        play.Struck(0f, damage: 1_000_000);
        shots.Add(Look(play));
        var alive = shots[^1].Film;
        Assert.True(alive.CallTick > 85f, "He should have died with his arms up.");
        Watch(play, shots, 40);

        Assert.True(play.Warden.IsDead);
        foreach (var shot in shots.Skip(shots.Count - 40))
        {
            Assert.Equal(1f, shot.Film.CallWeight);
            Assert.Equal(alive.CallTick, shot.Film.CallTick, 0.01f);
        }
    }

    [Fact]
    public void A_warden_that_dies_while_his_arms_sink_after_a_broken_call_keeps_them_where_they_were()
    {
        var (play, shots) = Calling();
        Watch(play, shots, 90);
        play.World.ApplyStatus(play.Warden, StatusKind.Stun, play.World.Player);
        Watch(play, shots, (int)CryptWardenReactions.CallBreakTicks / 2);
        play.Struck(0f, damage: 1_000_000);
        shots.Add(Look(play));
        var died = shots[^1].Film;
        Assert.True(play.Warden.IsDead);
        Assert.InRange(died.CallWeight, 0.1f, 0.9f); // half-way down
        Watch(play, shots, 40);

        Assert.All(shots.Skip(shots.Count - 40), shot => Assert.Equal(died, shot.Film));
    }

    [Fact]
    public void A_hit_in_the_recovery_after_the_call_keeps_the_staff_over_the_floor()
    {
        var (play, shots) = Calling();
        Watch(play, shots, (int)CryptWardenSwing.CallTicks + 30);
        Assert.Equal(CryptWardenState.Recovering, play.Warden.State);
        play.Struck(90f);
        for (var tick = 0; tick < 40; tick++)
        {
            play.Tick();
            var film = play.Reactions.FilmOf(play.Warden);
            var frames = Frames(film);
            WardenRecoilPose.Apply(play.Reactions.RecoilOf(play.Warden), WardenRecoilPlay.Pivots, frames);
            Assert.True(WardenRecoilPlay.Lowest(frames) > -0.01f, $"Something sinks into the floor at {film}.");
        }
    }

    // What must never touch: the arms, the staff and the lantern against the head, the trunk and the cloth, the staff
    // against the arms that do not hold it. Joints that meet in the model (arm in shoulder, fist round staff) are not asked.
    private static readonly (string[] Moving, string[] Against)[] Apart =
    [
        (["forearm_l", "hand_l", "forearm_r", "hand_r", "pole", "lantern"], ["head", "torso", "tabard", "thigh_l", "thigh_r"]),
        (["upper_arm_l", "upper_arm_r"], ["head"]),
        (["pole", "lantern"], ["upper_arm_l", "upper_arm_r", "forearm_l", "hand_l", "shin_l", "shin_r", "foot_l", "foot_r"]),
        (["hand_l", "forearm_l"], ["hand_r", "forearm_r"]),
    ];

    private static readonly Matrix4x4[] GuardFrames = Frames(new WardenFilm(0f));

    private static void AssertNothingCuts(Matrix4x4[] frames, string where)
    {
        foreach (var (moving, against) in Apart)
        {
            foreach (var one in moving)
            {
                foreach (var other in against)
                {
                    var cuts = Cuts(frames, one, other);
                    if (cuts > 0)
                    {
                        // What the model itself does at rest is no fault of the pose.
                        Assert.True(cuts <= Cuts(GuardFrames, one, other), $"{one} cuts {other} ({cuts} pairs of faces) at {where}.");
                    }
                }
            }
        }
    }

    private static int Cuts(Matrix4x4[] frames, string one, string other) =>
        ClubBendTests.PiercingPairs(Placed(frames, one), Placed(frames, other));

    private static Vector3[] Placed(Matrix4x4[] frames, string part) =>
        [.. Triangles[part].Select(corner => Vector3.Transform(corner, frames[Part(part)]))];

    private static float Lowest(Matrix4x4[] frames, string part) => Placed(frames, part).Min(corner => corner.Y);

    private static float Highest(Matrix4x4[] frames, string part) => Placed(frames, part).Max(corner => corner.Y);
}
