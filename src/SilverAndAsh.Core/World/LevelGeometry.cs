using System.Numerics;

namespace SilverAndAsh.Core.World;

/// <summary>What kind of surface a face is - the renderer chooses its look from this.</summary>
public enum SurfaceKind
{
    /// <summary>Walkable ground, facing up.</summary>
    Floor,

    /// <summary>Top of a room, facing down.</summary>
    Ceiling,

    /// <summary>Vertical wall, facing into the room.</summary>
    Wall,
}

/// <summary>
/// One flat four-cornered face of the level. Corners A, B, C, D run counter-clockwise when looked at
/// from the side the <see cref="Normal"/> points to - that is the visible side (see "backface culling").
/// </summary>
public readonly record struct Face(Vector3 A, Vector3 B, Vector3 C, Vector3 D, Vector3 Normal, SurfaceKind Kind);

/// <summary>
/// Turns a <see cref="Level"/> into the faces that can actually be seen: floor and ceiling of every walkable
/// cell, a wall face wherever a walkable cell borders a solid one, and the vertical pieces between walkable
/// cells of different heights (step edges, pit walls). Faces between two solid cells are never visible and are
/// left out. So is the ceiling over the place of a staircase that rises through it (<see cref="Level.StairsPlace"/>, issue
/// #1813): the vault and the ring of masonry among the fittings of the room close it. Built once when a level is loaded, not every frame.
/// </summary>
public static class LevelGeometry
{
    private static readonly (int Dx, int Dz, Vector3 Normal)[] Directions =
    [
        // Neighbour offset, and the normal of the wall face: it points from the wall back INTO the walkable cell.
        (-1, 0, Vector3.UnitX),
        (1, 0, -Vector3.UnitX),
        (0, -1, Vector3.UnitZ),
        (0, 1, -Vector3.UnitZ),
    ];

    /// <summary>All visible faces of <paramref name="level"/>.</summary>
    public static IReadOnlyList<Face> Build(Level level)
    {
        ArgumentNullException.ThrowIfNull(level);
        var faces = new List<Face>();
        var open = level.StairsPlace is { } stairs ? Gameplay.Stairs.CellsAt(stairs) : [];
        var cutouts = level.WallCutouts.ToDictionary(cutout => (cutout.X, cutout.Z, cutout.Behind.Dx, cutout.Behind.Dz));

        for (var z = 0; z < level.Depth; z++)
        {
            for (var x = 0; x < level.Width; x++)
            {
                var cell = level[x, z];
                if (cell.IsSolid)
                {
                    continue;
                }

                AddFloor(faces, x, z, cell);
                if (!open.Contains((x, z)))
                {
                    AddCeiling(faces, x, z, cell);
                }

                foreach (var (dx, dz, normal) in Directions)
                {
                    var neighbour = level[x + dx, z + dz];
                    if (neighbour.IsSolid)
                    {
                        if (cutouts.TryGetValue((x, z, dx, dz), out var cutout) && Fits(cutout, cell))
                        {
                            AddWallAround(faces, cutout, normal, cell);
                        }
                        else
                        {
                            faces.Add(WallFace(x, z, dx, dz, normal, cell.FloorHeight, cell.CeilingHeight));
                        }

                        continue;
                    }

                    // Two walkable cells with different heights: the vertical piece in between is seen from the
                    // LOWER floor (a step edge or a pit wall) ...
                    if (neighbour.FloorHeight > cell.FloorHeight)
                    {
                        faces.Add(WallFace(x, z, dx, dz, normal, cell.FloorHeight, neighbour.FloorHeight));
                    }

                    // ... and from the HIGHER ceiling (the edge where a ceiling drops down).
                    if (neighbour.CeilingHeight < cell.CeilingHeight)
                    {
                        faces.Add(WallFace(x, z, dx, dz, normal, neighbour.CeilingHeight, cell.CeilingHeight));
                    }
                }
            }
        }

        return faces;
    }

    /// <summary>
    /// The walkable cell <paramref name="face"/> belongs to: the cell under a floor or ceiling, the cell in front of a
    /// wall (on the side its normal points to). That cell's room decides the face's texture (issue #244).
    /// </summary>
    public static (int X, int Z) CellOf(Face face)
    {
        var middle = (face.A + face.B + face.C + face.D) / 4f;

        // A wall's middle lies on the border between two cells: half a cell along the normal is the middle of its cell.
        if (face.Kind == SurfaceKind.Wall)
        {
            middle += face.Normal * (Level.CellSize / 2f);
        }

        return ((int)MathF.Floor(middle.X / Level.CellSize), (int)MathF.Floor(middle.Z / Level.CellSize));
    }

    private static void AddFloor(List<Face> faces, int x, int z, Cell cell)
    {
        var (x0, x1, z0, z1) = Edges(x, z);
        var floor = cell.FloorHeight;
        faces.Add(new Face(
            new Vector3(x0, floor, z0), new Vector3(x0, floor, z1), new Vector3(x1, floor, z1), new Vector3(x1, floor, z0),
            Vector3.UnitY, SurfaceKind.Floor));
    }

    // The same four corners as the floor in the opposite order: it is seen from below.
    private static void AddCeiling(List<Face> faces, int x, int z, Cell cell)
    {
        var (x0, x1, z0, z1) = Edges(x, z);
        var ceiling = cell.CeilingHeight;
        faces.Add(new Face(
            new Vector3(x1, ceiling, z0), new Vector3(x1, ceiling, z1), new Vector3(x0, ceiling, z1), new Vector3(x0, ceiling, z0),
            -Vector3.UnitY, SurfaceKind.Ceiling));
    }

    private static (float X0, float X1, float Z0, float Z1) Edges(int x, int z) =>
        (x * Level.CellSize, (x * Level.CellSize) + Level.CellSize, z * Level.CellSize, (z * Level.CellSize) + Level.CellSize);

    // A hole still fits under the cell's ceiling: a later copy of the level may have lowered the ceiling or raised the
    // floor (Level.WithCells). If not, the wall face is drawn whole, as for a hole whose wall is gone.
    private static bool Fits(WallCutout cutout, Cell cell) => cutout.Top <= cell.CeilingHeight - cell.FloorHeight;

    /// <summary>
    /// The wall face of a cell with a hole (issue #553): up to four pieces around it - left and right of it at full
    /// height, under and over it across its width. Pieces without area are left out.
    /// </summary>
    private static void AddWallAround(List<Face> faces, WallCutout cutout, Vector3 normal, Cell cell)
    {
        var (x, z, (dx, dz)) = (cutout.X, cutout.Z, cutout.Behind);
        var (floor, ceiling) = (cell.FloorHeight, cell.CeilingHeight);
        (float From, float To, float Bottom, float Top)[] pieces =
        [
            (0f, cutout.From, floor, ceiling),
            (cutout.To, Level.CellSize, floor, ceiling),
            (cutout.From, cutout.To, floor, floor + cutout.Bottom),
            (cutout.From, cutout.To, floor + cutout.Top, ceiling),
        ];

        foreach (var (from, to, bottom, top) in pieces)
        {
            if (to > from && top > bottom)
            {
                faces.Add(WallFace(x, z, dx, dz, normal, bottom, top, from, to));
            }
        }
    }

    /// <summary>
    /// The wall face on the border between walkable cell (x, z) and its solid neighbour (x+dx, z+dz), or the part of it
    /// from <paramref name="from"/> to <paramref name="to"/> metres along the border (from the corner with the smaller
    /// x or z; without them the whole border).
    /// </summary>
    private static Face WallFace(
        int x, int z, int dx, int dz, Vector3 normal, float bottom, float top, float from = 0f, float to = Level.CellSize)
    {
        // The two ends of the shared border line, on the ground plane.
        Vector2 start, end;
        var size = Level.CellSize;
        var x0 = x * size;
        var z0 = z * size;

        if (dx != 0)
        {
            var borderX = dx < 0 ? x0 : x0 + size;
            start = new Vector2(borderX, z0 + from);
            end = new Vector2(borderX, z0 + to);
        }
        else
        {
            var borderZ = dz < 0 ? z0 : z0 + size;
            start = new Vector2(x0 + from, borderZ);
            end = new Vector2(x0 + to, borderZ);
        }

        // Order the corners counter-clockwise as seen from the room (the side the normal points to).
        var a = new Vector3(start.X, bottom, start.Y);
        var b = new Vector3(end.X, bottom, end.Y);
        var c = new Vector3(end.X, top, end.Y);
        var d = new Vector3(start.X, top, start.Y);

        var faceNormal = Vector3.Cross(b - a, c - a);
        return Vector3.Dot(faceNormal, normal) > 0f
            ? new Face(a, b, c, d, normal, SurfaceKind.Wall)
            : new Face(b, a, d, c, normal, SurfaceKind.Wall);
    }
}
