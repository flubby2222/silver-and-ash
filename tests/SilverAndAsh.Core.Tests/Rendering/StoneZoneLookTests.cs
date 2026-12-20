using System.Numerics;
using SilverAndAsh.Game.Rendering.Roar;
using SilverAndAsh.Game.Rendering.StoneZone;

namespace SilverAndAsh.Core.Tests.Rendering;

// Issue #1045: the landing zone of one of Gorm's stones - a ring at the zone's edge and a disc that fills up with the time.
// Size and time come from the game state (Gorm.StoneReach, FallingStone.Progress), so the tests rebuild the stones the way
// the game does and use Balance.Default, no balancing number of their own.
public class StoneZoneLookTests
{
    private static readonly float Reach = Balance.Default.Gorm.StoneRadius;
    private static readonly Vector3 Spot = new(12f, 0.5f, -3f);

    [Fact]
    public void The_disc_grows_from_nothing_to_the_zones_full_reach()
    {
        Assert.Equal(0f, StoneZoneLook.DiscRadius(Reach, 0f));
        Assert.Equal(Reach, StoneZoneLook.DiscRadius(Reach, 1f), 4);
        Assert.Equal(Reach / 2f, StoneZoneLook.DiscRadius(Reach, 0.5f), 4);
        var radii = Enumerable.Range(0, 11).Select(i => StoneZoneLook.DiscRadius(Reach, i / 10f)).ToList();
        Assert.Equal(radii.Order(), radii);
    }

    [Fact]
    public void The_disc_follows_the_zone_of_the_stone_not_a_fixed_size()
    {
        Assert.Equal(2.5f, StoneZoneLook.DiscRadius(5f, 0.5f), 4);
        Assert.Equal(StoneZoneLook.DiscRadius(Reach, 0.7f) * 3f, StoneZoneLook.DiscRadius(Reach * 3f, 0.7f), 4);
    }

    [Fact]
    public void The_disc_is_a_closed_fan_of_triangles_inside_the_zone_and_empty_before_it_has_a_size()
    {
        Assert.Empty(StoneZoneLook.Disc(Spot, 0f));
        var radius = StoneZoneLook.DiscRadius(Reach, 0.6f);
        var disc = StoneZoneLook.Disc(Spot, radius);
        Assert.Equal(StoneZoneLook.Segments, disc.Count);
        Assert.All(disc, triangle =>
        {
            Assert.All(new[] { triangle.A, triangle.B, triangle.C }, point => Assert.Equal(Spot.Y + StoneZoneLook.DiscLift, point.Y, 4));
            Assert.Equal(0f, Flat(triangle.A - Spot), 4);
            Assert.Equal(radius, Flat(triangle.B - Spot), 3);
            Assert.Equal(radius, Flat(triangle.C - Spot), 3);
        });
        for (var i = 0; i < disc.Count; i++)
        {
            Assert.Equal(disc[i].C, disc[(i + 1) % disc.Count].B);
        }
    }

    [Fact]
    public void The_ring_is_one_closed_band_whose_outer_edge_is_exactly_the_zone()
    {
        var rim = StoneZoneLook.Rim(Spot, Reach);
        Assert.Equal(StoneZoneLook.Segments, rim.Count);
        var inner = Reach - StoneZoneLook.RimWidth(Reach);
        Assert.All(rim, quad =>
        {
            Assert.Equal(Reach, Flat(quad.A - Spot), 3);
            Assert.Equal(Reach, Flat(quad.B - Spot), 3);
            Assert.Equal(inner, Flat(quad.C - Spot), 3);
            Assert.Equal(inner, Flat(quad.D - Spot), 3);
            Assert.All(new[] { quad.A, quad.B, quad.C, quad.D }, point => Assert.Equal(Spot.Y + StoneZoneLook.RimLift, point.Y, 4));
        });
        for (var i = 0; i < rim.Count; i++)
        {
            Assert.Equal(rim[i].B, rim[(i + 1) % rim.Count].A);
            Assert.Equal(rim[i].C, rim[(i + 1) % rim.Count].D);
        }
    }

    [Fact]
    public void The_ring_is_wide_enough_to_be_a_few_pixels_from_the_other_end_of_the_hall()
    {
        // 480 rows, 70 degrees: a point at the side of the zone, 8 m away, seen from 1.6 m, shows the ring's width in pixels.
        var pixels = 240f / MathF.Tan(35f * MathF.PI / 180f) * StoneZoneLook.RimWidth(Reach) / 8f;
        Assert.True(pixels >= 2f, $"the ring is {pixels:F1} px wide at 8 m");
    }

    [Fact]
    public void The_ring_gets_lighter_with_the_time_and_flickers_in_the_last_part()
    {
        var steps = Enumerable.Range(0, 100).Select(i => StoneZoneLook.RimStep(i / 100f)).ToList();
        Assert.Equal(3, steps[0]);
        var lightness = steps.Select(step => RoarColours.OfWave(step)).Select(colour => colour.R + colour.G + colour.B).ToList();
        var calm = lightness.Take(85).ToList();
        Assert.Equal(calm.Order(), calm);
        Assert.True(lightness[84] > lightness[0]);
        Assert.Contains(0, steps.Skip(85));
        Assert.Contains(1, steps.Skip(85));
        Assert.All(steps, step => Assert.InRange(step, 0, RoarColours.Wave.Count - 1));
    }

    [Fact]
    public void The_disc_gets_lighter_with_the_time_and_uses_only_steps_of_the_stone_ramp()
    {
        var steps = Enumerable.Range(0, 101).Select(i => StoneZoneLook.DiscStep(i / 100f)).ToList();
        Assert.All(steps, step => Assert.Contains(step, RoarColours.Steps.Keys));
        Assert.Equal(steps.Order(), steps);
        Assert.True(steps[^1] > steps[0]);
    }

    [Fact]
    public void Nothing_is_red()
    {
        var colours = Enumerable.Range(0, 101).SelectMany(i => new[] { RoarColours.OfWave(StoneZoneLook.RimStep(i / 100f)), RoarColours.Of(StoneZoneLook.DiscStep(i / 100f)) });
        Assert.All(colours, colour => Assert.True(colour.R - colour.G < 40 && colour.R - colour.B < 40, $"({colour.R}, {colour.G}, {colour.B}) leans red"));
    }

    [Fact]
    public void The_warning_of_a_stone_is_long_enough_to_read_the_zone_and_step_out()
    {
        // Issue #1045: the warning rose from 1 s to 1.5 s (provisional); a player must not get less time than that again.
        Assert.True(Balance.Default.Gorm.StoneWarning >= 1.5f);
    }

    [Fact]
    public void The_ring_lies_above_the_disc_so_the_zone_edge_is_never_covered()
    {
        Assert.True(StoneZoneLook.RimLift > StoneZoneLook.DiscLift);
    }

    private static float Flat(Vector3 v) => MathF.Sqrt((v.X * v.X) + (v.Z * v.Z));
}
