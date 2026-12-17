using System.Numerics;
using System.Text.Json;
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
    private static readonly RoarSpawn Spawn = new(new Vector3(10f, 0f, 10f), Vector3.UnitX, new Vector3(22f, 0f, 10f), 6f, 7);

    private static RoarEffect Started(float strength = 1f)
    {
        var roar = new RoarEffect { ShakeStrength = strength };
        roar.Start(RoarProfile.Phase2, Spawn);
        return roar;
    }

    private static void Run(RoarEffect roar, float seconds, bool roaring = true)
    {
        for (var tick = 0; tick < (int)MathF.Round(seconds / Tick); tick++)
        {
            roar.Update(Tick, Spawn.Foot, roaring);
        }
    }

    [Fact]
    public void The_first_ring_leaves_the_mouth_after_a_third_of_a_second_and_the_last_is_gone_after_2_4_seconds()
    {
        var roar = Started();
        Run(roar, 0.25f);
        Assert.Empty(roar.Rings);

        Run(roar, 0.1f);
        Assert.Single(roar.Rings);

        Run(roar, 1.0f);
        Assert.True(roar.Rings.Count > 1);
        Assert.True(roar.Rings.Count <= RoarEffect.MostRings);

        Run(roar, 1.2f);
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
        roar.Start(RoarProfile.Phase2, new RoarSpawn(new Vector3(10f, 0f, 10f), Vector3.UnitX, new Vector3(10f, 0f, -5f), 6f, 7));
        Run(roar, 0.8f);

        Assert.All(roar.Rings, ring => Assert.Equal(-Vector3.UnitZ, ring.Axis));
        Assert.All(roar.Rings, ring => Assert.True(ring.Centre.Z < 10f && MathF.Abs(ring.Centre.X - 10f) < 1e-3f));
    }

    [Fact]
    public void The_blocks_of_a_ring_stand_across_its_way_on_a_circle_round_it()
    {
        var ring = new RoarRing(new Vector3(10f, 3f, 4f), Vector3.UnitX, 3f, 5f, 0.9f, 0f);
        var blocks = RoarShell.Blocks(ring, 28, 0.4f).ToList();

        Assert.Equal(28 + 14, blocks.Count);
        var front = blocks.Where(block => block.Step == RoarColours.Front[0]).ToList();
        Assert.Equal(28, front.Count);
        Assert.All(front, block =>
        {
            // In the plane x = 10 (across the way), at the radius less half the band, round the way's centre line.
            Assert.Equal(10f, block.Position.X, 3);
            var round = new Vector2(block.Position.Y - 3f, block.Position.Z - 4f).Length();
            Assert.Equal(3f - 0.2f, round, 3);
            Assert.Equal(0f, Vector3.Dot(block.Tangent, block.Radial), 4);
            Assert.Equal(0f, Vector3.Dot(block.Tangent, block.Axis), 4);
        });

        // The trail lies behind the front, away from where it runs to; the front blocks leave gaps between them.
        Assert.All(blocks.Where(block => block.Step == RoarColours.Trail && block.Position.X < 10f), block => Assert.True(block.Position.X < 10f));
        Assert.Equal(14, blocks.Count(block => block.Position.X < 10f - 1e-3f));
        Assert.All(front, block => Assert.True(block.Size.X < 2f * MathF.PI * 3f / 28f));
    }

    [Fact]
    public void The_ring_ramp_goes_from_light_to_dark_with_age_so_the_wave_dies_down()
    {
        var steps = new[] { 0f, 0.25f, 0.5f, 0.75f, 0.99f }
            .Select(life => RoarShell.Blocks(new RoarRing(Vector3.Zero, Vector3.UnitX, 2f, 3f, 0.9f, life), 4, 0.4f).First().Step)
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
        Run(shaken, 0.5f);
        Assert.NotEqual(Vector2.Zero, shaken.Shake());
        Assert.NotEmpty(shaken.Rings);
        Assert.NotEmpty(shaken.Debris);
    }

    [Fact]
    public void The_shake_starts_with_the_first_ring_stays_below_its_strength_and_dies_down()
    {
        var roar = Started();
        var profile = RoarProfile.Phase2;
        Run(roar, profile.ShakeStart - 0.05f);
        Assert.Equal(Vector2.Zero, roar.Shake());

        var firstHalf = 0f;
        var lastQuarter = 0f;
        var age = profile.ShakeStart - 0.05f;
        while (age < profile.ShakeStart + profile.ShakeSeconds + 0.1f)
        {
            roar.Update(Tick, Spawn.Foot);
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
        Assert.Contains(roar.Rings, ring => ring.Distance < RoarProfile.Phase2.ClearOfGormRadius);
        Assert.Contains(roar.Rings, ring => ring.Distance >= RoarProfile.Phase2.ClearOfGormRadius);

        roar.Update(Tick, Spawn.Foot, roaring: false);

        Assert.NotEmpty(roar.Rings);
        Assert.All(roar.Rings, ring => Assert.True(ring.Distance >= RoarProfile.Phase2.ClearOfGormRadius));

        // And a ring that leaves the mouth later is never near him.
        Run(roar, 0.5f, roaring: false);
        Assert.All(roar.Rings, ring => Assert.True(ring.Distance >= RoarProfile.Phase2.ClearOfGormRadius));
    }

    [Fact]
    public void The_roar_is_over_after_its_total_time_and_not_before()
    {
        var roar = Started();
        Run(roar, RoarProfile.Phase2.TotalSeconds - 0.1f);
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
        Run(roar, RoarProfile.Phase2.TotalSeconds - 0.9f);
        Assert.True(roar.Active);

        Run(roar, 1.2f);
        Assert.False(roar.Active);
    }

    [Fact]
    public void The_mouth_rises_and_tips_back_in_half_a_second_after_the_shake_starts()
    {
        var roar = Started();
        var profile = RoarProfile.Phase2;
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
        Assert.InRange(RoarColours.Trail, 0, RoarColours.Wave.Count - 1);
    }
}
