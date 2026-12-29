using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The loot of a dead crypt warden (issue #1546): it appears only when it falls from his belt, 38 ticks after his death,
/// beside him - on open floor, never in a wall, a column or a pit.
/// </summary>
public class CryptWardenLootTests
{
    // Every warden leaves all five pieces: silver, three vials and a key.
    private static readonly Balance Full = Balance.Default with
    {
        Keys = Balance.Default.Keys with { CryptWardenChance = 1f },
        Drops = Balance.Default.Drops with { CryptWardenVialsMin = 3, CryptWardenVialsMax = 3 },
    };

    private const int Delay = GameWorld.WardenLootDelayTicks;

    private static Level Room(string[] rows, (int X, int Z) warden) =>
        LevelParser.Parse(string.Join('\n', rows)).WithEnemies([], [], null, [warden]);

    private static readonly string[] Hall =
        [".........", "....P....", ".........", ".........", ".........", ".........", ".........", "........."];

    private static int Pieces(GameWorld world) => world.Pickups.Count + world.Loot.Count;

    // Ticks until the warden's death is in the events; returns the tick it happened in.
    private static long DieBy(GameWorld world, PlayerInput first)
    {
        world.Tick(first);
        for (var i = 0; i < 600 && !world.Events.Any(e => e is CryptWardenDied); i++)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.Contains(world.Events, e => e is CryptWardenDied);
        return world.Ticks;
    }

    // The tick in which the first piece is there, ticking on from now.
    private static long FirstPiece(GameWorld world)
    {
        for (var i = 0; i < 4 * Delay && Pieces(world) == 0; i++)
        {
            world.Tick(PlayerInput.None);
        }

        return world.Ticks;
    }

    [Fact]
    public void After_a_blow_the_loot_comes_all_at_once_38_ticks_after_the_death()
    {
        var world = new GameWorld(Room(Hall, (4, 2)), 3, Full);
        var warden = world.CryptWardens[0];
        warden.TakeDamage(warden.MaxHealth - 1, []);

        // The number the issue names: the other tests count with the constant, this one says which it is.
        Assert.Equal(38, Delay);

        // The blade from the front does at least one point: the death happens inside a tick, before the loot's step.
        var died = DieBy(world, PlayerInput.None with { Melee = true });

        Assert.Equal(0, Pieces(world));
        Assert.Equal(died + Delay, FirstPiece(world));
        Assert.Equal(5, Pieces(world));
        Assert.Equal(1, world.Loot.Count(loot => loot.Kind == LootKind.Key));
    }

    [Fact]
    public void After_a_death_by_burning_the_wait_is_the_same()
    {
        // Burning kills after the loot's step of the tick: the death is seen one tick later, the loot is not later.
        var world = new GameWorld(Room(Hall, (4, 6)), 3, Full);
        var warden = world.CryptWardens[0];
        warden.TakeDamage(warden.MaxHealth - 1, []);
        world.ApplyStatus(warden, StatusKind.CleansingFlame, world.Player);

        var died = DieBy(world, PlayerInput.None);

        Assert.True(warden.IsDead);
        Assert.Equal(died + Delay, FirstPiece(world));
    }

    [Fact]
    public void A_death_between_two_ticks_counts_from_the_tick_before()
    {
        var world = new GameWorld(Room(Hall, (4, 6)), 3, Full);
        RunTicks(world, PlayerInput.None, 10);
        world.CryptWardens[0].TakeDamage(world.CryptWardens[0].MaxHealth, []);

        RunTicks(world, PlayerInput.None, Delay - 1);
        Assert.Equal(0, Pieces(world));

        world.Tick(PlayerInput.None);
        Assert.Equal(5, Pieces(world));
        Assert.Equal(3, world.Events.Count(e => e is PickupDropped));
    }

    [Fact]
    public void In_the_open_the_pieces_lie_at_their_places_beside_him()
    {
        var level = Room(Hall, (4, 4));
        var death = level.CellCenter(4, 4);

        var places = CryptWardenLootPlacement.Places(level, death, Vector3.UnitZ, 5);

        // Looking along +Z, the side of the spots (x below 0) is at smaller world x: front left for a player facing him.
        Assert.Equal(CryptWardenLootPlacement.Spots.Select(spot => death + spot), places);
    }

    [Fact]
    public void Turned_round_the_places_turn_with_him()
    {
        var level = Room(Hall, (4, 4));
        var death = level.CellCenter(4, 4);

        var place = CryptWardenLootPlacement.Places(level, death, Vector3.UnitX, 1).Single();

        // Looking along +X: ahead is +X, the spot's side (x below 0 in the file) is towards +Z.
        Assert.Equal(death.X + CryptWardenLootPlacement.Spots[0].Z, place.X, 4);
        Assert.Equal(death.Z - CryptWardenLootPlacement.Spots[0].X, place.Z, 4);
    }

    // A wall beside him on the spots' side, a column and a pit at the first spots, a passage one cell wide, a corner.
    public static TheoryData<string, string[]> Tight() => new()
    {
        { "wall", [".........", "....P....", ".........", "...#.....", "...#.....", "...#.....", ".........", "........."] },
        { "column", [".........", "....P....", ".........", ".........", ".........", "...o.....", ".........", "........."] },
        { "pit", [".........", "....P....", ".........", "...__....", "...__....", "...__....", ".........", "........."] },
        { "passage", [".........", "....P....", ".........", "####.####", "####.####", "####.####", ".........", "........."] },
        { "step", [".........", "....P....", ".........", "...11....", "...11....", "...11....", ".........", "........."] },
    };

    [Theory]
    [MemberData(nameof(Tight))]
    public void In_a_tight_place_every_piece_lies_on_open_floor_at_his_height(string name, string[] rows)
    {
        // 'o' stands for a column here; the level format has none.
        var columns = rows.SelectMany((row, z) => row.Select((symbol, x) => (symbol, x, z))).Where(cell => cell.symbol == 'o').ToList();
        var level = Room([.. rows.Select(row => row.Replace('o', '.'))], (4, 4)).WithColumns(columns.Select(cell => Column.AtCell(cell.x, cell.z)));
        var death = level.CellCenter(4, 4);

        for (var turn = 0; turn < 16; turn++)
        {
            var facing = new Vector3(MathF.Sin(turn * MathF.PI / 8f), 0f, MathF.Cos(turn * MathF.PI / 8f));

            var places = CryptWardenLootPlacement.Places(level, death, facing, 5);

            for (var i = 0; i < places.Count; i++)
            {
                AssertFree(level, places[i], death, $"{name}, turn {turn}, piece {i}");
                Assert.All(places.Take(i), other => Assert.True(
                    Vector3.Distance(other, places[i]) >= CryptWardenLootPlacement.PieceDistance, $"{name}, turn {turn}: two pieces on one place."));
            }
        }
    }

    [Fact]
    public void With_nothing_free_round_him_the_pieces_lie_where_he_stood()
    {
        var level = Room(["#####", "#.#P#", "#####"], (1, 1));
        var death = level.CellCenter(1, 1) + new Vector3(0.6f, 0f, 0.6f);

        var places = CryptWardenLootPlacement.Places(level, death, Vector3.UnitZ, 5);

        Assert.All(places, place => AssertFree(level, place, death, "cell"));
    }

    public static TheoryData<string> EveryProp() => [.. PropLibrary.Kinds.Select(kind => kind.Name)];

    // A prop of each kind stands on his first spot and one on its mirrored side: the loot, laid in the real run of the
    // world, keeps clear of both. The bucket is lower than the line of sight to a place, so only the ground plan says so.
    [Theory]
    [MemberData(nameof(EveryProp))]
    public void No_piece_lies_in_a_prop_that_stands_on_his_spots(string name)
    {
        var kind = PropLibrary.Kinds.Single(kind => kind.Name == name);
        var open = new GameWorld(Room(Hall, (4, 4)), 3, Full).CryptWardens[0];
        var spot = CryptWardenLootPlacement.Spots[0];
        Prop[] props =
        [
            .. new[] { spot, spot with { X = -spot.X } }
                .Select(local => CryptWardenLootPlacement.ToWorld(local, open.Position, open.Facing))
                .Select(at => new Prop(kind, at.X, at.Z)),
        ];
        var world = new GameWorld(Room(Hall, (4, 4)).WithProps(props), 3, Full);
        var warden = world.CryptWardens[0];
        warden.TakeDamage(warden.MaxHealth, []);

        RunTicks(world, PlayerInput.None, Delay);

        var lying = world.Pickups.Select(pickup => pickup.Position).Concat(world.Loot.Select(loot => loot.Position)).ToList();
        Assert.Equal(5, lying.Count);
        Assert.All(lying, place => Assert.All(props, prop => Assert.False(
            prop.Covers(new Vector2(place.X, place.Z), BodySizes.Pickup.Radius, 0f), $"{place} lies in the {name} at {prop.Centre}.")));
    }

    private static void AssertFree(Level level, Vector3 place, Vector3 death, string where)
    {
        foreach (var (dx, dz) in new[] { (-1f, -1f), (-1f, 1f), (1f, -1f), (1f, 1f) })
        {
            var (x, z) = Level.ToGrid(place.X + (dx * 0.24f), place.Z + (dz * 0.24f));
            Assert.False(level[x, z].IsSolid, $"{where}: {place} reaches into a wall.");
            Assert.True(MathF.Abs(level[x, z].FloorHeight - death.Y) < 0.01f, $"{where}: {place} lies on another height.");
        }

        Assert.All(level.Columns, column => Assert.True(
            Vector2.Distance(column.Centre, new(place.X, place.Z)) >= Column.Radius + BodySizes.Pickup.Radius, $"{where}: {place} in a column."));
    }
}
