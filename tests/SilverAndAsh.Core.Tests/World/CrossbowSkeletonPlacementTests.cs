using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>Crossbow skeletons (issue #334) appear from the middle combat rooms on, a few per room.</summary>
public class CrossbowSkeletonPlacementTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly DifficultyBalance Difficulty = Balance.Default.Difficulty;

    private static readonly Lazy<GeneratedLevel[]> ManyLevels = new(() => Enumerable.Range(0, 60).Select(seed => Populate(seed, Difficulty)).ToArray());

    private static GeneratedLevel Populate(int seed, DifficultyBalance difficulty) =>
        EnemyPlacement.Populate(LevelGenerator.Generate(Templates, seed, Balance.Default.Layout), difficulty);

    private static PlacedRoom RoomOf(GeneratedLevel generated, Vector3 position)
    {
        var cell = Level.ToGrid(position.X, position.Z);
        return generated.Rooms.Single(room => room.FloorCells.Contains(cell));
    }

    [Fact]
    public void They_stand_only_in_combat_rooms_from_the_middle_on()
    {
        var levelsWithOne = 0;
        Assert.All(ManyLevels.Value, generated =>
        {
            var combat = generated.Rooms.Where(room => room.Kind == RoomKind.Combat).ToList();
            var (nearest, farthest) = (combat.Min(room => room.DistanceFromStart), combat.Max(room => room.DistanceFromStart));
            Assert.All(generated.Level.SkeletonPositions, position =>
            {
                var room = RoomOf(generated, position);
                Assert.Equal(RoomKind.Combat, room.Kind);
                Assert.True(
                    room.DistanceFromStart - nearest >= (Difficulty.CrossbowSkeletonFromShare * (farthest - nearest)) - 0.001f,
                    $"A skeleton in room {room.DistanceFromStart} of {nearest} to {farthest}.");
            });
            levelsWithOne += generated.Level.SkeletonPositions.Count > 0 ? 1 : 0;
        });

        Assert.True(levelsWithOne >= 45, $"Only {levelsWithOne} of 60 levels have a skeleton.");
    }

    [Fact]
    public void A_room_never_has_more_than_the_balance_says()
    {
        Assert.All(ManyLevels.Value, generated => Assert.All(generated.Rooms, room => Assert.InRange(
            generated.Level.SkeletonPositions.Count(position => RoomOf(generated, position) == room), 0, Difficulty.MaxCrossbowSkeletonsPerRoom)));
    }

    [Fact]
    public void The_same_seed_gives_the_same_skeletons()
    {
        Assert.Equal(Populate(11, Difficulty).Level.SkeletonPositions, Populate(11, Difficulty).Level.SkeletonPositions);
    }

    [Fact]
    public void Without_weight_there_are_none()
    {
        Assert.All(Enumerable.Range(0, 10), seed =>
            Assert.Empty(Populate(seed, Difficulty with { CrossbowSkeletonWeight = 0f }).Level.SkeletonPositions));
    }

    [Fact]
    public void Where_there_is_place_for_one_the_crypt_warden_gets_it()
    {
        // So far apart that a room holds a single enemy, and the skeletons are drawn nearly every time.
        var cramped = Difficulty with { Spacing = 1000f, CrossbowSkeletonWeight = 1000f };
        var contested = 0;
        for (var seed = 0; seed < 30; seed++)
        {
            var generated = Populate(seed, cramped);
            var without = Populate(seed, cramped with { CryptWardensPerLevelMax = 0 });
            foreach (var room in EnemyPlacement.WardenRooms(generated, cramped))
            {
                Assert.Single(generated.Level.WardenPositions, position => RoomOf(generated, position) == room);
                Assert.DoesNotContain(generated.Level.SkeletonPositions, position => RoomOf(generated, position) == room);
                contested += without.Level.SkeletonPositions.Count(position => room.FloorCells.Contains(Level.ToGrid(position.X, position.Z)));
            }
        }

        Assert.True(contested >= 30, $"Only {contested} rooms would hold a skeleton without the warden.");
    }

    [Fact]
    public void A_level_made_for_another_start_keeps_its_skeletons()
    {
        var generated = ManyLevels.Value.First(level => level.Level.SkeletonPositions.Count > 0).Level;

        Assert.Equal(generated.SkeletonPositions, generated.WithColumns([]).SkeletonPositions);
        Assert.Equal(generated.SkeletonPositions, generated.WithWallCutouts([]).SkeletonPositions);
        Assert.Equal(generated.SkeletonPositions, generated.WithCells([]).SkeletonPositions);
        Assert.Equal(generated.SkeletonPositions, generated.WithLights([]).SkeletonPositions);
        Assert.Equal(generated.SkeletonPositions, generated.WithLayers([]).SkeletonPositions);
    }
}
