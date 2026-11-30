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

    private const int Worlds = 150;
    private const int GhoulsPerWorld = 20;

    private static VariantBalance Standard => Balance.Default.Variants.Ghoul;

    /// <summary>Variants from level 2: 20 %, then 10 points more per level, at most 45 %.</summary>
    private static readonly Balance Stepped = Balance.Default with
    {
        Variants = new VariantsBalance { Ghoul = Standard with { FirstLevel = 2, Chance = 0.2f, ChancePerLevel = 0.1f, MaxChance = 0.45f } },
    };

    /// <summary>Every ghoul is a variant, from level 0 on (to test what a variant does).</summary>
    private static readonly Balance AllVariants = Balance.Default with
    {
        Variants = new VariantsBalance { Ghoul = Standard with { FirstLevel = 0, Chance = 1f, MaxChance = 1f } },
    };

    private static Balance WithoutSilver(Balance balance) =>
        balance with { Silver = balance.Silver with { GhoulChance = 0f, BatChance = 0f } };

    private static (double Low, double High) Band(int tries, double chance)
    {
        var expected = tries * chance;
        var deviation = Math.Sqrt(tries * chance * (1.0 - chance));
        return (expected - (4.5 * deviation), expected + (4.5 * deviation));
    }

    private static int VariantsOnLevel(Balance balance, int level)
    {
        var count = 0;
        for (var seed = 0; seed < Worlds; seed++)
        {
            var world = new GameWorld(LevelParser.Parse(Row), seed, balance, levelNumber: level);
            Assert.Equal(GhoulsPerWorld, world.Ghouls.Count);
            count += world.Ghouls.Count(ghoul => ghoul.IsVariant);
        }

        return count;
    }

    private static void Kill(ITarget target) => target.TakeDamage(10_000, []);

    // ---- How often ----------------------------------------------------------------------------------------------------

    [Fact]
    public void On_the_first_level_there_are_no_variants()
    {
        Assert.Equal(0, VariantsOnLevel(Balance.Default, 0));
    }

    [Fact]
    public void With_the_standard_values_variants_appear_from_the_second_level_on()
    {
        var (low, high) = Band(Worlds * GhoulsPerWorld, Standard.Chance);

        Assert.InRange(VariantsOnLevel(Balance.Default, Standard.FirstLevel), low, high);
    }

    [Theory]
    [InlineData(0, 0.0)]
    [InlineData(1, 0.0)]
    [InlineData(2, 0.2)]
    [InlineData(3, 0.3)]
    [InlineData(4, 0.4)]
    public void The_share_of_variants_grows_with_every_level_after_the_first(int level, double chance)
    {
        // 3000 ghouls per level; the band is 4.5 standard deviations of that many throws, so a wrong chance
        // (a step too many, a step missing) falls outside it, but a good run never does (fixed seeds).
        var count = VariantsOnLevel(Stepped, level);

        if (chance == 0.0)
        {
            Assert.Equal(0, count);
            return;
        }

        var (low, high) = Band(Worlds * GhoulsPerWorld, chance);
        Assert.InRange(count, low, high);
    }

    [Fact]
    public void The_share_never_grows_beyond_the_maximum()
    {
        var (low, high) = Band(Worlds * GhoulsPerWorld, 0.45);

        Assert.InRange(VariantsOnLevel(Stepped, 40), low, high);
    }

    [Fact]
    public void The_chance_follows_the_rule_level_by_level()
    {
        Assert.Equal(0f, EnemyVariants.ChanceAt(Stepped.Variants.Ghoul, 0));
        Assert.Equal(0f, EnemyVariants.ChanceAt(Stepped.Variants.Ghoul, 1));
        Assert.Equal(0.2f, EnemyVariants.ChanceAt(Stepped.Variants.Ghoul, 2), 5);
        Assert.Equal(0.3f, EnemyVariants.ChanceAt(Stepped.Variants.Ghoul, 3), 5);
        Assert.Equal(0.4f, EnemyVariants.ChanceAt(Stepped.Variants.Ghoul, 4), 5);
        Assert.Equal(0.45f, EnemyVariants.ChanceAt(Stepped.Variants.Ghoul, 5), 5);
        Assert.Equal(0.45f, EnemyVariants.ChanceAt(Stepped.Variants.Ghoul, 99), 5);
    }

    [Fact]
    public void The_same_seed_gives_the_same_variants_and_another_seed_other_ones()
    {
        static List<bool> Variants(int seed) =>
            new GameWorld(LevelParser.Parse(Row), seed, Stepped, levelNumber: 4).Ghouls.Select(ghoul => ghoul.IsVariant).ToList();

        Assert.Equal(Variants(7), Variants(7));
        Assert.Contains(Enumerable.Range(8, 10), seed => !Variants(seed).SequenceEqual(Variants(7)));
    }

    [Fact]
    public void A_restarted_world_stays_on_its_level()
    {
        var world = new GameWorld(LevelParser.Parse(Row), 3, AllVariants, levelNumber: 4);

        var again = world.Restarted();

        Assert.Equal(4, again.LevelNumber);
        Assert.All(again.Ghouls, ghoul => Assert.True(ghoul.IsVariant));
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
            Variants = new VariantsBalance { Ghoul = Standard with { FirstLevel = 5 } },
        });
        Assert.True(RunUntil(world, PlayerInput.None, 3 * Second, w => w.Events.Any(e => e is GhoulWindUp)));
        var before = world.Player.Health;

        RunTicks(world, PlayerInput.None, SimulationClock.SecondsToTicks(Balance.Default.Ghoul.WindUpTime));

        Assert.False(world.Ghouls[0].IsVariant);
        Assert.Equal(before - Balance.Default.Ghoul.AttackDamage, world.Player.Health);
    }

    // ---- What the picture gets to know --------------------------------------------------------------------------------

    [Fact]
    public void The_world_tells_the_picture_how_much_bigger_a_variant_is_and_leaves_its_hit_body_alone()
    {
        var ordinary = new GameWorld(LevelParser.Parse("PG"), 1).Ghouls[0];
        var variant = new GameWorld(LevelParser.Parse("PG"), 1, AllVariants).Ghouls[0];

        Assert.Equal(1f, ordinary.SizeScale);
        Assert.Equal(Standard.SizeFactor, variant.SizeScale);
        Assert.InRange(variant.SizeScale, 1.1f, 2f);

        // Issue #851 changes the hit body; in this issue it stays as it is.
        Assert.Equal(ordinary.Body.Radius, variant.Body.Radius);
        Assert.Equal(ordinary.Body.Height, variant.Body.Height);
        Assert.Equal(ordinary.ShotBodies.Select(body => (body.Radius, body.Height)), variant.ShotBodies.Select(body => (body.Radius, body.Height)));
    }

    // ---- The key ------------------------------------------------------------------------------------------------------

    private static int KeysFromKilling(Balance balance, int worlds)
    {
        var keys = 0;
        for (var seed = 0; seed < worlds; seed++)
        {
            var world = new GameWorld(LevelParser.Parse("P#G"), seed, balance);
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
        var both = WithoutSilver(AllVariants) with
        {
            Keys = new KeysBalance { RoomChance = 1f, EnemyChance = 0f },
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
        var plain = Balance.Default with { Variants = new VariantsBalance { Ghoul = Standard with { FirstLevel = 99 } } };
        var some = Balance.Default with
        {
            Variants = new VariantsBalance
            {
                Ghoul = Standard with { FirstLevel = 0, Chance = 0.5f, MaxChance = 0.5f, KeyChance = Balance.Default.Keys.EnemyChance },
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
        // up a number of the generators for silver and keys, with or without variants in the level.
        var (silver, keys, things) = (0, 0, 0);
        for (var seed = 1; seed <= 20; seed++)
        {
            var world = new GameWorld(LevelParser.Parse(TwoRows), seed, Balance.Default);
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
