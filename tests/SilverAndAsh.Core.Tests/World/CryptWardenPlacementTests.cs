using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>The crypt warden (issue #335) appears only in the combat rooms just before the boss room.</summary>
public class CryptWardenPlacementTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly DifficultyBalance Difficulty = Balance.Default.Difficulty;

    private static readonly Lazy<GeneratedLevel[]> ManyLevels = new(() => Enumerable.Range(0, 60)
        .Select(seed => EnemyPlacement.Populate(LevelGenerator.Generate(Templates, seed, Balance.Default.Layout), Difficulty))
        .ToArray());

    private static PlacedRoom RoomOf(GeneratedLevel generated, Vector3 position)
    {
        var cell = Level.ToGrid(position.X, position.Z);
        return generated.Rooms.Single(room => room.FloorCells.Contains(cell));
    }

    [Fact]
    public void Wardens_stand_only_in_combat_rooms_just_before_the_boss_room()
    {
        var seen = 0;
        Assert.All(ManyLevels.Value, generated =>
        {
            var boss = generated.Rooms.Single(room => room.Kind == RoomKind.Boss);
            foreach (var position in generated.Level.WardenPositions)
            {
                var room = RoomOf(generated, position);
                Assert.Equal(RoomKind.Combat, room.Kind);
                Assert.InRange(boss.DistanceFromStart - room.DistanceFromStart, 0, Difficulty.CryptWardenRoomsBeforeBoss);
                seen++;
            }
        });

        Assert.True(seen >= 10, $"Only {seen} wardens in 60 levels - the test would prove too little.");
    }

    [Fact]
    public void A_room_buys_at_most_one_warden()
    {
        Assert.All(ManyLevels.Value, generated => Assert.All(generated.Rooms, room =>
            Assert.InRange(generated.Level.WardenPositions.Count(position => RoomOf(generated, position) == room), 0, 1)));
    }

    [Fact]
    public void No_warden_appears_when_the_balance_says_none()
    {
        var none = Difficulty with { CryptWardenRoomsBeforeBoss = 0 };

        var generated = EnemyPlacement.Populate(LevelGenerator.Generate(Templates, 7, Balance.Default.Layout), none);

        Assert.Empty(generated.Level.WardenPositions);
    }

    [Fact]
    public void The_same_seed_gives_the_same_wardens()
    {
        var first = EnemyPlacement.Populate(LevelGenerator.Generate(Templates, 11, Balance.Default.Layout), Difficulty);
        var second = EnemyPlacement.Populate(LevelGenerator.Generate(Templates, 11, Balance.Default.Layout), Difficulty);

        Assert.Equal(first.Level.WardenPositions, second.Level.WardenPositions);
    }

    [Fact]
    public void The_rule_says_no_to_rooms_further_away_and_to_levels_without_a_boss_room()
    {
        var generated = LevelGenerator.Generate(Templates, 3, Balance.Default.Layout);
        var boss = generated.Rooms.Single(room => room.Kind == RoomKind.Boss);
        var far = generated.Rooms.Where(room => room.Kind == RoomKind.Combat && boss.DistanceFromStart - room.DistanceFromStart > Difficulty.CryptWardenRoomsBeforeBoss).ToList();
        var near = generated.Rooms.Where(room => room.Kind == RoomKind.Combat && boss.DistanceFromStart - room.DistanceFromStart <= Difficulty.CryptWardenRoomsBeforeBoss).ToList();
        var withoutBoss = generated.Rooms.Where(room => room.Kind != RoomKind.Boss).ToList();

        Assert.NotEmpty(far);
        Assert.All(far, room => Assert.False(EnemyPlacement.WardenMayAppearIn(room, generated.Rooms, Difficulty)));
        Assert.All(near, room => Assert.True(EnemyPlacement.WardenMayAppearIn(room, generated.Rooms, Difficulty)));
        Assert.All(withoutBoss, room => Assert.False(EnemyPlacement.WardenMayAppearIn(room, withoutBoss, Difficulty)));
    }
}
