using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Physics;

/// <summary>Where a shot with a width passes a body and where it meets stone (issue #1028).</summary>
public class WideShotTests
{
    private static readonly CylinderBody Body = new(new Vector3(5f, 0.5f, 5f), 0.4f, 1.5f);

    [Theory]
    [InlineData(5.1f, 1f, 5.2f, 5.1f, 1f, 5.2f)]     // inside: itself
    [InlineData(6f, 1f, 5f, 5.4f, 1f, 5f)]           // beside
    [InlineData(5.2f, 3f, 5f, 5.2f, 2f, 5f)]         // above
    [InlineData(5f, 0f, 4f, 5f, 0.5f, 4.6f)]         // before and below: the edge
    public void The_nearest_point_of_a_body(float x, float y, float z, float nearX, float nearY, float nearZ)
    {
        var near = WideShot.NearestPoint(Body, new Vector3(x, y, z));

        Assert.Equal(nearX, near.X, 0.0001f);
        Assert.Equal(nearY, near.Y, 0.0001f);
        Assert.Equal(nearZ, near.Z, 0.0001f);
    }

    [Fact]
    public void A_line_beside_a_body_is_nearest_to_it_beside_its_middle()
    {
        var graze = WideShot.Past(new Vector3(5.5f, 1f, 0f), Vector3.UnitZ, 50f, Body, 0.11f);

        Assert.Equal(5f, graze!.Value.Distance, 0.02f);
        Assert.Equal(5.4f, graze.Value.Point.X, 0.001f);
        Assert.Null(WideShot.Past(new Vector3(5.5f, 1f, 0f), Vector3.UnitZ, 50f, Body, 0.09f));
        Assert.Null(WideShot.Past(new Vector3(5f, 1f, 0f), Vector3.UnitZ, 50f, Body, 0f));
    }

    [Fact]
    public void Above_a_body_only_the_height_counts()
    {
        Assert.NotNull(WideShot.Past(new Vector3(5f, 2.05f, 0f), Vector3.UnitZ, 50f, Body, 0.06f));
        Assert.Null(WideShot.Past(new Vector3(5f, 2.05f, 0f), Vector3.UnitZ, 50f, Body, 0.04f));
    }

    [Fact]
    public void It_looks_no_further_than_the_reach_and_not_behind_the_start()
    {
        var origin = new Vector3(5.5f, 1f, 0f);

        Assert.Null(WideShot.Past(origin, Vector3.UnitZ, 4f, Body, 0.11f));
        var short_ = WideShot.Past(origin, Vector3.UnitZ, 4.95f, Body, 0.11f);
        Assert.Equal(4.95f, short_!.Value.Distance);
        Assert.Equal(0f, WideShot.Past(origin with { Z = 5.05f }, Vector3.UnitZ, 50f, Body, 0.11f)!.Value.Distance);
        Assert.Null(WideShot.Past(origin with { Z = 6f }, Vector3.UnitZ, 50f, Body, 0.11f));
    }

    [Fact]
    public void A_far_body_is_found_as_exactly_as_a_near_one()
    {
        var far = Body with { Position = new Vector3(5f, 0.5f, 79f) };

        Assert.Equal(79f, WideShot.Past(new Vector3(5.5f, 1f, 0f), Vector3.UnitZ, 80f, far, 0.101f)!.Value.Distance, 0.02f);
    }

    // The wall begins at x = 6 m.
    private static readonly Level Walled = LevelParser.Parse("P..#\n...#\n...#");

    [Fact]
    public void Without_a_radius_it_is_the_ray()
    {
        var origin = new Vector3(1f, 1.4f, 1f);
        var direction = Vector3.Normalize(new Vector3(1f, 0.05f, 0.4f));

        Assert.Equal(Raycast.AgainstLevel(Walled, origin, direction, 20f), WideShot.AgainstLevel(Walled, origin, direction, 20f, 0f));
    }

    [Theory]
    [InlineData(0.05f, 0.04f, false)]
    [InlineData(0.05f, 0.06f, true)]
    public void The_rim_meets_the_floor_before_the_middle_does(float above, float radius, bool meets)
    {
        // Straight along, close above the floor: the floor itself never comes nearer, a step 0.25 m high does.
        var step = LevelParser.Parse("P..\n111");
        var origin = new Vector3(1f, 0.25f + above, 0.5f);

        var hit = WideShot.AgainstLevel(step, origin, Vector3.UnitZ, 3f, radius);

        Assert.Equal(meets, hit is not null);
        Assert.True(hit is null || MathF.Abs(hit.Value.Distance - 1.5f) < 0.001f);
    }

    // No factory value gives a shot a radius for the stone (all are 0), so the rim along x is checked here alone.
    [Theory]
    [InlineData(0.04f, false)]
    [InlineData(0.06f, true)]
    public void The_rim_goes_round_a_shot_along_x_too(float radius, bool meets)
    {
        var step = LevelParser.Parse("P1\n.1");
        var origin = new Vector3(0.5f, 0.3f, 1f);

        var hit = WideShot.AgainstLevel(step, origin, Vector3.UnitX, 3f, radius);

        Assert.Equal(meets, hit is not null);
        Assert.True(hit is null || MathF.Abs(hit.Value.Distance - 1.5f) < 0.001f);
        Assert.Equal(meets, WideShot.IsInStone(step, origin with { X = 3f }, Vector3.UnitX, radius));
    }

    [Fact]
    public void A_wide_shot_straight_at_a_wall_meets_it_with_its_middle()
    {
        // Middle and rim come to the wall at once: the mark belongs in the middle.
        var hit = WideShot.AgainstLevel(Walled, new Vector3(3f, 1.4f, 3f), Vector3.UnitX, 10f, 0.1f);

        Assert.Equal(6f, hit!.Value.Point.X, 0.001f);
        Assert.Equal(1.4f, hit.Value.Point.Y, 0.0001f);
        Assert.Equal(3f, hit.Value.Point.Z, 0.0001f);
    }

    [Theory]
    [InlineData(50f)]
    [InlineData(5f)]   // ends over the middle of the body
    public void A_level_line_over_a_flat_top_is_nearest_to_it_where_it_gets_there(float reach)
    {
        Assert.Equal(4.6f, WideShot.Past(new Vector3(5f, 2.05f, 0f), Vector3.UnitZ, reach, Body, 0.06f)!.Value.Distance, 0.01f);
    }

    [Fact]
    public void A_body_exactly_beside_the_start_is_at_distance_0()
    {
        // Not a little more than 0: a shot would take that for someone before the eyes.
        Assert.Equal(0f, WideShot.Past(new Vector3(5.5f, 1f, 5f), Vector3.UnitZ, 5f, Body, 0.11f)!.Value.Distance);
    }

    [Fact]
    public void A_low_wide_body_just_beyond_the_reach_is_found()
    {
        // 5 m off, its skin 5 cm beyond the reach: the quick look at the distance to its middle must not drop it.
        var low = new CylinderBody(new Vector3(5f, 0.5f, 5f), 0.4f, 0.2f);

        Assert.Equal(4.55f, WideShot.Past(new Vector3(5f, 0.6f, 0f), Vector3.UnitZ, 4.55f, low, 0.06f)!.Value.Distance);
    }

    [Fact]
    public void A_way_that_ends_in_stone_is_not_open()
    {
        // Only its last point is in the wall, half a centimetre deep.
        var before = new Vector3(5.9f, 1.4f, 3f);

        Assert.False(WideShot.IsOpenClose(Walled, before, before with { X = 6.005f }));
        Assert.True(WideShot.IsOpenClose(Walled, before, before with { X = 5.995f }));
    }

    [Fact]
    public void A_shot_along_a_wall_it_touches_with_its_rim_from_the_start_is_not_stopped_by_it()
    {
        var along = new Vector3(5.95f, 1.4f, 0.5f);

        Assert.Null(WideShot.AgainstLevel(Walled, along, Vector3.UnitZ, 5f, 0.1f));
        Assert.NotNull(WideShot.AgainstLevel(Walled, along, Vector3.UnitZ, 6f, 0.1f));   // the outer wall at z = 6 m
    }

    [Fact]
    public void A_ball_is_in_stone_with_its_rim_too()
    {
        var beside = new Vector3(5.95f, 1.4f, 3f);

        Assert.False(WideShot.IsInStone(Walled, beside, Vector3.UnitZ, 0f));
        Assert.False(WideShot.IsInStone(Walled, beside, Vector3.UnitZ, 0.04f));
        Assert.True(WideShot.IsInStone(Walled, beside, Vector3.UnitZ, 0.06f));
        Assert.True(WideShot.IsInStone(Walled, beside + new Vector3(0.1f, 0f, 0f), Vector3.UnitZ, 0f));
        Assert.True(WideShot.IsInStone(Walled, new Vector3(3f, 0.05f, 3f), Vector3.UnitZ, 0.06f));
        Assert.True(WideShot.IsInStone(Walled, beside, Vector3.UnitY, 0.06f));
    }

    [Fact]
    public void A_way_is_open_up_to_the_skin_of_a_body_that_touches_the_wall()
    {
        var eye = new Vector3(1f, 1.4f, 3f);

        Assert.True(WideShot.IsOpen(Walled, eye, new Vector3(6f, 1.4f, 3f)));
        Assert.False(WideShot.IsOpen(Walled, eye, new Vector3(6.1f, 1.4f, 3f)));
        Assert.True(WideShot.IsOpen(Walled, eye, eye));
        Assert.True(WideShot.IsOpenClose(Walled, eye, eye + new Vector3(0.2f, 0f, 0f)));
        Assert.False(WideShot.IsOpenClose(Walled, new Vector3(6.01f, 1.4f, 3f), new Vector3(5.9f, 1.4f, 3f)));
    }
}
