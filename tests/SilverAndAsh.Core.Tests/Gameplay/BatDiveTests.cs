using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>Issue #1694: what a dive of a bat comes to, and the places it tries one from (<see cref="BatDive"/>).</summary>
public class BatDiveTests
{
    private static readonly BatBalance Bat = Balance.Default.Bat;
    private static readonly float Step = Bat.DiveSpeed * SimulationClock.SecondsPerTick;

    // 13 x 13 open cells (2 m each), a player in the middle one.
    private static Level Hall(float floor = 0f, float ceiling = Cell.DefaultCeilingHeight)
    {
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 13).Select(z => z == 6 ? "......P......" : ".............")));
        return level.WithCells(
            from x in Enumerable.Range(0, 13)
            from z in Enumerable.Range(0, 13)
            select (x, z, new Cell(false, floor, ceiling)));
    }

    private static Player PlayerIn(Level level) => new(level, new Random(0), balance: Balance.Default);

    private static List<Vector3> Places(Level level, Player player, Vector3 from) =>
        BatDive.PlacesFor(level, player.Position + from, player, Step, Bat.SightRange, Bat.CircleHeightMin);

    // Heights from the floor the player stands on: a bat is 0.4 m high, the player 1.8 m.
    [Theory]
    [InlineData(-0.5f, 0f, false)]
    [InlineData(-0.3f, 0f, true)]
    [InlineData(1.7f, 0f, true)]
    [InlineData(1.9f, 0f, false)]
    [InlineData(1f, 0.7f, true)]
    [InlineData(1f, 0.8f, false)]
    public void It_touches_a_player_only_where_the_two_bodies_meet(float height, float beside, bool touches)
    {
        var player = PlayerIn(Hall());

        Assert.Equal(touches, BatDive.Touches(player.Position + new Vector3(beside, height, 0f), player.Body));
    }

    [Fact]
    public void In_the_open_it_takes_the_nearest_far_place_first_and_then_ones_well_apart()
    {
        var level = Hall();
        var player = PlayerIn(level);

        var places = Places(level, player, new Vector3(6f, 2f, 0f));

        Assert.Equal(4, places.Count);
        Assert.True(Vector3.Distance(player.Position + new Vector3(4f, Bat.CircleHeightMin, 0f), places[0]) < 0.001f, $"{places[0]}");
        Assert.All(places, place => Assert.True(EnemySteering.FlatDistance(place, player.Position) > BatDive.LeastFar - 0.001f, $"{place}"));
        for (var i = 0; i < places.Count; i++)
        {
            Assert.All(places.Skip(i + 1), other => Assert.True(EnemySteering.FlatDistance(places[i], other) >= 1f, $"{places[i]} and {other}"));
        }
    }

    // The lowest circling height above the floor, but never with the head in the ceiling.
    [Theory]
    [InlineData(0f, 3.5f, 2f)]
    [InlineData(1f, 4.5f, 3f)]
    [InlineData(0f, 2.4f, 1.7f)]
    public void A_place_keeps_clear_of_floor_and_ceiling(float floor, float ceiling, float height)
    {
        var level = Hall(floor, ceiling);
        var places = Places(level, PlayerIn(level), new Vector3(6f, 2f, 0f));

        Assert.NotEmpty(places);
        Assert.All(places, place => Assert.Equal(height, place.Y, 3));
    }

    // The column stands behind the place as seen from the player: a dive from there gets clear of it with its first step,
    // but no bat fits in there.
    [Fact]
    public void A_place_that_reaches_into_a_column_is_none()
    {
        var open = Hall();
        var player = PlayerIn(open);
        var nearest = player.Position + new Vector3(4f, 0f, 0f);
        var level = open.WithColumns([new Column(nearest.X + Column.Radius + 0.3f, nearest.Z)]);

        Assert.All(Places(level, player, new Vector3(6f, 2f, 0f)), place => Assert.False(BatDive.IsStoppedAt(level, place), $"{place}"));
        Assert.Equal(BatDiveEnd.Bite, BatDive.EndFrom(level, nearest + new Vector3(0f, 2f, 0f), player, Step));
    }

    // Only mirrors in its way count as mirrors, not that there are some elsewhere in the room.
    [Fact]
    public void A_dive_ends_at_a_mirror_only_if_one_is_in_its_way()
    {
        var hall = Hall();
        var player = PlayerIn(hall);
        var from = player.Position + new Vector3(4f, 2f, 0f);
        var (beside, between) = (player.Position + new Vector3(-6f, 0f, 0f), player.Position + new Vector3(2f, 0f, 0f));

        BatDiveEnd End(Vector3 mirrors, params Column[] columns)
        {
            var level = hall.WithSolids([new TeleporterBody(mirrors.X, mirrors.Z, 0f, Vector2.UnitY)]).WithColumns(columns);
            return BatDive.EndFrom(level, from, player, Step);
        }

        Assert.Equal(BatDiveEnd.Bite, End(beside));
        Assert.Equal(BatDiveEnd.AtAMirror, End(between));
        Assert.Equal(BatDiveEnd.Elsewhere, End(beside, new Column(between.X, between.Z)));
    }
}
