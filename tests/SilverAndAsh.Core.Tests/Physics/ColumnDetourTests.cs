using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Physics;

/// <summary>Issue #539: the smallest way round a column for an enemy walking straight at a point.</summary>
public class ColumnDetourTests
{
    private static readonly float Body = BodySizes.Ghoul.Radius;
    private static readonly float Reach = Column.Radius + Body + ColumnDetour.Margin;
    private static readonly Column Middle = Column.AtCell(4, 4);
    private static readonly Level Hall = ColumnCollisionTests.Open(9, 9).WithColumns([Middle]);

    [Fact]
    public void Without_a_column_in_the_way_the_target_stays_the_same()
    {
        var from = new Vector3(1f, 0f, 1f);
        var to = new Vector3(17f, 0.5f, 9f);

        var beside = new Vector3(17f, 0f, 1f);

        Assert.Equal(to, ColumnDetour.Around(ColumnCollisionTests.Open(9, 9), from, to, Body));
        Assert.Equal(beside, ColumnDetour.Around(Hall, from, beside, Body));                           // passes far beside it
    }

    [Fact]
    public void A_column_behind_the_body_or_beyond_the_target_is_not_in_the_way()
    {
        var from = new Vector3(Middle.X - 4f, 0f, Middle.Z);

        Assert.Equal(new Vector3(1f, 0f, Middle.Z), ColumnDetour.Around(Hall, from, new Vector3(1f, 0f, Middle.Z), Body));
        Assert.Equal(new Vector3(Middle.X - 2f, 0f, Middle.Z), ColumnDetour.Around(Hall, from, new Vector3(Middle.X - 2f, 0f, Middle.Z), Body));
    }

    [Fact]
    public void Exactly_in_line_it_heads_past_the_edge_always_on_the_same_side()
    {
        // Walking +X straight at the middle: the heading touches the widened circle, on the clockwise side (-Z) ...
        var east = Heading(new Vector3(Middle.X - 4f, 0f, Middle.Z), new Vector3(Middle.X + 4f, 0f, Middle.Z));
        Assert.True(east.Y < 0f);
        Assert.Equal(Reach, Miss(new Vector2(Middle.X - 4f, Middle.Z), east), 0.001f);

        // ... and walking -X the same way round, which is the other side of the hall (+Z).
        var west = Heading(new Vector3(Middle.X + 4f, 0f, Middle.Z), new Vector3(Middle.X - 4f, 0f, Middle.Z));
        Assert.True(west.Y > 0f);
    }

    [Fact]
    public void Slightly_beside_the_line_it_passes_on_the_side_it_is_on()
    {
        var above = Heading(new Vector3(Middle.X - 4f, 0f, Middle.Z + 0.1f), new Vector3(Middle.X + 4f, 0f, Middle.Z + 0.1f));
        var below = Heading(new Vector3(Middle.X - 4f, 0f, Middle.Z - 0.1f), new Vector3(Middle.X + 4f, 0f, Middle.Z - 0.1f));

        Assert.True(above.Y > 0f);
        Assert.True(below.Y < 0f);
    }

    [Fact]
    public void The_new_target_is_as_far_as_the_old_and_at_its_height()
    {
        var from = new Vector3(Middle.X - 4f, 0f, Middle.Z);
        var to = new Vector3(Middle.X + 4f, 0.25f, Middle.Z);

        var around = ColumnDetour.Around(Hall, from, to, Body);

        Assert.Equal(8f, new Vector2(around.X - from.X, around.Z - from.Z).Length(), 0.001f);
        Assert.Equal(0.25f, around.Y);
    }

    [Fact]
    public void Already_against_the_column_it_heads_across_the_radius()
    {
        var from = new Vector3(Middle.X - Column.Radius - Body, 0f, Middle.Z);
        var heading = Heading(from, new Vector3(Middle.X + 4f, 0f, Middle.Z));

        Assert.Equal(0f, heading.X, 0.001f);
        Assert.Equal(-1f, heading.Y, 0.001f);
    }

    [Fact]
    public void A_waypoint_under_a_column_is_skipped_unless_it_is_the_last()
    {
        var under = new Vector3(Middle.X, 0f, Middle.Z);
        var beyond = new Vector3(Middle.X + 4f, 0f, Middle.Z);
        List<Vector3> waypoints = [under, beyond];

        ColumnDetour.SkipUnreachable(waypoints, Hall, Body);
        Assert.Equal([beyond], waypoints);

        List<Vector3> last = [under];
        ColumnDetour.SkipUnreachable(last, Hall, Body);
        Assert.Equal([under], last);

        Assert.False(ColumnDetour.CanStandAt(Hall, new Vector3(Middle.X + Reach - 0.01f, 0f, Middle.Z), Body));
        Assert.True(ColumnDetour.CanStandAt(Hall, new Vector3(Middle.X + Reach + 0.01f, 0f, Middle.Z), Body));
    }

    // ---- Issue #873: tests for the mutants Stryker found alive (see the pull request for the table) ----

    [Fact]
    public void A_missing_level_or_list_is_refused()
    {
        var spot = new Vector3(1f, 0f, 1f);

        Assert.Throws<ArgumentNullException>(() => ColumnDetour.Around(null!, spot, spot, Body));
        Assert.Throws<ArgumentNullException>(() => ColumnDetour.CanStandAt(null!, spot, Body));
        Assert.Throws<ArgumentNullException>(() => ColumnDetour.SkipUnreachable(null!, Hall, Body));
    }

    [Fact]
    public void A_step_of_exactly_the_smallest_length_still_goes_round_a_column_it_starts_in()
    {
        // Column 0.5 m ahead, the body already inside its widened circle, the way exactly 1e-5 m long (the epsilon).
        var level = ColumnCollisionTests.Open(9, 9).WithColumns([new Column(0.5f, 0f)]);
        var from = new Vector3(0f, 0f, 0f);
        var to = new Vector3(1e-5f, 0f, 0f);

        // Preconditions, so that this test turns red instead of testing nothing if the epsilon ever changes.
        Assert.Equal(1e-5f, Epsilon());
        Assert.Equal(Epsilon(), new Vector2(to.X - from.X, to.Z - from.Z).Length());

        var around = ColumnDetour.Around(level, from, to, Body);

        Assert.True(around.Z < 0f, "heads across the radius (clockwise side) instead of returning the target");
    }

    [Fact]
    public void A_column_exactly_one_epsilon_away_does_not_give_the_direction()
    {
        // The middle is exactly Epsilon away, which is too close to give a direction: the way itself is the direction.
        var level = ColumnCollisionTests.Open(9, 9).WithColumns([new Column(Epsilon(), 0f)]);
        Assert.Equal(Epsilon(), new Vector2(Epsilon(), 0f).Length());

        var around = ColumnDetour.Around(level, new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 1f), Body);

        // The way (1, 1) is rotated a quarter turn, as long as the way (1.41 m): the point (-1, 1). The mutant would take
        // the direction to the middle (1, 0) instead and end at (0, 1.41).
        Assert.Equal(-1f, around.X, 0.01f);
        Assert.Equal(1f, around.Z, 0.01f);
    }

    [Fact]
    public void A_column_beside_the_start_does_not_hide_the_column_ahead()
    {
        // Column A stands exactly abreast of the start (not ahead); column B is 3 m ahead, on the line. The way goes
        // round B and does not run through its widened circle (a column abreast must never count as the nearest ahead).
        var level = ColumnCollisionTests.Open(9, 9).WithColumns([new Column(9f, 9f), new Column(12f, 9.5f)]);
        var from = new Vector3(9f, 0f, 9.5f);
        var to = new Vector3(17f, 0f, 9.5f);

        var around = ColumnDetour.Around(level, from, to, Body);

        var start = new Vector2(from.X, from.Z);
        var heading = Vector2.Normalize(new Vector2(around.X, around.Z) - start);
        var ahead = new Vector2(12f, 9.5f);
        var toAhead = ahead - start;
        var miss = MathF.Abs((heading.X * toAhead.Y) - (heading.Y * toAhead.X));

        Assert.NotEqual(to, around);
        Assert.True(miss >= Reach - 0.001f, $"passes {miss} m from the column ahead, needs {Reach}");
        Assert.Equal(8f, (new Vector2(around.X, around.Z) - start).Length(), 0.001f);
    }

    // Epsilon is private to ColumnDetour: read it here so the tests above notice a change.
    private static float Epsilon() =>
        (float)typeof(ColumnDetour).GetField("Epsilon", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetRawConstantValue()!;

    [Fact]
    public void Inside_the_circle_off_the_line_it_heads_across_the_radius_from_the_column_middle()
    {
        // 3-4-5: the column's middle is 0.5 m away, 0.3 m ahead and 0.4 m beside the start; the way runs +X.
        var from = new Vector3(Middle.X - 0.3f, 0f, Middle.Z - 0.4f);
        var heading = Heading(from, new Vector3(Middle.X + 3.7f, 0f, Middle.Z - 0.4f));

        Assert.Equal(0.8f, heading.X, 0.001f);
        Assert.Equal(-0.6f, heading.Y, 0.001f);
    }

    [Fact]
    public void Starting_next_to_the_middle_of_a_column_it_still_uses_the_way_as_its_direction()
    {
        // The middle is one float step ahead (closer than the epsilon): the direction to it is not trusted, the way is.
        var from = new Vector3(MathF.BitDecrement(Middle.X), 0f, Middle.Z);
        var heading = Heading(from, new Vector3(from.X + 2.4f, 0f, from.Z + 3.2f));

        Assert.Equal(-0.8f, heading.X, 0.001f);
        Assert.Equal(0.6f, heading.Y, 0.001f);

        // ... and the new target is as far away as the old one (4 m), not 4 m times 4.
        var around = ColumnDetour.Around(Hall, from, new Vector3(from.X + 2.4f, 0f, from.Z + 3.2f), Body);
        Assert.Equal(4f, new Vector2(around.X - from.X, around.Z - from.Z).Length(), 0.001f);
    }

    [Theory]
    [InlineData(0.2f)]
    [InlineData(0.4f)]
    [InlineData(0.6f)]
    public void A_way_just_inside_the_widened_circle_goes_round_and_just_outside_does_not(float body)
    {
        var reach = Column.Radius + body + ColumnDetour.Margin;
        var start = new Vector2(Middle.X - 4f, Middle.Z + reach - 0.02f);
        var to = new Vector3(Middle.X + 4f, 0f, start.Y);

        var heading = Heading(new Vector3(start.X, 0f, start.Y), to, body);
        Assert.True(heading.Y > 0f);
        Assert.Equal(reach, Miss(start, heading), 0.001f);

        var outside = new Vector3(Middle.X + 4f, 0f, Middle.Z + reach + 0.02f);
        Assert.Equal(outside, ColumnDetour.Around(Hall, new Vector3(start.X, 0f, outside.Z), outside, body));
    }

    [Fact]
    public void A_way_exactly_on_the_edge_of_the_widened_circle_does_not_go_round()
    {
        // Column at the level's edge so that the distances are exact: the line passes exactly Reach from its middle.
        var level = ColumnCollisionTests.Open(9, 9).WithColumns([new Column(4f, 0f)]);
        var from = new Vector3(0f, 0f, Reach);
        var to = new Vector3(8f, 0f, Reach);

        Assert.Equal(to, ColumnDetour.Around(level, from, to, Body));
    }

    [Fact]
    public void A_column_exactly_abreast_of_the_start_is_not_ahead()
    {
        var from = new Vector3(Middle.X, 0f, Middle.Z + 0.5f);
        var to = new Vector3(Middle.X + 4f, 0f, Middle.Z + 0.5f);

        Assert.Equal(to, ColumnDetour.Around(Hall, from, to, Body));
    }

    [Fact]
    public void Of_two_columns_equally_far_ahead_it_goes_round_the_first_in_the_list()
    {
        // A tie rule only (the first in the list wins, so the result is deterministic), not a wanted route: this
        // detour even leads towards the second column.
        var level = ColumnCollisionTests.Open(9, 9).WithColumns([new Column(Middle.X, Middle.Z + 0.3f), new Column(Middle.X, Middle.Z - 0.3f)]);
        var around = ColumnDetour.Around(level, new Vector3(Middle.X - 4f, 0f, Middle.Z), new Vector3(Middle.X + 4f, 0f, Middle.Z), Body);

        Assert.True(around.Z < Middle.Z, "away from the first column (above the line), so below it");
    }

    [Theory]
    [InlineData(3.2f, -1f)]   // the middle lies on one side of the way: it passes on the other
    [InlineData(2.8f, 1f)]    // the middle lies on the other side
    public void On_a_diagonal_it_passes_on_the_side_away_from_the_middle_with_the_right_angle(float middleAhead, float side)
    {
        // The way runs diagonally (8, 8); the middle is (3, middleAhead) from the start: 0.14 m off the line.
        var start = new Vector2(Middle.X - 3f, Middle.Z - middleAhead);
        var heading = Heading(new Vector3(start.X, 0f, start.Y), new Vector3(start.X + 8f, 0f, start.Y + 8f));
        var toCentre = Middle.Centre - start;

        // Independent of the code's rotation: the angle of the heading is the angle of the middle turned by asin(Reach / distance).
        var angle = MathF.Atan2(toCentre.Y, toCentre.X) + (side * MathF.Asin(Reach / toCentre.Length()));
        Assert.Equal(MathF.Cos(angle), heading.X, 0.001f);
        Assert.Equal(MathF.Sin(angle), heading.Y, 0.001f);
        Assert.Equal(Reach, Miss(start, heading), 0.001f);
    }

    [Fact]
    public void Standing_room_is_checked_against_every_column_and_exactly_on_the_edge_is_free()
    {
        var level = ColumnCollisionTests.Open(9, 9).WithColumns([new Column(0f, 0f), new Column(8f, 8f)]);

        Assert.False(ColumnDetour.CanStandAt(level, new Vector3(0.5f, 0f, 0f), Body));            // near the first only
        Assert.False(ColumnDetour.CanStandAt(level, new Vector3(8f, 0f, 7.5f), Body));            // near the second only
        Assert.True(ColumnDetour.CanStandAt(level, new Vector3(4f, 0f, 4f), Body));
        Assert.True(ColumnDetour.CanStandAt(level, new Vector3(Reach, 0f, 0f), Body));            // exactly Reach away
    }

    [Theory]
    [InlineData(0.2f)]
    [InlineData(0.6f)]
    public void The_standing_room_grows_with_the_body(float body)
    {
        var reach = Column.Radius + body + ColumnDetour.Margin;

        Assert.False(ColumnDetour.CanStandAt(Hall, new Vector3(Middle.X + reach - 0.05f, 0f, Middle.Z), body));
        Assert.True(ColumnDetour.CanStandAt(Hall, new Vector3(Middle.X + reach + 0.05f, 0f, Middle.Z), body));
    }

    // The direction (on the ground plane, length 1) the detour sends a body from from to to.
    private static Vector2 Heading(Vector3 from, Vector3 to, float body = -1f)
    {
        var around = ColumnDetour.Around(Hall, from, to, body < 0f ? Body : body);
        return Vector2.Normalize(new Vector2(around.X - from.X, around.Z - from.Z));
    }

    // How close a straight line from start along heading comes to the column's middle.
    private static float Miss(Vector2 start, Vector2 heading)
    {
        var toCentre = Middle.Centre - start;
        return MathF.Abs((heading.X * toCentre.Y) - (heading.Y * toCentre.X));
    }
}
