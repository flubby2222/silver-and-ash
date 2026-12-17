using System.Numerics;
using System.Text.Json;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Game.Rendering.Roar;

namespace SilverAndAsh.Core.Tests.Rendering;

/// <summary>
/// Issue #1240: the roar of Gorm (rings as blocks in the room, falling dust, shake of the camera) without a window - its time
/// course, where the wave is in the room, its strength at shake setting 0, the end of the rings when the charge begins.
/// </summary>
public class RoarEffectTests
{
    private const float Tick = 1f / 60f;
    // The profile the game really uses: Phase2 cut for the roar time of the balance.
    private static readonly RoarProfile Game = RoarProfile.Phase2.ForRoarSeconds(Balance.Default.Gorm.RoarTime);
    private static readonly RoarSpawn Spawn = new(new Vector3(10f, 0f, 10f), Vector3.UnitX, new Vector3(22f, 0f, 10f), 6f, 7);

    private static RoarEffect Started(float strength = 1f)
    {
        var roar = new RoarEffect { ShakeStrength = strength };
        roar.Start(Game, Spawn);
        return roar;
    }

    private static void Run(RoarEffect roar, float seconds, bool roaring = true)
    {
        for (var tick = 0; tick < (int)MathF.Round(seconds / Tick); tick++)
        {
            roar.Update(Tick, Spawn.Foot, roaring);
        }
    }

    // The way the game feeds the effect: Gorm roars exactly as long as gorm.roarTime, then the state ends (he walks or charges).
    private static void RunAsTheGame(RoarEffect roar, float seconds)
    {
        for (var tick = 0; tick < (int)MathF.Round(seconds / Tick); tick++)
        {
            roar.Update(Tick, Spawn.Foot, tick * Tick < Balance.Default.Gorm.RoarTime);
        }
    }

    [Fact]
    public void The_planned_end_of_the_roar_lets_the_shake_and_the_dust_run_out_in_full()
    {
        // Review of PR 1242, second round: the end after roarTime was treated like a death and cut the shake (1.36 s instead of 2.2 s).
        var planned = Started();
        var endless = Started();
        var shakeEnd = 0f;
        for (var tick = 0; tick < 360; tick++)
        {
            planned.Update(Tick, Spawn.Foot, tick * Tick < Balance.Default.Gorm.RoarTime);
            endless.Update(Tick, Spawn.Foot);
            Assert.Equal(endless.Shake(), planned.Shake());
            Assert.Equal(endless.Debris.Count, planned.Debris.Count);
            if (planned.Shake() != Vector2.Zero)
            {
                shakeEnd = (tick + 1) * Tick;
            }
        }

        Assert.True(shakeEnd >= Game.ShakeStart + Game.ShakeSeconds - 0.1f, $"The shake ended at {shakeEnd} s.");
    }

    [Fact]
    public void The_first_ring_leaves_the_mouth_when_the_jaw_is_open_and_the_last_is_gone_after_the_end_of_the_roar_plus_its_life()
    {
        // Before the order of 2026-12-17 fixed seconds (0.3 s / 2.4 s); now the shares of the roar's progress (27 % to 86.5 %).
        var roar = Started();
        var profile = Game;
        var first = profile.RingStarts.Min();
        Run(roar, first - 0.05f);
        Assert.Empty(roar.Rings);

        Run(roar, 0.1f);
        Assert.Single(roar.Rings);

        Run(roar, 0.6f);
        Assert.True(roar.Rings.Count > 1);
        Assert.True(roar.Rings.Count <= RoarEffect.MostRings);

        Run(roar, profile.RingStarts.Max() + profile.RingSeconds - (first + 0.65f) + 0.05f);
        Assert.Empty(roar.Rings);
    }

    [Fact]
    public void A_ring_runs_out_from_the_mouth_along_his_way_widens_slows_and_thins_until_it_dies()
    {
        var profile = RoarProfile.Phase2 with { RingStarts = [0.3f] };
        var mouth = new Vector3(4f, 3f, 5f);
        var rings = Enumerable.Range(0, 66).Select(tick => RoarEffect.RingsAt(profile, mouth, Vector3.UnitX, 0.3f + (tick * Tick)).FirstOrDefault()).Where(ring => ring.Thickness > 0f).ToList();

        Assert.True(rings.Count > 40, "The ring lives long enough to be seen.");
        Assert.True(Vector3.Distance(rings[0].Centre, mouth) < 0.5f, "A new ring is at the mouth.");
        Assert.Equal(profile.RingThickness, rings[0].Thickness, 3);
        Assert.All(rings.Zip(rings.Skip(1)), pair =>
        {
            Assert.True(pair.Second.Distance > pair.First.Distance);
            Assert.True(pair.Second.Radius > pair.First.Radius);
            Assert.True(pair.Second.Thickness < pair.First.Thickness);
            Assert.True(pair.Second.Centre.X > pair.First.Centre.X, "It runs along his looking direction.");
            Assert.Equal(mouth.Y, pair.Second.Centre.Y, 4);
            Assert.Equal(mouth.Z, pair.Second.Centre.Z, 4);
        });

        // Slows down: the first third covers more way than the last third.
        var third = rings.Count / 3;
        Assert.True(rings[third].Distance - rings[0].Distance > rings[^1].Distance - rings[rings.Count - 1 - third].Distance);
        Assert.Equal(profile.RingStartRadius + (profile.RingSpread * rings[^1].Distance), rings[^1].Radius, 3);
    }

    [Fact]
    public void The_wave_reaches_a_player_standing_eleven_metres_away_within_its_life()
    {
        var roar = Started();
        var reached = false;
        for (var tick = 0; tick < 240; tick++)
        {
            roar.Update(Tick, Spawn.Foot);
            reached |= roar.Rings.Any(ring => ring.Centre.X - Spawn.Foot.X > 11f);
        }

        Assert.True(reached);
    }

    [Fact]
    public void The_wave_runs_at_the_player_whichever_way_Gorms_body_points()
    {
        var roar = new RoarEffect();
        roar.Start(Game, new RoarSpawn(new Vector3(10f, 0f, 10f), Vector3.UnitX, new Vector3(10f, 0f, -5f), 6f, 7));
        Run(roar, 0.8f);

        Assert.All(roar.Rings, ring => Assert.Equal(-Vector3.UnitZ, ring.Axis));
        Assert.All(roar.Rings, ring => Assert.True(ring.Centre.Z < 10f && MathF.Abs(ring.Centre.X - 10f) < 1e-3f));
    }

    [Fact]
    public void A_ring_is_a_closed_hoop_of_an_outer_and_an_inner_wall_with_the_width_and_depth_asked_for()
    {
        // Verdict 2026-12-17: "mach den mal als ein objekt. Sieht aus, als wär er aus vielen kacheln." - no single pieces, no gaps.
        var ring = new RoarRing(new Vector3(10f, 3f, 4f), Vector3.UnitX, 3f, 5f, 0.9f, 0f);
        var quads = RoarShell.Band(ring, 28, 0.4f);

        // Two walls per corner: the front and the back are left open (the double line that was accepted).
        Assert.Equal(28 * 2, quads.Count);
        var half = MathF.Min(0.9f * 0.1f, 0.4f / 2f);
        var radii = new List<float>();
        foreach (var quad in quads)
        {
            foreach (var corner in new[] { quad.A, quad.B, quad.C, quad.D })
            {
                // Across the way (plane x = 10), as deep as asked, at the outer radius or the inner one round the centre line.
                Assert.InRange(corner.X, 10f - half - 1e-3f, 10f + half + 1e-3f);
                radii.Add(new Vector2(corner.Y - 3f, corner.Z - 4f).Length());
            }
        }

        Assert.Equal(3f, radii.Max(), 3);
        Assert.Equal(3f - 0.4f, radii.Min(), 3);
        Assert.Equal(2f * half, quads.SelectMany(quad => new[] { quad.A.X, quad.B.X, quad.C.X, quad.D.X }).Max() - quads.SelectMany(quad => new[] { quad.A.X, quad.B.X, quad.C.X, quad.D.X }).Min(), 3);

        // Each wall meets the next exactly at its edge, and the last meets the first: closed, no gap.
        foreach (var parity in new[] { 0, 1 })
        {
            var walls = quads.Where((_, index) => index % 2 == parity).ToList();
            for (var i = 0; i < walls.Count; i++)
            {
                var next = walls[(i + 1) % walls.Count];
                Assert.True(Vector3.Distance(walls[i].B, next.A) < 1e-4f);
                Assert.True(Vector3.Distance(walls[i].C, next.D) < 1e-4f);
            }
        }
    }

    [Fact]
    public void The_rings_keep_the_newest_when_more_than_the_most_rings_are_alive()
    {
        var starts = Enumerable.Range(0, 10).Select(i => i * 0.05f).ToArray();
        var profile = Game with { RingStarts = starts, ShakeStart = 0f };
        var roar = new RoarEffect();
        roar.Start(profile, Spawn);
        Run(roar, 0.5f);

        Assert.Equal(RoarEffect.MostRings, roar.Rings.Count);
        // The oldest two rings (starts 0 and 0.05, furthest out) are the ones dropped.
        var oldest = RoarEffect.RingsAt(profile, roar.Mouth!.Value, Vector3.UnitX, 0.5f).First().Distance;
        Assert.All(roar.Rings, ring => Assert.True(ring.Distance < oldest - 0.1f));
    }

    [Fact]
    public void A_ring_runs_on_from_the_place_where_it_left_the_mouth_when_Gorm_walks_on()
    {
        var roar = Started();
        Run(roar, Game.RingStarts[0] + 0.1f);
        var ring = roar.Rings[0];
        var origin = ring.Centre - (ring.Axis * ring.Distance);

        // Gorm charges away (the mouth would follow him); the ring must not go with him.
        roar.Update(Tick, Spawn.Foot + new Vector3(0f, 0f, 6f));
        var later = roar.Rings[0];

        Assert.True(later.Distance > ring.Distance);
        Assert.True(Vector3.Distance(origin, later.Centre - (later.Axis * later.Distance)) < 1e-3f);
    }

    [Theory]
    [InlineData(1.5f)]
    [InlineData(2.0f)]
    public void The_profile_cut_for_a_roar_keeps_shake_mouth_dust_and_floor_waves_at_their_share_of_its_progress(float seconds)
    {
        var profile = RoarProfile.Phase2.ForRoarSeconds(seconds);
        var scale = seconds / 1.5f;

        Assert.Equal(0.27f * seconds, profile.RingStarts[0], 4);
        Assert.Equal(profile.RingStarts[0], profile.ShakeStart, 4);
        Assert.Equal(0.5f * scale, profile.RiseSeconds, 4);
        Assert.Equal(14f / 60f * scale, profile.DebrisFrom, 4);
        Assert.Equal(100f / 60f * scale, profile.DebrisTo, 4);
        Assert.Equal(profile.RingStarts[0], profile.FloorWaves[0], 4);
        Assert.Equal(0.80f * scale, profile.FloorWaves[1], 4);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-3f)]
    public void A_roar_of_no_length_still_gives_finite_rising_times_above_a_floor(float seconds)
    {
        var profile = RoarProfile.Phase2.ForRoarSeconds(seconds);

        Assert.Equal(MathF.Max(0.1f, seconds), profile.RoarSeconds);
        Assert.All(profile.RingStarts, start => Assert.True(float.IsFinite(start) && start > 0f));
        Assert.True(profile.RingStarts.Zip(profile.RingStarts.Skip(1)).All(pair => pair.Second > pair.First));
        Assert.Equal(0.27f * 0.1f, profile.RingStarts[0], 4);
        Assert.Equal(0.1f / 1.5f * 0.5f, profile.RiseSeconds, 4);
        Assert.True(float.IsFinite(profile.TotalSeconds));
    }

    [Fact]
    public void Eight_rings_leave_the_mouth_only_while_the_jaw_is_open_and_the_roar_not_yet_over()
    {
        // The order of 2026-12-17: the rhythm follows the progress of the roar (gorm.roarTime), not fixed ticks.
        var roarSeconds = Balance.Default.Gorm.RoarTime;
        var starts = RoarProfile.Phase2.ForRoarSeconds(roarSeconds).RingStarts;

        Assert.Equal(8, starts.Count);
        Assert.True(starts.Zip(starts.Skip(1)).All(pair => pair.Second > pair.First));
        Assert.Equal(0.27f * roarSeconds, starts.Min(), 3);
        Assert.Equal(0.865f * roarSeconds, starts.Max(), 3);
        Assert.True(starts.Count <= RoarEffect.MostRings);
    }

    [Fact]
    public void A_longer_roar_stretches_the_rings_with_it_and_keeps_their_share_of_the_progress()
    {
        var short1 = RoarProfile.Phase2.ForRoarSeconds(1.5f).RingStarts;
        var longer = RoarProfile.Phase2.ForRoarSeconds(2.0f).RingStarts;

        for (var i = 0; i < short1.Count; i++)
        {
            Assert.Equal(short1[i] / 1.5f, longer[i] / 2.0f, 4);
        }

        Assert.Equal(0.865f * 2.0f, longer.Max(), 3);
    }

    [Fact]
    public void The_ring_ramp_goes_from_light_to_dark_with_age_so_the_wave_dies_down()
    {
        var steps = new[] { 0f, 0.25f, 0.5f, 0.75f, 0.99f }
            .Select(life => RoarShell.StepOf(new RoarRing(Vector3.Zero, Vector3.UnitX, 2f, 3f, 0.9f, life)))
            .ToList();

        Assert.Equal(RoarColours.Front, steps);
        var brightness = steps.Select(step => RoarColours.OfWave(step)).Select(colour => colour.R + colour.G + colour.B).ToList();
        Assert.True(brightness.Zip(brightness.Skip(1)).All(pair => pair.Second <= pair.First));
        Assert.True(brightness[0] > brightness[^1]);
    }

    [Fact]
    public void At_shake_strength_0_the_camera_stands_still_but_the_rings_and_dust_run()
    {
        var roar = Started(strength: 0f);
        var strongest = 0f;
        for (var tick = 0; tick < 200; tick++)
        {
            roar.Update(Tick, Spawn.Foot);
            strongest = MathF.Max(strongest, roar.Shake().Length());
        }

        Assert.Equal(0f, strongest);

        var shaken = Started();
        // Just after the shake began (it begins with the first ring, which depends on the roar time).
        Run(shaken, Game.ShakeStart + 0.1f);
        Assert.NotEqual(Vector2.Zero, shaken.Shake());
        Assert.NotEmpty(shaken.Rings);
        Assert.NotEmpty(shaken.Debris);
    }

    [Fact]
    public void The_shake_starts_with_the_first_ring_stays_below_its_strength_and_dies_down()
    {
        var roar = Started();
        var profile = Game;
        RunAsTheGame(roar, profile.ShakeStart - 0.05f);
        Assert.Equal(Vector2.Zero, roar.Shake());

        var firstHalf = 0f;
        var lastQuarter = 0f;
        var age = profile.ShakeStart - 0.05f;
        while (age < profile.ShakeStart + profile.ShakeSeconds + 0.1f)
        {
            // As in the game: roaring until the roar time, then the state ends (the end must not cut the shake).
            roar.Update(Tick, Spawn.Foot, age < Balance.Default.Gorm.RoarTime);
            age += Tick;
            var strength = roar.Shake().Length();
            Assert.True(strength <= profile.ShakeRadians * MathF.Sqrt(2f) + 1e-5f);
            var inShake = age - profile.ShakeStart;
            if (inShake is > 0f and < 1.1f)
            {
                firstHalf = MathF.Max(firstHalf, strength);
            }
            else if (inShake > profile.ShakeSeconds * 0.75f && inShake < profile.ShakeSeconds)
            {
                lastQuarter = MathF.Max(lastQuarter, strength);
            }
        }

        Assert.True(firstHalf > lastQuarter * 1.5f, $"{firstHalf} against {lastQuarter}");
        Assert.Equal(Vector2.Zero, roar.Shake());
    }

    [Fact]
    public void Half_the_strength_gives_half_the_shake()
    {
        var full = Started();
        var half = Started(0.5f);
        Run(full, 0.7f);
        Run(half, 0.7f);

        Assert.Equal(full.Shake().X * 0.5f, half.Shake().X, 5);
        Assert.Equal(full.Shake().Y * 0.5f, half.Shake().Y, 5);
    }

    [Fact]
    public void A_strength_above_1_or_below_0_is_held_to_the_range()
    {
        var full = Started();
        var over = Started(7f);
        var under = Started(-3f);
        Run(full, 0.7f);
        Run(over, 0.7f);
        Run(under, 0.7f);

        Assert.Equal(full.Shake(), over.Shake());
        Assert.Equal(Vector2.Zero, under.Shake());
    }

    [Fact]
    public void When_Gorm_stops_roaring_the_rings_near_him_vanish_and_those_further_out_run_on()
    {
        var roar = Started();
        Run(roar, 1.0f);
        Assert.Contains(roar.Rings, ring => ring.Distance < Game.ClearOfGormRadius);
        Assert.Contains(roar.Rings, ring => ring.Distance >= Game.ClearOfGormRadius);

        roar.Update(Tick, Spawn.Foot, roaring: false);

        Assert.NotEmpty(roar.Rings);
        Assert.All(roar.Rings, ring => Assert.True(ring.Distance >= Game.ClearOfGormRadius));

        // And a ring that leaves the mouth later is never near him.
        Run(roar, 0.5f, roaring: false);
        Assert.All(roar.Rings, ring => Assert.True(ring.Distance >= Game.ClearOfGormRadius));
    }

    [Theory]
    [InlineData(1.5f, true)]
    [InlineData(2.0f, false)]
    public void At_the_planned_end_the_rings_near_Gorm_vanish_while_the_shake_and_the_dust_run_out(float roarSeconds, bool ringNearAtEnd)
    {
        // Review of PR 1242, third round: the planned end must release the near rings (he charges after the roar), without any cut.
        // The youngest ring is still nearer than the clear radius at the end of a 1.5 s roar, not of a 2.0 s one (about 4.5 m out).
        var profile = RoarProfile.Phase2.ForRoarSeconds(roarSeconds);
        var planned = new RoarEffect();
        var endless = new RoarEffect();
        planned.Start(profile, Spawn);
        endless.Start(profile, Spawn);
        for (var tick = 0; tick < (int)MathF.Round((roarSeconds + Tick) / Tick); tick++)
        {
            planned.Update(Tick, Spawn.Foot, tick * Tick < roarSeconds);
            endless.Update(Tick, Spawn.Foot);
        }

        Assert.Equal(ringNearAtEnd, endless.Rings.Any(ring => ring.Distance < profile.ClearOfGormRadius));
        Assert.NotEmpty(planned.Rings);
        Assert.All(planned.Rings, ring => Assert.True(ring.Distance >= profile.ClearOfGormRadius));
        Assert.NotEqual(Vector2.Zero, planned.Shake());
        Assert.Equal(endless.Debris.Count, planned.Debris.Count);
    }

    [Theory]
    [InlineData(0.02f, true)]
    [InlineData(0.1f, false)]
    public void A_stop_within_the_slack_before_the_planned_end_counts_as_the_end_and_an_earlier_one_cuts(float before, bool runsOut)
    {
        var stopAt = Balance.Default.Gorm.RoarTime - before;

        // Look when a cut shake has faded to nothing (stop + fade + a few ticks); one that runs out in full still shakes then.
        var cut = Started();
        var length = (int)MathF.Round((stopAt + RoarEffect.ShakeFadeSeconds + (3 * Tick)) / Tick);
        for (var tick = 0; tick < length; tick++)
        {
            cut.Update(Tick, Spawn.Foot, tick * Tick < stopAt);
        }

        Assert.Equal(runsOut, cut.Shake() != Vector2.Zero);
    }

    [Fact]
    public void When_Gorm_dies_before_the_first_ring_nothing_of_the_roar_ever_appears()
    {
        var roar = Started();
        Run(roar, 0.2f);
        for (var tick = 0; tick < 300; tick++)
        {
            roar.Update(Tick, Spawn.Foot, roaring: false);
            Assert.Empty(roar.Rings);
            Assert.Equal(Vector2.Zero, roar.Shake());
            Assert.Empty(roar.Debris);
        }
    }

    [Fact]
    public void When_Gorm_dies_in_the_middle_of_the_roar_nothing_new_begins_and_the_shake_dies_down()
    {
        // Review of PR 1242 (tester): a roar of a dead Gorm went on with new rings, chips and shake.
        const float StopsAt = 0.62f;
        var stopped = Started();
        var control = Started();
        Run(stopped, StopsAt);
        Run(control, StopsAt);
        Assert.NotEmpty(stopped.Rings);

        var time = StopsAt;
        var shaken = false;
        for (var tick = 0; tick < 240; tick++)
        {
            stopped.Update(Tick, Spawn.Foot, roaring: false);
            control.Update(Tick, Spawn.Foot);
            time += Tick;
            // No ring that left the mouth after the roar stopped: its birth lies before the stop.
            Assert.All(stopped.Rings, ring => Assert.True(time - (ring.Life * Game.RingSeconds) <= StopsAt + 0.02f));
            if (time > StopsAt + 0.3f)
            {
                Assert.Equal(Vector2.Zero, stopped.Shake());
                shaken |= control.Shake() != Vector2.Zero;
            }
        }

        Assert.True(shaken);

        // The pieces that had begun fall out, none begins later: well before the control is done, the stopped one is empty.
        var late = Started();
        Run(late, StopsAt);
        Run(late, (RoarEffect.LongestDebrisTicks / 60f) + 0.1f, roaring: false);
        Assert.Empty(late.Debris);
        Assert.Empty(late.Rings);
    }

    [Fact]
    public void A_roar_is_not_released_by_the_first_ticks_before_Gorm_has_begun_to_roar()
    {
        // The roar starts the tick the state begins; for a moment the state may not read "roaring" yet.
        var roar = Started();
        Run(roar, 0.05f, roaring: false);
        Run(roar, 0.75f);

        Assert.Contains(roar.Rings, ring => ring.Distance < Game.ClearOfGormRadius);
    }

    [Fact]
    public void The_roar_is_over_after_its_total_time_and_not_before()
    {
        var roar = Started();
        Run(roar, Game.TotalSeconds - 0.1f);
        Assert.True(roar.Active);

        Run(roar, 0.2f);
        Assert.False(roar.Active);
        Assert.Empty(roar.Rings);
        Assert.Empty(roar.Debris);
        Assert.Equal(Vector2.Zero, roar.Shake());
    }

    [Fact]
    public void The_dust_falls_from_below_the_ceiling_and_never_sinks_below_the_floor()
    {
        var roar = Started();
        var seen = 0;
        for (var tick = 0; tick < 200; tick++)
        {
            roar.Update(Tick, Spawn.Foot);
            seen = Math.Max(seen, roar.Debris.Count);
            Assert.All(roar.Debris, piece =>
            {
                Assert.True(piece.Position.Y <= Spawn.Ceiling + 0.01f);
                Assert.True(piece.Position.Y >= -0.001f);
                Assert.Contains(piece.StoneStep, RoarColours.Steps.Keys);
                Assert.InRange(piece.Size, 0.1f, 0.3f);
            });
        }

        Assert.True(seen > 30, $"{seen} pieces at once");
    }

    [Fact]
    public void The_same_seed_gives_the_same_dust_and_another_seed_another()
    {
        var one = Started();
        var two = Started();
        var other = new RoarEffect();
        other.Start(RoarProfile.Phase2, Spawn with { Seed = 8 });
        Run(one, 1f);
        Run(two, 1f);
        Run(other, 1f);

        Assert.Equal(one.Debris, two.Debris);
        Assert.NotEqual(one.Debris, other.Debris);
    }

    [Fact]
    public void Two_roars_run_side_by_side_and_each_ends_on_its_own()
    {
        var roar = Started();
        Run(roar, 1f);
        roar.Start(RoarProfile.Phase2, Spawn with { Seed = 9 });
        Run(roar, Game.TotalSeconds - 0.9f);
        Assert.True(roar.Active);

        Run(roar, 1.2f);
        Assert.False(roar.Active);
    }

    [Fact]
    public void The_mouth_rises_and_tips_back_in_half_a_second_after_the_shake_starts()
    {
        var roar = Started();
        var profile = Game;
        var before = roar.Mouth!.Value;
        Assert.Equal(Spawn.Foot.Y + profile.MouthRest.Height, before.Y, 3);
        Assert.Equal(Spawn.Foot.X + profile.MouthRest.Forward, before.X, 3);

        Run(roar, profile.ShakeStart + profile.RiseSeconds + 0.1f);

        Assert.Equal(Spawn.Foot.Y + profile.MouthUp.Height, roar.Mouth!.Value.Y, 3);
        Assert.Equal(Spawn.Foot.X + profile.MouthUp.Forward, roar.Mouth!.Value.X, 3);
    }

    [Fact]
    public void Only_the_roar_into_phase_2_starts_an_effect()
    {
        Assert.Same(RoarProfile.Phase2, RoarTriggers.ProfileFor(new GormRoared(3)));
        Assert.Null(RoarTriggers.ProfileFor(new GormDied(3)));
        Assert.Null(RoarTriggers.ProfileFor(new GormHit(3, 10, false)));
    }

    [Fact]
    public void Photo_mode_starts_the_roar_from_the_state_only_for_a_Gorm_that_has_just_begun_to_roar()
    {
        var gorm = new Gorm(1, Vector3.Zero, new Random(1));
        Assert.False(RoarTriggers.JustBeganRoaring(gorm));

        gorm.BeginPhase2([]);
        Assert.True(RoarTriggers.JustBeganRoaring(gorm));
    }

    [Fact]
    public void The_seed_of_a_roar_is_a_fixed_calculation_of_the_tick_and_Gorms_number()
    {
        // Not HashCode.Combine: that mixes in a value drawn anew at every program start, so no two runs would drop the same dust.
        Assert.Equal(1000 * 31 + 3, RoarTriggers.SeedFor(1000, 3));
        Assert.Equal(RoarTriggers.SeedFor(777, 2), RoarTriggers.SeedFor(777, 2));
        Assert.NotEqual(RoarTriggers.SeedFor(777, 2), RoarTriggers.SeedFor(778, 2));
        Assert.NotEqual(RoarTriggers.SeedFor(777, 2), RoarTriggers.SeedFor(777, 3));
    }

    [Fact]
    public void The_colours_of_the_roar_are_steps_of_the_stone_ramp_of_the_main_palette()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(RepositoryFiles.Find("assets/palette/hauptpalette.json")));
        var stone = json.RootElement.GetProperty("grund").EnumerateArray()
            .Single(entry => entry.GetProperty("name").GetString() == "Stein")
            .GetProperty("farben").EnumerateArray()
            .Select(colour => colour.EnumerateArray().Select(channel => (byte)channel.GetInt32()).ToArray())
            .Select(channels => (channels[0], channels[1], channels[2]))
            .ToList();

        Assert.All(RoarColours.Steps, step => Assert.Equal(stone[step.Key], step.Value));

        // The wave is grey-white: the series Werkstein, the lightest neutral series of the palette.
        var workStone = json.RootElement.GetProperty("akzent").EnumerateArray()
            .Single(entry => entry.GetProperty("name").GetString() == "Werkstein")
            .GetProperty("farben").EnumerateArray()
            .Select(colour => colour.EnumerateArray().Select(channel => (byte)channel.GetInt32()).ToArray())
            .Select(channels => (channels[0], channels[1], channels[2]))
            .ToList();
        Assert.All(RoarColours.Wave, colour => Assert.Contains(colour, workStone));
        Assert.All(RoarColours.Front, step => Assert.InRange(step, 0, RoarColours.Wave.Count - 1));
    }
}
