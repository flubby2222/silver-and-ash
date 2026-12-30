using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.World;

/// <summary>
/// The free-standing columns of the boss room (issue #597, six since issue #1285): the cover a player finds from
/// Gorm's chain swing and shock wave until three blows break it (issue #590). They stand on a grid round the room's
/// middle - <see cref="ColumnsBalance.BossRoomPerSide"/> across the room, <see cref="ColumnsBalance.BossRoomRows"/> rows
/// along the way from its door to Gorm - <see cref="ColumnsBalance.BossRoomSpacing"/> apart across and
/// <see cref="ColumnsBalance.BossRoomRowSpacing"/> apart along, each moved onto the nearest corner of four cells, so no
/// figure that starts in a cell's middle starts inside one. The way itself (door, Gorm, staircase) lies between the
/// two files and stays free whichever way the room is turned. A grid point where <see cref="ColumnPlacement"/> forbids a
/// column, or too near Gorm's place or the cells the staircase rises in after his death, stays empty. Nothing is
/// rolled: the same room always gets the same columns. Other kinds of room get none here - their pieces are issue
/// #284's rules.
/// </summary>
public static class BossRoomColumns
{
    /// <summary>A copy of <paramref name="generated"/> with columns in its boss room (none if it has no boss room).</summary>
    public static GeneratedLevel Place(GeneratedLevel generated, ColumnsBalance balance)
    {
        ArgumentNullException.ThrowIfNull(generated);
        ArgumentNullException.ThrowIfNull(balance);
        if (generated.Rooms.FirstOrDefault(room => room.Kind == RoomKind.Boss) is not { } boss)
        {
            return generated;
        }

        var doorCells = generated.Doors.SelectMany(door => door.Cells).ToList();
        var floor = boss.FloorCells.ToHashSet();
        var keptClear = KeptClear(boss);
        var required = ColumnPlacement.RequiredGap(balance);
        var level = generated.Level;
        foreach (var column in Grid(boss, balance))
        {
            if (floor.Contains(Level.ToGrid(column.X, column.Z))
                && ColumnPlacement.Check(level, column, doorCells, balance) == ColumnFit.Fits
                && keptClear.All(cell => ColumnPlacement.GapToCell(column, cell) >= required))
            {
                level = level.WithColumns([.. level.Columns, column]);
            }
        }

        return generated with { Level = level };
    }

    /// <summary>
    /// The grid points of <paramref name="room"/>, row by row (a row is a line across the way from the door to Gorm):
    /// round the mean of its floor cells' middles, each on the nearest corner of four cells - whether a column may stand
    /// there is not checked.
    /// </summary>
    public static IEnumerable<Column> Grid(PlacedRoom room, ColumnsBalance balance)
    {
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(balance);
        var middle = new Vector2(
            room.FloorCells.Average(cell => (cell.X + 0.5f) * Level.CellSize),
            room.FloorCells.Average(cell => (cell.Z + 0.5f) * Level.CellSize));
        var wayAlongX = WayRunsAlongX(room);
        for (var row = 0; row < balance.BossRoomRows; row++)
        {
            for (var place = 0; place < balance.BossRoomPerSide; place++)
            {
                var across = (place - ((balance.BossRoomPerSide - 1) / 2f)) * balance.BossRoomSpacing;
                var along = (row - ((balance.BossRoomRows - 1) / 2f)) * balance.BossRoomRowSpacing;
                var offset = wayAlongX ? new Vector2(along, across) : new Vector2(across, along);
                yield return new Column(OnCorner(middle.X + offset.X), OnCorner(middle.Y + offset.Y));
            }
        }
    }

    /// <summary>
    /// The cells of <paramref name="room"/> no column may come near (closer than <see cref="ColumnPlacement.RequiredGap"/>):
    /// Gorm's place (as <see cref="EnemyPlacement"/> puts him) and the cells the staircase rises in
    /// (<see cref="Stairs.PlaceIn"/>).
    /// </summary>
    public static IReadOnlyList<(int X, int Z)> KeptClear(PlacedRoom room)
    {
        ArgumentNullException.ThrowIfNull(room);
        var gorm = room.BossSlots is { Count: > 0 } slots ? slots[0] : PlacementMath.MiddleCell(room.FloorCells);
        // The fittings are put into the level only after the columns, so the room is asked for the place, not the level.
        return room.Fittings?.Moved(FittingMove.By(room.X, room.Z)).Stairs is { } place
            ? [gorm, .. Stairs.CellsAt(place)]
            : [gorm, Stairs.CellIn(room.FloorCells)];
    }

    // Whether the way from the door to Gorm's place runs east-west: the room's middle lies further from his cell in x than
    // in z. The templates are turned and mirrored when laid, so the way may run either way; a tie (or no slot) is north-south.
    private static bool WayRunsAlongX(PlacedRoom room)
    {
        var (gormX, gormZ) = room.BossSlots is { Count: > 0 } slots ? slots[0] : PlacementMath.MiddleCell(room.FloorCells);
        var middleX = room.FloorCells.Average(cell => cell.X);
        var middleZ = room.FloorCells.Average(cell => cell.Z);
        return MathF.Abs(gormX - (float)middleX) > MathF.Abs(gormZ - (float)middleZ);
    }

    // The nearest multiple of the cell size: a corner shared by four cells.
    private static float OnCorner(float metres) => MathF.Round(metres / Level.CellSize, MidpointRounding.AwayFromZero) * Level.CellSize;
}
