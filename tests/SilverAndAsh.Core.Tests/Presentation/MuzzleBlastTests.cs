using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #853: the muzzle blast of the pistol shot (probe C "Pulverdampf") as a calculation in ticks and metres. The
/// numbers are those of the probe's formulas (design/proben/effekte/muendungsfeuer/muendungsfeuer.py) worked out apart from
/// the code, one pixel of the probe being 0.001358 m: the squares of the smoke tick by tick, the flash cone, the light,
/// the colours and the clock that turns real time into ticks.
/// </summary>
public class MuzzleBlastTests
{
    private const float Tolerance = 0.00001f;

    // Square (index) of the smoke in tick: along, side, rise, size in metres, and the colour step it has.
    [Theory]
    [InlineData(0, 4, 0.010864f, 0f, 0f, 0.016296f)]                   // the square that starts last: just born, 8 px ahead, 12 px big
    [InlineData(0, 5, 0.025619f, 0.0000803f, 0.000627f, 0.017544f)]    // one tick on
    [InlineData(0, 20, 0.148873f, 0.001284f, 0.010029f, 0.036261f)]    // in the middle of its life
    [InlineData(0, 39, 0.159108f, 0.001445f, 0.021939f, 0.036715f)]    // its last tick (35 of 36 passed)
    [InlineData(8, 0, 0.010864f, 0f, 0f, 0.016296f)]                   // the one that starts at once, shot tick 0
    [InlineData(8, 18, 0.133960f, 0.031779f, 0.015982f, 0.041487f)]    // half way: spread to its full side and size
    [InlineData(8, 35, 0.141655f, 0.031779f, 0.031076f, 0.041487f)]    // its last tick
    public void The_smoke_squares_follow_the_probes_numbers_tick_by_tick(int index, int tick, float along, float side, float rise, float size)
    {
        var square = MuzzleBlast.Puff(index, tick);

        Assert.NotNull(square);
        Assert.Equal(along, square.Value.Along, Tolerance);
        Assert.Equal(side, square.Value.Side, Tolerance);
        Assert.Equal(rise, square.Value.Rise, Tolerance);
        Assert.Equal(size, square.Value.Size, Tolerance);
    }

    [Theory]
    [InlineData(8, 36)]    // 36 ticks after its start (0): gone
    [InlineData(8, 40)]
    [InlineData(7, 0)]     // starts in tick 1
    [InlineData(3, 3)]     // starts in tick 4
    [InlineData(0, 3)]     // the same, starts in tick 4
    [InlineData(0, 40)]    // 36 ticks after its start (4): gone
    public void A_square_is_not_there_before_it_starts_and_not_after_its_life(int index, int tick)
    {
        Assert.Null(MuzzleBlast.Puff(index, tick));
    }

    [Fact]
    public void A_square_that_starts_in_tick_1_is_there_in_tick_1()
    {
        var square = MuzzleBlast.Puff(7, 1);

        Assert.NotNull(square);
        Assert.Equal(0.010864f, square.Value.Along, Tolerance);
    }

    [Theory]
    [InlineData(0, 1)]     // the cloud wells up in the first 5 ticks ...
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(3, 7)]
    [InlineData(4, 10)]    // ... until all ten stand
    [InlineData(20, 10)]
    [InlineData(35, 10)]   // for 0.6 s
    [InlineData(36, 9)]    // then they go one after the other
    [InlineData(37, 8)]
    [InlineData(38, 6)]
    [InlineData(39, 3)]
    [InlineData(40, 0)]    // and nothing is left
    public void The_cloud_wells_up_stands_and_goes_square_by_square(int tick, int count)
    {
        Span<BlastSquare> squares = stackalloc BlastSquare[MuzzleBlast.PuffCount];

        Assert.Equal(count, MuzzleBlast.Puffs(tick, squares));
        Assert.Equal(39, MuzzleBlast.LastTick);
    }

    [Theory]
    [InlineData(0, 0.084196f, 0.029876f, 0.050518f, 0.017926f)]   // tick 0: 62 x 22 px, the core at 0.6
    [InlineData(1, 0.054727f, 0.019419f, 0.032836f, 0.011652f)]   // tick 1: 0.65 of it
    [InlineData(2, 0.029469f, 0.010457f, 0.017681f, 0.006274f)]   // tick 2: 0.35 of it
    public void The_flash_cone_shrinks_over_three_ticks(int tick, float length, float width, float coreLength, float coreWidth)
    {
        Span<Vector2> wide = stackalloc Vector2[5];
        Span<Vector2> core = stackalloc Vector2[5];

        Assert.True(MuzzleBlast.FlashPolygon(tick, 0, wide));
        Assert.True(MuzzleBlast.FlashPolygon(tick, 1, core));

        Assert.Equal(MuzzleBlast.ConeStart + length, wide[2].X, Tolerance);        // the tip
        Assert.Equal(0f, wide[2].Y, Tolerance);
        Assert.Equal(MuzzleBlast.ConeStart + (length * 0.55f), wide[1].X, Tolerance);   // the widest place
        Assert.Equal(width, wide[1].Y, Tolerance);
        Assert.Equal(-width, wide[3].Y, Tolerance);
        Assert.Equal(7f * MuzzleBlast.PixelMetres, wide[0].Y, Tolerance);          // the root is 7 px to each side
        Assert.Equal(-7f * MuzzleBlast.PixelMetres, wide[4].Y, Tolerance);
        Assert.Equal(MuzzleBlast.ConeStart + coreLength, core[2].X, Tolerance);
        Assert.Equal(coreWidth, core[1].Y, Tolerance);
        Assert.Equal(7f * 0.6f * MuzzleBlast.PixelMetres, core[0].Y, Tolerance);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(3, 0)]    // no flash after 3 ticks
    [InlineData(0, 2)]    // only two layers
    [InlineData(0, -1)]
    public void There_is_no_flash_cone_outside_its_three_ticks_and_two_layers(int tick, int layer)
    {
        Span<Vector2> points = stackalloc Vector2[5];

        Assert.False(MuzzleBlast.FlashPolygon(tick, layer, points));
    }

    [Theory]
    [InlineData(0, 0.50f)]
    [InlineData(1, 0.38f)]
    [InlineData(2, 0.18f)]
    [InlineData(3, 0.06f)]
    [InlineData(4, 0f)]
    [InlineData(-1, 0f)]
    public void The_surroundings_light_up_for_four_ticks_and_fade(int tick, float strength)
    {
        Assert.Equal(strength, MuzzleBlast.LightStrength(tick), Tolerance);
    }

    [Theory]
    [InlineData(0f, 1f)]        // at the muzzle: all of it
    [InlineData(0.5f, 0.625f)]  // (1 - 0.2)^2 = 0.64, rounded to eighths
    [InlineData(1.0f, 0.375f)]  // 0.36 -> 3/8
    [InlineData(1.25f, 0.25f)]  // 0.25 -> 2/8
    [InlineData(2.0f, 0f)]      // 0.04 -> nothing
    [InlineData(2.5f, 0f)]      // at the reach: gone
    [InlineData(4f, 0f)]        // beyond: gone
    public void The_light_falls_in_eighths_to_nothing_at_its_reach(float distance, float fall)
    {
        Assert.Equal(fall, MuzzleBlast.LightFall(distance), Tolerance);
    }

    // Square 0 starts in tick 4; its age is (tick - 4) / 36, and the grey steps change at 0.3, 0.6 and 0.85 of it: the last
    // tick before and the first tick after each change (ages 0.278 | 0.306, 0.583 | 0.611, 0.833 | 0.861).
    [Theory]
    [InlineData(13, BlastShade.SmokeYoung)]
    [InlineData(14, BlastShade.SmokeYoung)]
    [InlineData(15, BlastShade.SmokeMiddle)]
    [InlineData(25, BlastShade.SmokeMiddle)]
    [InlineData(26, BlastShade.SmokeOld)]
    [InlineData(33, BlastShade.SmokeOld)]
    [InlineData(34, BlastShade.SmokeOld)]
    [InlineData(35, BlastShade.SmokeLast)]
    public void The_grey_steps_change_at_a_third_three_fifths_and_six_sevenths_of_the_life(int tick, BlastShade shade)
    {
        Assert.Equal(shade, MuzzleBlast.Puff(0, tick)!.Value.Shade);
    }

    [Fact]
    public void Fresh_smoke_takes_the_flashs_gold_by_turns_and_then_greys_with_age()
    {
        // In the flash ticks 0..2, however young or old: gold - square 8 (even) the dark step, square 7 (odd) the light one.
        Assert.Equal(BlastShade.FreshSmokeDark, MuzzleBlast.Puff(8, 0)!.Value.Shade);
        Assert.Equal(BlastShade.FreshSmokeLight, MuzzleBlast.Puff(7, 1)!.Value.Shade);
        Assert.Equal(BlastShade.FreshSmokeDark, MuzzleBlast.Puff(8, 2)!.Value.Shade);    // the last flash tick is still gold
        Assert.Equal(BlastShade.FreshSmokeLight, MuzzleBlast.Puff(7, 2)!.Value.Shade);
        Assert.Equal(BlastShade.SmokeYoung, MuzzleBlast.Puff(8, 3)!.Value.Shade);        // the first tick after it is grey

        // From tick 3 on it is grey even when young; the steps follow the age: 0.03 young, 0.44 middle, 0.5 middle, 0.97 last.
        Assert.Equal(BlastShade.SmokeYoung, MuzzleBlast.Puff(0, 5)!.Value.Shade);
        Assert.Equal(BlastShade.SmokeMiddle, MuzzleBlast.Puff(0, 20)!.Value.Shade);
        Assert.Equal(BlastShade.SmokeMiddle, MuzzleBlast.Puff(8, 18)!.Value.Shade);
        Assert.Equal(BlastShade.SmokeOld, MuzzleBlast.Puff(8, 25)!.Value.Shade);   // 25/36 = 0.69
        Assert.Equal(BlastShade.SmokeLast, MuzzleBlast.Puff(8, 35)!.Value.Shade);
    }

    [Fact]
    public void The_colours_are_those_of_the_probe_and_the_consecrated_shot_keeps_its_own()
    {
        Assert.Equal(((byte)227, (byte)202, (byte)111), MuzzleBlast.Colour(BlastShade.FlashOuter, consecrated: false));   // Messing/Gold 6
        Assert.Equal(((byte)238, (byte)228, (byte)160), MuzzleBlast.Colour(BlastShade.FlashInner, consecrated: false));   // Messing/Gold 7
        Assert.Equal(((byte)214, (byte)170, (byte)64), MuzzleBlast.Colour(BlastShade.FreshSmokeDark, consecrated: false)); // Messing/Gold 5
        Assert.Equal(((byte)132, (byte)113, (byte)121), MuzzleBlast.Colour(BlastShade.SmokeYoung, consecrated: false));    // Stein 12
        Assert.Equal(((byte)79, (byte)67, (byte)73), MuzzleBlast.Colour(BlastShade.SmokeLast, consecrated: false));        // Stein 6

        Assert.Equal(((byte)168, (byte)181, (byte)199), MuzzleBlast.Colour(BlastShade.FlashOuter, consecrated: true));     // Stoff 7
        Assert.Equal(((byte)198, (byte)205, (byte)210), MuzzleBlast.Colour(BlastShade.FlashInner, consecrated: true));     // Eisen 7
        Assert.Equal(((byte)126, (byte)145, (byte)178), MuzzleBlast.Colour(BlastShade.FreshSmokeDark, consecrated: true)); // Stoff 6
        Assert.Equal(((byte)163, (byte)175, (byte)187), MuzzleBlast.Colour(BlastShade.FreshSmokeLight, consecrated: true)); // Eisen 6

        // The grey smoke is the same for both.
        Assert.Equal(MuzzleBlast.Colour(BlastShade.SmokeOld, false), MuzzleBlast.Colour(BlastShade.SmokeOld, true));
    }

    [Fact]
    public void The_clock_shows_tick_0_at_the_shot_and_then_one_tick_per_sixtieth_of_a_second()
    {
        var clock = new MuzzleBlastClock();
        Assert.False(clock.IsActive);

        clock.Fire(consecrated: false);
        clock.Step(1f / 60f);                       // the frame that fires does not advance
        Assert.True(clock.IsActive);
        Assert.Equal(0, clock.Tick);
        Assert.Equal(0.50f, clock.LightStrength, Tolerance);

        clock.Step(1f / 60f);
        Assert.Equal(1, clock.Tick);
        Assert.Equal(0.38f, clock.LightStrength, Tolerance);

        for (var tick = 2; tick <= 39; tick++)
        {
            clock.Step(1f / 60f);
            Assert.Equal(tick, clock.Tick);
            Assert.True(clock.IsActive);
        }

        Assert.Equal(0f, clock.LightStrength, Tolerance);   // long over by tick 4
        clock.Step(1f / 60f);                                // tick 40: nothing is left
        Assert.False(clock.IsActive);
        Assert.Equal(0f, clock.LightStrength, Tolerance);
    }

    [Fact]
    public void The_clock_follows_frames_of_other_lengths_and_a_new_shot_starts_over()
    {
        var clock = new MuzzleBlastClock();
        clock.Fire(consecrated: true);
        Assert.True(clock.Consecrated);

        clock.Step(1f / 30f);       // fires: no advance
        clock.Step(1f / 30f);       // 2 ticks
        Assert.Equal(2, clock.Tick);
        clock.Step(1f / 30f);
        Assert.Equal(4, clock.Tick);

        clock.Fire(consecrated: false);
        Assert.False(clock.Consecrated);
        Assert.Equal(0, clock.Tick);
        clock.Step(1f / 30f);
        Assert.Equal(0, clock.Tick);
        clock.Step(0.1f);           // 6 ticks
        Assert.Equal(6, clock.Tick);
    }
}
