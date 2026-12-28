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

    // Issue #1518: every level has at least one warden and never more than the cap.
    private static readonly Lazy<GeneratedLevel[]> Layouts = new(() => Enumerable.Range(0, 400)
        .Select(seed => LevelGenerator.Generate(Templates, seed, Balance.Default.Layout))
        .ToArray());

    private static readonly Lazy<GeneratedLevel[]> Populated = new(() => Layouts.Value
        .Select(layout => EnemyPlacement.Populate(layout, Difficulty))
        .ToArray());

    // The rooms that could have a warden, cap or not.
    private static List<PlacedRoom> EligibleRooms(GeneratedLevel generated) => generated.Rooms
        .Where(room => EnemyPlacement.WardenMayAppearIn(room, generated.Rooms, Difficulty)
            && EnemyPlacement.BudgetOf(room, generated.Rooms, Difficulty) >= Difficulty.CryptWardenCost)
        .ToList();

    [Fact]
    public void Every_level_has_at_least_one_warden_and_at_most_the_cap()
    {
        Assert.All(Populated.Value, generated => Assert.True(
            generated.Level.WardenPositions.Count >= 1 && generated.Level.WardenPositions.Count <= Difficulty.CryptWardensPerLevelMax,
            $"Seed {generated.Seed}: {generated.Level.WardenPositions.Count} wardens, 1 to {Difficulty.CryptWardensPerLevelMax} wanted."));
    }

    [Fact]
    public void A_level_with_more_possible_rooms_than_the_cap_holds_exactly_the_cap()
    {
        var capped = Populated.Value.Where(generated => EligibleRooms(generated).Count > Difficulty.CryptWardensPerLevelMax).ToList();

        Assert.True(capped.Count >= 20, $"Only {capped.Count} levels had more rooms than the cap - the test would prove too little.");
        Assert.All(capped, generated => Assert.Equal(Difficulty.CryptWardensPerLevelMax, generated.Level.WardenPositions.Count));
    }

    [Fact]
    public void A_room_the_cap_leaves_out_spends_its_budget_on_other_enemies()
    {
        var leftOut = 0;
        Assert.All(Populated.Value, generated =>
        {
            foreach (var room in EligibleRooms(generated).Except(EnemyPlacement.WardenRooms(generated, Difficulty)))
            {
                var ghouls = generated.Level.GhoulPositions.Count(position => RoomOf(generated, position) == room);
                var bats = generated.Level.BatPositions.Count(position => RoomOf(generated, position) == room);
                var skeletons = generated.Level.SkeletonPositions.Count(position => RoomOf(generated, position) == room);
                var spent = (ghouls * Difficulty.GhoulCost) + (bats * Difficulty.BatCost) + (skeletons * Difficulty.CrossbowSkeletonCost);
                var budget = EnemyPlacement.BudgetOf(room, generated.Rooms, Difficulty);

                Assert.DoesNotContain(generated.Level.WardenPositions, position => RoomOf(generated, position) == room);
                Assert.True(spent > budget - Difficulty.GhoulCost, $"Seed {generated.Seed}, room {room.Index}: {spent} of {budget} spent.");
                leftOut++;
            }
        });

        Assert.True(leftOut >= 20, $"Only {leftOut} rooms left out - the test would prove too little.");
    }

    [Fact]
    public void The_seed_alone_draws_the_rooms_and_not_only_the_first_ones()
    {
        var notTheFirst = 0;
        Assert.All(Layouts.Value, layout =>
        {
            var drawn = EnemyPlacement.WardenRooms(layout, Difficulty);

            Assert.Equal(drawn, EnemyPlacement.WardenRooms(layout, Difficulty));
            if (!drawn.SequenceEqual(EligibleRooms(layout).Take(Difficulty.CryptWardensPerLevelMax)))
            {
                notTheFirst++;
            }
        });

        Assert.True(notTheFirst >= 10, $"Only {notTheFirst} draws differ from the first rooms in the list.");
    }

    [Fact]
    public void The_draw_comes_from_the_wardens_own_seed_stream()
    {
        var capped = Layouts.Value.Where(layout => EligibleRooms(layout).Count > Difficulty.CryptWardensPerLevelMax).ToList();

        Assert.True(capped.Count >= 20, $"Only {capped.Count} levels had more rooms than the cap - the test would prove too little.");
        Assert.All(capped, layout =>
        {
            var expected = EligibleRooms(layout);
            var random = SeedStreams.Start(SeedStream.Wardens, layout.Seed);
            while (expected.Count > Difficulty.CryptWardensPerLevelMax)
            {
                expected.RemoveAt(random.Next(expected.Count));
            }

            Assert.Equal(expected, EnemyPlacement.WardenRooms(layout, Difficulty));
        });
    }

    [Fact]
    public void No_warden_stands_in_the_start_room_or_next_to_it_however_far_the_reach_is()
    {
        var everywhere = Difficulty with { CryptWardenRoomsBeforeBoss = 1000, CryptWardensPerLevelMax = 1000 };
        var nextToStart = 0;
        Assert.All(Layouts.Value.Take(60), layout =>
        {
            var generated = EnemyPlacement.Populate(layout, everywhere);
            nextToStart += generated.Rooms.Count(room => room.Kind == RoomKind.Combat && room.DistanceFromStart <= 1);

            Assert.All(generated.Level.WardenPositions, position => Assert.True(RoomOf(generated, position).DistanceFromStart > 1));
        });

        Assert.True(nextToStart >= 10, $"Only {nextToStart} combat rooms next to a start room - the test would prove too little.");
    }

    [Fact]
    public void A_cap_of_nothing_means_no_warden()
    {
        var none = Difficulty with { CryptWardensPerLevelMax = 0 };

        Assert.Empty(EnemyPlacement.Populate(Layouts.Value[7], none).Level.WardenPositions);
    }
}
