using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The map the walkers find their way in (issue #1733): which cells are walls in it, that it follows every change, and that
/// looking for one makes no object and touches no map already given out.
/// </summary>
public class EnemyWaysTests
{
    private static readonly Level Hall = LevelParser.Parse("P......\n.......\n.......\n.......\n......D");

    private static Player PlayerAt(int x, int z) => new(new Level(Cells(Hall), x, z), new Random(0));

    private static Cell[,] Cells(Level level)
    {
        var cells = new Cell[level.Width, level.Depth];
        foreach (var (x, z) in All(level))
        {
            cells[x, z] = level[x, z];
        }

        return cells;
    }

    private static IEnumerable<(int X, int Z)> All(Level level) =>
        Enumerable.Range(0, level.Depth).SelectMany(z => Enumerable.Range(0, level.Width).Select(x => (x, z)));

    private static (int X, int Z)[] Walls(Level level) => [.. All(level).Where(cell => level[cell.X, cell.Z].IsSolid)];

    private static Chest ChestAt(int x, int z, bool hidden = false) =>
        new(0, new ChestPlan(x, z, 0, ItemTier.Common, IsLocked: false, RisesWhenCleared: hidden), Hall);

    private static Prop BarrelIn(int x, int z) => new(PropLibrary.Barrel, (x * 2f) + 1f, (z * 2f) + 1f);

    [Fact]
    public void Chests_the_well_the_teleporters_and_the_stairs_are_walls_in_it_and_nothing_else()
    {
        var well = new GameWorld(Hall, 1, Balance.Default, well: new WellPlan(4, 0, 0)).Well;
        var teleporter = new Teleporter(0, new TeleporterPlan(2, 2, 0, TeleporterSite.Midway), Hall);
        var ways = new EnemyWays([PlayerAt(0, 4)], [ChestAt(2, 0), ChestAt(3, 0, hidden: true)], well, [teleporter]);

        Assert.Equal([(2, 0), (4, 0), (2, 2)], Walls(ways.Map(Hall, null)));

        // In the middle of the cell (5, 3) it fills that one alone.
        var stairs = new Stairs(Hall.CellCenter(5, 3), 1f, 4f);
        Assert.Equal([(2, 0), (4, 0), (2, 2), (5, 3)], Walls(ways.Map(Hall, stairs)));
        Assert.Equal([(2, 0), (4, 0), (4, 1), (2, 2)], Walls(ways.Map(Hall, new Stairs(Hall.CellCenter(4, 1), 1f, 4f))));
        Assert.Equal([(2, 0), (4, 0), (2, 2)], Walls(ways.Map(Hall, null)));
    }

    [Fact]
    public void A_chest_that_rises_becomes_a_wall()
    {
        var chest = ChestAt(3, 2, hidden: true);
        var ways = new EnemyWays([PlayerAt(0, 4)], [chest], null, []);
        Assert.Empty(Walls(ways.Map(Hall, null)));

        chest.StartRising();
        chest.Tick();

        Assert.Equal([(3, 2)], Walls(ways.Map(Hall, null)));
    }

    [Fact]
    public void The_start_the_dummies_and_the_cell_of_every_player_stay_open()
    {
        Chest[] chests = [ChestAt(0, 0), ChestAt(6, 4), ChestAt(3, 1), ChestAt(5, 2), ChestAt(1, 3)];
        var ways = new EnemyWays([PlayerAt(3, 1), PlayerAt(5, 2)], chests, null, []);

        Assert.Equal([(1, 3)], Walls(ways.Map(Hall, null)));
    }

    // The lists of this tick and of the map change places each time: every step has to be noticed, also the one back to where
    // it was two maps ago, and with more cells or fewer.
    [Fact]
    public void It_follows_a_player_from_chest_to_chest_and_back()
    {
        List<Player> players = [PlayerAt(0, 4)];
        var ways = new EnemyWays(players, [ChestAt(1, 1), ChestAt(2, 1), ChestAt(4, 3)], null, []);

        foreach (var (x, z) in ((int, int)[])[(0, 4), (1, 1), (2, 1), (1, 1), (0, 4), (4, 3), (1, 1), (0, 4), (0, 3)])
        {
            players[0] = PlayerAt(x, z);
            Assert.Equal((((int, int)[])[(1, 1), (2, 1), (4, 3)]).Where(cell => cell != (x, z)), Walls(ways.Map(Hall, null)));
        }
    }

    [Fact]
    public void It_follows_a_player_from_prop_to_prop_and_back()
    {
        var level = Hall.WithProps([BarrelIn(1, 1), BarrelIn(3, 2), BarrelIn(5, 3)]);
        List<Player> players = [PlayerAt(0, 4)];
        var ways = new EnemyWays(players, [], null, []);

        foreach (var (x, z) in ((int, int)[])[(0, 4), (1, 1), (3, 2), (1, 1), (0, 4), (5, 3), (1, 1), (0, 4), (0, 3)])
        {
            players[0] = PlayerAt(x, z);
            Assert.Equal((((int, int)[])[(1, 1), (3, 2), (5, 3)]).Where(cell => cell != (x, z)), Walls(ways.Map(level, null)));
        }
    }

    [Fact]
    public void It_is_the_same_map_until_a_cell_changes_or_the_level_does()
    {
        List<Player> players = [PlayerAt(0, 4)];
        var ways = new EnemyWays(players, [ChestAt(1, 1)], null, []);
        var map = ways.Map(Hall, null);

        players[0] = PlayerAt(0, 3);
        Assert.Same(map, ways.Map(Hall, null));
        players[0] = PlayerAt(1, 1);
        Assert.NotSame(map, ways.Map(Hall, null));

        var furnished = Hall.WithProps([BarrelIn(3, 2)]);
        ways.Forget();
        Assert.Equal([(3, 2)], Walls(ways.Map(furnished, null)));
        ways.Forget();
        Assert.Empty(Walls(ways.Map(Hall, null)));
    }

    [Fact]
    public void In_the_world_a_door_that_opens_is_open_in_it_too()
    {
        var world = new GameWorld(LevelParser.Parse("#P#\n#.#\n#.#"), 1, Balance.Default, [new LevelDoor(1, 1, 0, 1, RoomSide.South)]);
        Assert.True(world.EnemyPaths()[1, 1].IsSolid);

        world.Tick(PlayerInput.None with { Interact = true });

        Assert.False(world.EnemyPaths()[1, 1].IsSolid);
    }

    // Enemies keep the map they were given until their next turn.
    [Fact]
    public void A_map_already_given_out_never_changes()
    {
        List<Player> players = [PlayerAt(0, 4)];
        var level = Hall.WithProps([BarrelIn(3, 2)]);
        var ways = new EnemyWays(players, [ChestAt(1, 1), ChestAt(4, 1)], null, []);
        var first = ways.Map(level, null);

        foreach (var (x, z) in ((int, int)[])[(1, 1), (4, 1), (3, 2), (1, 1)])
        {
            players[0] = PlayerAt(x, z);
            ways.Map(level, null);
        }

        Assert.Equal([(1, 1), (4, 1), (3, 2)], Walls(first));
        Assert.Empty(Walls(level));
    }

    [Fact]
    public void Without_anything_in_the_way_it_is_the_level_itself()
    {
        var ways = new EnemyWays([PlayerAt(0, 4)], [], null, []);

        Assert.Same(Hall, ways.Map(Hall, null));
    }

    [Fact]
    public void Asking_again_makes_no_object()
    {
        var level = Hall.WithProps([BarrelIn(3, 2), BarrelIn(5, 1)]);
        var teleporter = new Teleporter(0, new TeleporterPlan(2, 3, 0, TeleporterSite.Midway), Hall);
        var stairs = new Stairs(Hall.CellCenter(5, 3), 1f, 4f);
        var ways = new EnemyWays([PlayerAt(3, 2)], [ChestAt(1, 1), ChestAt(4, 1)], null, [teleporter]);
        ways.Map(level, stairs);
        var map = ways.Map(level, stairs);

        const int Times = 50;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < Times; i++)
        {
            ways.Map(level, stairs);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal([(1, 1), (4, 1), (5, 1), (2, 3), (5, 3)], Walls(map));
    }
}
