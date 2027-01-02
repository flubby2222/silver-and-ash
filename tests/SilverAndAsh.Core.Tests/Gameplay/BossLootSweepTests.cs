using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Balancing;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #833, review of PR #837: the rule for Gorm's loot (<see cref="BossLootPlacement.Places"/>) over every place
/// he can die at in generated boss rooms, facing every way - next to the staircase, before walls, in corners, among
/// the columns. Hand-picked cases missed the staircase; this sweep does not pick.
/// </summary>
public class BossLootSweepTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    /// <summary>How far apart the places are at which Gorm dies, in metres: an eighth of a cell.</summary>
    private const float Grid = 0.25f;

    /// <summary>The ways he faces at each place: every 11.25°.</summary>
    private const int Facings = 32;

    /// <summary>Less than this (metres) is a rounding error, not a piece lying where it must not.</summary>
    private const float Rounding = 0.0005f;

    /// <summary>
    /// Wherever Gorm's body fits in the boss room and whichever way he faces: no piece of his loot lies under his
    /// fallen body, in the staircase's box, in stone (a wall, a column, a portal, outside the room, on another floor)
    /// or on another piece - and no piece needs its last resort. That includes the second piece of equipment Gorm gives
    /// where no chest outside the secret rooms gives any (issue #1042).
    /// </summary>
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(184, true)]   // seeds re-found after issue #1306 moved the chest rolls (were 240 and 258)
    [InlineData(199, true)]
    public void Wherever_gorm_dies_in_a_generated_boss_room_every_piece_of_his_loot_lies_free(int seed, bool givesTwoPieces) =>
        Assert.True(Sweeps.Get((seed, givesTwoPieces)));

    // The five sweeps are independent (a level of their own each, nothing shared but the read-only templates) and take
    // 20 to 26 s each in Debug (issue #1161): the first case that asks starts them all and they run side by side. Each
    // sweep holds the checks of the case; a failed check is thrown in the case that asks for its sweep.
    private static readonly SharedRuns<(int Seed, bool GivesTwoPieces), bool> Sweeps = new(
        [(1, false), (2, false), (3, false), (184, true), (199, true)],
        sweep => Sweep(sweep.Seed, sweep.GivesTwoPieces));

    private static bool Sweep(int seed, bool givesTwoPieces)
    {
        if (givesTwoPieces)
        {
            // Issue #1042: without a chest outside the secret rooms that gives equipment Gorm really gives two pieces - the
            // second one lies at the fourth place, which the sweep checks like the others. Since issue #1568 the standard
            // treasure chests always give, so this is a level without treasure chests.
            var noTreasureChests = Balance.Default with
            {
                Chests = Balance.Default.Chests with { TreasureChestsMin = 0, TreasureChestsMax = 0 },
            };
            var run = LootReport.Run(Templates, noTreasureChests, seed, seed, withPropsAndWell: false).Single();
            Assert.Equal(2, run.Pieces.Count(piece => piece.Source == LootReport.Gorm));
        }

        // With its fittings (issue #1813): they say where the staircase rises, and their coffins and barrels stand in the way.
        var built = RoomFittingsPlacement.Place(
            BossRoomColumns.Place(LevelGenerator.Generate(Templates, seed, Balance.Default.Layout), Balance.Default.Columns));
        var world = new GameWorld(built.Level, built.Seed, Balance.Default, built.Doors, built.Rooms, built.Chests);
        var level = world.Level;
        var cells = world.Rooms.First(room => room.Kind == RoomKind.Boss).Cells;
        var stairs = Stairs.PlaceIn(level, cells);
        var floor = level.CellAt(stairs).FloorHeight;
        var (minX, maxX) = (cells.Min(c => c.X) * Level.CellSize, (cells.Max(c => c.X) + 1) * Level.CellSize);
        var (minZ, maxZ) = (cells.Min(c => c.Z) * Level.CellSize, (cells.Max(c => c.Z) + 1) * Level.CellSize);
        var cases = 0;
        var nextToTheStairs = 0;
        var wrong = new List<string>();

        for (var x = minX; x <= maxX; x += Grid)
        {
            for (var z = minZ; z <= maxZ; z += Grid)
            {
                var at = new Vector3(x, floor, z);
                if (!BodyFits(level, cells, at, floor))
                {
                    continue;
                }

                nextToTheStairs += Vector3.Distance(at, stairs) < Stairs.Radius + BodySizes.Gorm.Radius ? 1 : 0;
                for (var step = 0; step < Facings; step++)
                {
                    var turn = step * MathF.Tau / Facings;
                    var facing = new Vector3(MathF.Sin(turn), 0f, MathF.Cos(turn));
                    cases++;
                    var places = BossLootPlacement.Places(level, cells, at, facing, Balance.Default.Gorm.VialDistance);
                    var faults = Faults(level, cells, stairs, at, facing, places);
                    if (faults.Count > 0 && wrong.Count < 10)
                    {
                        wrong.Add(string.Create(
                            CultureInfo.InvariantCulture,
                            $"Gorm at ({x:0.00}|{z:0.00}) facing {step * 360f / Facings:0.##}°: {string.Join(", ", faults)}"));
                    }
                }
            }
        }

        Assert.True(cases > 50_000, $"Only {cases} cases - the sweep would prove nothing.");
        Assert.True(nextToTheStairs > 50, $"Only {nextToTheStairs} places next to the stairs - the sweep would prove nothing.");
        Assert.True(wrong.Count == 0, $"Seed {seed}, stairs at ({stairs.X}|{stairs.Z}):\n{string.Join('\n', wrong)}");
        return true;
    }

    // What is wrong with the four places, in words; empty if nothing is.
    private static List<string> Faults(
        Level level, IReadOnlySet<(int X, int Z)> cells, Vector3 stairs, Vector3 at, Vector3 facing, BossLootPlacement.GormLootPlaces places)
    {
        (string Name, Vector3 Position, float HalfWidth, float Reach, Vector3 LastResort)[] pieces =
        [
            ("piece", places.Equipment, EquipmentDrop.BoxRadius, BossLootPlacement.EquipmentReach, at - (facing * BossLootPlacement.UnderGormDistance)),
            ("vial", places.Vial, BodySizes.Pickup.Radius, BodySizes.Pickup.Radius, at + (facing * BossLootPlacement.UnderGormDistance)),
            ("silver", places.Silver, BodySizes.Pickup.Radius, BodySizes.Pickup.Radius, at),
            ("second piece", places.SecondEquipment, EquipmentDrop.BoxRadius, BossLootPlacement.EquipmentReach, at - (facing * BossLootPlacement.UnderGormDistance * 0.5f)),
        ];
        var faults = new List<string>();
        var lies = at + GormCorpse.Slide(level, cells, at, facing);
        foreach (var (name, position, halfWidth, reach, lastResort) in pieces)
        {
            var where = string.Create(CultureInfo.InvariantCulture, $"{name} at ({position.X:0.00}|{position.Z:0.00})");
            if (Vector3.Distance(position, lastResort) < Rounding)
            {
                faults.Add($"{where} took its last resort");
            }

            // His body lies where it has slid out of the stone (issue #1530).
            if (GormCorpse.Covers(lies, facing, position, reach))
            {
                faults.Add($"{where} lies under his body");
            }

            if (MathF.Max(MathF.Abs(position.X - stairs.X), MathF.Abs(position.Z - stairs.Z)) < Stairs.Radius + halfWidth - Rounding)
            {
                faults.Add($"{where} reaches into the staircase's box");
            }

            if (!OnOpenFloor(level, cells, position, halfWidth, at.Y))
            {
                faults.Add($"{where} lies in stone");
            }
        }

        for (var first = 0; first < pieces.Length; first++)
        {
            for (var second = first + 1; second < pieces.Length; second++)
            {
                var between = Vector3.Distance(pieces[first].Position, pieces[second].Position);
                if (between < pieces[first].HalfWidth + pieces[second].HalfWidth)
                {
                    faults.Add(string.Create(
                        CultureInfo.InvariantCulture, $"{pieces[first].Name} and {pieces[second].Name} lie in each other ({between:0.00} m apart)"));
                }
            }
        }

        return faults;
    }

    // True if Gorm's standing body fits at this place: on the room's floor all round, clear of columns and portals.
    private static bool BodyFits(Level level, IReadOnlySet<(int X, int Z)> cells, Vector3 at, float floor)
    {
        for (var degrees = 0; degrees < 360; degrees += 15)
        {
            var turn = degrees * MathF.PI / 180f;
            var cell = Level.ToGrid(at.X + (MathF.Sin(turn) * BodySizes.Gorm.Radius), at.Z + (MathF.Cos(turn) * BodySizes.Gorm.Radius));
            if (!cells.Contains(cell) || level[cell.X, cell.Z].IsSolid || MathF.Abs(level[cell.X, cell.Z].FloorHeight - floor) > 0.01f)
            {
                return false;
            }
        }

        var flat = new Vector2(at.X, at.Z);
        return level.Columns.All(column => Vector2.Distance(column.Centre, flat) >= Column.Radius + BodySizes.Gorm.Radius)
            && !level.Portals.Any(portal => portal.Covers(flat, BodySizes.Gorm.Radius));
    }

    // True if the square of a piece lies on the room's open floor at Gorm's height, outside every column and portal.
    private static bool OnOpenFloor(Level level, IReadOnlySet<(int X, int Z)> cells, Vector3 at, float halfWidth, float floor)
    {
        foreach (var (dx, dz) in new[] { (-1f, -1f), (-1f, 1f), (1f, -1f), (1f, 1f) })
        {
            var cell = Level.ToGrid(at.X + (dx * halfWidth), at.Z + (dz * halfWidth));
            if (!cells.Contains(cell) || level[cell.X, cell.Z].IsSolid || MathF.Abs(level[cell.X, cell.Z].FloorHeight - floor) > 0.01f)
            {
                return false;
            }
        }

        var flat = new Vector2(at.X, at.Z);
        foreach (var column in level.Columns)
        {
            var nearest = Vector2.Clamp(column.Centre, flat - new Vector2(halfWidth), flat + new Vector2(halfWidth));
            if (Vector2.Distance(nearest, column.Centre) < Column.Radius)
            {
                return false;
            }
        }

        return !level.Portals.Any(portal => portal.Covers(flat, halfWidth));
    }
}
