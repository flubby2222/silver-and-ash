namespace SilverAndAsh.Core.World;

/// <summary>
/// Which wall piece stands where in a generated level (issue #1543), rolled from the level's seed on its own stream - the
/// same seed gives the same pieces, and nothing else of the run moves. Sparse: a room gets at most one piece per
/// <see cref="FieldsPerPiece"/> wall fields, none twice, with at least one plain field between two. Never beside a door,
/// behind a teleporter, the well, a chest, stairs or a flame, at a corner that sticks out, or back to back with
/// another hole in the same block of wall. Behind a prop (issue #1443) only a piece above it: rubble and tombs that reach
/// the floor stand out into the room, right where the prop leans on the wall. A room with
/// fixed fittings (issue #1585) has the pieces of its plan instead.
/// </summary>
public static class WallTilePlacement
{
    /// <summary>One piece for this many wall fields of a room, at least one and at most <see cref="MostPerRoom"/>.</summary>
    public const int FieldsPerPiece = 5;

    /// <summary>The most pieces one room gets.</summary>
    public const int MostPerRoom = 5;

    /// <summary>Cells between two pieces, counted the longer way (x or z): 2 leaves at least one plain field.</summary>
    public const int Spacing = 2;

    /// <summary>A flame closer than this to a wall field keeps it plain, in metres on the ground plane.</summary>
    public const float LightRoom = 1f;

    // From this height above the floor on a piece is clear of the props below it: none is taller than 1.2 m.
    private const float AboveProps = 2f;

    private static readonly RoomSide[] Sides = [RoomSide.North, RoomSide.South, RoomSide.West, RoomSide.East];

    /// <summary>The pieces of <paramref name="generated"/>.</summary>
    public static IReadOnlyList<WallTile> Place(GeneratedLevel generated)
    {
        ArgumentNullException.ThrowIfNull(generated);
        var level = generated.Fittings.LeftOutOf(generated.Level);
        var random = SeedStreams.Start(SeedStream.WallTiles, generated.Seed);
        var blocked = BlockedCells(generated);
        var tiles = new List<WallTile>();
        var usedBlocks = level.WallCutouts.Select(cutout => Behind(cutout.X, cutout.Z, cutout.Side)).ToHashSet();

        foreach (var room in generated.Rooms)
        {
            var floor = room.FloorCells.ToHashSet();
            var fields = WallFields(level, room);
            var allowance = Math.Clamp(fields.Count / FieldsPerPiece, 1, MostPerRoom);
            Shuffle(fields, random);
            var kinds = new HashSet<WallTileKind>();
            foreach (var (x, z, side) in fields)
            {
                if (kinds.Count >= allowance)
                {
                    break;
                }

                if (blocked.Contains((x, z))
                    || usedBlocks.Contains(Behind(x, z, side))
                    || !IsPlain(level, x, z, side)
                    || tiles.Any(tile => Math.Max(Math.Abs(tile.X - x), Math.Abs(tile.Z - z)) < Spacing))
                {
                    continue;
                }

                var fitting = WallTileShape.All
                    .Where(shape => shape.Rolled
                        && !kinds.Contains(shape.Kind)
                        && shape.FitsHeight(level[x, z].CeilingHeight - level[x, z].FloorHeight)
                        && (shape.Bottom >= AboveProps || !room.HasPropPlace((x, z)))
                        && (!shape.MiddleOfWall || GoesOn(level, floor, x, z, side)))
                    .ToList();
                if (fitting.Count == 0)
                {
                    continue;
                }

                var shape = fitting[random.Next(fitting.Count)];
                kinds.Add(shape.Kind);
                usedBlocks.Add(Behind(x, z, side));
                tiles.Add(new WallTile(x, z, side, shape.Kind));
            }
        }

        // Rolled for every room, or the pieces of the rooms after it would change; shown only where no fixed ones stand.
        var fitted = generated.Rooms.Where(room => room.Fittings is not null).SelectMany(room => room.FloorCells).ToHashSet();
        return [.. tiles.Where(tile => !fitted.Contains((tile.X, tile.Z))), .. generated.Fittings.Tiles];
    }

    /// <summary>The solid cell behind the <paramref name="side"/> wall of (<paramref name="x"/>, <paramref name="z"/>).</summary>
    public static (int X, int Z) Behind(int x, int z, RoomSide side) => side switch
    {
        RoomSide.North => (x, z - 1),
        RoomSide.South => (x, z + 1),
        RoomSide.West => (x - 1, z),
        RoomSide.East => (x + 1, z),
        _ => throw new ArgumentOutOfRangeException(nameof(side), side, null),
    };

    // The cells to both sides of (x, z) seen from the wall.
    private static ((int X, int Z) Left, (int X, int Z) Right) Beside(int x, int z, RoomSide side) =>
        side is RoomSide.North or RoomSide.South ? ((x - 1, z), (x + 1, z)) : ((x, z - 1), (x, z + 1));

    // Every wall field of a room in a fixed order.
    private static List<(int X, int Z, RoomSide Side)> WallFields(Level level, PlacedRoom room)
    {
        var fields = new List<(int X, int Z, RoomSide Side)>();
        foreach (var (x, z) in room.FloorCells.OrderBy(cell => cell.Z).ThenBy(cell => cell.X))
        {
            foreach (var side in Sides)
            {
                var (bx, bz) = Behind(x, z, side);
                if (level[bx, bz].IsSolid)
                {
                    fields.Add((x, z, side));
                }
            }
        }

        return fields;
    }

    // A field a piece can be built into: the floor on a whole metre (the pieces carry the wall's texture from the floor up,
    // one tile per metre), no corner sticking out beside it (the piece's flanks would fight with the other wall), no flame.
    private static bool IsPlain(Level level, int x, int z, RoomSide side)
    {
        var height = level[x, z].FloorHeight;
        if (MathF.Abs(height - MathF.Round(height)) > 0.001f)
        {
            return false;
        }

        var (left, right) = Beside(x, z, side);
        var leftBehind = Behind(left.X, left.Z, side);
        var rightBehind = Behind(right.X, right.Z, side);
        if (!level[leftBehind.X, leftBehind.Z].IsSolid || !level[rightBehind.X, rightBehind.Z].IsSolid)
        {
            return false;
        }

        var centre = level.CellCenter(x, z);
        var (bx, bz) = Behind(x, z, side);
        var faceX = centre.X + ((bx - x) * Level.CellSize / 2f);
        var faceZ = centre.Z + ((bz - z) * Level.CellSize / 2f);
        var along = side is RoomSide.North or RoomSide.South;
        foreach (var light in level.Lights())
        {
            var dx = light.Position.X - faceX;
            var dz = light.Position.Z - faceZ;
            var beyond = MathF.Max(MathF.Abs(along ? dx : dz) - (Level.CellSize / 2f), 0f);
            var off = along ? dz : dx;
            if ((beyond * beyond) + (off * off) < LightRoom * LightRoom)
            {
                return false;
            }
        }

        return true;
    }

    // The wall goes on to both sides within the room.
    private static bool GoesOn(Level level, HashSet<(int X, int Z)> floor, int x, int z, RoomSide side)
    {
        var (left, right) = Beside(x, z, side);
        return floor.Contains(left) && floor.Contains(right);
    }

    // Cells whose walls stay plain: doors and their neighbours, and everything that stands in front of a wall.
    private static HashSet<(int X, int Z)> BlockedCells(GeneratedLevel generated)
    {
        var blocked = new HashSet<(int X, int Z)>();
        foreach (var (x, z) in generated.Doors.SelectMany(door => door.Cells))
        {
            blocked.UnionWith([(x, z), (x - 1, z), (x + 1, z), (x, z - 1), (x, z + 1)]);
        }

        blocked.UnionWith((generated.Chests ?? []).Select(chest => (chest.X, chest.Z)));
        blocked.UnionWith((generated.Teleporters ?? []).Select(teleporter => (teleporter.X, teleporter.Z)));
        blocked.UnionWith(generated.Level.Stairs.SelectMany(stairs => Gameplay.Stairs.CellsAt(stairs.Centre)));
        if (generated.Well is { } well)
        {
            blocked.Add((well.X, well.Z));
        }

        return blocked;
    }

    private static void Shuffle<T>(List<T> items, Random random)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
