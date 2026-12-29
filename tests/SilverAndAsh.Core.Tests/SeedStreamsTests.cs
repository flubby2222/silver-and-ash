using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests;

/// <summary>
/// Issue #484 (findings 6 and 18): every part of a run draws from a stream of its own, derived from the run's seed - the
/// level generator, the enemy placement and the world no longer get the same sequence of numbers.
/// </summary>
public class SeedStreamsTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly SeedStream[] AllStreams = Enum.GetValues<SeedStream>();

    [Fact]
    public void Every_stream_gets_a_seed_of_its_own()
    {
        foreach (var seed in Enumerable.Range(0, 1000))
        {
            var seeds = AllStreams.Select(stream => SeedStreams.Of(stream, seed)).ToList();

            Assert.Equal(AllStreams.Length, seeds.Distinct().Count());
        }
    }

    [Fact]
    public void Generator_enemies_and_world_draw_different_sequences()
    {
        foreach (var seed in Enumerable.Range(0, 1000))
        {
            var level = Draws(SeedStream.Level, seed);
            var enemies = Draws(SeedStream.Enemies, seed);
            var world = Draws(SeedStream.World, seed);

            Assert.NotEqual(level, enemies);
            Assert.NotEqual(level, world);
            Assert.NotEqual(enemies, world);
        }
    }

    [Fact]
    public void The_same_seed_gives_the_same_stream()
    {
        Assert.Equal(Draws(SeedStream.Enemies, 42), Draws(SeedStream.Enemies, 42));
        Assert.Equal(SeedStreams.Next(42), SeedStreams.Next(42));
    }

    [Fact]
    public void The_level_stream_is_the_run_seed_so_levels_stay_as_they_were()
    {
        // The rooms of a seed must not move with the streams: the generator still starts from the seed itself.
        Assert.All(Enumerable.Range(-5, 20), seed => Assert.Equal(seed, SeedStreams.Of(SeedStream.Level, seed)));
    }

    [Fact]
    public void A_new_stream_moves_none_of_the_others()
    {
        // The seeds of every stream there was before the ghoul's deaths (issue #1480), worked out by hand from the run seed 42:
        // a new stream must not shift the enemies, the loot or the fights of a seed.
        var before = new Dictionary<SeedStream, int>
        {
            [SeedStream.Level] = 42,
            [SeedStream.Enemies] = 239964027,
            [SeedStream.Chests] = 807789,
            [SeedStream.WellPlace] = 18115,
            [SeedStream.World] = 813048970,
            [SeedStream.Silver] = 5330624,
            [SeedStream.Shots] = 345905,
            [SeedStream.WellGifts] = 5268583,
            [SeedStream.Variants] = 8258737,
            [SeedStream.Equipment] = 2124863506,
            [SeedStream.ChestEquipment] = 1237967,
            [SeedStream.Keys] = 1853157595,
            [SeedStream.WeaponFinds] = 4004525,
            [SeedStream.WeaponHits] = 3023233,
            [SeedStream.Sound] = 1347767918,
            [SeedStream.NextRun] = 49077887,
            [SeedStream.ChestKinds] = 78663737,
            [SeedStream.DoorLocks] = 30745621,
        };

        Assert.All(before, pair => Assert.Equal(pair.Value, SeedStreams.Of(pair.Key, 42)));
        Assert.DoesNotContain(SeedStreams.Of(SeedStream.DeathLooks, 42), before.Values);
    }

    // Worked out by hand from the run seed 42 (issue #1443): the props of a seed and the silver in them stay where they are.
    [Theory]
    [InlineData(SeedStream.PropPlace, 990855897)]
    [InlineData(SeedStream.PropSilver, 1511958793)]
    public void The_streams_of_the_props_stay_as_they_are(SeedStream stream, int expected)
    {
        Assert.Equal(expected, SeedStreams.Of(stream, 42));
    }

    [Fact]
    public void Every_run_seed_gives_every_stream_a_seed_of_its_own()
    {
        // Neighbouring seeds above all: if they shared a stream, two runs would roll the same props, enemies or loot.
        Assert.All(AllStreams, stream =>
            Assert.Equal(1000, Enumerable.Range(0, 1000).Select(seed => SeedStreams.Of(stream, seed)).Distinct().Count()));
    }

    [Fact]
    public void An_unknown_stream_is_refused()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => SeedStreams.Of((SeedStream)999, 1));

        Assert.Equal("stream", error.ParamName);
    }

    [Fact]
    public void The_next_run_seed_is_not_the_first_number_of_the_generator()
    {
        foreach (var seed in Enumerable.Range(0, 1000))
        {
            Assert.NotEqual(new Random(seed).Next(), SeedStreams.Next(seed));
        }
    }

    [Fact]
    public void Enemies_are_placed_with_the_enemy_stream()
    {
        var layout = LevelGenerator.Generate(Templates, 42, Balance.Default.Layout);

        var placed = EnemyPlacement.Populate(layout, Balance.Default.Difficulty);
        var twin = EnemyPlacement.Populate(layout, Balance.Default.Difficulty, SeedStreams.Start(SeedStream.Enemies, 42));
        var withLevelStream = EnemyPlacement.Populate(layout, Balance.Default.Difficulty, SeedStreams.Start(SeedStream.Level, 42));

        Assert.Equal(twin.Level.GhoulPositions, placed.Level.GhoulPositions);
        Assert.Equal(twin.Level.BatPositions, placed.Level.BatPositions);
        Assert.False(
            withLevelStream.Level.GhoulPositions.SequenceEqual(placed.Level.GhoulPositions)
            && withLevelStream.Level.BatPositions.SequenceEqual(placed.Level.BatPositions));
    }

    [Fact]
    public void Enemy_placement_without_a_generator_is_refused()
    {
        var layout = LevelGenerator.Generate(Templates, 42, Balance.Default.Layout);

        var error = Assert.Throws<ArgumentNullException>(() => EnemyPlacement.Populate(layout, Balance.Default.Difficulty, null!));

        Assert.Equal("random", error.ParamName);
    }

    [Fact]
    public void The_bats_of_a_world_draw_from_the_world_stream()
    {
        const int seed = 7;
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\nB"), seed);
        var bat = world.Bats[0];

        var twin = new Bat(bat.Id, bat.Position, SeedStreams.Start(SeedStream.World, seed), world.Balance);
        var withLevelStream = new Bat(bat.Id, bat.Position, SeedStreams.Start(SeedStream.Level, seed), world.Balance);

        Assert.Equal(twin.CircleRadius, bat.CircleRadius);
        Assert.NotEqual(withLevelStream.CircleRadius, bat.CircleRadius);
    }

    [Fact]
    public void A_restarted_world_and_the_next_run_take_the_next_run_seed()
    {
        var world = new GameWorld(LevelParser.Parse("P\n."), 55);

        Assert.Equal(SeedStreams.Next(55), world.Restarted().Seed);
        Assert.Equal(SeedStreams.Next(55), new LevelZero(Templates).NextRun(new LevelZero(Templates).NewRun(55, Balance.Default)).Seed);
    }

    [Fact]
    public void A_bat_without_a_generator_is_refused()
    {
        var error = Assert.Throws<ArgumentNullException>(() => new Bat(1, Vector3.Zero, null!));

        Assert.Equal("random", error.ParamName);
    }

    [Fact]
    public void Gorm_without_a_generator_is_refused()
    {
        var error = Assert.Throws<ArgumentNullException>(() => new Gorm(1, Vector3.Zero, null!));

        Assert.Equal("random", error.ParamName);
    }

    [Fact]
    public void A_player_without_a_generator_is_refused()
    {
        var error = Assert.Throws<ArgumentNullException>(() => new Player(LevelParser.Parse("P"), null!));

        Assert.Equal("random", error.ParamName);
    }

    private static int[] Draws(SeedStream stream, int seed)
    {
        var random = SeedStreams.Start(stream, seed);
        return Enumerable.Range(0, 8).Select(_ => random.Next()).ToArray();
    }
}
