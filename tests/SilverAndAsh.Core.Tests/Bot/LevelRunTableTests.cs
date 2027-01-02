using System.Numerics;
using System.Reflection;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #1859: what the table of mode "run" counts and lists, and what keeps its bot from going to and fro, checked on
// events, results and worlds built here - no run is played.
public class LevelRunTableTests
{
    private static readonly Balance Values = Balance.Default;

    private static readonly LevelZero Zero = new(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));

    [Fact]
    public void EveryTierOfLoot_HasItsColumn()
    {
        var tiers = Enum.GetValues<ItemTier>();
        var found = new TierCounts(tier => (int)tier + 1);

        var head = Cells(RunMode.Header);
        var column = Array.FindIndex(head, cell => cell.StartsWith("found ", StringComparison.Ordinal));
        var row = Cells(new RunMode().Row("1", "won", new RunNumbers { Found = found }, mean: false));

        Assert.Equal("found " + string.Join("/", tiers.Select(tier => tier.ToString()[0])), head[column]);
        Assert.Equal(string.Join("/", tiers.Select(tier => (int)tier + 1)), row[column]);
    }

    [Fact]
    public void TheTally_CountsEveryPieceOnce_ByItsTier_AndWhatIsTaken()
    {
        var tally = new RunTally();

        tally.Add(Equipment.All.Select((piece, i) => new EquipmentDropped(i, piece, Vector3.Zero)));
        tally.Add([new EquipmentTaken(0, 0, Equipment.All[0], Vector3.Zero), new EquipmentTaken(1, 0, Equipment.All[1], Vector3.Zero)]);

        foreach (var tier in Enum.GetValues<ItemTier>())
        {
            Assert.Equal(Equipment.All.Count(piece => piece.Tier == tier), tally.Of(tier));
        }

        Assert.Equal(2, tally.ItemsTaken);
    }

    [Fact]
    public void TheNumbers_TakeLootExperienceAndDamage_FromTheWorldAndItsEvents()
    {
        var world = Zero.NewRun(1, Values);
        var events = new List<GameEvent>();
        // Two levels paid and a bit more: what the levels cost counts too, not only what is left over.
        world.Player.AddExperience(Values.Experience.CostFrom(0) + Values.Experience.CostFrom(1) + 5, events);
        world.Statistics.Count([new PlayerHit(world.Player.Id, 7), new PlayerHit(world.Player.Id, 4)]);
        var tally = new RunTally();
        tally.Add(Equipment.All.Select((piece, i) => new EquipmentDropped(i, piece, Vector3.Zero)));
        tally.Add([new EquipmentTaken(0, 0, Equipment.All[0], Vector3.Zero)]);

        var numbers = LevelRun.Numbers(world, tally, Values);

        Assert.Equal(2, numbers.Level);
        Assert.Equal(events.OfType<ExperienceGained>().Sum(gained => gained.Amount), numbers.Experience);
        Assert.Equal(11, numbers.DamageTaken);
        Assert.Equal(1, numbers.ItemsTaken);
        Assert.Equal(Equipment.All.Count, numbers.Found.Sum);
        Assert.All(Enum.GetValues<ItemTier>(), tier => Assert.Equal(Equipment.All.Count(piece => piece.Tier == tier), numbers.Found.Of(tier)));
    }

    [Fact]
    public void TheMean_IsTheAverage_NumberByNumberAndTierByTier()
    {
        var mean = RunNumbers.Mean(
        [
            new RunNumbers { Ticks = 100, SilverFound = 10, Found = new TierCounts(_ => 1) },
            new RunNumbers { Ticks = 300, SilverFound = 40, Found = new TierCounts(tier => (int)tier) },
        ]);

        Assert.Equal(200, mean.Ticks);
        Assert.Equal(25, mean.SilverFound);
        Assert.All(Enum.GetValues<ItemTier>(), tier => Assert.Equal((1 + (int)tier) / 2.0, mean.Found.Of(tier)));
    }

    [Fact]
    public void TheMean_CountsOnlyTheRunsWon_AndSaysWhichAreLeftOut()
    {
        var lines = new RunMode().Table(
            [
                Outcome(1, FightEnd.Won, silver: 100),
                Outcome(2, FightEnd.Died, silver: 7000),
                Outcome(3, FightEnd.Won, silver: 200),
                Outcome(4, FightEnd.Stuck, silver: 7000),
                Outcome(5, FightEnd.TickLimit, silver: 7000),
            ],
            played: 6);

        var mean = Cells(Assert.Single(lines, line => line.StartsWith("| mean |", StringComparison.Ordinal)));
        Assert.Equal("2 of 6 won", mean[2]);
        Assert.StartsWith("150.0/", mean[Array.FindIndex(Cells(RunMode.Header), cell => cell.StartsWith("silver ", StringComparison.Ordinal))]);
        Assert.Equal("The mean counts only the 2 won run(s) of 6. Left out: 1 died, 1 stuck, 1 tick limit, 1 failed with an exception.", lines[^1]);
        Assert.Contains(lines, line => line.StartsWith("| 2 | died |", StringComparison.Ordinal));
    }

    [Fact]
    public void WithoutARunWon_ThereIsNoMean()
    {
        var lines = new RunMode().Table([Outcome(1, FightEnd.Died, silver: 5), Outcome(2, FightEnd.Died, silver: 5)], played: 2);

        Assert.DoesNotContain(lines, line => line.StartsWith("| mean |", StringComparison.Ordinal));
        Assert.Equal("No mean: none of the 2 run(s) was won. Left out: 2 died.", lines[^1]);
    }

    [Fact]
    public void WithEveryRunWon_TheMeanSaysSo()
    {
        var lines = new RunMode().Table([Outcome(1, FightEnd.Won, silver: 5), Outcome(2, FightEnd.Won, silver: 7)], played: 2);

        Assert.Equal("The mean counts all 2 run(s): every one was won.", lines[^1]);
    }

    [Fact]
    public void TheShortestPlan_IsAShortestWayFromTheStartToGorm()
    {
        for (var seed = 1; seed <= 10; seed++)
        {
            var world = Zero.NewRun(seed, Values);
            var start = world.Rooms.Single(room => room.Kind == RoomKind.Start).Index;
            var boss = world.Rooms.Single(room => room.Kind == RoomKind.Boss).Index;
            Func<Door, bool> plain = door => door.Kind is not (DoorKind.Locked or DoorKind.Cracked);
            var usable = Doors(world, plain, _ => true, start, boss) is null ? door => door.Kind != DoorKind.Cracked : plain;

            var plan = Bot(world, RunOrder.Shortest).Plan;

            var doors = Doors(world, usable, _ => true, start, boss);
            Assert.NotNull(doors);
            Assert.Equal(doors, Doors(world, usable, plan.Contains, start, boss));
            Assert.Equal(doors + 1, plan.Count);
            Assert.True(plan.Count < world.Rooms.Count);
            Assert.Equal(world.Rooms.Count, Bot(world, RunOrder.All).Plan.Count);
        }
    }

    [Fact]
    public void SilverAndKeysLeftLying_AreListedWithRoomCellAndWhy()
    {
        var world = Zero.NewRun(1, Values);
        var bot = Bot(world, RunOrder.Shortest);
        var off = world.Rooms.First(room => !bot.Plan.Contains(room.Index));
        var on = world.Rooms.First(room => bot.Plan.Contains(room.Index));
        var (far, near) = (off.Cells.First(), on.Cells.First());
        world.Drop(LootKind.Silver, 12, world.Level.CellCenter(far.X, far.Z));
        world.Drop(LootKind.Key, 1, world.Level.CellCenter(near.X, near.Z));

        var lines = LevelRun.Leftovers(world, bot);

        Assert.Contains($"silver 12 | room {off.Index} ({off.Kind}) cell {far.X},{far.Z} | room not on the way", lines);
        Assert.Contains($"key | room {on.Index} ({on.Kind}) cell {near.X},{near.Z} | not reached", lines);
    }

    // Seed 106 has a door with a way round it. The cell before it, found from one side, must not be walked to from the
    // other: the bot went out of the room for it, planned anew, came back - and did so for ever.
    [Fact]
    public void TheCellBeforeADoor_IsOnTheSideTheBotStandsOn()
    {
        var (world, door, here, there) = DoorWithAWayRound(106);
        var play = new Play(world, new Report(holdLines: true), "door");
        var fight = new FightBot(play, WeaponKind.SilverBlade, Values);
        var (roomHere, roomThere) = (RoomAt(world, here), RoomAt(world, there));

        play.PlaceAt(there);
        var fromThere = fight.CellBefore(door, roomHere);
        play.PlaceAt(here);
        var fromHere = fight.CellBefore(door, roomThere);

        Assert.Equal(there, Play.Cell(fromThere!.Value));
        Assert.Equal(here, Play.Cell(fromHere!.Value));
    }

    // Farther off, the cell behind a door with a way round can be the nearer one as the crow flies: it is not taken all
    // the same (issue #708, the other half of the fix for seed 106).
    [Fact]
    public void TheCellBeforeADoor_IsNeverOneOfTheRoomBehind_EvenWhereThatIsNearer()
    {
        var (world, door, here, there) = DoorWithAWayRound(106);
        var play = new Play(world, new Report(holdLines: true), "door");
        var fight = new FightBot(play, WeaponKind.SilverBlade, Values);
        var roomThere = RoomAt(world, there);
        var spot = NearerTo(world, door, there, here, roomThere);
        play.PlaceAt(spot);

        var found = fight.CellBefore(door, roomThere);

        Assert.True(Play.Distance(spot, Centre(world, there)) < Play.Distance(spot, Centre(world, here)));
        Assert.Equal(here, Play.Cell(found!.Value));
    }

    // Without a room behind named, as on the way to Gorm: the nearer side.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheNearSideOfADoor_IsTheCellNearestToTheBot(bool fromHere)
    {
        var (world, door, here, there) = DoorWithAWayRound(106);
        var play = new Play(world, new Report(holdLines: true), "door");
        var fight = new FightBot(play, WeaponKind.SilverBlade, Values);
        var side = fromHere ? here : there;
        play.PlaceAt(Centre(world, side));

        Assert.Equal(side, Play.Cell(fight.NearSide(door)!.Value));
    }

    // With every door closed nothing leads round this one: the cell on its other side is no place to walk to.
    [Fact]
    public void TheNearSideOfADoor_IsNeverACellThatCannotBeWalkedTo()
    {
        var (_, open, here, there) = DoorWithAWayRound(106);
        var world = Zero.NewRun(106, Values);
        var play = new Play(world, new Report(holdLines: true), "door");
        var fight = new FightBot(play, WeaponKind.SilverBlade, Values);
        play.PlaceAt(Centre(world, there));
        Assert.Null(Pathfinder.FindPath(world.Level, there, here));

        var found = fight.NearSide(world.Doors[open.Id], behind: RoomAt(world, there));

        Assert.Null(found);
    }

    // What the run bot says about itself in the first line of its output (issue #708).
    [Fact]
    public void TheNote_NamesThatTheBotTurnsAtOnce_AndThatTheImmortalGetsNoHealthBoon()
    {
        Assert.Contains("turns its view to its target at once, not through the input", RunMode.ReadingNote, StringComparison.Ordinal);
        Assert.Contains("is never offered the boon Health", RunMode.ReadingNote, StringComparison.Ordinal);
    }

    // The second of these, from the rules of the game: over many level ups, Health is among the offers of a mortal player
    // only.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void TheBoonHealth_IsOfferedToAMortalPlayerOnly(bool mortal, bool offered)
    {
        var balance = new RunSettings(Balance.Default) { Mortal = mortal }.World;
        var level = LevelParser.Parse("#####\n#.P.#\n#####");
        var seen = false;
        for (var seed = 1; seed <= 20; seed++)
        {
            var player = new GameWorld(level, seed, balance).Player;
            player.AddExperience(1_000, []);
            Assert.True(player.PendingBoons > 0);
            while (player.PendingBoons > 0)
            {
                seen |= player.CurrentOffer.Contains(Boon.Health);
                Assert.True(player.Choose(player.CurrentOffer[0], []));
            }
        }

        Assert.Equal(offered, seen);
    }

    // Seed 103 (121 before the rooms of issue #1011): from off the corner of this secret wall the blade went past it, for as
    // long as the bot tried.
    [Fact]
    public void ASecretWall_FallsWhenStruckFromOffItsCorner()
    {
        var world = Zero.NewRun(103, Values with { Player = Values.Player with { MaxHealth = 1_000_000 } });
        var wall = world.Doors.Single(door => door.Kind == DoorKind.Cracked && door.Cells.Contains((64, 10)));
        var play = new Play(world, new Report(holdLines: true), "wall");
        var bot = new RunBot(play, new FightBot(play, WeaponKind.SilverBlade, Values), Values, RunOrder.All);
        var secret = world.Rooms[wall.RoomB];
        Assert.Equal(RoomKind.Secret, secret.Kind);
        Assert.Contains((65, 11), world.Rooms[wall.RoomA].Cells);
        Assert.DoesNotContain(wall.Cells, cell => cell.X == 65 || cell.Z == 11);   // off its corner, before no side of it
        play.PlaceAt(new Vector3(130.8f, world.Level.CellCenter(65, 11).Y, 22.4f));

        for (var tick = 0; tick < 60 * 10 && !wall.IsOpen && !wall.IsCrumbling; tick++)
        {
            play.Tick(bot.StrikeWall(world.Player, wall, secret));
        }

        Assert.True(wall.IsOpen || wall.IsCrumbling, $"the wall still stands, the player at {world.Player.Position}");
    }

    [Fact]
    public void WalkingToAndFro_RunsOutOfTime_AndGettingOnDoesNot()
    {
        var effort = new ChoreEffort();
        var chore = (ChoreKind.Room, 13);
        var other = (ChoreKind.Prop, 4);
        var nothing = default(Achieved);

        // Two doors from one room, three from the next, and another chore in between.
        var ticks = 0;
        for (var i = 0; i < 100; i++)
        {
            effort.Spend(other, 0, nothing);
            ticks = effort.Spend(chore, i % 2 == 0 ? 2 : 3, nothing);
        }

        Assert.Equal(100, ticks);
        // A door nearer than ever, or something achieved: the count starts over.
        Assert.Equal(1, effort.Spend(chore, 1, nothing));
        Assert.Equal(2, effort.Spend(chore, 1, nothing));
        Assert.Equal(1, effort.Spend(chore, 2, nothing with { Doors = 1 }));
    }

    private static RunBot Bot(GameWorld world, RunOrder order)
    {
        var play = new Play(world, new Report(holdLines: true), "plan");
        return new RunBot(play, new FightBot(play, WeaponKind.SilverBlade, Values), Values, order);
    }

    // The fewest doors from one room to another through the rooms that may be used, or null.
    private static int? Doors(GameWorld world, Func<Door, bool> usable, Func<int, bool> room, int from, int to)
    {
        var found = new Dictionary<int, int> { [from] = 0 };
        var queue = new Queue<int>([from]);
        while (queue.TryDequeue(out var at))
        {
            foreach (var door in world.Rooms[at].DoorIds.Select(id => world.Doors[id]).Where(usable))
            {
                var next = door.RoomA == at ? door.RoomB : door.RoomA;
                if (next >= 0 && next < world.Rooms.Count && room(next) && found.TryAdd(next, found[at] + 1))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return found.TryGetValue(to, out var doors) ? doors : null;
    }

    // A level with every door open but one that can be walked round: the world, that door and the cells on its two sides.
    private static (GameWorld World, Door Door, (int X, int Z) Here, (int X, int Z) There) DoorWithAWayRound(int seed)
    {
        for (var id = 0; id < Zero.NewRun(seed, Values).Doors.Count; id++)
        {
            var world = Zero.NewRun(seed, Values);
            var door = world.Doors[id];
            foreach (var other in world.Doors.Where(each => each.Id != door.Id && !each.IsOpen))
            {
                other.Open(Vector3.Zero);
            }

            // As GameWorld.OpenDoor does: only a new level takes the open doors out of the walls.
            typeof(GameWorld).GetMethod("UpdateLevel", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(world, null);

            var beside = door.Cells
                .SelectMany(cell => new[] { (cell.X + 1, cell.Z), (cell.X - 1, cell.Z), (cell.X, cell.Z + 1), (cell.X, cell.Z - 1) })
                .Where(cell => !door.Cells.Contains(cell))
                .ToList();
            var here = beside.Where(cell => door.RoomA >= 0 && world.Rooms[door.RoomA].Cells.Contains(cell)).ToList();
            var there = beside.Where(cell => door.RoomB >= 0 && world.Rooms[door.RoomB].Cells.Contains(cell)).ToList();
            if (!door.IsOpen && here.Count == 1 && there.Count == 1 && Pathfinder.FindPath(world.Level, here[0], there[0]) is not null)
            {
                return (world, door, here[0], there[0]);
            }
        }

        throw new InvalidOperationException($"seed {seed} has no door with a way round it");
    }

    private static Vector3 Centre(GameWorld world, (int X, int Z) cell) => world.Level.CellCenter(cell.X, cell.Z);

    // A spot outside the room behind, with a way to both cells, nearer to <paramref name="behind"/> than to <paramref name="near"/>.
    private static Vector3 NearerTo(GameWorld world, Door door, (int X, int Z) behind, (int X, int Z) near, RoomState room) =>
        world.Rooms.Where(each => each.Index != room.Index).SelectMany(each => each.Cells)
            .Where(cell => !world.Level[cell.X, cell.Z].IsSolid && !door.Cells.Contains(cell)
                && Play.Distance(Centre(world, cell), Centre(world, behind)) + 0.5f < Play.Distance(Centre(world, cell), Centre(world, near))
                && Pathfinder.FindPath(world.Level, cell, behind) is not null
                && Pathfinder.FindPath(world.Level, cell, near) is not null)
            .Select(cell => (Vector3?)Centre(world, cell))
            .FirstOrDefault() ?? throw new InvalidOperationException("no spot nearer to the cell behind the door");

    private static RoomState RoomAt(GameWorld world, (int X, int Z) cell) => world.Rooms.Single(room => room.Cells.Contains(cell));

    private static LevelOutcome Outcome(int seed, FightEnd end, double silver) => new(seed, end, "", new RunNumbers { SilverFound = silver });

    // The cells of a line of the table, the first one at 1.
    private static string[] Cells(string line) => [.. line.Split('|').Select(cell => cell.Trim())];
}
