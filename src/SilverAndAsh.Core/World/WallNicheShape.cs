using System.Numerics;

namespace SilverAndAsh.Core.World;

/// <summary>The two sizes of wall niche (issue #538): one per ceiling height of the game.</summary>
public enum WallNicheSize
{
    /// <summary>A flat niche for a corridor (3.5 m clear height), standing out 0.125 m.</summary>
    Corridor,

    /// <summary>A deeper niche for a room (6 m clear height), standing out 0.25 m.</summary>
    Room,
}

/// <summary>How a wall niche is built (issue #553): set flat on the wall, or with a real pocket set into it.</summary>
public enum WallNicheForm
{
    /// <summary>The flat niche of issue #538: frame and dark plate in front of the wall, one model per size.</summary>
    Flat,

    /// <summary>A pocket 0.3 m deep in a piece of wall that takes the place of the cell's wall face up to 3 m.</summary>
    Deep,

    /// <summary>The deep niche with a stone shelf across its pocket.</summary>
    DeepWithShelf,
}

/// <summary>What stands in the pocket of a deep wall niche (issue #553): nothing, or one of the fillings the human took.</summary>
public enum WallNicheFilling
{
    /// <summary>An empty pocket.</summary>
    None,

    /// <summary>Seven green bottles lying in a stack of 3-2-2, necks with corks to the front, pushed into the left corner.</summary>
    Bottles,

    /// <summary>Five burnt-down candles with lumps of wax, not lit (the light comes later).</summary>
    Candles,

    /// <summary>Three skulls, one on top of the other two.</summary>
    Skulls,
}

/// <summary>
/// The measures of a wall niche (issues #538 and #553) and where one may stand, for the rules and the picture alike. Its
/// models, parts and fillings are the picture's business.
/// </summary>
public static class WallNicheShape
{
    /// <summary>The width of the frame and the sill, in metres.</summary>
    public const float Width = 1.5f;

    /// <summary>The height of the frame's apex above the floor, in metres.</summary>
    public const float Height = 2.2655f;

    /// <summary>How far the pocket of a deep niche reaches into the wall, in metres (the human's verdict on issue #553).</summary>
    public const float PocketDepth = 0.3f;

    /// <summary>The height of a deep niche's piece of wall - and of the hole it leaves in the wall face - in metres.</summary>
    public const float DeepHeight = 3f;

    /// <summary>How far apart two heights may lie and still count as the same, in metres.</summary>
    public const float HeightTolerance = 1e-3f;

    // Clear height -> size. A new size is one more line here.
    private static readonly (float ClearHeight, WallNicheSize Size)[] Sizes =
    [
        (Cell.DefaultCeilingHeight, WallNicheSize.Corridor),
        (RoomTemplate.RoomCeilingHeight, WallNicheSize.Room),
    ];

    // Form -> how deep it reaches into the wall, its width and height along the wall, and what its pocket takes. A form with
    // depth leaves a hole of its width and height in the wall face; only one with a shelf has something for candles and
    // skulls to stand on. A new form is one more line here.
    private static readonly (WallNicheForm Form, float Depth, float Width, float Height, WallNicheFilling[] Fillings)[] Forms =
    [
        (WallNicheForm.Flat, 0f, Width, Height, [WallNicheFilling.None]),
        (WallNicheForm.Deep, PocketDepth, Level.CellSize, DeepHeight, [WallNicheFilling.None, WallNicheFilling.Bottles]),
        (WallNicheForm.DeepWithShelf, PocketDepth, Level.CellSize, DeepHeight, Enum.GetValues<WallNicheFilling>()),
    ];

    /// <summary>How far a niche of <paramref name="form"/> reaches into the wall, in metres: 0 for a flat niche.</summary>
    public static float SetIn(WallNicheForm form) => ShapeOf(form).Depth;

    /// <summary>The width along the wall and the height above the floor a niche of <paramref name="form"/> takes, in metres.</summary>
    public static (float Width, float Height) Extent(WallNicheForm form)
    {
        var shape = ShapeOf(form);
        return (shape.Width, shape.Height);
    }

    /// <summary>
    /// True if a niche of <paramref name="form"/> takes <paramref name="filling"/>: a flat niche has no pocket, and only
    /// one with a shelf has something for candles and skulls to stand on.
    /// </summary>
    public static bool Fits(WallNicheForm form, WallNicheFilling filling) => ShapeOf(form).Fillings.Contains(filling);

    /// <summary>
    /// The hole a niche of <paramref name="form"/> against the <paramref name="wall"/> side of the cell (<paramref name="x"/>,
    /// <paramref name="z"/>) leaves in the wall face (<see cref="Level.WithWallCutouts"/>), or null if it leaves none - a
    /// flat niche stands in front of the wall. A deep niche takes the whole width of the cell's wall from the floor up.
    /// Its model lays the joints of the wall texture as for a floor at 0 m and a niche in the middle of a cell's wall
    /// (a whole metre, see tools/models/wall_niche_deep.py): on a raised floor its joints would slip against the wall's.
    /// </summary>
    public static WallCutout? Cutout(WallNicheForm form, int x, int z, RoomSide wall)
    {
        var entry = ShapeOf(form);
        if (entry.Depth <= 0f)
        {
            return null;
        }

        var from = (Level.CellSize - entry.Width) / 2f;
        return new WallCutout(x, z, wall, from, from + entry.Width, 0f, entry.Height);
    }

    /// <summary>
    /// The size of niche for a cell of <paramref name="clearHeight"/> metres between floor and ceiling, or null if none
    /// is built for it - then no niche stands there.
    /// </summary>
    public static WallNicheSize? SizeFor(float clearHeight)
    {
        foreach (var (height, size) in Sizes)
        {
            if (MathF.Abs(height - clearHeight) <= HeightTolerance)
            {
                return size;
            }
        }

        return null;
    }

    /// <summary>
    /// Where a niche stands against the <paramref name="wall"/> side of the cell (<paramref name="x"/>,
    /// <paramref name="z"/>) of <paramref name="level"/>, and which size it takes: on the cell's floor in the middle of
    /// that wall, looking into the cell.
    /// <para>
    /// A niche may stand there only if the cell is open floor with a clear height (ceiling minus floor) a niche is built
    /// for, the cell behind that side is wall, and the cells on both sides along the wall are open floor at the same
    /// height with wall behind them too - the frame reaches into them, so it must not hang into a corner, an opening or a
    /// door, nor stand over a step. Wall pillars are no cells; keeping niches away from them is up to the layout.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentException">If no niche may stand there.</exception>
    public static (Vector3 Position, Vector3 Facing, WallNicheSize Size) Place(Level level, int x, int z, RoomSide wall)
    {
        ArgumentNullException.ThrowIfNull(level);
        var (facing, along) = Axes(wall);
        var cell = level[x, z];
        if (cell.IsSolid)
        {
            throw new ArgumentException($"Cell ({x}, {z}) is no open floor.", nameof(level));
        }

        var size = SizeFor(cell.CeilingHeight - cell.FloorHeight)
            ?? throw new ArgumentException($"Cell ({x}, {z}) has a clear height no niche is built for.", nameof(level));
        if (!WallBehind(level, x, z, facing))
        {
            throw new ArgumentException($"Cell ({x}, {z}) has no wall on its {wall} side.", nameof(level));
        }

        foreach (var side in (ReadOnlySpan<int>)[-1, 1])
        {
            var (nx, nz) = (x + (side * (int)along.X), z + (side * (int)along.Z));
            var next = level[nx, nz];
            if (next.IsSolid || MathF.Abs(next.FloorHeight - cell.FloorHeight) > HeightTolerance
                || !WallBehind(level, nx, nz, facing))
            {
                throw new ArgumentException(
                    $"The niche at cell ({x}, {z}) would reach into cell ({nx}, {nz}), which has no plain wall on its {wall} side.",
                    nameof(level));
            }
        }

        return (level.CellCenter(x, z) - (facing * (Level.CellSize / 2f)), facing, size);
    }

    // The direction the niche looks (away from the wall into the cell) and the direction along the wall.
    private static (Vector3 Facing, Vector3 Along) Axes(RoomSide wall) => wall switch
    {
        RoomSide.North => (Vector3.UnitZ, Vector3.UnitX),
        RoomSide.South => (-Vector3.UnitZ, Vector3.UnitX),
        RoomSide.West => (Vector3.UnitX, Vector3.UnitZ),
        RoomSide.East => (-Vector3.UnitX, Vector3.UnitZ),
        _ => throw new ArgumentOutOfRangeException(nameof(wall), wall, null),
    };

    private static bool WallBehind(Level level, int x, int z, Vector3 facing) =>
        level[x - (int)facing.X, z - (int)facing.Z].IsSolid;

    /// <summary>The side of its cell whose wall a niche looking along <paramref name="facing"/> stands against.</summary>
    public static RoomSide SideOf(Vector3 facing)
    {
        foreach (var side in (ReadOnlySpan<RoomSide>)[RoomSide.North, RoomSide.South, RoomSide.West, RoomSide.East])
        {
            if (Vector3.Distance(Axes(side).Facing, facing) < HeightTolerance)
            {
                return side;
            }
        }

        throw new ArgumentException($"A niche looks along one of the four sides, not along {facing}.", nameof(facing));
    }

    private static (WallNicheForm Form, float Depth, float Width, float Height, WallNicheFilling[] Fillings) ShapeOf(WallNicheForm form)
    {
        foreach (var shape in Forms)
        {
            if (shape.Form == form)
            {
                return shape;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(form), form, null);
    }
}
