using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1510: when an enemy follows a way that fits its body (<see cref="FittedWay"/>), and how long. That it gets there is
/// tested in PropRoomWaysTests.
/// </summary>
public class EnemyFittedWayTests
{
    private const int RepathTicks = 30;
    private const float Radius = BodySizes.Gorm.Radius;

    // Gorm starts at (13, 5). The hall of seed 1963 of the bot's mode "furnished".
    private const string Hall = "#########\n#...t...#\n#.b.kb..#\n#....b..#\n#.k.P.up#\n#...p...#\n#.......#\n#...b...#\n#########";

    private static readonly Vector3 Start = new(13f, 0f, 5f);
    private static readonly Vector3 Player = new(9f, 0f, 9f);

    private readonly Level _level = LevelParser.Parse(Hall);
    private readonly Level _ways;
    private readonly EnemySteering _gorm = new(Radius, BodySizes.Gorm.Height, Balance.Default.Player.Gravity, RepathTicks, near: Balance.Default.Gorm.StopDistance);

    public EnemyFittedWayTests() => _ways = WaysOf(_level);

    // The map of the grid search, as the game world builds it: closed where a prop stands and a way round it is left.
    private static Level WaysOf(Level level) => level.WithCells(
        PropWays.CellsToClose(level, PropWays.CellsWithProps(level).Where(cell => cell != Level.ToGrid(Player.X, Player.Z)))
            .Select(cell => (cell.X, cell.Z, Cell.Wall)));

    private FittedWay.Ground Ground => new(_ways, _level, Radius, BodySizes.Gorm.Height, BodySizes.Player.StepHeight);

    private Vector3? Next(Vector3 position, Vector3 target) => _gorm.NextPoint(_ways, _level, position, target);

    // Walks with the steering until it follows a way that fits; returns where it is then.
    private Vector3 WalkUntilFitted()
    {
        var position = Start;
        for (var tick = 0; tick < 10 * SimulationClock.TicksPerSecond; tick++)
        {
            var next = Assert.NotNull(Next(position, Player));
            if (_gorm.PastSolids(_level, position, next) == next && FittedWay.IsFree(Ground, position, next)
                && _gorm.Waypoints.Count > 1 && _gorm.Waypoints[^1] == Player)
            {
                return position;
            }

            var velocity = EnemySteering.FacingTowards(position, _gorm.PastSolids(_level, position, next), Vector3.UnitX) * 3f;
            (position, _) = _gorm.Walk(_level, position, Vector3.Zero, velocity, []);
        }

        Assert.Fail("it never followed a way that fits its body");
        return default;
    }

    [Fact]
    public void Every_point_of_the_way_that_fits_is_one_it_can_walk_to_straight()
    {
        var position = WalkUntilFitted();

        // The last one is the player: it stops before that.
        foreach (var point in _gorm.Waypoints.SkipLast(1))
        {
            Assert.True(FittedWay.IsFree(Ground, position, point), $"no free way from {position} to {point}");
            position = point;
        }
    }

    [Fact]
    public void It_keeps_that_way_when_the_next_search_is_due()
    {
        var position = WalkUntilFitted();
        var way = _gorm.Waypoints.ToList();

        // Walking on: from any other place a new search would find other points.
        for (var tick = 0; tick <= RepathTicks; tick++)
        {
            var next = Assert.NotNull(Next(position, Player));
            (position, _) = _gorm.Walk(_level, position, Vector3.Zero, Vector3.Normalize((next - position) with { Y = 0f }) * 0.5f, []);
        }

        Assert.NotEmpty(_gorm.Waypoints);
        Assert.Equal(way.TakeLast(_gorm.Waypoints.Count), _gorm.Waypoints);
    }

    [Fact]
    public void It_searches_anew_when_pushed_to_where_the_way_is_not_free()
    {
        WalkUntilFitted();
        var pushedTo = new Vector3(3f, 0f, 3f);
        Assert.False(FittedWay.IsFree(Ground, pushedTo, _gorm.Waypoints[0]));

        for (var tick = 0; tick <= RepathTicks; tick++)
        {
            Next(pushedTo, Player);
        }

        Assert.True(FittedWay.IsFree(Ground, pushedTo, _gorm.Waypoints[0]), $"from {pushedTo} the way to {_gorm.Waypoints[0]} is not free");
    }

    [Fact]
    public void It_searches_anew_when_the_target_moved_within_its_cell()
    {
        var position = WalkUntilFitted();
        var moved = Player + new Vector3(-0.6f, 0f, 0f);
        Assert.Equal(Level.ToGrid(Player.X, Player.Z), Level.ToGrid(moved.X, moved.Z));

        for (var tick = 0; tick <= RepathTicks; tick++)
        {
            Next(position, moved);
        }

        Assert.Equal(moved, _gorm.Waypoints[^1]);
    }

    [Fact]
    public void It_goes_straight_as_soon_as_nothing_is_in_between()
    {
        WalkUntilFitted();
        var target = new Vector3(5f, 0f, 13f);
        var beside = target with { X = target.X + 5f };

        Assert.Equal(target, Next(beside, target));
        Assert.Empty(_gorm.Waypoints);
    }

    [Fact]
    public void A_flier_never_follows_one()
    {
        // It flies over the props the way of a walker runs between.
        var bat = new EnemySteering(BodySizes.Bat.Radius, BodySizes.Bat.Height, 0f, RepathTicks, BodySizes.Bat.StepHeight);
        var prop = new Prop(PropLibrary.Table, 9f, 5f);
        var level = LevelParser.Parse("######\n#..#P#\n#....#\n######").WithProps([prop]);

        var next = Assert.NotNull(bat.NextWaypoint(level, level, new Vector3(3f, 0f, 5f), new Vector3(9f, 0f, 3f)));

        Assert.Equal(new Vector3(9f, 0f, 5f), next);
    }
}
