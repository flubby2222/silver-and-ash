using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1510: an enemy searches a way that fits its body only when it needs one, and then at once - and to which place, if the
/// target is too far for that search.
/// </summary>
public class FittedWayWhenNeededTests
{
    private const int RepathTicks = 30;
    private const float Radius = BodySizes.Ghoul.Radius;

    // Down on the left, along the bottom, up on the right: from (3, 3) round the corners (3, 7) and (7, 7) to (7, 3).
    private const string Bend = "#####\n#P#.#\n#.#.#\n#...#\n#####";

    private static readonly Vector3 Start = new(3f, 0f, 3f);
    private static readonly Vector3 AtTheCorner = new(3f, 0f, 6.9f);
    private static readonly Vector3 Target = new(7f, 0f, 3f);

    // A block along the bottom, in the way from the first corner to the second; beside it the body fits past.
    private static readonly Level BendWithBlock = LevelParser.Parse(Bend).WithProps([Block(5f, 6.5f)]);

    private readonly EnemySteering _ghoul = new(Radius, BodySizes.Ghoul.Height, 0f, RepathTicks);

    private static Prop Block(float x, float z) => new(PropLibrary.Table with { Body = PropBody.Box(1f, 1f, 2.4f) }, x, z);

    // A hall one cell wide, z from 2 to 4, with blocks that leave 1 m beside them.
    private static Level Corridor(int cells, params float[] blocksAt) =>
        LevelParser.Parse($"{new string('#', cells + 2)}\n#P{new string('.', cells - 1)}#\n{new string('#', cells + 2)}")
            .WithProps([.. blocksAt.Select(x => Block(x, 2.5f))]);

    private static FittedWay.Ground GroundOf(Level level) =>
        new(level, level, Radius, BodySizes.Ghoul.Height, BodySizes.Player.StepHeight);

    // One tick of its own; returns how many ways that fit it searched in it.
    private int SearchesIn(Level level, Vector3 position, Vector3 target)
    {
        _ghoul.FittedWays.BeginTick();
        _ghoul.NextPoint(level, level, position, target);
        return _ghoul.FittedWays.ThisTick;
    }

    [Fact]
    public void It_searches_none_as_long_as_no_prop_is_in_the_way_to_the_next_point()
    {
        // The block stands behind the next corner.
        for (var tick = 0; tick <= 2 * RepathTicks; tick++)
        {
            Assert.Equal(0, SearchesIn(BendWithBlock, Start, Target));
        }

        Assert.Equal(new Vector3(3f, 0f, 7f), _ghoul.Waypoints[0]);
    }

    [Fact]
    public void It_searches_one_in_the_tick_in_which_it_reaches_the_point_before_the_prop()
    {
        Assert.Equal(0, SearchesIn(BendWithBlock, Start, Target));

        // Long before the next search over the cells is due.
        Assert.Equal(1, SearchesIn(BendWithBlock, AtTheCorner, Target));
        Assert.True(FittedWay.IsFree(GroundOf(BendWithBlock), AtTheCorner, _ghoul.Waypoints[0]));
    }

    [Fact]
    public void It_no_longer_waits_for_one_after_it_went_straight()
    {
        // It needs one at the corner, but another enemy had the only one of this tick.
        var used = new FittedWaySearches(mostPerTick: 1);
        used.Find(GroundOf(BendWithBlock), Start, Start, near: 1f);
        _ghoul.FittedWays = used;
        _ghoul.NextPoint(BendWithBlock, BendWithBlock, AtTheCorner, Target);
        Assert.False(FittedWay.IsFree(GroundOf(BendWithBlock), AtTheCorner, _ghoul.Waypoints[0]));

        Assert.Equal(Start, _ghoul.NextPoint(BendWithBlock, BendWithBlock, AtTheCorner, Start));

        Assert.Equal(0, SearchesIn(BendWithBlock, Start, Target));
    }

    [Fact]
    public void It_searches_anew_at_once_when_the_target_steps_into_the_next_cell()
    {
        // From cell 5 into cell 6, by less than what counts as moved within a cell.
        var level = Corridor(9, 6f);
        var (before, after) = (new Vector3(11.9f, 0f, 3f), new Vector3(12.1f, 0f, 3f));
        _ghoul.NextWaypoint(level, level, Start, before);
        Assert.Equal(before, _ghoul.Waypoints[^1]);

        _ghoul.NextWaypoint(level, level, Start, after);

        Assert.Equal(after, _ghoul.Waypoints[^1]);
    }

    [Fact]
    public void To_a_target_too_far_away_it_goes_as_far_as_the_search_reaches()
    {
        var level = Corridor(14, 6f);

        _ghoul.NextWaypoint(level, level, Start, new Vector3(27f, 0f, 3f));

        Assert.Equal(1, _ghoul.FittedWays.ThisTick);
        Assert.InRange(_ghoul.Waypoints[^1].X - Start.X, FittedWay.Reach - EnemySteering.WaypointReached, FittedWay.Reach);
    }

    [Fact]
    public void If_the_way_over_the_cells_ends_within_reach_it_goes_to_that_end()
    {
        // The middle of the target's cell is 9.8 m away, the target itself 10.6 m.
        var level = Corridor(9, 6f);
        var position = Start with { X = 3.2f };

        _ghoul.NextWaypoint(level, level, position, new Vector3(13.8f, 0f, 3f));

        Assert.Equal(1, _ghoul.FittedWays.ThisTick);
        Assert.Equal(new Vector3(13f, 0f, 3f), _ghoul.Waypoints[^1]);
    }

    [Fact]
    public void If_a_prop_stands_where_the_search_ends_it_goes_to_the_last_place_before_it()
    {
        // The second block reaches from x = 12.3 to 13.3: there is no room on the way from 12 on, and at 13 the search ends.
        var level = Corridor(14, 6f, 12.8f);

        _ghoul.NextWaypoint(level, level, Start, new Vector3(27f, 0f, 3f));

        Assert.Equal(1, _ghoul.FittedWays.ThisTick);
        Assert.InRange(_ghoul.Waypoints[^1].X, 12.3f - Radius - EnemySteering.WaypointReached, 12.3f - Radius);
        Assert.True(GroundOf(level).HasRoomAt(_ghoul.Waypoints[^1]));
    }

    [Fact]
    public void One_that_waits_for_its_turn_searches_none_and_afterwards_does_not_go_back_to_its_old_way()
    {
        // Issue #1403: a ghoul reaches a player over a low table and waits. Its way led round the upper end of the table; going
        // round the player it gets to where the lower end is nearer. Then the player steps back, less than a move within a cell.
        const float Reach = 1.6f;
        var level = LevelParser.Parse("#########\n#P......#\n#.......#\n#.......#\n#.......#\n#########")
            .WithProps([new Prop(PropLibrary.Table with { Body = PropBody.Box(0.4f, 3f, 0.7f) }, 8f, 4.7f)]);
        var player = new Player(level, new Random(0));
        player.PlaceAt(new Vector3(8.7f, 0f, 4.7f));
        var (position, velocity) = (new Vector3(7.3f, 0f, 4.3f), Vector3.UnitZ);
        _ghoul.NextWaypoint(level, level, position, player.Position);
        Assert.True(_ghoul.Waypoints[0].Z < 3.2f);
        var way = _ghoul.Waypoints.ToList();

        for (var tick = 0; tick < 2 * SimulationClock.TicksPerSecond && position.Z < 5.4f; tick++)
        {
            _ghoul.FittedWays.BeginTick();
            var eye = position + new Vector3(0f, BodySizes.Ghoul.EyeHeight, 0f);
            Assert.False(_ghoul.MustGoRoundTo(level, position, eye, player));
            var round = new ProwlRound(player.Position, Reach, 1.5f, SideTicks: 120);
            var flat = _ghoul.Prowl(level, level, position, eye, velocity, player, round, [], id: 1);
            (position, velocity) = _ghoul.Walk(level, position, velocity, flat, []);

            Assert.Equal(0, _ghoul.FittedWays.ThisTick);
            Assert.Equal(way, _ghoul.Waypoints);
            Assert.InRange(EnemySteering.FlatDistance(position, player.Position), Reach - 0.3f, Reach);
        }

        Assert.InRange(position.Z, 5.4f, 5.5f);
        var steppedTo = player.Position + new Vector3(0.4f, 0f, 0f);
        Assert.Equal(1, SearchesIn(level, position, steppedTo));
        Assert.True(_ghoul.Waypoints[0].Z > 6.2f, $"from {position} it goes back to {_ghoul.Waypoints[0]}");
        Assert.Equal(steppedTo, _ghoul.Waypoints[^1]);
    }
}
