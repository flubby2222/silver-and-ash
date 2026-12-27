using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1510: the enemies of a world take turns at the search for a way that fits their body, one in a tick, so that
/// a tick in which many of them need one is no longer than the others.
/// </summary>
public class FittedWayTurnsTests
{
    private const int Ticks = 5 * SimulationClock.TicksPerSecond;

    // A wall with one opening, and in it a prop that leaves room for the body beside it: every enemy on the left needs a way
    // that fits it to get to the player on the right.
    private const string Hall = "#########\n#....#P.#\n#.......#\n#....#..#\n#########";

    // The hall of EnemyFittedWayTests, wide enough for Gorm.
    private const string GormsHall = "#########\n#...t...#\n#.b.kb..#\n#....b..#\n#.k.P.up#\n#...p...#\n#.......#\n#...b...#\n#########";

    private static readonly (int X, int Z)[] None = [];

    private static GameWorld WorldWith(string enemy, int count)
    {
        var radius = enemy == "warden" ? BodySizes.CryptWarden.Radius : BodySizes.Ghoul.Radius;
        var gapEnd = 4f + (2f * radius) + 0.12f;
        var prop = new Prop(PropLibrary.Table with { Body = PropBody.Box(1f, 6f - gapEnd, 2.4f) }, 11f, (gapEnd + 6f) / 2f);
        (int X, int Z)[] row = [.. Enumerable.Range(1, count).Select(place => (5 - place, 2))];
        var level = enemy == "Gorm"
            ? LevelParser.Parse(GormsHall).WithEnemies(None, None, [(6, 2)])
            : LevelParser.Parse(Hall).WithProps([prop]).WithEnemies(
                enemy == "ghoul" ? row : None, None, None, enemy == "warden" ? row : None);

        // Gorm only walks: his charge and his throw would hide whether he searches a way.
        var world = new GameWorld(level, balance: Balance.Default with
        {
            Player = Balance.Default.Player with { MaxHealth = 1_000_000 },
            Gorm = Balance.Default.Gorm with { NearRange = 0f, FarRange = 0f },
        });
        foreach (var target in world.Enemies)
        {
            target.TakeDamage(1, []);
        }

        return world;
    }

    private static List<int> SearchesPerTick(GameWorld world)
    {
        var searches = new List<int>();
        for (var tick = 0; tick < Ticks; tick++)
        {
            world.Tick(PlayerInput.None);
            searches.Add(world.FittedWays.ThisTick);
        }

        return searches;
    }

    [Fact]
    public void Of_four_ghouls_that_need_a_way_at_once_one_searches_in_each_tick()
    {
        var searches = SearchesPerTick(WorldWith("ghoul", 4));

        Assert.Equal(1, searches.Max());

        // One after the other, and then each has its way: the count begins anew in every tick.
        Assert.Equal([1, 1, 1, 1, 0], searches.SkipWhile(count => count == 0).Take(5));
    }

    [Theory]
    [InlineData("ghoul")]
    [InlineData("warden")]
    [InlineData("Gorm")]
    public void Every_kind_that_walks_searches_with_the_ones_of_its_world(string enemy)
    {
        Assert.Contains(1, SearchesPerTick(WorldWith(enemy, 1)));
    }

    [Fact]
    public void Taking_turns_two_runs_are_still_the_same()
    {
        Assert.Equal(Places(), Places());

        static List<Vector3> Places()
        {
            var world = WorldWith("ghoul", 4);
            SearchesPerTick(world);
            return world.Enemies.Select(enemy => enemy.ShownPosition).ToList();
        }
    }
}
