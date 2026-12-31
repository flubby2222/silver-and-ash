using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>The stronger ghoul variant (issue #336): how often, how tough, how hard it hits, its key, its size.</summary>
public class GhoulVariantTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;

    /// <summary>One player and twenty ghouls in a row: 21 cells.</summary>
    private const string Row = "PGGGGGGGGGGGGGGGGGGGG";

    /// <summary>A player, ghouls and bats in four rows.</summary>
    private const string TwoRows = "PGGGG\nBBBBB\nGGGGG\nBBBBB";

    private const int Worlds = 400;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));
    private static readonly LevelZero Catacombs = new(Templates);

    private static VariantBalance Standard => Balance.Default.Variants.Ghoul;

    /// <summary>Variants from 3 rooms away: 20 %, then 10 points more per room, at most 45 %.</summary>
    private static readonly Balance Stepped = Balance.Default with
    {
        Variants = new VariantsBalance { Ghoul = Standard with { MinDistance = 3, Chance = 0.2f, ChancePerStep = 0.1f, MaxChance = 0.45f } },
    };

    /// <summary>Every ghoul is a variant, wherever it stands (to test what a variant does).</summary>
    private static readonly Balance AllVariants = Balance.Default with
    {
        Variants = new VariantsBalance { Ghoul = Standard with { MinDistance = 0, Chance = 1f, MaxChance = 1f } },
    };

    private static Balance WithoutSilver(Balance balance) =>
        balance with { Silver = balance.Silver with { GhoulChance = 0f, BatChance = 0f } };

    /// <summary>Seeds that are far apart (not 0, 1, 2 ...), so the throws are not tied to each other.</summary>
    private static int SeedNumber(int index) => new Random(index).Next();

    private static (double Low, double High) Band(int tries, double chance)
    {
        var expected = tries * chance;
        var deviation = Math.Sqrt(tries * chance * (1.0 - chance));
        return (expected - (3.5 * deviation), expected + (3.5 * deviation));
    }

    /// <summary>
    /// A row of 21 cells: the player in cell 0, a ghoul in each of the others. Every cell is a room of its own,
    /// and the room in cell n lies n rooms away from the start.
    /// </summary>
    private static GameWorld Ladder(int seed, Balance balance)
    {
        var rooms = Enumerable.Range(0, 21)
            .Select(cell => new PlacedRoom(cell, cell == 0 ? RoomKind.Start : RoomKind.Combat, "cell", cell, 0, 1, 1, cell, [(cell, 0)], [], []))
            .ToList();
        return new GameWorld(LevelParser.Parse(Row), seed, balance, [], rooms);
    }

    /// <summary>How many of the ghouls in the cell <paramref name="distance"/> rooms from the start are variants, over many seeds.</summary>
    private static int VariantsAtDistance(Balance balance, int distance)
    {
        var count = 0;
        for (var index = 0; index < Worlds; index++)
        {
            var world = Ladder(SeedNumber(index), balance);
            var ghoul = Assert.Single(world.Ghouls, g => Level.ToGrid(g.Position.X, g.Position.Z) == (distance, 0));
            count += ghoul.IsVariant ? 1 : 0;
        }

        return count;
    }

    private static void Kill(ITarget target) => target.TakeDamage(1_000_000, []);

    // ---- How often ----------------------------------------------------------------------------------------------------

    [Fact]
    public void Near_the_start_there_are_no_variants()
    {
        for (var distance = 1; distance < Standard.MinDistance; distance++)
        {
            Assert.Equal(0, VariantsAtDistance(Balance.Default, distance));
        }
    }

    [Fact]
    public void The_standard_values_keep_the_start_room_and_its_neighbours_free_and_still_reach_far_rooms()
    {
        // The start room is at distance 0, its direct neighbours at 1; the deepest rooms of a run lie about 12 rooms away.
        Assert.InRange(Standard.MinDistance, 2, 8);
        Assert.Equal(0f, EnemyVariants.ChanceAt(Standard, 0));
        Assert.Equal(0f, EnemyVariants.ChanceAt(Standard, 1));
        Assert.True(EnemyVariants.ChanceAt(Standard, 12) > 0f);
    }

    [Fact]
    public void With_the_standard_values_variants_appear_from_the_first_far_room_on()
    {
        var (low, high) = Band(Worlds, Standard.Chance);

        Assert.InRange(VariantsAtDistance(Balance.Default, Standard.MinDistance), low, high);
    }

    [Theory]
    [InlineData(1, 0.0)]
    [InlineData(2, 0.0)]
    [InlineData(3, 0.2)]
    [InlineData(4, 0.3)]
    [InlineData(5, 0.4)]
    [InlineData(6, 0.45)]
    [InlineData(20, 0.45)]
    public void The_share_of_variants_grows_with_every_room_further_from_the_start_up_to_the_maximum(int distance, double chance)
    {
        // 400 ghouls at each distance; the band is 3.5 standard deviations of that many throws. It catches gross errors
        // (a step missing, no cap); the exact rule is secured by The_chance_follows_the_rule_room_by_room.
        var count = VariantsAtDistance(Stepped, distance);

        if (chance == 0.0)
        {
            Assert.Equal(0, count);
            return;
        }

        var (low, high) = Band(Worlds, chance);
        Assert.InRange(count, low, high);
    }

    [Fact]
    public void The_chance_follows_the_rule_room_by_room()
    {
        var ghoul = Stepped.Variants.Ghoul;

        Assert.Equal(0f, EnemyVariants.ChanceAt(ghoul, 0));
        Assert.Equal(0f, EnemyVariants.ChanceAt(ghoul, 2));
        Assert.Equal(0.2f, EnemyVariants.ChanceAt(ghoul, 3), 5);
        Assert.Equal(0.3f, EnemyVariants.ChanceAt(ghoul, 4), 5);
        Assert.Equal(0.4f, EnemyVariants.ChanceAt(ghoul, 5), 5);
        Assert.Equal(0.45f, EnemyVariants.ChanceAt(ghoul, 6), 5);
        Assert.Equal(0.45f, EnemyVariants.ChanceAt(ghoul, 99), 5);
    }

    [Fact]
    public void A_ghoul_outside_every_room_counts_as_standing_at_the_start()
    {
        // Levels without rooms (the training hall, small test levels) have no far rooms, so no variants.
        var world = new GameWorld(LevelParser.Parse(Row), 5, Stepped);

        Assert.All(world.Ghouls, ghoul => Assert.False(ghoul.IsVariant));
    }

    [Fact]
    public void The_same_seed_gives_the_same_variants_and_another_seed_other_ones()
    {
        static List<bool> Variants(int seed) => Ladder(seed, Stepped).Ghouls.Select(ghoul => ghoul.IsVariant).ToList();

        Assert.Equal(Variants(7), Variants(7));
        Assert.Contains(Enumerable.Range(8, 10), seed => !Variants(seed).SequenceEqual(Variants(7)));
    }

    [Fact]
    public void A_restarted_world_has_variants_only_in_far_rooms_as_well()
    {
        var (near, far) = (0, 0);
        for (var index = 0; index < 40; index++)
        {
            var again = Ladder(SeedNumber(index), Stepped).Restarted();

            foreach (var ghoul in again.Ghouls.Where(ghoul => ghoul.IsVariant))
            {
                var (cell, _) = Level.ToGrid(ghoul.Position.X, ghoul.Position.Z);
                near += cell < Stepped.Variants.Ghoul.MinDistance ? 1 : 0;
                far += cell >= Stepped.Variants.Ghoul.MinDistance ? 1 : 0;
            }
        }

        Assert.Equal(0, near);
        Assert.True(far > 100, "A restarted world has no variants - the test would prove nothing.");
    }

    // ---- The real flow: a world as the game starts it ---------------------------------------------------------------------

    private static int RoomDistanceOf(IReadOnlyList<PlacedRoom> rooms, Ghoul ghoul)
    {
        var cell = Level.ToGrid(ghoul.Position.X, ghoul.Position.Z);
        return rooms.First(room => room.FloorCells.Contains(cell)).DistanceFromStart;
    }

    [Fact]
    public void A_run_as_level_zero_starts_it_has_variants_in_far_rooms_and_none_near_the_start()
    {
        var (variants, far, near) = (0, 0, 0);

        for (var index = 0; index < 40; index++)
        {
            var seed = SeedNumber(index);
            var rooms = Catacombs.Build(seed, Balance.Default).Rooms;
            var world = Catacombs.NewRun(seed, Balance.Default);

            foreach (var ghoul in world.Ghouls)
            {
                var distance = RoomDistanceOf(rooms, ghoul);
                if (ghoul.IsVariant)
                {
                    variants++;
                    Assert.True(distance >= Standard.MinDistance, $"A variant stood {distance} rooms from the start (seed {seed}).");
                }

                if (distance < Standard.MinDistance)
                {
                    near++;
                }
                else
                {
                    far++;
                }
            }
        }

        Assert.True(near > 0, "No ghoul stood near the start - the test would prove nothing.");
        Assert.True(far > 0, "No ghoul stood in a far room - the test would prove nothing.");
        Assert.True(variants > 40, $"Only {variants} variants in 40 runs - they hardly ever appear in the real game.");
    }

    // ---- How tough, how hard ------------------------------------------------------------------------------------------

    [Fact]
    public void A_variant_has_the_health_factor_times_the_health_of_the_ordinary_ghoul()
    {
        var ordinary = new GameWorld(LevelParser.Parse("PG"), 1).Ghouls[0];
        var variant = new GameWorld(LevelParser.Parse("PG"), 1, AllVariants).Ghouls[0];

        Assert.False(ordinary.IsVariant);
        Assert.True(variant.IsVariant);
        Assert.Equal(Balance.Default.Ghoul.MaxHealth, ordinary.Health);
        Assert.Equal((int)Math.Round(Balance.Default.Ghoul.MaxHealth * Standard.HealthFactor), variant.Health);
        Assert.Equal(variant.Health, variant.MaxHealth);
        Assert.InRange(Standard.HealthFactor, 1.5f, 3f);
        Assert.True(variant.Health > ordinary.Health);
    }

    [Fact]
    public void A_variant_dies_only_after_all_of_its_health_is_gone()
    {
        var world = new GameWorld(LevelParser.Parse("PG"), 1, AllVariants);
        var variant = world.Ghouls[0];

        variant.TakeDamage(Balance.Default.Ghoul.MaxHealth, []);
        Assert.False(variant.IsDead);

        variant.TakeDamage(variant.MaxHealth - Balance.Default.Ghoul.MaxHealth, []);
        Assert.True(variant.IsDead);
    }

    [Fact]
    public void A_variants_blow_does_the_damage_factor_times_the_ordinary_damage_to_the_player()
    {
        var world = new GameWorld(LevelParser.Parse("P..G"), 1, AllVariants);
        Assert.True(RunUntil(world, PlayerInput.None, 3 * Second, w => w.Events.Any(e => e is GhoulWindUp)));
        var before = world.Player.Health;
        var windUpTicks = SimulationClock.SecondsToTicks(Balance.Default.Ghoul.WindUpTime);

        RunTicks(world, PlayerInput.None, windUpTicks - 1);
        Assert.Equal(before, world.Player.Health);
        world.Tick(PlayerInput.None);

        var expected = (int)Math.Round(Balance.Default.Ghoul.AttackDamage * Standard.DamageFactor, MidpointRounding.AwayFromZero);
        Assert.Equal(before - expected, world.Player.Health);
        Assert.Contains(new PlayerHit(world.Player.Id, expected), world.Events);
        Assert.InRange(Standard.DamageFactor, 1.05f, 1.6f);
        Assert.True(expected > Balance.Default.Ghoul.AttackDamage);
    }

    [Fact]
    public void An_ordinary_ghouls_blow_stays_as_it_was()
    {
        var world = new GameWorld(LevelParser.Parse("P..G"), 1, Balance.Default with
        {
            Variants = new VariantsBalance { Ghoul = Standard with { MinDistance = 99 } },
        });
        Assert.True(RunUntil(world, PlayerInput.None, 3 * Second, w => w.Events.Any(e => e is GhoulWindUp)));
        var before = world.Player.Health;

        RunTicks(world, PlayerInput.None, SimulationClock.SecondsToTicks(Balance.Default.Ghoul.WindUpTime));

        Assert.False(world.Ghouls[0].IsVariant);
        Assert.Equal(before - Balance.Default.Ghoul.AttackDamage, world.Player.Health);
    }

    // ---- What the picture gets to know --------------------------------------------------------------------------------

    [Fact]
    public void The_world_tells_the_picture_how_much_bigger_a_variant_is_and_its_hit_body_grows_with_it()
    {
        var ordinary = new GameWorld(LevelParser.Parse("PG"), 1).Ghouls[0];
        var variant = new GameWorld(LevelParser.Parse("PG"), 1, AllVariants).Ghouls[0];

        Assert.Equal(1f, ordinary.SizeScale);
        Assert.Equal(Standard.SizeFactor, variant.SizeScale);
        Assert.InRange(variant.SizeScale, 1.1f, 2f);

        // Issue #851: the hit body grows with the picture (the old version of this test required it to stay as it was).
        Assert.Equal(ordinary.Body.Radius * Standard.BodyFactor, variant.Body.Radius, 5);
        Assert.Equal(ordinary.Body.Height * Standard.BodyFactor, variant.Body.Height, 5);
        Assert.Equal(
            ordinary.ShotBodies.Select(body => (body.Radius * Standard.BodyFactor, body.Height * Standard.BodyFactor)),
            variant.ShotBodies.Take(ordinary.ShotBodies.Count).Select(body => (body.Radius, body.Height)));
        // The hump and the crest of the stronger model are a third shot body, which the ordinary ghoul has no counterpart of.
        Assert.Equal(ordinary.ShotBodies.Count + 1, variant.ShotBodies.Count);
    }

    // ---- The key ------------------------------------------------------------------------------------------------------

    private static int KeysFromKilling(Balance balance, int worlds)
    {
        var keys = 0;
        for (var index = 0; index < worlds; index++)
        {
            var world = new GameWorld(LevelParser.Parse("P#G"), SeedNumber(index), balance);
            Kill(world.Ghouls[0]);
            world.Tick(PlayerInput.None);
            keys += world.Loot.Count(loot => loot.Kind == LootKind.Key);
        }

        return keys;
    }

    [Fact]
    public void A_killed_variant_drops_a_key_with_its_own_chance_and_not_with_the_one_of_the_others()
    {
        const int Kills = 2000;
        var (low, high) = Band(Kills, Standard.KeyChance);

        var keys = KeysFromKilling(WithoutSilver(AllVariants), Kills);

        Assert.InRange(keys, low, high);
        Assert.InRange(Standard.KeyChance, 0.15f, 0.4f);
        Assert.True(keys > Kills * Balance.Default.Keys.EnemyChance * 3, "That is still the chance of an ordinary enemy.");
    }

    [Fact]
    public void A_killed_ordinary_ghoul_keeps_the_chance_of_every_enemy()
    {
        const int Kills = 2000;
        var (low, high) = Band(Kills, Balance.Default.Keys.EnemyChance);

        var keys = KeysFromKilling(WithoutSilver(Balance.Default), Kills);

        Assert.InRange(keys, low, high);
    }

    [Fact]
    public void A_variant_with_a_sure_key_always_drops_it_where_it_died()
    {
        var sure = AllVariants with
        {
            Variants = new VariantsBalance { Ghoul = AllVariants.Variants.Ghoul with { KeyChance = 1f } },
        };
        var world = new GameWorld(LevelParser.Parse("P\n.\nG"), 1, WithoutSilver(sure) with { Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 0f } });
        var ghoul = world.Ghouls[0];

        Kill(ghoul);
        world.Tick(PlayerInput.None);

        var key = Assert.Single(world.Loot);
        Assert.Equal(LootKind.Key, key.Kind);
        Assert.Equal(ghoul.Position.Z, key.Position.Z, 0.01f);
    }

    [Fact]
    public void A_variant_with_no_key_chance_drops_none_even_if_every_other_enemy_does()
    {
        var never = AllVariants with
        {
            Variants = new VariantsBalance { Ghoul = AllVariants.Variants.Ghoul with { KeyChance = 0f } },
            Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 1f },
        };
        var world = new GameWorld(LevelParser.Parse("P\n.\nG"), 1, WithoutSilver(never));

        Kill(world.Ghouls[0]);
        world.Tick(PlayerInput.None);

        Assert.Empty(world.Loot);
    }

    // ---- The key of a cleared room stays as it is -----------------------------------------------------------------------

    private const string ArenaMap = "#.P.#\n##.##\n#...#\n#...#\n#.G.#\n#...#\n##.##\n#...#\n#...#";

    private static List<(int X, int Z)> Rows(int from, int to) =>
        Enumerable.Range(from, to - from + 1).SelectMany(z => new[] { (1, z), (2, z), (3, z) }).ToList();

    private static GameWorld Arena(Balance balance)
    {
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 0, 5, 1, 0, Rows(0, 0), [], []),
            new(1, RoomKind.Combat, "arena", 0, 2, 5, 4, 1, Rows(2, 5), [(2, 4)], []),
            new(2, RoomKind.Corridor, "corridor", 0, 7, 5, 2, 2, Rows(7, 8), [], []),
        ];
        LevelDoor[] doors = [new(2, 1, 0, 1, RoomSide.South), new(2, 6, 1, 2, RoomSide.South)];
        return new GameWorld(LevelParser.Parse(ArenaMap), 1, balance, doors, rooms);
    }

    private static GameWorld ClearedArena(Balance balance)
    {
        var world = Arena(balance);
        var forward = PlayerInput.None with { Move = new System.Numerics.Vector2(0f, 1f) };
        Run(world, PlayerInput.None with { Interact = true }, 1);
        Run(world, forward, 3 * Second, () => world.Rooms[1].IsSealed);
        Assert.True(world.Rooms[1].IsSealed, "The arena never sealed - the test would prove nothing.");
        Kill(world.Ghouls[0]);
        Run(world, PlayerInput.None, 1);
        Assert.True(world.Rooms[1].IsCleared);
        return world;
    }

    [Fact]
    public void A_cleared_room_with_a_variant_still_leaves_its_key_by_the_room_chance()
    {
        var onlyRoom = WithoutSilver(AllVariants) with
        {
            Keys = new KeysBalance { RoomChance = 1f, EnemyChance = 0f },
            Variants = new VariantsBalance { Ghoul = AllVariants.Variants.Ghoul with { KeyChance = 0f } },
        };

        var world = ClearedArena(onlyRoom);

        Assert.True(world.Ghouls[0].IsVariant);
        var key = Assert.Single(world.Loot);
        Assert.Equal(3.5f * Level.CellSize, key.Position.Z, 0.01f);
    }

    [Fact]
    public void The_key_chance_of_a_variant_does_not_make_a_cleared_room_leave_a_second_key()
    {
        // Two keys on a map without a lock, so the cap of a level (issue #1811, KeyCapTests) is put out of the way.
        var both = WithoutSilver(AllVariants) with
        {
            Keys = new KeysBalance { RoomChance = 1f, EnemyChance = 0f, MaxAboveLocks = 100 },
            Variants = new VariantsBalance { Ghoul = AllVariants.Variants.Ghoul with { KeyChance = 1f } },
        };

        var world = ClearedArena(both);

        Assert.Equal(2, world.Loot.Count(loot => loot.Kind == LootKind.Key));
        Assert.Single(world.Loot, loot => Math.Abs(loot.Position.Z - (3.5f * Level.CellSize)) < 0.01f);
    }

    [Fact]
    public void Without_the_room_chance_a_cleared_room_with_a_variant_leaves_no_key()
    {
        var noRoom = WithoutSilver(AllVariants) with
        {
            Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 1f },
            Variants = new VariantsBalance { Ghoul = AllVariants.Variants.Ghoul with { KeyChance = 0f } },
        };

        var world = ClearedArena(noRoom);

        Assert.Empty(world.Loot);
    }

    // ---- The dice of silver and keys ------------------------------------------------------------------------------------

    [Fact]
    public void Variants_do_not_move_the_rolls_of_silver_and_keys()
    {
        // Same seed, same kills. In B a share of the ghouls are variants, but with the key chance of every enemy: what
        // lies on the floor afterwards (kind, amount, place) must be exactly what A has, because the roll for the variants
        // has a generator of its own.
        var plain = Balance.Default with { Variants = new VariantsBalance { Ghoul = Standard with { MinDistance = 99 } } };
        var some = Balance.Default with
        {
            Variants = new VariantsBalance
            {
                Ghoul = Standard with { MinDistance = 0, Chance = 0.5f, MaxChance = 0.5f, KeyChance = Balance.Default.Keys.EnemyChance },
            },
        };
        var (mixed, others) = (0, 0);

        for (var seed = 1; seed <= 20; seed++)
        {
            var a = new GameWorld(LevelParser.Parse("PGGGG\nBBBBB\nGGGGG\nBBBBB"), seed, plain);
            var b = new GameWorld(LevelParser.Parse("PGGGG\nBBBBB\nGGGGG\nBBBBB"), seed, some);
            mixed += b.Ghouls.Count(ghoul => ghoul.IsVariant);
            foreach (var world in new[] { a, b })
            {
                foreach (var target in world.Targets.ToList())
                {
                    Kill(target);
                }

                world.Tick(PlayerInput.None);
            }

            Assert.Equal(
                a.Loot.Select(loot => (loot.Kind, loot.Amount, loot.Position)),
                b.Loot.Select(loot => (loot.Kind, loot.Amount, loot.Position)));
            others += a.Loot.Count;
        }

        Assert.True(mixed > 50, "No variants appeared - the test would prove nothing.");
        Assert.True(others > 30, "Nothing dropped - the test would prove nothing.");
    }

    [Fact]
    public void The_loot_of_fixed_seeds_is_the_loot_the_game_gave_before_variants_existed()
    {
        // The numbers were taken from the game before issue #336 (no variant roll existed): the variant roll must not use
        // up a number of the generators for silver and keys, with or without variants in the level. The key chances are
        // pinned to the values of that time (issue #205 lowered the standard enemy chance): the numbers below depend on them.
        // There was no cap on the keys of a level then either (issue #1811), so it is put out of the way.
        var balance = Balance.Default with { Keys = new KeysBalance { RoomChance = 0.1f, EnemyChance = 0.025f, MaxAboveLocks = 100 } };
        var (silver, keys, things) = (0, 0, 0);
        for (var seed = 1; seed <= 20; seed++)
        {
            var world = new GameWorld(LevelParser.Parse(TwoRows), seed, balance);
            foreach (var target in world.Targets.ToList())
            {
                Kill(target);
            }

            world.Tick(PlayerInput.None);
            silver += world.Loot.Where(loot => loot.Kind == LootKind.Silver).Sum(loot => loot.Amount);
            keys += world.Loot.Count(loot => loot.Kind == LootKind.Key);
            things += world.Loot.Count;
        }

        Assert.Equal((348, 12, 185), (silver, keys, things));
    }
}
