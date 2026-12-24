using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1007: props where a room bends, narrows or opens hold up no enemy. Every kind of enemy starts out of the player's
/// sight, and a hit wakes it; what counts is that it hits the player, who stands still, in the end.
/// </summary>
public class PropRoomWaysTests
{
    private const int Second = SimulationClock.TicksPerSecond;

    // Without a prop the slowest of them, the warden, needs up to 18 seconds.
    private const int LongEnough = 25 * Second;

    // E: the enemy, P: the player, X: a prop. A bend one cell wide is too narrow for Gorm.
    private static readonly Dictionary<string, (string Map, bool FitsGorm)> Rooms = new()
    {
        ["bend, before it"] = ("#######\n#E...X#\n#####.#\n#P....#\n#######", false),
        ["bend, in it"] = ("#######\n#E....#\n#####X#\n#P....#\n#######", false),
        ["bend, behind it"] = ("#######\n#E....#\n#####.#\n#P...X#\n#######", false),
        ["dividing wall, before its end"] = ("#########\n#E......#\n#.....X.#\n######..#\n#.......#\n#P......#\n#########", true),
        ["dividing wall, behind its end"] = ("#########\n#E......#\n#.......#\n######..#\n#.....X.#\n#P......#\n#########", true),
        ["dividing wall, on both sides"] = ("#########\n#E......#\n#.....X.#\n######..#\n#.....X.#\n#P......#\n#########", true),
        ["wide passage, in it"] = ("#######\n#..E..#\n#.....#\n##X.###\n#.....#\n#..P..#\n#######", true),
        ["wide passage, before and behind it"] = ("#######\n#..E..#\n#..X..#\n##..###\n#.X...#\n#..P..#\n#######", true),
        ["hall, in the middle"] = ("#######\n#E....#\n#..X..#\n#..X..#\n#....P#\n#######", true),
        ["hall, round the player"] = ("#######\n#E....#\n#.....#\n#...X.#\n#...XP#\n#######", true),
    };

    public static TheoryData<string, char, string> RoomsPropsAndEnemies
    {
        get
        {
            var data = new TheoryData<string, char, string>();
            foreach (var (room, (_, fitsGorm)) in Rooms)
            {
                foreach (var set in PropLibrary.Sets)
                {
                    foreach (var enemy in (string[])["ghoul", "bat", "warden", .. fitsGorm ? ["Gorm"] : (string[])[]])
                    {
                        data.Add(room, set.Symbol, enemy);
                    }
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(RoomsPropsAndEnemies))]
    public void Every_enemy_hits_the_player_behind_it(string room, char symbol, string enemy)
    {
        var world = WorldWith(Rooms[room].Map.Replace('X', symbol), enemy);

        Assert.True(TicksToTheHit(world, enemy) is not null, $"the {enemy} is stuck at {Feet(world)}");
    }

    [Theory]
    [InlineData("ghoul", 1.5f, 1.5f, 10.8f)]
    [InlineData("ghoul", 2f, 2f, 10.8f)]
    [InlineData("ghoul", 2.6f, 1.2f, 11.2f)]
    [InlineData("warden", 2.6f, 1.2f, 11.2f)]
    public void A_waypoint_deep_in_a_wide_prop_leads_round_the_corner_behind_it(string enemy, float width, float depth, float x)
    {
        // Before the end of the wall, over the cell's middle at which the way bends: from where the enemy comes, the next
        // waypoint lies behind the wall.
        var block = new Prop(PropLibrary.Table with { Body = PropBody.Box(width, depth, 2.4f) }, x, 4.4f);
        var world = WorldWith("########\n#E.....#\n#......#\n#####..#\n#P.....#\n#......#\n########", enemy, block);

        Assert.True(TicksToTheHit(world, enemy) is not null, $"the {enemy} is stuck at {Feet(world)}");
    }

    [Fact]
    public void A_warden_takes_the_wider_side_of_a_table_before_a_passage()
    {
        // 1.43 m on the left, 1.07 m on the right: the cell the table covers less stays open for the search.
        var table = new Prop(PropLibrary.Table, 6.18f, 5.94f);
        var world = WorldWith("#######\n#..E..#\n#.....#\n##..###\n#.....#\n#..P..#\n#######", "warden", table);

        Assert.True(TicksToTheHit(world, "warden") is not null, $"the warden is stuck at {Feet(world)}");
    }

    [Fact]
    public void A_bat_flies_over_a_low_prop_at_a_bend_as_if_it_was_not_there()
    {
        const string Bend = "#######\n#E....#\n#####.#\n#P....#\n#######";
        var barrel = new Prop(PropLibrary.Barrel, 11f, 7f);

        Assert.Equal(TicksToTheHit(WorldWith(Bend, "bat"), "bat"), TicksToTheHit(WorldWith(Bend, "bat", barrel), "bat"));
    }

    [Fact]
    public void Gorm_finds_his_way_round_a_prop_on_the_edge_of_two_cells()
    {
        // Between the crate and the lower wall he does not fit, above it there is room for three of him.
        var crate = new Prop(PropLibrary.LargeCrate, 8.75f, 8.1f);
        var world = WorldWith("#######\n#E....#\n#.....#\n#.....#\n#....P#\n#######", "Gorm", crate);

        Assert.True(TicksToTheHit(world, "Gorm") is not null, $"Gorm is stuck at {Feet(world)}");
    }

    [Fact]
    public void Gorm_walks_out_of_the_cell_of_a_prop_that_leaves_him_room_in_it()
    {
        // The bucket stands in a corner of the cell he starts in: a wall for the grid search, but not for him.
        var bucket = new Prop(PropLibrary.Bucket, 3.8f, 5.8f);
        var world = WorldWith("#########\n#.......#\n#E......#\n######..#\n#.......#\n#P......#\n#########", "Gorm", bucket);

        Assert.True(TicksToTheHit(world, "Gorm") is not null, $"Gorm is stuck at {Feet(world)}");
    }

    [Fact]
    public void A_ghoul_still_finds_a_player_who_steps_into_the_cell_of_a_prop_while_it_hunts_them()
    {
        // The table's cell is closed for the search as long as nobody stands in it. Now the player leans on the table.
        var table = new Prop(PropLibrary.Table, 7f, 9f);
        var world = WorldWith("########\n#E.....#\n######.#\n#......#\n#......#\n#P.....#\n########", "ghoul", table);
        RunTicks(world, PlayerInput.None, Second);

        world.Player.PlaceAt(new Vector3(7f, 0f, table.Ground.Max.Y + BodySizes.Player.Radius));

        Assert.Equal((3, 4), Level.ToGrid(world.Player.Position.X, world.Player.Position.Z));
        Assert.True(TicksToTheHit(world, "ghoul") is not null, $"the ghoul is stuck at {Feet(world)}");
    }

    private static GameWorld WorldWith(string map, string enemy, params Prop[] props)
    {
        var at = map.IndexOf('E');
        var row = map[..at].Count(sign => sign == '\n');
        (int X, int Z)[] start = [(at - (map[..at].LastIndexOf('\n') + 1), row)];
        (int X, int Z)[] none = [];
        var level = LevelParser.Parse(map.Replace('E', '.'));
        level = level.WithProps([.. level.Props, .. props]).WithEnemies(
            enemy == "ghoul" ? start : none, enemy == "bat" ? start : none, enemy == "Gorm" ? start : none, enemy == "warden" ? start : none);

        // Gorm only walks: his charge and his throw would hide whether he finds his way.
        var world = new GameWorld(level, balance: Tough with { Gorm = Tough.Gorm with { NearRange = 0f, FarRange = 0f } });
        Assert.Single(world.Enemies).TakeDamage(1, []);
        return world;
    }

    // The ticks until the enemy first hits the player - Gorm: until he stands before them - or null if it never does.
    private static long? TicksToTheHit(GameWorld world, string enemy)
    {
        var health = world.Player.Health;
        var before = world.Ticks;
        var arrived = RunUntil(world, PlayerInput.None, LongEnough, w => enemy == "Gorm"
            ? FlatDistance(Feet(w), w.Player.Position) <= w.Balance.Gorm.StopDistance + 0.1f
            : w.Player.Health < health);
        return arrived ? world.Ticks - before : null;
    }

    private static Vector3 Feet(GameWorld world) => Assert.Single(world.Enemies).ShownPosition;
}
