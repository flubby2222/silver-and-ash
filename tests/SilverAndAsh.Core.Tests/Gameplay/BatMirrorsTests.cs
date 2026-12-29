using System.Numerics;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1694: a bat finds its way to a player by a teleporter. Its mirrors hid the player, but stood in no way it
/// searched: it was caught between a mirror and a wall, or circled in a corner without ever seeing them. The rooms are the
/// surroundings of the teleporter "Midway Hall" of the seeds named; places are in metres from the teleporter's middle.
/// </summary>
public class BatMirrorsTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly int LongestTurn = SimulationClock.SecondsToTicks(Balance.Default.Bat.TurnRoundMax);

    // Seed 94: a corner of a wall beside the teleporter, the player 12 m further down the hall behind it.
    private static readonly Place Corner = new(
        5, 4, new Vector2(-0.7071068f, -0.7071068f),
        ".#####....#",
        ".#####....#",
        "..........#",
        "..........#",
        "P.........#",
        "#####.....#",
        "#####.....#",
        "#####.....#",
        "#####.....#",
        "#####.....#",
        "#####.....#",
        "#####.....#");

    private static readonly Vector3 FarDownTheHall = new(-0.089f, 0f, 12.65f);
    private static readonly Vector3 BetweenMirrorAndWall = new(-1.043f, 2.25f, 0.65f);

    // Seed 73: the player among the mirrors, the front looks at a narrow hall with a corner at each end.
    private static readonly Place NarrowHall = new(
        5, 4, new Vector2(-1f, 0f),
        "##.....####",
        "##.###.####",
        "##.#.#.####",
        ".#.....####",
        "P......####",
        ".#.....####",
        "##.#.#.####",
        "##.###.####",
        "##.....####");

    private static readonly Vector3 AmongTheMirrors = new(-0.192f, 0f, -0.137f);

    // Seed 2047: past the edge of a mirror the bat sees the player for a tick now and then, but no dive gets there.
    private static readonly Place Nook = new(
        5, 4, new Vector2(0f, -1f),
        "#####P..###",
        "#####.#####",
        "#####.#####",
        "#.........#",
        "#.##...##.#",
        "#.#.....#.#",
        "#.##...##.#",
        "#.........#",
        "###########");

    // Seed 19: the straight way and the searched one lead round the teleporter on different sides.
    private static readonly Place OpenHall = new(
        5, 4, new Vector2(-0.96152395f, 0.27472112f),
        "#####...###",
        "#####...###",
        "#####...###",
        "#####...###",
        "........###",
        "...........",
        "...........",
        "...........",
        "P..........");

    // Seed 40005: halls on two sides, the wall runs right along the mirrors.
    private static readonly Place TwoHalls = new(
        5, 5, new Vector2(0.7071068f, 0.7071068f),
        "#P....#####",
        "#.....#####",
        "#.....#####",
        "#.....#####",
        "#.....#####",
        "#..........",
        "#..........",
        "#..........",
        "#....#####.",
        "#....#####.",
        "#....#####.");

    // Seeds 30096 and 40071: a wide hall, the teleporter at its edge beside the way into the next one.
    private static readonly Place EdgeOfTheHall = new(
        5, 5, new Vector2(0.7071068f, 0.7071068f),
        "###########",
        "P..........",
        "...........",
        "...........",
        "...........",
        "........###",
        "#####...###",
        "#####...###",
        "#####...###",
        "#####...###",
        "#####......");

    // Seed 41026: a small chamber with a way round it, the front looks at the way out.
    private static readonly Place Chamber = new(
        5, 5, new Vector2(0f, 1f),
        "###########",
        "###########",
        "###########",
        "###########",
        "#P........#",
        "#.##...##.#",
        "#.#.....#.#",
        "#.##...##.#",
        "#.........#",
        "#####.#####",
        "#####.#####");

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Between_a_mirror_and_the_corner_of_a_wall_it_is_not_caught(int seed)
    {
        var world = Corner.World(seed, FarDownTheHall, BetweenMirrorAndWall);

        Assert.True(BitesWithin(world, 12 * Second), $"Never bit the player, ends at {Corner.From(world.Bats[0].Position)}.");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void It_does_not_circle_out_of_sight_for_good(int seed)
    {
        var world = NarrowHall.World(seed, AmongTheMirrors, new Vector3(-1.6f, 2.2f, 3.2f));

        Assert.True(BitesWithin(world, 30 * Second), $"Never bit the player, ends at {NarrowHall.From(world.Bats[0].Position)}.");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Glimpses_past_the_edge_of_a_mirror_do_not_keep_it_circling(int seed)
    {
        var world = Nook.World(seed, new Vector3(-1.524f, 0f, 0.345f), new Vector3(2.65f, 2.3f, -0.95f));

        Assert.True(BitesWithin(world, 30 * Second), $"Never bit the player, ends at {Nook.From(world.Bats[0].Position)}.");
    }

    // Straight at the player in one tick and along the searched way in the next, it would tremble on the spot for good.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void On_its_way_round_the_mirrors_it_never_turns_back_from_tick_to_tick(int seed)
    {
        var world = OpenHall.World(seed, new Vector3(-0.65f, 0f, -1.048f), new Vector3(-0.663f, 2.18f, 2.964f));
        var bat = world.Bats[0];
        var (seeking, bites) = (0, 0);
        var (before, heading) = (bat.Position, Vector3.Zero);

        for (var tick = 0; tick < 40 * Second; tick++)
        {
            var sought = bat.SeeksWayIn;
            world.Tick(PlayerInput.None);
            var step = (bat.Position - before) with { Y = 0f };
            before = bat.Position;
            bites += world.Events.OfType<BatBit>().Count();
            if (sought && bat.SeeksWayIn)
            {
                seeking++;
                Assert.True(step.Length() > 0.01f, $"Tick {tick}: it stands at {OpenHall.From(bat.Position)}.");
                Assert.True(Vector3.Dot(step, heading) >= 0f, $"Tick {tick}: it turns back at {OpenHall.From(bat.Position)}.");
            }

            heading = step;
        }

        Assert.True(seeking > 0, "It never flew to the player - the test proves nothing.");
        Assert.True(bites > 0, "It never bit the player.");
    }

    // The rule tick by tick: it sets off once it has circled as long as it goes one way at most without a way in, and
    // having found one it circles for that long again.
    [Fact]
    public void It_flies_to_the_player_exactly_when_it_circled_too_long_without_a_way_in()
    {
        var world = NarrowHall.World(1, AmongTheMirrors, new Vector3(-1.6f, 2.2f, 3.2f));
        var bat = world.Bats[0];
        var circled = 0;
        var waits = new List<int>();

        for (var tick = 0; tick < 60 * Second; tick++)
        {
            var (circling, sought) = (bat.State is BatState.Circling or BatState.Lurking, bat.SeeksWayIn);
            world.Tick(PlayerInput.None);
            circled = sought ? 0 : circling ? circled + 1 : circled;
            if (bat.SeeksWayIn)
            {
                Assert.False(CouldDive(world), $"Tick {tick}: it is over the player and still on its way.");
                if (!sought)
                {
                    waits.Add(circled);
                }
            }
        }

        Assert.True(waits.Count > 1, $"It set off {waits.Count} times.");
        Assert.Equal(LongestTurn, waits[0]);
        Assert.All(waits, wait => Assert.True(wait >= LongestTurn, $"It set off again after {wait} ticks."));
    }

    // Four ways in which it waited for good for a dive that never came. It must go on biting to the end of the minute:
    // the first bites came in time even where it hung still afterwards.
    [Theory]
    [InlineData(40005)]
    [InlineData(400050)]
    public void Wedged_between_a_mirror_and_a_wall_on_its_way_in_it_tries_another_place(int seed) =>
        AssertKeepsBiting(TwoHalls, seed, new Vector3(0.287f, 0f, -0.944f), new Vector3(-2.296f, 2.2f, 1.548f));

    [Theory]
    [InlineData(30096)]
    [InlineData(300960)]
    public void Right_over_the_player_but_behind_a_mirror_it_tries_another_place(int seed) =>
        AssertKeepsBiting(EdgeOfTheHall, seed, new Vector3(-0.944f, 0f, 0.416f), new Vector3(1.372f, 2.2f, -0.882f));

    [Theory]
    [InlineData(40071)]
    [InlineData(400710)]
    public void Among_the_mirrors_itself_it_flies_out_to_dive(int seed) =>
        AssertKeepsBiting(EdgeOfTheHall, seed, new Vector3(-1f, 0f, 0.477f), new Vector3(-4.306f, 2.2f, -0.626f));

    [Theory]
    [InlineData(41026)]
    [InlineData(410260)]
    public void Seeing_the_player_from_outside_it_does_not_only_spit(int seed) =>
        AssertKeepsBiting(Chamber, seed, new Vector3(-0.03f, 0f, 0.38f), new Vector3(3.12f, 2.2f, -2.05f));

    // It never gets to any place: it gives each of them up after a while, circles, and looks again.
    [Fact]
    public void A_place_it_does_not_get_to_does_not_hold_it_for_good()
    {
        var world = NarrowHall.World(1, AmongTheMirrors, new Vector3(-1.6f, 2.2f, 3.2f), HangingStill);
        var bat = world.Bats[0];
        var (seeking, longest, setOff) = (0, 0, 0);

        for (var tick = 0; tick < 60 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
            setOff += bat.SeeksWayIn && seeking == 0 ? 1 : 0;
            seeking = bat.SeeksWayIn ? seeking + 1 : 0;
            longest = Math.Max(longest, seeking);
        }

        Assert.True(setOff > 1, $"It set off {setOff} times.");
        Assert.InRange(longest, LongestTurn, 4 * LongestTurn);
    }

    // The places are for a player where they stood. After a few steps it looks for new ones, but not before a search of a way
    // is due again: looking anew with every step, it would change its goal all the time. It hangs where it is, so that
    // every place it tries takes its whole time and the ticks show how many it tried from when on.
    [Fact]
    public void Once_the_player_has_walked_on_it_looks_for_new_places()
    {
        const int Steps = 14;
        var world = NarrowHall.World(1, AmongTheMirrors, new Vector3(-1.6f, 2.2f, 3.2f), HangingStill);
        var bat = world.Bats[0];
        for (var tick = 0; tick < 2 * LongestTurn && !bat.SeeksWayIn; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.True(bat.SeeksWayIn, "It never set off - the test proves nothing.");
        var stood = world.Player.Position;
        var sought = 0;
        while (bat.SeeksWayIn && sought < 10 * LongestTurn)
        {
            world.Tick(sought < Steps ? new PlayerInput(new Vector2(0f, 1f), Vector2.Zero, false) : PlayerInput.None);
            sought++;
        }

        var walked = EnemySteering.FlatDistance(world.Player.Position, stood);
        Assert.InRange(walked, 0.6f, 1.2f);
        var places = BatDive.PlacesFor(
            world.Level, bat.Position, world.Player, Lasting.Bat.DiveSpeed * SimulationClock.SecondsPerTick, Lasting.Bat.SightRange, Lasting.Bat.CircleHeightMin);
        Assert.Equal(SimulationClock.SecondsToTicks(Lasting.Bat.RepathTime) + (places.Count * LongestTurn), sought);
    }

    // The mirrors stand in the doorway between two halves of a room, and every place to dive from is on the other side:
    // the map with the closed teleporter knows no way there, so it flies through between the mirrors.
    [Theory]
    [InlineData(24, -1f, 0f, -1.76f, 0.62f, 3.77f, 1.84f)]
    [InlineData(37, 0.7071068f, 0.7071068f, -1.41f, 0.24f, 2.15f, -0.37f)]
    public void Through_the_mirrors_in_a_doorway_it_gets_to_a_place_behind_them(
        int seed, float frontX, float frontZ, float playerX, float playerZ, float batX, float batZ)
    {
        var doorway = new Place(
            5, 3, new Vector2(frontX, frontZ),
            "###########",
            "#...###...#",
            "#...###...#",
            "P.........#",
            "#...###...#",
            "#...###...#",
            "###########");

        var world = doorway.World(seed, new Vector3(playerX, 0f, playerZ), new Vector3(batX, 2.2f, batZ));

        Assert.True(BitesWithin(world, 12 * Second), $"Never bit the player, ends at {doorway.From(world.Bats[0].Position)}.");
    }

    // A place may be a gap hardly wider than the bat: it slows down for the last step. Flying past the place and back
    // again and again it would never be there, and bite once or twice in the whole minute.
    [Theory]
    [InlineData(25, 0.7071068f, 0.7071068f, 0.05f, 0.13f, 2.72f, -1.5f)]
    [InlineData(39, 0f, -1f, 0.44f, 0.21f, 3.98f, -2.8f)]
    public void It_stops_right_at_its_place_and_goes_on_biting(
        int seed, float frontX, float frontZ, float playerX, float playerZ, float batX, float batZ)
    {
        var niche = new Place(
            5, 5, new Vector2(frontX, frontZ),
            "###########",
            "###########",
            "###########",
            "#P.......##",
            "#........##",
            "###.#.#####",
            "###...#####",
            "###########");
        // How often it bites counts here, so it does not hold back out of the player's sight (issue #1403).
        var ownRhythm = Lasting with { AttackTurns = Lasting.AttackTurns with { BehindDelay = 0f } };
        var world = niche.World(seed, new Vector3(playerX, 0f, playerZ), new Vector3(batX, 2.2f, batZ), ownRhythm);
        var bites = 0;

        for (var tick = 0; tick < 60 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
            bites += world.Events.OfType<BatBit>().Count();
        }

        Assert.True(bites >= 4, $"It bit only {bites} times, ends at {niche.From(world.Bats[0].Position)}.");
    }

    // It rises straight up after a bite and may fly to a place above the player: from there every way out is as good.
    [Fact]
    public void Right_above_the_player_it_flies_out_onto_its_circle()
    {
        var level = LevelParser.Parse("#########\n#.......#\n#.......#\n#...P...#\n#.......#\n#.......#\n#########");
        var world = new GameWorld(level.WithEnemies([], [(4, 5)]), 1, Lasting);
        var bat = world.Bats[0];
        bat.PlaceAt(world.Player.Position + new Vector3(0f, 2.2f, 0f));
        bat.TakeDamage(1, []);

        for (var tick = 0; tick < 2 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.InRange(EnemySteering.FlatDistance(bat.Position, world.Player.Position), 3f, bat.CircleRadius + 0.5f);
    }

    // Its walls are only for the search of a way. The player's start cannot be one, a level like that cannot be built.
    [Fact]
    public void A_teleporter_on_the_players_start_does_not_break_the_tick()
    {
        var onTheStart = new Place(1, 1, new Vector2(0f, 1f), "#######", "#P....#", "#.....#", "#.....#", "#.....#", "#######");
        var world = onTheStart.World(1, new Vector3(6f, 0f, 6f), new Vector3(0f, 2.2f, 3f));

        Assert.True(BitesWithin(world, 30 * Second), "Never bit the player.");
    }

    // The player stands still, so every dive it begins must get through between the mirrors.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void It_begins_no_dive_that_ends_at_a_mirror(int seed)
    {
        var world = NarrowHall.World(seed, AmongTheMirrors, new Vector3(-1.6f, 2.2f, 3.2f));
        var bites = 0;

        for (var tick = 0; tick < 60 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
            bites += world.Events.OfType<BatBit>().Count();
            Assert.True(!world.Events.OfType<BatDiveMissed>().Any(), $"Tick {tick}: its dive ends at {NarrowHall.From(world.Bats[0].Position)}, the player is at {NarrowHall.From(world.Player.Position)}.");
        }

        Assert.True(bites > 1, $"It bit {bites} times.");
    }

    // A column hides the player as well, but it circles on as before: only mirrors have an inside to look into.
    [Fact]
    public void Behind_a_column_it_circles_on()
    {
        var hall = LevelParser.Parse("#########\n#.......#\n#.......#\n#...P...#\n#.......#\n#.......#\n#########").WithColumns([new Column(9f, 9f)]);
        var world = new GameWorld(hall.WithEnemies([], [(4, 5)]), 1, HangingStill);
        var bat = world.Bats[0];
        bat.TakeDamage(1, []);
        var hidden = 0;

        for (var tick = 0; tick < 3 * LongestTurn; tick++)
        {
            world.Tick(PlayerInput.None);
            hidden += LineOfSight.IsClear(world.Level, bat.Centre, world.Player.EyePosition) ? 0 : 1;
            Assert.False(bat.SeeksWayIn, $"Tick {tick}");
        }

        Assert.True(hidden > LongestTurn, $"The column hid the player for only {hidden} ticks.");
    }

    // The mirrors stand in the only way: it flies up to them as before, instead of hanging still where it is.
    [Fact]
    public void A_teleporter_in_the_only_way_does_not_keep_it_from_setting_out()
    {
        var corridor = new Place(5, 0, new Vector2(-1f, 0f), "P..........", "#########.#", "#########.#");
        var world = corridor.World(1, new Vector3(-10f, 0f, 0f), new Vector3(8f, 2.2f, 4f));

        world.Tick(PlayerInput.None);
        for (var tick = 0; tick < 3 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.InRange(corridor.From(world.Bats[0].Position).X, -10f, 2f);
    }

    [Fact]
    public void From_among_the_mirrors_it_gets_out_to_a_player_far_away()
    {
        for (var seed = 1; seed <= 5; seed++)
        {
            var world = Corner.World(seed, FarDownTheHall, new Vector3(0f, 2f, 0f));

            Assert.True(BitesWithin(world, 12 * Second), $"Seed {seed}: never bit the player, ends at {Corner.From(world.Bats[0].Position)}.");
        }
    }

    [Fact]
    public void The_same_seed_gives_the_same_flight()
    {
        List<Vector3> Flight()
        {
            var world = NarrowHall.World(7, AmongTheMirrors, new Vector3(-1.6f, 2.2f, 3.2f));
            return Enumerable.Range(0, 20 * Second).Select(_ =>
            {
                world.Tick(PlayerInput.None);
                return world.Bats[0].Position;
            }).ToList();
        }

        Assert.Equal(Flight(), Flight());
    }

    // A bat that cannot fly anywhere stays behind what hides the player.
    private static Balance HangingStill => Lasting with { Bat = Lasting.Bat with { CircleSpeed = 0f, FlySpeed = 0f } };

    // The player outlasts every run.
    private static Balance Lasting => Balance.Default with { Player = Balance.Default.Player with { MaxHealth = 1_000_000 } };

    // It sees the player right below it: there is no nearer place to fly to.
    private static bool CouldDive(GameWorld world)
    {
        var (bat, player) = (world.Bats[0], world.Player);
        return EnemySteering.FlatDistance(bat.Position, player.Position) < 0.6f
            && LineOfSight.IsClear(world.Level, bat.Centre, player.EyePosition);
    }

    // For a minute: no two bites more than half of it apart, and it never hangs still for longer than from one dive to the next.
    private static void AssertKeepsBiting(Place place, int seed, Vector3 player, Vector3 bat)
    {
        var world = place.World(seed, player, bat);
        var still = new StillCounter(world.Bats[0].Position);
        var (last, longest) = (0, 0);
        for (var tick = 1; tick <= 60 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
            still.Step(world.Bats[0].Position);
            last = world.Events.OfType<BatBit>().Any() ? tick : last;
            longest = Math.Max(longest, tick - last);
        }

        var end = $"ends at {place.From(world.Bats[0].Position)}";
        Assert.True(longest <= 30 * Second, $"No bite for {longest} ticks, {end}.");
        Assert.True(still.Longest <= SimulationClock.SecondsToTicks(Balance.Default.Bat.DiveInterval + Balance.Default.Bat.ScreechTime), $"Hangs still for {still.Longest} ticks, {end}.");
    }

    private static bool BitesWithin(GameWorld world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Tick(PlayerInput.None);
            if (world.Events.OfType<BatBit>().Any())
            {
                return true;
            }
        }

        return false;
    }

    // A room with a teleporter in the cell (X, Z) whose front looks along Front, and one bat that is awake.
    private sealed record Place(int X, int Z, Vector2 Front, params string[] Rows)
    {
        private readonly Level _level = LevelParser.Parse(string.Join('\n', Rows));

        private Vector3 Middle => _level.CellCenter(X, Z);

        public Vector3 From(Vector3 position) => position - Middle;

        public GameWorld World(int seed, Vector3 player, Vector3 bat, Balance? balance = null)
        {
            var world = new GameWorld(
                _level.WithEnemies([], [(X, Z)]), seed, balance ?? Lasting,
                teleporters: [new TeleporterPlan(X, Z, 0, TeleporterSite.Midway) { Facing = Front }]);
            world.Player.TeleportTo(Middle + player);
            world.Bats[0].PlaceAt(Middle + bat);
            world.Bats[0].TakeDamage(1, []);
            return world;
        }
    }
}
