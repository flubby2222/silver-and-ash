using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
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

    // A ghoul trembled at the edge of a cell with a prop: from one side its way led right, from the other left.
    private const string TwoWays =
        "##########\n#........#\n#..b.....#\n#ut.c....#\n#E...uP..#\n#.....u..#\n#......s.#\n#........#\n#........#\n##########";

    // The way of the grid led through the cell of the pumpkin, the way round the props outside.
    private const string PumpkinInTheRow =
        "##########\n#........#\n#........#\n#........#\n#........#\n#........#\n#........#\n#E.u.....#\n#..pP....#\n##########";

    // The player between three props that count as one rectangle for Gorm: it must not enclose them.
    private const string PlayerInANook =
        "##############\n#.k..........#\n#........t...#\n#..........e.#\n#....cu......#\n#...........c#\n#.......E....#\n#............#\n"
        + "#.....s.k....#\n#.....k......#\n#....tPk.....#\n#......b.....#\n#.......c....#\n##############";

    // The way round the bucket is longer than two cells: its cell must be closed all the same.
    private const string LongWayRound =
        "#########\n#.....c.#\n#.p...P.#\n#.....k.#\n#....uEe#\n#.......#\n#.......#\n#.......#\n#########";

    // Issue #1510: the middle of the last free cell between the props lies in one of them, but Gorm fits past beside it.
    // The halls of seeds 1706 and 1963 of the bot's mode "furnished".
    private const string LastFreeCell1706 =
        "##############\n#......c...p.#\n#.......k....#\n#b......t....#\n#....P.....u.#\n#.......c.e..#\n#..........s.#\n#t...........#\n"
        + "#...b........#\n#....s.......#\n#.......eb...#\n#s...........#\n#Ee.b......k.#\n##############";

    private const string LastFreeCell1963 =
        "#########\n#...t...#\n#.b.kbE.#\n#....b..#\n#.k.P.up#\n#...p...#\n#.......#\n#...b...#\n#########";

    // Halls four times as full, where he walks between props that nearly touch him: from inside such a gap the way of the
    // grid or the one round the props leads back out, so he must not leave the way that fits him there.
    private const string GapBesideTheWay =
        "###########\n#..P..ps..#\n#.....c.E.#\n#...c.pp..#\n#.pt.c..b.#\n#u..k...k.#\n#c.k......#\n#.........#\n#..s..p...#\n#..c.p.tb.#\n###########";

    private const string GapInSightOfThePlayer =
        "##########\n#...Ek.k.#\n#b.ku..u.#\n#eu.b.Pt.#\n#uu.k..b.#\n#......c.#\n#.....tpk#\n#...kk.kk#\n#..bb...s#\n##########";

    // The way of the grid search runs through the middle of a cell with a prop that was left open (furnished, seed 23635, and
    // seed 617 of halls four times as full): every waypoint is free, the way between two of them is not.
    private const string ThroughAnOpenCell =
        "#########\n#..p..e.#\n#.....eE#\n#.....p.#\n#....t..#\n#b...Pu.#\n#.....cs#\n#.......#\n#########";

    // Seed 33887: the line passes the bucket by, the body does not.
    private const string BesideTheLine =
        "#########\n#.....c.#\n#.......#\n#.s..c.u#\n#.....sP#\n#E...t..#\n#ct..t..#\n#....e..#\n#########";

    private const string TwoWaysInTurns =
        "########\n#c.....#\n#P.u...#\n#s.uc.c#\n#......#\n#..sucp#\n#bp.tEu#\n########";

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
        ["platform, at the foot of the only way down"] = ("########\n#E12333#\n######X#\n######.#\n#P.....#\n########", false),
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
                var isCorner = Corners.Contains(room);
                foreach (var set in PropLibrary.Sets.Where(set => (fitsGorm || !TooDeepForABend.Contains(set.Symbol))
                    && !(isCorner && TooWideForACorner.Contains(set.Symbol))))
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

    // Issue #1475: the straw bed, the iron cage and the shut grille door leave a warden (1 m wide) no way past them where a room
    // is one cell wide. They stand in all other rooms above.
    private const string TooDeepForABend = "rig";

    // Issue #1531: the pew and the grave cross stand free in the middle of their cell and reach so far out that a warden does
    // not get round them where a room one cell wide turns. In a straight stretch and everywhere else they stand above.
    private const string TooWideForACorner = "vy";

    private static readonly string[] Corners = ["bend, before it", "bend, behind it"];

    [Fact]
    public void Only_pieces_a_warden_does_not_fit_past_are_left_out_of_the_narrow_rooms()
    {
        foreach (var set in PropLibrary.Sets)
        {
            var depth = set.Parts.Where(part => part.Kind.BlocksWay).Sum(part => 2f * part.Kind.Body.HalfSize.Y);
            var leavesTooLittle = set.Parts.Count == 1
                && (set.Alignment == PropAlignment.Passage || Level.CellSize - depth < 2f * BodySizes.CryptWarden.Radius);
            Assert.Equal(TooDeepForABend.Contains(set.Symbol), leavesTooLittle);
        }
    }

    [Fact]
    public void Only_free_pieces_a_warden_does_not_get_round_are_left_out_of_the_corners()
    {
        // A free piece stands in the middle of its cell. At a corner the warden has to pass between it and the inner corner
        // of the walls.
        foreach (var set in PropLibrary.Sets.Where(set => set.Alignment == PropAlignment.Free && !TooDeepForABend.Contains(set.Symbol)))
        {
            var kind = set.Parts[0].Kind;
            var gap = Vector2.Max(Vector2.Zero, new Vector2(Level.CellSize / 2f) - kind.Body.HalfSize).Length();

            Assert.Equal(TooWideForACorner.Contains(set.Symbol), kind.BlocksWay && gap < 2f * BodySizes.CryptWarden.Radius);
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

    // Issue #1475: nobody goes round the ball, steps onto it or stops before it. Straight on its way, in the middle of a hall.
    [Theory]
    [InlineData("ghoul")]
    [InlineData("warden")]
    [InlineData("Gorm")]
    public void An_enemy_walks_through_the_iron_ball_as_if_it_was_not_there(string enemy)
    {
        const string Hall = "#######\n#..E..#\n#.....#\n#.....#\n#.....#\n#.....#\n#..P..#\n#######";
        var ball = new Prop(PropLibrary.BallAndChain, 7f, 8f);
        var (without, with) = (new List<Vector3>(), new List<Vector3>());

        Assert.NotNull(TicksToTheHit(WorldWith(Hall, enemy), enemy, world => without.Add(Feet(world))));
        Assert.NotNull(TicksToTheHit(WorldWith(Hall, enemy, ball), enemy, world => with.Add(Feet(world))));

        Assert.Equal(without, with);
        Assert.Contains(with, feet => FlatDistance(feet, new Vector3(7f, 0f, 8f)) < ball.Kind.Body.HalfSize.X);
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

    [Theory]
    [InlineData(TwoWays, "ghoul")]
    [InlineData(TwoWays, "bat")]
    [InlineData(TwoWays, "warden")]
    [InlineData(TwoWays, "Gorm")]
    [InlineData(PumpkinInTheRow, "ghoul")]
    [InlineData(PumpkinInTheRow, "bat")]
    [InlineData(PumpkinInTheRow, "warden")]
    [InlineData(PumpkinInTheRow, "Gorm")]
    [InlineData(PlayerInANook, "Gorm")]
    [InlineData(LongWayRound, "Gorm")]
    [InlineData(LastFreeCell1706, "ghoul")]
    [InlineData(LastFreeCell1706, "warden")]
    [InlineData(LastFreeCell1706, "Gorm")]
    [InlineData(LastFreeCell1963, "ghoul")]
    [InlineData(LastFreeCell1963, "warden")]
    [InlineData(LastFreeCell1963, "Gorm")]
    [InlineData(GapBesideTheWay, "Gorm")]
    [InlineData(GapInSightOfThePlayer, "Gorm")]
    [InlineData(ThroughAnOpenCell, "Gorm")]
    [InlineData(TwoWaysInTurns, "warden")]
    [InlineData(BesideTheLine, "Gorm")]
    public void In_a_furnished_hall_it_comes_straight_through_without_turning_back_and_forth(string map, string enemy) =>
        AssertComesThrough(map, enemy);

    [Theory]
    [InlineData("ghoul")]
    [InlineData("bat")]
    [InlineData("warden")]
    [InlineData("Gorm")]
    public void In_random_halls_every_enemy_comes_through(string enemy)
    {
        // 6 to 12 cells wide, 3 to 12 % of them with props, the same halls in every run.
        for (var seed = 0; seed < 60; seed++)
        {
            AssertComesThrough(RandomHall(seed), enemy);
        }
    }

    private static void AssertComesThrough(string map, string enemy) => AssertComesThrough(WorldWith(map, enemy), enemy, map);

    private static void AssertComesThrough(GameWorld world, string enemy, string map)
    {
        var (at, heading, turns) = (Feet(world), Vector3.Zero, 0);
        var ticks = TicksToTheHit(world, enemy, w =>
        {
            var step = (Feet(w) - at) with { Y = 0f };
            at = Feet(w);
            if (step.Length() > 0.001f)
            {
                turns += Vector3.Dot(Vector3.Normalize(step), heading) < -0.5f ? 1 : 0;
                heading = Vector3.Normalize(step);
            }
        });

        Assert.True(ticks is not null, $"the {enemy} is stuck at {at} after {turns} turns in\n{map}");

        // A bat circles before it dives, and turns at the walls while it does - in an empty hall too.
        Assert.True(enemy == "bat" || turns <= 4, $"the {enemy} turned round {turns} times in\n{map}");
    }

    // Issue #1728: the player walks up to a stack of crates and leans on its smaller one. A ghoul that came from beyond the
    // other end of the stack stepped to and fro at the stack's corner, just out of reach, as long as he stood there. So did
    // Gorm, where a barrel stood so near the stack that he had to go round both.
    [Theory]
    [InlineData("ghoul", '.', -1f)]
    [InlineData("ghoul", '.', 1f)]
    [InlineData("Gorm", 'b', -1f)]
    public void An_enemy_from_any_side_comes_to_a_player_who_walked_up_to_a_stack_of_crates_and_leans_on_it(string enemy, char beside, float side)
    {
        var hall = string.Join('\n', Enumerable.Range(0, 17).Select(z => string.Concat(Enumerable.Range(0, 17).Select(x =>
            x is 0 or 16 || z is 0 or 16 ? '#' : (x, z) switch { (8, 8) => 'c', (7, 9) => beside, (8, 6) => 'P', (2, 2) => 'E', _ => '.' }))));
        for (var degrees = 0; degrees < 360; degrees += 15)
        {
            var world = WorldWith(hall, enemy);
            var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180f);
            Assert.Single(world.Enemies).PlaceAt(new Vector3(17.5f + (6f * cos), 0f, 17f + (0.64f * side) + (6f * sin)));

            LeanOnTheSmallCrate(world, new Vector2(17f, 17f), side);
            AssertComesThrough(world, enemy, $"the hall with the stack, from {degrees} degrees");
        }
    }

    // The player walks at the smaller crate of the stack in the middle of a cell, from one side of it, until it stops them.
    private static void LeanOnTheSmallCrate(GameWorld world, Vector2 stack, float side)
    {
        var (player, x) = (world.Player, stack.X + 0.5f);
        player.PlaceAt(new Vector3(x, 0f, stack.Y + (1.5f * side)));
        PhotoStudio.Face(player, new Vector3(x, BodySizes.Player.EyeHeight, stack.Y));
        RunTicks(world, new PlayerInput(new Vector2(0f, 1f), Vector2.Zero, false), Second / 2);
        Assert.InRange(MathF.Abs(player.Position.Z - stack.Y), 0.6f, 0.7f);
    }

    private static string RandomHall(int seed)
    {
        var random = new Random(seed);
        var size = 6 + random.Next(7);
        var share = 0.03 + (random.NextDouble() * 0.09);

        // The props of paket 1 in this order, as in FurnishedHalls of the bot run: one more in the draw would turn the hall
        // of every seed into another one (issue #1475). The pieces of the dungeon cell are in the rooms above.
        const string symbols = "bpctseuk";
        var rows = Enumerable.Range(0, size + 2)
            .Select(z => Enumerable.Range(0, size + 2)
                .Select(x => x == 0 || z == 0 || x > size || z > size ? '#'
                    : random.NextDouble() < share ? symbols[random.Next(symbols.Length)] : '.')
                .ToArray())
            .ToArray();
        (int X, int Z) Cell() => (1 + random.Next(size), 1 + random.Next(size));

        var player = Cell();
        var enemy = Cell();
        while (enemy == player)
        {
            enemy = Cell();
        }

        rows[player.Z][player.X] = 'P';
        rows[enemy.Z][enemy.X] = 'E';
        return string.Join('\n', rows.Select(row => new string(row)));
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
    private static long? TicksToTheHit(GameWorld world, string enemy, Action<GameWorld>? eachTick = null)
    {
        var health = world.Player.Health;
        var before = world.Ticks;
        var arrived = RunUntil(world, PlayerInput.None, LongEnough, w =>
        {
            eachTick?.Invoke(w);
            return enemy == "Gorm"
                ? FlatDistance(Feet(w), w.Player.Position) <= w.Balance.Gorm.StopDistance + 0.1f
                : w.Player.Health < health;
        });
        return arrived ? world.Ticks - before : null;
    }

    private static Vector3 Feet(GameWorld world) => Assert.Single(world.Enemies).ShownPosition;
}
