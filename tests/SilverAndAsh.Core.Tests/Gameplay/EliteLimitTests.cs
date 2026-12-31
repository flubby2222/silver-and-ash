using SilverAndAsh.Core.Balancing;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// At most so many elite enemies in one room (issue #1812): stronger ghouls, crossbow skeletons and the crypt warden
/// together. The set ones stay; a ghoul above the limit is an ordinary one.
/// </summary>
public class EliteLimitTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));
    private static readonly LevelZero Zero = new(Templates);

    private static Balance Limited(int most, Balance? balance = null)
    {
        var basis = balance ?? Balance.Default;
        return basis with { Difficulty = basis.Difficulty with { MaxElitesPerRoom = most } };
    }

    /// <summary>A limit no room reaches: the worlds as they were before the limit existed.</summary>
    private static readonly Balance Unlimited = Limited(1000);

    private static bool IsElite(IEnemy enemy) => enemy.Class is EnemyClass.Elite or EnemyClass.ElitePlus;

    [Fact]
    public void The_standard_limit_is_two_and_the_file_says_the_same()
    {
        var file = BalanceFile.Load(RepositoryFiles.Find("assets/balance.json"));

        Assert.Empty(file.Warnings);
        Assert.Equal(2, Balance.Default.Difficulty.MaxElitesPerRoom);
        Assert.Equal(2, file.Balance.Difficulty.MaxElitesPerRoom);
    }

    // ---- The real flow: every world as the game starts it ----------------------------------------------------------------

    [Fact]
    public void In_the_worlds_of_1000_seeds_no_room_holds_more_elites_and_only_ghouls_step_back_for_it()
    {
        var most = Balance.Default.Difficulty.MaxElitesPerRoom;
        var (full, cut, withoutPlace) = (0, 0, 0);

        for (var seed = 1; seed <= 1000; seed++)
        {
            var world = Zero.NewRun(seed, Balance.Default);
            var before = Zero.NewRun(seed, Unlimited);

            Assert.Equal(before.Ghouls.Count, world.Ghouls.Count);
            Assert.Equal(before.CrossbowSkeletons.Select(one => (one.Id, one.Position)), world.CrossbowSkeletons.Select(one => (one.Id, one.Position)));
            Assert.Equal(before.CryptWardens.Select(one => (one.Id, one.Position)), world.CryptWardens.Select(one => (one.Id, one.Position)));
            // A ghoul only steps back, none becomes strong that was not.
            Assert.All(world.Ghouls.Zip(before.Ghouls), pair => Assert.True(pair.Second.IsVariant || !pair.First.IsVariant, $"seed {seed}"));

            foreach (var (room, unlimited) in world.Rooms.Zip(before.Rooms))
            {
                var elites = room.Enemies.Count(IsElite);
                Assert.True(elites <= most, $"Seed {seed}, room {room.Index}: {elites} elites.");

                // The rule: as many strong ghouls as were rolled, as far as the set elites leave room.
                var rolled = unlimited.Enemies.OfType<Ghoul>().Count(ghoul => ghoul.IsVariant);
                var set = room.Enemies.Count(enemy => enemy is not Ghoul && IsElite(enemy));
                var strong = room.Enemies.OfType<Ghoul>().Count(ghoul => ghoul.IsVariant);
                Assert.Equal(Math.Min(rolled, most - set), strong);

                full += elites == most ? 1 : 0;
                cut += rolled > strong ? 1 : 0;
                withoutPlace += rolled > 0 && set == most ? 1 : 0;
            }
        }

        Assert.True(full > 1000, $"Only {full} rooms reach the limit - the test would prove little.");
        Assert.True(cut > 500, $"Only {cut} rooms had a ghoul too many - the test would prove little.");
        Assert.True(withoutPlace > 0, "Skeleton and warden never filled a room on their own - the test would prove nothing.");
    }

    [Fact]
    public void A_restarted_world_keeps_to_the_limit()
    {
        var many = Balance.Default with
        {
            Variants = Balance.Default.Variants with { Ghoul = Balance.Default.Variants.Ghoul with { MinDistance = 0, Chance = 1f, MaxChance = 1f } },
        };

        var again = Zero.NewRun(3, many).Restarted();

        Assert.Equal(Balance.Default.Difficulty.MaxElitesPerRoom, again.Rooms.Max(room => room.Enemies.Count(IsElite)));
    }

    [Fact]
    public void The_limit_changes_no_other_roll_of_a_seed()
    {
        var (demoted, things) = (0, 0);
        for (var seed = 1; seed <= 100; seed++)
        {
            var world = Zero.NewRun(seed, Balance.Default);
            var before = Zero.NewRun(seed, Unlimited);
            demoted += before.Ghouls.Count(ghoul => ghoul.IsVariant) - world.Ghouls.Count(ghoul => ghoul.IsVariant);

            // Places: every enemy, prop, chest and teleporter and the well stand where they stood.
            Assert.Equal(before.Enemies.Select(enemy => (enemy.Id, enemy.Body.Position)), world.Enemies.Select(enemy => (enemy.Id, enemy.Body.Position)));
            Assert.Equal(before.Level.Props, world.Level.Props);
            Assert.Equal(before.Chests.Select(chest => (chest.Position, chest.IsLocked, chest.Plan)), world.Chests.Select(chest => (chest.Position, chest.IsLocked, chest.Plan)));
            Assert.Equal(before.Teleporters.Select(one => one.Position), world.Teleporters.Select(one => one.Position));
            Assert.Equal(before.Well?.Position, world.Well?.Position);

            // Silver, vials and ammunition of the dead: the same rolls. Only keys may differ, with the chance of the ghoul.
            var given = new[] { before, world }.Select(one =>
            {
                foreach (var enemy in one.Enemies.ToList())
                {
                    enemy.TakeDamage(1_000_000, new List<GameEvent>());
                }

                Run(one, PlayerInput.None, GameWorld.WardenLootDelayTicks + 1);
                return one.Loot.Where(loot => loot.Kind != LootKind.Key).Select(loot => (loot.Kind, loot.Amount, loot.Position)).ToList();
            }).ToList();
            Assert.Equal(given[0], given[1]);
            things += given[0].Count;
        }

        Assert.True(demoted > 50, $"Only {demoted} ghouls stepped back - the test would prove little.");
        Assert.True(things > 500, $"Only {things} things dropped - the test would prove little.");
    }

    // ---- Who stays strong -------------------------------------------------------------------------------------------------

    /// <summary>A generator that gives the draws it is told to.</summary>
    private sealed class Draws(params double[] values) : Random
    {
        public int Taken { get; private set; }

        public override double NextDouble() => values[Taken++];
    }

    // A player and three ghouls in one combat room; skeletons and warden beside them if asked for.
    private static (Level Level, PlacedRoom[] Rooms) OneRoom(int skeletons = 0, int wardens = 0)
    {
        var level = LevelParser.Parse("P.......").WithEnemies(
            [(1, 0), (2, 0), (3, 0)], [], null, Enumerable.Range(4, wardens).Select(x => (x, 0)), Enumerable.Range(6, skeletons).Select(x => (x, 0)));
        var floor = Enumerable.Range(0, 8).Select(x => (x, 0)).ToList();
        // The empty boss room is only there because the balance report measures the way to it.
        return (level,
        [
            new PlacedRoom(0, RoomKind.Combat, "room", 0, 0, 8, 1, 6, floor, [], []),
            new PlacedRoom(1, RoomKind.Boss, "boss", 0, 1, 1, 1, 7, [], [], []),
        ]);
    }

    private static readonly Balance EveryGhoul = Balance.Default with
    {
        Variants = Balance.Default.Variants with { Ghoul = Balance.Default.Variants.Ghoul with { MinDistance = 0, Chance = 0.9f, ChancePerStep = 0f, MaxChance = 0.9f } },
    };

    private static bool[] Strong(double[] draws, int most, int skeletons = 0, int wardens = 0)
    {
        var (level, rooms) = OneRoom(skeletons, wardens);
        var random = new Draws(draws);
        var strong = EnemyVariants.RollGhouls(level, rooms, Limited(most, EveryGhoul), random);
        Assert.Equal(3, random.Taken);   // one draw for every ghoul, whatever becomes of it
        return strong;
    }

    [Theory]
    [InlineData(0.3, 0.1, 0.2, false, true, true)]
    [InlineData(0.1, 0.3, 0.2, true, false, true)]
    [InlineData(0.1, 0.2, 0.3, true, true, false)]
    public void Of_three_rolled_ghouls_the_two_with_the_lowest_draws_stay_strong(
        double first, double second, double third, bool isFirst, bool isSecond, bool isThird)
    {
        Assert.Equal([isFirst, isSecond, isThird], Strong([first, second, third], 2));
    }

    [Fact]
    public void A_ghoul_that_was_not_rolled_takes_no_place_of_the_limit()
    {
        // The first draw is above the chance of 0.9: two are rolled, both stay.
        Assert.Equal([false, true, true], Strong([0.95, 0.5, 0.6], 2));
    }

    [Fact]
    public void A_ghoul_too_near_the_start_to_be_the_variant_takes_its_draw_all_the_same()
    {
        // The chance is 0 in the first room: the ghoul behind it must not get its draw (one draw per ghoul).
        var level = LevelParser.Parse("P..").WithEnemies([(1, 0), (2, 0)], []);
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Combat, "near", 0, 0, 2, 1, 0, [(0, 0), (1, 0)], [], []),
            new(1, RoomKind.Combat, "far", 2, 0, 1, 1, 9, [(2, 0)], [], []),
        ];
        var fromTheSecondRoomOn = EveryGhoul with
        {
            Variants = EveryGhoul.Variants with { Ghoul = EveryGhoul.Variants.Ghoul with { MinDistance = 1 } },
        };
        var random = new Draws(0.1, 0.99);

        var strong = EnemyVariants.RollGhouls(level, rooms, fromTheSecondRoomOn, random);

        Assert.Equal([false, false], strong);
        Assert.Equal(2, random.Taken);
    }

    [Theory]
    [InlineData(2, 1, 0, 1)]
    [InlineData(2, 0, 1, 1)]
    [InlineData(2, 1, 1, 0)]
    [InlineData(1, 1, 1, 0)]
    [InlineData(0, 0, 0, 0)]
    [InlineData(1, 0, 0, 1)]
    [InlineData(3, 0, 0, 3)]
    public void The_set_elites_of_the_room_count_first(int most, int skeletons, int wardens, int strongGhouls)
    {
        Assert.Equal(strongGhouls, Strong([0.1, 0.2, 0.3], most, skeletons, wardens).Count(strong => strong));
    }

    [Fact]
    public void Every_room_has_a_limit_of_its_own()
    {
        var level = LevelParser.Parse("P......").WithEnemies([(1, 0), (2, 0), (3, 0), (4, 0), (5, 0), (6, 0)], []);
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Combat, "left", 0, 0, 4, 1, 6, [(0, 0), (1, 0), (2, 0), (3, 0)], [], []),
            new(1, RoomKind.Combat, "right", 4, 0, 3, 1, 7, [(4, 0), (5, 0), (6, 0)], [], []),
        ];

        var strong = EnemyVariants.RollGhouls(level, rooms, EveryGhoul, new Draws(0.1, 0.2, 0.3, 0.4, 0.5, 0.6));

        Assert.Equal([true, true, false, true, true, false], strong);
    }

    [Fact]
    public void Ghouls_outside_of_every_room_have_no_limit()
    {
        var world = new GameWorld(LevelParser.Parse("PGGGGG"), 1, Limited(2, EveryGhoul));

        Assert.True(world.Ghouls.Count(ghoul => ghoul.IsVariant) > 2, "The test would prove nothing.");
    }

    // ---- The balance report ------------------------------------------------------------------------------------------------

    private static double Value(IReadOnlyList<Figure> figures, string group, string name) =>
        Assert.Single(figures, figure => figure.Group == group && figure.Name == name).Value;

    [Fact]
    public void The_report_expects_as_many_strong_ghouls_and_keys_as_the_worlds_hold()
    {
        // Every ghoul rolled with 90 % and a sure key: the limit decides alone how many are strong, so the expectation of
        // the report can be held against the world of the same level, seed by seed. Only strong ghouls give keys here.
        var balance = EveryGhoul with
        {
            Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 0f, CryptWardenChance = 0f, CrossbowSkeletonChance = 0f, MaxAboveLocks = 1000 },
            Variants = EveryGhoul.Variants with { Ghoul = EveryGhoul.Variants.Ghoul with { Chance = 1f, MaxChance = 1f, KeyChance = 1f } },
        };

        for (var seed = 1; seed <= 20; seed++)
        {
            var figures = BalanceReport.Measure(Zero.Build(seed, balance), balance);
            var strong = Zero.NewRun(seed, balance).Ghouls.Count(ghoul => ghoul.IsVariant);

            Assert.Equal(strong, Value(figures, BalanceReport.Enemies, "Ghoul variants (expected)"), 6);
            Assert.Equal(strong, Value(figures, BalanceReport.Keys, "Keys (expected)"), 6);
            Assert.Equal(
                Value(figures, BalanceReport.Keys, "Sure keys") + strong, Value(figures, BalanceReport.Keys, "Keys with sure ones and cap (expected)"), 6);
        }
    }

    [Theory]
    [InlineData(0.5f, 0f)]
    [InlineData(0.5f, 0.25f)]
    public void The_expected_keys_of_a_room_follow_the_limit_over_every_outcome(float keyChance, float enemyChance)
    {
        // One room with three ghouls, each strong with 90 %, at most two of them: every outcome of the three rolls added up.
        var (level, rooms) = OneRoom();
        var balance = Limited(2, EveryGhoul) with
        {
            Keys = new KeysBalance { RoomChance = 0f, EnemyChance = enemyChance, MaxAboveLocks = 1 },
            Variants = EveryGhoul.Variants with { Ghoul = EveryGhoul.Variants.Ghoul with { KeyChance = keyChance } },
        };

        var figures = BalanceReport.Measure(new GeneratedLevel(1, level, rooms, []), balance);

        const double Chance = 0.9f;
        var (strongExpected, keys, capped) = (0.0, 0.0, 0.0);
        for (var rolls = 0; rolls < 8; rolls++)
        {
            var rolled = (rolls & 1) + ((rolls >> 1) & 1) + ((rolls >> 2) & 1);
            var likely = Math.Pow(Chance, rolled) * Math.Pow(1 - Chance, 3 - rolled);
            var strong = Math.Min(rolled, 2);
            strongExpected += likely * strong;
            for (var drops = 0; drops < 8; drops++)
            {
                var chances = Enumerable.Range(0, 3).Select(ghoul => ghoul < strong ? (double)keyChance : enemyChance).ToList();
                var probability = likely * chances.Select((chance, ghoul) => ((drops >> ghoul) & 1) == 1 ? chance : 1 - chance).Aggregate((a, b) => a * b);
                var given = (drops & 1) + ((drops >> 1) & 1) + ((drops >> 2) & 1);
                keys += probability * given;
                capped += probability * Math.Min(given, 1);   // no lock: the level gives at most one
            }
        }

        Assert.Equal(strongExpected, Value(figures, BalanceReport.Enemies, "Ghoul variants (expected)"), 6);
        Assert.Equal(keys, Value(figures, BalanceReport.Keys, "Keys (expected)"), 6);
        Assert.Equal(capped, Value(figures, BalanceReport.Keys, "Keys with sure ones and cap (expected)"), 6);
    }
}
