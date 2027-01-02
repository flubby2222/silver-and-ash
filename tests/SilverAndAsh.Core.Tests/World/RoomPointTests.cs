using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1012: the places of enemies and loot are set by hand in the room templates, the seed only says which are used.
/// </summary>
public class RoomPointTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly DifficultyBalance Difficulty = Balance.Default.Difficulty;

    private static readonly Lazy<GeneratedLevel[]> ManyLevels = new(() => Enumerable.Range(0, 300)
        .Select(seed => EnemyPlacement.Populate(LevelGenerator.Generate(Templates, seed, Balance.Default.Layout), Difficulty))
        .ToArray());

    private static IEnumerable<RoomTemplate> CombatRooms => Templates.Where(room => room.Kind == RoomKind.Combat);

    public static TheoryData<string> CombatRoomNames => new(CombatRooms.Select(room => room.Name));

    private static RoomTemplate Template(string name) => Templates.Single(room => room.Name == name);

    private static IEnumerable<(int X, int Z)> Cells(IEnumerable<Vector3> positions) =>
        positions.Select(position => Level.ToGrid(position.X, position.Z));

    private static List<(int X, int Z)> OnTheGround(GeneratedLevel generated) =>
        Cells(generated.Level.GhoulPositions.Concat(generated.Level.SkeletonPositions).Concat(generated.Level.WardenPositions)).ToList();

    private static List<(int X, int Z)> InTheAir(GeneratedLevel generated) => Cells(generated.Level.BatPositions).ToList();

    [Fact]
    public void Every_room_with_a_fight_has_points_for_enemies_and_every_room_with_chests_points_for_loot()
    {
        Assert.Equal(4, CombatRooms.Count());
        Assert.All(CombatRooms, room =>
        {
            Assert.NotEmpty(room.GhoulSlots);
            Assert.True(room.BatSlots.Count >= Difficulty.MaxBatsPerRoom, $"{room.Name} has only {room.BatSlots.Count} places for bats.");
            Assert.NotEmpty(RoomPoint.ForLoot(room));
        });
        Assert.All(Templates.Where(room => room.Kind is RoomKind.Treasure or RoomKind.Secret), room => Assert.NotEmpty(RoomPoint.ForLoot(room)));

        // The boss has his own place; rooms without a fight have none for enemies.
        Assert.All(Templates.Where(room => room.Kind != RoomKind.Combat), room => Assert.Empty(RoomPoint.ForEnemies(room)));
    }

    [Fact]
    public void A_point_is_named_by_its_symbol_and_its_number_in_reading_order()
    {
        var room = RoomTemplateParser.Parse("###+###\n#..C..#\n#G.B.G#\n#.B.C.#\n#######", RoomKind.Combat, "r");

        Assert.Equal([new("G1", 1, 2), new("G2", 5, 2), new("B1", 3, 2), new("B2", 2, 3)], RoomPoint.ForEnemies(room));
        Assert.Equal([new("C1", 3, 1), new("C2", 4, 3)], RoomPoint.ForLoot(room));
    }

    [Theory]
    [MemberData(nameof(CombatRoomNames))]
    public void A_point_keeps_its_name_when_the_room_is_turned_or_mirrored(string name)
    {
        var room = Template(name);
        var points = RoomPoint.ForEnemies(room).Concat(RoomPoint.ForLoot(room)).ToList();
        var turned = room.Rotated(1);
        var mirrored = room.Mirrored();

        Assert.Equal(points.Count, points.Select(point => point.Name).Distinct().Count());
        Assert.Equal(
            points.Select(point => new RoomPoint(point.Name, room.Depth - 1 - point.Z, point.X)),
            RoomPoint.ForEnemies(turned).Concat(RoomPoint.ForLoot(turned)));
        Assert.Equal(
            points.Select(point => point with { X = room.Width - 1 - point.X }),
            RoomPoint.ForEnemies(mirrored).Concat(RoomPoint.ForLoot(mirrored)));
    }

    [Theory]
    [MemberData(nameof(CombatRoomNames))]
    public void No_enemy_point_lies_in_the_entrance_zone_of_any_door_slot(string name)
    {
        var room = Template(name);

        Assert.All(room.DoorSlots, door =>
        {
            var zone = EntranceZone.Behind(door);
            Assert.All(RoomPoint.ForEnemies(room), point => Assert.False(
                zone.Contains((point.X, point.Z)), $"{name}: {point.Name} lies in the entrance zone of the {door.Side} door."));
        });
    }

    [Theory]
    [MemberData(nameof(CombatRoomNames))]
    public void All_points_of_a_room_can_be_taken_at_once(string name)
    {
        var points = RoomPoint.ForEnemies(Template(name));

        Assert.All(points, point => Assert.All(points.Where(other => other != point), other => Assert.True(
            Metres((point.X, point.Z), (other.X, other.Z)) >= Difficulty.Spacing, $"{name}: {point.Name} and {other.Name} are too close.")));
    }

    /// <summary>Whichever of its door slots a room uses, the points that keep clear of those doors hold the dearest line-up.</summary>
    [Theory]
    [MemberData(nameof(CombatRoomNames))]
    public void With_any_doors_the_points_hold_the_most_enemies_a_room_can_buy(string name)
    {
        var room = Template(name);
        var floor = Enumerable.Range(0, room.Width).SelectMany(x => Enumerable.Range(0, room.Depth).Select(z => (X: x, Z: z)))
            .Where(cell => !room.CellAt(cell.X, cell.Z).IsSolid).ToList();
        var most = Difficulty.BudgetFar / Math.Min(Difficulty.GhoulCost, Difficulty.BatCost);

        for (var used = 1; used < 1 << room.DoorSlots.Count; used++)
        {
            var doors = room.DoorSlots.Where((_, index) => (used & (1 << index)) != 0)
                .Select(slot => DoorClearance.Of((slot.X, slot.Z), floor)).ToList();

            var onGround = room.GhoulSlots.Count(cell => DoorClearance.Keeps(cell, doors, Difficulty));
            var inTheAir = room.BatSlots.Count(cell => DoorClearance.Keeps(cell, doors, Difficulty));
            Assert.True(onGround + inTheAir >= most, $"{name}, doors {used:b}: only {onGround + inTheAir} points for {most} enemies.");
            Assert.True(inTheAir >= Difficulty.MaxBatsPerRoom, $"{name}, doors {used:b}: only {inTheAir} points for bats.");
        }
    }

    [Fact]
    public void In_the_levels_of_the_game_every_enemy_stands_on_a_point_of_its_kind()
    {
        var bats = 0;
        var others = 0;
        foreach (var generated in ManyLevels.Value)
        {
            var onGround = generated.Rooms.SelectMany(room => room.GhoulSlots).ToHashSet();
            var inTheAir = generated.Rooms.SelectMany(room => room.BatSlots).ToHashSet();

            Assert.All(OnTheGround(generated), cell => Assert.Contains(cell, onGround));
            Assert.All(InTheAir(generated), cell => Assert.Contains(cell, inTheAir));
            others += OnTheGround(generated).Count;
            bats += InTheAir(generated).Count;
        }

        Assert.True(others > 3000 && bats > 300, $"Only {others} enemies on the ground and {bats} bats.");
    }

    /// <summary>
    /// The teleporter midway stands in the middle of a combat room, and a broad enemy may not start between its mirrors
    /// (issue #1611): no point lies where one may come to stand.
    /// </summary>
    [Fact]
    public void No_teleporter_stands_on_a_point()
    {
        var levelZero = new LevelZero(Templates);
        var seen = 0;
        for (var seed = 1; seed <= 300; seed++)
        {
            var generated = levelZero.Build(seed, Balance.Default);
            foreach (var plan in generated.Teleporters!.Where(plan => generated.Rooms[plan.Room].Kind == RoomKind.Combat))
            {
                var room = generated.Rooms[plan.Room];
                Assert.DoesNotContain((plan.X, plan.Z), room.GhoulSlots.Concat(room.BatSlots));
                seen++;
            }
        }

        Assert.True(seen > 200, $"Only {seen} teleporters in combat rooms.");
    }

    /// <summary>No point is there for nothing: over the seeds every one is used, in every room.</summary>
    [Fact]
    public void Every_point_is_used_in_some_level()
    {
        foreach (var template in CombatRooms)
        {
            var unused = Enumerable.Range(0, template.GhoulSlots.Count + template.BatSlots.Count).ToHashSet();
            foreach (var generated in ManyLevels.Value)
            {
                var taken = OnTheGround(generated).Concat(InTheAir(generated)).ToHashSet();
                foreach (var room in generated.Rooms.Where(room => room.TemplateName == template.Name))
                {
                    unused.RemoveWhere(index => taken.Contains(room.GhoulSlots.Concat(room.BatSlots).ElementAt(index)));
                }
            }

            Assert.True(unused.Count == 0, $"{template.Name}: never used: {string.Join(", ", unused.Select(index => RoomPoint.ForEnemies(template)[index].Name))}.");
        }
    }

    [Fact]
    public void The_same_seed_takes_the_same_points_and_another_seed_others()
    {
        // One level, its enemies drawn with ten seeds - each twice.
        var layout = LevelGenerator.Generate(Templates, 5, Balance.Default.Layout);
        string Choice(int seed)
        {
            var generated = EnemyPlacement.Populate(layout with { Seed = seed }, Difficulty);
            return string.Join(";", OnTheGround(generated).Concat(InTheAir(generated)).Order());
        }

        var first = Enumerable.Range(0, 10).Select(Choice).ToList();

        Assert.Equal(first, Enumerable.Range(0, 10).Select(Choice));
        Assert.Equal(10, first.Distinct().Count());
    }

    [Fact]
    public void The_points_are_drawn_with_a_stream_of_their_own_that_changes_neither_number_nor_kinds()
    {
        var layout = LevelGenerator.Generate(Templates, 42, Balance.Default.Layout);
        GeneratedLevel With(SeedStream points) => EnemyPlacement.Populate(
            layout, Difficulty, SeedStreams.Start(SeedStream.Enemies, 42), SeedStreams.Start(points, 42));

        var placed = EnemyPlacement.Populate(layout, Difficulty);
        var twin = With(SeedStream.EnemyPoints);
        var other = With(SeedStream.Level);

        Assert.Equal(twin.Level.GhoulPositions, placed.Level.GhoulPositions);
        Assert.Equal(twin.Level.BatPositions, placed.Level.BatPositions);
        Assert.NotEqual(other.Level.GhoulPositions, placed.Level.GhoulPositions);
        foreach (var room in layout.Rooms)
        {
            Assert.Equal(OnTheGround(other).Count(room.FloorCells.Contains), OnTheGround(placed).Count(room.FloorCells.Contains));
            Assert.Equal(InTheAir(other).Count(room.FloorCells.Contains), InTheAir(placed).Count(room.FloorCells.Contains));
        }
    }

    [Fact]
    public void A_bat_takes_a_place_on_the_ground_and_a_ghoul_one_in_the_air_before_any_other_floor()
    {
        var layout = LevelGenerator.Generate(Templates, 5, Balance.Default.Layout);
        var onlyGhouls = Difficulty with { BatWeightNear = 0f, BatWeightFar = 0f, CrossbowSkeletonWeight = 0f, CryptWardenRoomsBeforeBoss = 0 };
        var onlyBats = Difficulty with { GhoulWeightNear = 0f, GhoulWeightFar = 0f, CrossbowSkeletonWeight = 0f, CryptWardenRoomsBeforeBoss = 0 };

        var ghoulsOnly = EnemyPlacement.Populate(WithPoints(layout, room => room with { GhoulSlots = [] }), onlyGhouls);
        var batsOnly = EnemyPlacement.Populate(WithPoints(layout, room => room with { BatSlots = [] }), onlyBats);

        // The rooms have places for more bats than they may hold, but not for all their ghouls: those go to free floor.
        var inTheAir = layout.Rooms.SelectMany(room => room.BatSlots).ToHashSet();
        var onGround = layout.Rooms.SelectMany(room => room.GhoulSlots).ToHashSet();
        Assert.Contains(OnTheGround(ghoulsOnly), inTheAir.Contains);
        Assert.Contains(OnTheGround(ghoulsOnly), cell => !inTheAir.Contains(cell));
        Assert.NotEmpty(InTheAir(batsOnly));
        Assert.All(InTheAir(batsOnly), cell => Assert.Contains(cell, onGround));
    }

    [Fact]
    public void A_room_without_points_still_gets_all_its_enemies_on_free_floor()
    {
        // Rooms under test and the boss room have none.
        var layout = LevelGenerator.Generate(Templates, 5, Balance.Default.Layout);
        var placed = EnemyPlacement.Populate(layout, Difficulty);

        var without = EnemyPlacement.Populate(WithPoints(layout, room => room with { GhoulSlots = [], BatSlots = [] }), Difficulty);

        Assert.Equal(OnTheGround(placed).Count, OnTheGround(without).Count);
        Assert.Equal(InTheAir(placed).Count, InTheAir(without).Count);
        var points = layout.Rooms.SelectMany(room => room.GhoulSlots.Concat(room.BatSlots)).ToHashSet();
        Assert.Contains(OnTheGround(without), cell => !points.Contains(cell));
    }

    /// <summary>The points keep these rules by themselves; on free floor the placement has to. So here no room has points.</summary>
    [Fact]
    public void On_free_floor_enemies_keep_their_spacing_and_stay_off_the_props_and_the_boss()
    {
        var crowded = Difficulty with { BudgetNear = 40, BudgetFar = 40, BudgetBoss = 200 };
        var pairs = 0;
        for (var seed = 0; seed < 20; seed++)
        {
            var layout = LevelGenerator.Generate(Templates, seed, Balance.Default.Layout);
            var placed = EnemyPlacement.Populate(WithPoints(layout, room => room with { GhoulSlots = [], BatSlots = [] }), crowded);
            var enemies = OnTheGround(placed).Concat(InTheAir(placed)).ToList();
            foreach (var room in layout.Rooms)
            {
                var here = enemies.Where(room.FloorCells.Contains).ToList();
                Assert.DoesNotContain(here, room.HasPropPlace);
                Assert.DoesNotContain(here, cell => room.BossSlots?.Contains(cell) == true);
                foreach (var (enemy, index) in here.Select((enemy, index) => (enemy, index)))
                {
                    Assert.All(here.Skip(index + 1), other => Assert.True(
                        Metres(enemy, other) >= crowded.Spacing, $"seed {seed}: {enemy} and {other} in {room.TemplateName}"));
                    pairs += here.Count - index - 1;
                }
            }
        }

        Assert.True(pairs > 10_000, $"Only {pairs} pairs.");
    }

    [Fact]
    public void Without_any_spacing_two_enemies_still_never_share_a_cell()
    {
        var layout = LevelGenerator.Generate(Templates, 5, Balance.Default.Layout);

        var placed = EnemyPlacement.Populate(layout, Difficulty with { Spacing = 0f });

        var enemies = OnTheGround(placed).Concat(InTheAir(placed)).ToList();
        Assert.True(enemies.Count > 20, $"Only {enemies.Count} enemies.");
        Assert.Equal(enemies.Count, enemies.Distinct().Count());
    }

    [Fact]
    public void With_its_own_points_used_up_an_enemy_takes_one_of_the_other_kind()
    {
        var (room, first, second) = RoomWithTwoCells();

        Assert.Equal(second, Places(room with { GhoulSlots = [first], BatSlots = [second] }, 2f).Skip(1).First());
        Assert.Equal(second, Places(room with { GhoulSlots = [second], BatSlots = [first] }, 2f, flies: true).Skip(1).First());
    }

    [Fact]
    public void Two_points_exactly_the_spacing_apart_are_both_used()
    {
        var (room, first, second) = RoomWithTwoCells();
        var both = room with { GhoulSlots = [first, second], BatSlots = [] };

        Assert.Equal([first, second], Places(both, Metres(first, second)).Take(2).Order());
        Assert.NotEqual([first, second], Places(both, Metres(first, second) + 0.01f).Take(2).Order());
    }

    /// <summary>A combat room and two of its cells in one row, two cells apart and free of props.</summary>
    private static (PlacedRoom Room, (int X, int Z) First, (int X, int Z) Second) RoomWithTwoCells()
    {
        var room = LevelGenerator.Generate(Templates, 5, Balance.Default.Layout).Rooms.First(each => each.Kind == RoomKind.Combat);
        var free = room.FloorCells.Where(cell => !room.HasPropPlace(cell)).ToHashSet();
        var first = free.Order().First(cell => free.Contains((cell.X + 2, cell.Z)));
        return (room, first, (first.X + 2, first.Z));
    }

    /// <summary>The places <paramref name="room"/> gives away one after the other, without doors and bosses.</summary>
    private static IEnumerable<(int X, int Z)> Places(PlacedRoom room, float spacing, bool flies = false)
    {
        var places = new EnemyPlaces(room, [], [], Difficulty with { Spacing = spacing }, new Random(1), new Random(2));
        while (places.Take(flies) is { } cell)
        {
            yield return cell;
        }
    }

    /// <summary>A combat room is never empty: without any budget one enemy comes, a ghoul, or a bat where no ghouls come.</summary>
    [Theory]
    [InlineData(1f, false)]
    [InlineData(0f, true)]
    public void Without_any_budget_the_one_enemy_of_a_room_stands_on_a_point_of_its_kind(float ghoulWeight, bool flies)
    {
        var poor = Difficulty with
        {
            BudgetNear = 0, BudgetFar = 0, BudgetBoss = 0,
            GhoulWeightNear = ghoulWeight, GhoulWeightFar = ghoulWeight, BatWeightNear = 1f, BatWeightFar = 1f,
        };
        for (var seed = 0; seed < 10; seed++)
        {
            var layout = LevelGenerator.Generate(Templates, seed, Balance.Default.Layout);
            var placed = EnemyPlacement.Populate(layout, poor);
            var rooms = layout.Rooms.Where(room => room.Kind == RoomKind.Combat).ToList();
            var points = rooms.SelectMany(room => flies ? room.BatSlots : room.GhoulSlots).ToHashSet();

            var enemies = flies ? InTheAir(placed) : OnTheGround(placed);
            Assert.Equal(rooms.Count, enemies.Count);
            Assert.Empty(flies ? OnTheGround(placed) : InTheAir(placed));
            Assert.All(enemies, cell => Assert.Contains(cell, points));
        }
    }

    [Fact]
    public void Points_need_a_room()
    {
        Assert.Throws<ArgumentNullException>(() => RoomPoint.ForEnemies(null!));
        Assert.Throws<ArgumentNullException>(() => RoomPoint.ForLoot(null!));
    }

    [Fact]
    public void Chests_stand_on_the_points_for_loot_and_another_seed_takes_another_one()
    {
        // One level, its chests drawn with twenty seeds - each twice.
        var layout = LevelGenerator.Generate(Templates, 5, Balance.Default.Layout);
        List<(int X, int Z)> Choice(int seed) =>
            ChestPlacement.Place(layout with { Seed = seed }, Balance.Default.Chests).Chests!.Select(chest => (chest.X, chest.Z)).ToList();
        var points = layout.Rooms.SelectMany(room => room.ChestSlots ?? []).ToHashSet();

        var first = Enumerable.Range(0, 20).Select(Choice).ToList();

        Assert.Equal(first, Enumerable.Range(0, 20).Select(Choice));
        Assert.All(first.SelectMany(cells => cells), cell => Assert.Contains(cell, points));
        Assert.True(first.Select(cells => string.Join(";", cells)).Distinct().Count() > 1, "Every seed takes the same places.");
    }

    private static GeneratedLevel WithPoints(GeneratedLevel layout, Func<PlacedRoom, PlacedRoom> change) =>
        layout with { Rooms = layout.Rooms.Select(change).ToList() };

    private static float Metres((int X, int Z) a, (int X, int Z) b) =>
        Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z)) * Level.CellSize;
}
