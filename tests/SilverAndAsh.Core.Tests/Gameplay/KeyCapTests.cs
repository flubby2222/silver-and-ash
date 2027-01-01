using System.Numerics;
using SilverAndAsh.Core.Balancing;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1811: a level gives at most its locks plus <see cref="KeysBalance.MaxAboveLocks"/> keys. The sure keys always
/// come, a key by chance falls away once the level has no room for it, and nothing else of the loot changes with it.
/// </summary>
public class KeyCapTests
{
    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly LevelZero Zero = new(Templates);

    /// <summary>Every chance of a key at 1: far more keys are rolled than any level has locks.</summary>
    private static readonly Balance AllKeys = Balance.Default with
    {
        Keys = Balance.Default.Keys with { RoomChance = 1f, EnemyChance = 1f, CryptWardenChance = 1f, CrossbowSkeletonChance = 1f },
        Variants = Balance.Default.Variants with { Ghoul = Balance.Default.Variants.Ghoul with { KeyChance = 1f } },
    };

    private static Balance Above(Balance balance, int above) => balance with { Keys = balance.Keys with { MaxAboveLocks = above } };

    // The locks and sure keys of a level, counted here and not with the world's rule.
    private static (int Locks, int Sure) Count(int seed, Balance balance)
    {
        var level = Zero.Build(seed, balance);
        var locks = level.Doors.Count(door => door.Kind == DoorKind.Locked) + level.Chests!.Count(chest => chest.IsLocked);
        var sure = LootPlan.TreasureLocks(level.Chests!, level.Rooms, level.Doors) + GuaranteedLootKeyTests.LockedPromisedChests(level, balance);
        return (locks, sure);
    }

    private static int SeedWith(Func<int, int, bool> wanted, Balance balance)
    {
        for (var seed = 1; seed <= 500; seed++)
        {
            var (locks, sure) = Count(seed, balance);
            if (wanted(locks, sure))
            {
                return seed;
            }
        }

        Assert.Fail("No seed with such locks - the test would prove nothing.");
        return 0;
    }

    // Every enemy but Gorm falls; the world drops what the dead carry, a warden's a little later.
    private static List<GameEvent> KillEveryone(GameWorld world)
    {
        foreach (var enemy in world.Enemies.Where(enemy => !ReferenceEquals(enemy, world.Gorm)).ToList())
        {
            enemy.TakeDamage(1_000_000, new List<GameEvent>());
        }

        return Run(world, PlayerInput.None, GameWorld.WardenLootDelayTicks + 1);
    }

    // The player walks into every arena of the combat rooms, one after the other: each clears and leaves its keys.
    private static List<GameEvent> EnterArenas(GameWorld world)
    {
        var events = new List<GameEvent>();
        foreach (var room in world.Rooms.Where(room => room.Kind == RoomKind.Combat))
        {
            var (x, z) = PlacementMath.MiddleCell(room.Cells);
            world.Player.PlaceAt(world.Level.CellCenter(x, z));
            events.AddRange(Run(world, PlayerInput.None, 2));
            Assert.True(room.IsCleared, $"Room {room.Index} did not clear - the test would prove nothing.");
        }

        return events;
    }

    private static int Keys(IEnumerable<GameEvent> events) => events.Count(e => e is KeyDropped);

    // ---- The cap and the sure keys ----------------------------------------------------------------------------------

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void Keys_by_chance_before_the_first_sure_one_leave_room_for_every_sure_one(int above)
    {
        var balance = Above(AllKeys, above);
        var seed = SeedWith((_, sure) => sure >= 2, balance);
        var (locks, sure) = Count(seed, balance);
        var world = Zero.NewRun(seed, balance);

        var fromTheDead = Keys(KillEveryone(world));
        var fromTheRooms = Keys(EnterArenas(world));

        Assert.Equal(locks + above - sure, fromTheDead);
        Assert.Equal(sure, fromTheRooms);
    }

    [Fact]
    public void A_rolled_room_key_falls_away_over_the_cap_but_a_sure_one_comes()
    {
        // Only the rooms roll, every time: without a cap each arena would leave a key, with 0 above the locks the sure
        // rooms give exactly the sure ones and no other room gives any.
        var balance = Above(AllKeys, 0);
        balance = balance with
        {
            Keys = balance.Keys with { EnemyChance = 0f, CryptWardenChance = 0f, CrossbowSkeletonChance = 0f },
            Variants = Balance.Default.Variants with { Ghoul = Balance.Default.Variants.Ghoul with { KeyChance = 0f } },
        };
        var seed = SeedWith((locks, sure) => sure >= 1 && sure == locks, balance);
        var (_, sureKeys) = Count(seed, balance);
        var world = Zero.NewRun(seed, balance);
        KillEveryone(world);

        Assert.Equal(sureKeys, Keys(EnterArenas(world)));
    }

    [Fact]
    public void A_level_without_a_lock_still_gives_the_keys_above_its_locks_and_no_more()
    {
        var seed = SeedWith((locks, _) => locks == 0, AllKeys);
        var world = Zero.NewRun(seed, AllKeys);

        var keys = Keys(KillEveryone(world)) + Keys(EnterArenas(world));

        Assert.Equal(1, keys);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(5, 2)]
    public void Without_a_lock_the_value_above_the_locks_is_the_whole_cap(int above, int expected)
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\nG\n.\nG"), 1, Above(AllKeys, above));

        Assert.Equal(expected, Keys(KillEveryone(world)));
    }

    // ---- What counts --------------------------------------------------------------------------------------------------

    [Fact]
    public void Keys_taken_and_used_up_still_count()
    {
        // One locked chest: two keys at most. The first is picked up and spent on the chest, then two more kills.
        var level = LevelParser.Parse("P..\n...\n...\n...\nGGG");
        var world = new GameWorld(level, 1, AllKeys, chests: [new ChestPlan(2, 0, 0, ItemTier.Rare, true, false)]);

        var first = KillAndTick(world, 0);
        Assert.Equal(1, Keys(first));
        world.Player.PlaceAt(Assert.Single(world.Loot, loot => loot.Kind == LootKind.Key).Position);
        world.Tick(PlayerInput.None);
        Assert.Equal(1, world.Player.Keys);

        var chest = world.Chests[0];
        StandInFront(world, chest);
        world.Tick(PressF);
        Assert.True(chest.IsOpen, "The chest stays shut - the test would prove nothing.");
        Assert.Equal(0, world.Player.Keys);
        Assert.DoesNotContain(world.Loot, loot => loot.Kind == LootKind.Key);

        Assert.Equal(1, Keys(KillAndTick(world, 1)));
        Assert.Equal(0, Keys(KillAndTick(world, 2)));
    }

    [Fact]
    public void Keys_a_player_brought_along_do_not_count()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\nG\n.\nG"), 1, AllKeys);
        world.Player.AddKeys(5);

        Assert.Equal(1, Keys(KillAndTick(world, 0)));
        Assert.Equal(0, Keys(KillAndTick(world, 1)));
    }

    [Fact]
    public void Keys_lying_in_the_level_from_the_start_count_and_the_sure_ones_come_all_the_same()
    {
        var seed = SeedWith((_, sure) => sure >= 1, AllKeys);
        var (_, sureKeys) = Count(seed, AllKeys);
        var built = Zero.Build(seed, AllKeys);
        var far = built.Level.PlayerStartPosition with { Y = 0f };
        var world = new GameWorld(built.Level, seed, AllKeys, built.Doors, built.Rooms, built.Chests)
        {
            Finds = new GroundFinds([new ExhibitLoot(LootKind.Key, 10, far)], [], [], []),
        };

        Assert.Equal(0, Keys(KillEveryone(world)));
        Assert.Equal(sureKeys, Keys(EnterArenas(world)));
    }

    [Fact]
    public void The_next_level_counts_its_keys_anew()
    {
        var first = new GameWorld(LevelParser.Parse("P\n.\nG\n.\nG"), 1, AllKeys);
        Assert.Equal(1, Keys(KillEveryone(first)));

        var next = Zero.NextRun(first);
        var (locks, sure) = Count(next.Seed, AllKeys);

        Assert.Equal(locks + 1 - sure, Keys(KillEveryone(next)));
        Assert.True(locks + 1 - sure > 0, "No room for a key by chance - the test would prove nothing.");
    }

    // ---- The crypt warden ---------------------------------------------------------------------------------------------

    [Fact]
    public void A_wardens_key_over_the_cap_falls_away_and_the_rest_of_his_loot_lies_as_with_it()
    {
        // The ghoul's key fills the only place; the warden's loot falls later and comes without his key.
        var (capped, cappedEvents) = WardenAndGhoul(1);
        var (free, freeEvents) = WardenAndGhoul(2);

        Assert.Equal(1, Keys(cappedEvents));
        Assert.Equal(2, Keys(freeEvents));
        Assert.Equal(Silver(freeEvents), Silver(cappedEvents));
        Assert.Equal(Vials(freeEvents), Vials(cappedEvents));
        Assert.NotEmpty(Vials(cappedEvents));
        var fell = Assert.Single(cappedEvents.OfType<CryptWardenLootFell>());
        Assert.Single(fell.LootIds);
        Assert.Equal(2, Assert.Single(freeEvents.OfType<CryptWardenLootFell>()).LootIds.Count);
        Assert.Equal(free.Player.Silver, capped.Player.Silver);
    }

    private static (GameWorld World, List<GameEvent> Events) WardenAndGhoul(int above)
    {
        var level = LevelParser.Parse(string.Join('\n', ".........", "....P....", ".........", ".........", ".........", ".........", ".........", "........."))
            .WithEnemies([(1, 5)], [], null, [(5, 5)]);
        var world = new GameWorld(level, 3, Above(AllKeys, above));
        return (world, KillEveryone(world));
    }

    // ---- The same seed gives the same loot ----------------------------------------------------------------------------

    private static List<(int Amount, Vector3 Place)> Silver(IEnumerable<GameEvent> events) =>
        events.OfType<SilverDropped>().Select(silver => (silver.Amount, silver.Position)).ToList();

    private static List<(ConsumableKind Kind, Vector3 Place)> Vials(IEnumerable<GameEvent> events) =>
        events.OfType<PickupDropped>().Select(pickup => (pickup.Kind, pickup.Position)).ToList();

    private const int Seeds = 40;

    // A full run of 1000 seeds is the loot report's (tools/SilverAndAsh.LootReport); these are its first ones.
    [Fact]
    public void Across_many_seeds_the_cap_holds_no_lock_loses_its_key_and_the_other_loot_stays_the_same()
    {
        var standard = Balance.Default;
        var free = Above(standard, 100);
        var cappedRuns = 0;

        for (var seed = 1; seed <= Seeds; seed++)
        {
            var (locks, sure) = Count(seed, standard);
            var with = PlayDrops(seed, standard);
            var without = PlayDrops(seed, free);

            var cap = locks + standard.Keys.MaxAboveLocks;
            var keys = Keys(with);
            Assert.True(keys <= cap, $"Seed {seed}: {keys} keys, {locks} locks.");
            Assert.True(keys >= sure, $"Seed {seed}: {keys} keys, {sure} sure ones.");

            // Exactly the keys beyond the cap are gone, so every lock that had a key still has one.
            Assert.Equal(Math.Min(Keys(without), cap), keys);
            Assert.Equal(Silver(without), Silver(with));
            Assert.Equal(Vials(without), Vials(with));
            cappedRuns += keys < Keys(without) ? 1 : 0;
        }

        Assert.True(cappedRuns > Seeds / 2, $"The cap took a key in only {cappedRuns} of {Seeds} levels - the test would prove little.");
    }

    private static List<GameEvent> PlayDrops(int seed, Balance balance)
    {
        var world = Zero.NewRun(seed, balance);
        var events = KillEveryone(world);
        events.AddRange(EnterArenas(world));
        return events;
    }

    // ---- Room after room, as the game is played ---------------------------------------------------------------------

    public enum RoomOrder
    {
        AsBuilt,
        SureFirst,
        SureLast,
    }

    /// <summary>No key by chance at all: what a room leaves with it is its sure keys.</summary>
    private static readonly Balance NoKeyByChance = Balance.Default with
    {
        Keys = Balance.Default.Keys with { RoomChance = 0f, EnemyChance = 0f, CryptWardenChance = 0f, CrossbowSkeletonChance = 0f },
        Variants = Balance.Default.Variants with { Ghoul = Balance.Default.Variants.Ghoul with { KeyChance = 0f } },
    };

    // Keys by chance drop between the sure ones here: a room's enemies fall, the room clears, then the next one.
    [Theory]
    [InlineData(RoomOrder.AsBuilt)]
    [InlineData(RoomOrder.SureFirst)]
    [InlineData(RoomOrder.SureLast)]
    public void Room_after_room_the_level_gives_the_sure_keys_and_the_chances_up_to_the_cap(RoomOrder order)
    {
        for (var seed = 1; seed <= 10; seed++)
        {
            var bare = Zero.NewRun(seed, NoKeyByChance);
            var sureIn = bare.Rooms.Where(room => room.Kind == RoomKind.Combat)
                .ToDictionary(room => room.Index, room => Keys(ClearRoom(bare, room)));
            var rooms = order switch
            {
                RoomOrder.SureFirst => sureIn.Keys.OrderByDescending(index => sureIn[index]).ToList(),
                RoomOrder.SureLast => sureIn.Keys.OrderBy(index => sureIn[index]).ToList(),
                _ => sureIn.Keys.ToList(),
            };
            var (locks, sure) = Count(seed, Balance.Default);
            Assert.Equal(sure, sureIn.Values.Sum());

            var capped = Zero.NewRun(seed, Balance.Default);
            var free = Zero.NewRun(seed, Above(Balance.Default, 100));
            var (given, rolled, sureSoFar) = (0, 0, 0);
            var roomForChances = locks + Balance.Default.Keys.MaxAboveLocks - sure;
            foreach (var index in rooms)
            {
                given += Keys(ClearRoom(capped, capped.Rooms[index]));
                rolled += Keys(ClearRoom(free, free.Rooms[index]));
                sureSoFar += sureIn[index];

                var expected = sureSoFar + Math.Min(rolled - sureSoFar, roomForChances);
                Assert.True(expected == given, $"Seed {seed}, after room {index}: {given} keys instead of {expected}.");
            }

            // Whoever stands outside the combat rooms falls last.
            given += Keys(KillEveryone(capped));
            rolled += Keys(KillEveryone(free));
            Assert.Equal(sure + Math.Min(rolled - sure, roomForChances), given);
        }
    }

    // A player steps into the room, its enemies fall wave by wave until it is clear; a warden's loot comes down too.
    private static List<GameEvent> ClearRoom(GameWorld world, RoomState room)
    {
        var (x, z) = PlacementMath.MiddleCell(room.Cells);
        world.Player.PlaceAt(world.Level.CellCenter(x, z));
        var events = Run(world, PlayerInput.None, 1);
        var warden = room.Enemies.Any(enemy => enemy is CryptWarden);
        for (var wave = 0; wave < 5 && !room.IsCleared; wave++)
        {
            foreach (var enemy in room.Enemies.Where(enemy => !enemy.IsDead).ToList())
            {
                enemy.TakeDamage(1_000_000, new List<GameEvent>());
            }

            events.AddRange(Run(world, PlayerInput.None, 1));
        }

        Assert.True(room.IsCleared, $"Room {room.Index} did not clear - the test would prove nothing.");
        if (warden)
        {
            events.AddRange(Run(world, PlayerInput.None, GameWorld.WardenLootDelayTicks));
        }

        return events;
    }

    // ---- The balancing value ------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(100)]
    public void The_value_above_the_locks_is_read_from_the_file(int above)
    {
        var result = BalanceFile.Parse($$"""{ "keys": { "maxAboveLocks": {{above}} } }""");

        Assert.Empty(result.Warnings);
        Assert.Equal(above, result.Balance.Keys.MaxAboveLocks);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void A_value_above_the_locks_out_of_bounds_keeps_the_standard(int above)
    {
        var result = BalanceFile.Parse($$"""{ "keys": { "maxAboveLocks": {{above}} } }""");

        Assert.Contains("keys.maxAboveLocks", Assert.Single(result.Warnings));
        Assert.Equal(1, result.Balance.Keys.MaxAboveLocks);
    }

    // ---- The balance report -------------------------------------------------------------------------------------------

    [Fact]
    public void The_report_expects_the_sure_keys_and_the_chances_up_to_the_cap()
    {
        // Three bats at one half, no lock, two above: 0, 1, 2 or 3 keys, of which at most 2 come - 1.375 on average,
        // not the 1.5 of the chances alone.
        var balance = Above(Balance.Default, 2) with
        {
            Keys = Balance.Default.Keys with { MaxAboveLocks = 2, RoomChance = 0f, EnemyChance = 0.5f, CryptWardenChance = 0f, CrossbowSkeletonChance = 0f },
        };
        var built = Zero.Build(1, balance);
        var cell = (built.Level.PlayerStartX, built.Level.PlayerStartZ);
        var level = built with
        {
            Level = built.Level.WithEnemies([], [cell, cell, cell]),
            Chests = [],
            Doors = built.Doors.Where(door => door.Kind != DoorKind.Locked).ToList(),
        };

        var figures = BalanceReport.Measure(level, balance);

        Assert.Equal(0, Value(figures, "Sure keys"));
        Assert.Equal(2, Value(figures, "Most keys (cap)"));
        Assert.Equal(1.375, Value(figures, "Keys with sure ones and cap (expected)"), 6);
    }

    [Fact]
    public void The_report_counts_the_sure_keys_of_the_level_in_full()
    {
        var balance = Above(AllKeys, 0);
        var seed = SeedWith((_, sure) => sure >= 2, balance);
        var (locks, sure) = Count(seed, balance);

        var figures = BalanceReport.Measure(Zero.Build(seed, balance), balance);

        Assert.Equal(sure, Value(figures, "Sure keys"));
        Assert.Equal(locks, Value(figures, "Most keys (cap)"));
        Assert.Equal(locks, Value(figures, "Keys with sure ones and cap (expected)"), 6);
    }

    [Fact]
    public void The_report_takes_the_chance_of_every_source_and_none_for_a_room_with_a_sure_key()
    {
        // Every source has a chance of its own, and the cap is far out of the way: the expected keys are the sure ones
        // plus the plain sum of the chances.
        var balance = Above(Balance.Default, 1000) with
        {
            Keys = new KeysBalance { RoomChance = 0.5f, EnemyChance = 0.25f, CryptWardenChance = 0.6f, CrossbowSkeletonChance = 0.2f, MaxAboveLocks = 1000 },
            Variants = Balance.Default.Variants with
            {
                Ghoul = Balance.Default.Variants.Ghoul with { MinDistance = 0, Chance = 0.5f, MaxChance = 0.5f, ChancePerStep = 0f, KeyChance = 0.9f },
            },
            // Nor a limit of elites in a room (issue #1812): it would take some of the ghouls' chances.
            Difficulty = Balance.Default.Difficulty with { MaxElitesPerRoom = 1000 },
        };
        var seed = SeedWith((_, sure) => sure >= 2, balance);
        var (_, sure) = Count(seed, balance);
        var built = Zero.Build(seed, balance);
        var arenas = built.Rooms.Count(room => room.Kind is RoomKind.Combat or RoomKind.Boss);
        var (ghouls, bats) = (built.Level.GhoulPositions.Count, built.Level.BatPositions.Count);
        var (wardens, skeletons) = (built.Level.WardenPositions.Count, built.Level.SkeletonPositions.Count);
        Assert.True(ghouls > 0 && wardens > 0 && skeletons > 0, "A source is missing - the test would prove nothing.");

        var figures = BalanceReport.Measure(built, balance);

        Assert.Equal(sure, Value(figures, "Sure keys"));
        var chances = ((arenas - sure) * 0.5) + (ghouls * ((0.5 * 0.9) + (0.5 * 0.25))) + (bats * 0.25)
            + (wardens * (double)0.6f) + (skeletons * (double)0.2f);
        Assert.Equal(sure + chances, Value(figures, "Keys with sure ones and cap (expected)"), 4);
    }

    private static double Value(IReadOnlyList<Figure> figures, string name) =>
        Assert.Single(figures, figure => figure.Group == BalanceReport.Keys && figure.Name == name).Value;

    [Fact]
    public void The_loot_report_counts_every_lock_of_a_run()
    {
        var seed = SeedWith((locks, sure) => locks > sure && sure > 0, Balance.Default);
        var (locks, _) = Count(seed, Balance.Default);

        var run = Assert.Single(LootReport.Run(Templates, Balance.Default, seed, seed));

        Assert.Equal(locks, run.Locks);
        Assert.Contains("Locks per run (all doors and chests)", LootReport.ToMarkdown([run]));
    }

    // Kills the ghoul of that number and lets the world drop what it carries.
    private static List<GameEvent> KillAndTick(GameWorld world, int ghoul)
    {
        world.Ghouls[ghoul].TakeDamage(1_000_000, new List<GameEvent>());
        return Run(world, PlayerInput.None, 1);
    }

    // 0.9 m in front of the chest, on the first side from which F would use it, looking at it.
    private static void StandInFront(GameWorld world, Chest chest)
    {
        var player = world.Player;
        foreach (var step in new[] { new Vector3(0f, 0f, 0.9f), new Vector3(0f, 0f, -0.9f), new Vector3(0.9f, 0f, 0f), new Vector3(-0.9f, 0f, 0f) })
        {
            player.PlaceAt(chest.Position + step);
            var to = chest.Position + new Vector3(0f, Chest.Height / 2f, 0f) - player.EyePosition;
            var turn = MathF.IEEERemainder(player.View.YawRadians - MathF.Atan2(to.X, to.Z), MathF.Tau);
            var pitch = MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length());
            player.Look(PlayerInput.None with { Look = new Vector2(turn, player.View.PitchRadians - pitch) / ControlSettings.MouseSensitivity });
            if (ReferenceEquals(world.InteractionTarget(player), chest))
            {
                return;
            }
        }

        Assert.Fail("No side of the chest is free to stand on.");
    }
}
