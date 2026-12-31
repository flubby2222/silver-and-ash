using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>One raster pixel of the player's arrow: gold, or of the dark outline around it.</summary>
public readonly record struct MinimapArrowPixel(int X, int Y, bool Gold);

/// <summary>
/// Paints the map of the minimap (issue #1463) into raster pixels, RGBA row by row: every pixel asks which cell lies
/// under its middle. Walls are drawn one and a half raster pixels wide, so they stay unbroken at every angle. Outside
/// the octagon the pixels stay clear; the frame of the HUD lies over the edge.
/// </summary>
public static class MinimapRaster
{
    /// <summary>The dark ground of the map where nothing is known, a little see-through like the HUD's frames.</summary>
    public static readonly (byte R, byte G, byte B, byte A) Ground = (20, 14, 24, 219);

    /// <summary>The player's arrow, gold as on the big map.</summary>
    public static readonly HudColor PlayerColour = new(230, 190, 90);

    // Width of the wall lines in raster pixels: at least the square root of two, so no diagonal line breaks apart.
    private const float WallWidth = 1.5f;

    // A door's square is at least this many canvas pixels wide, as far as its cell is (issue #1806): at a small scale it
    // fills the cell instead of shrinking to a dot.
    private const float SmallestDoorSquare = 4f;

    // Length of the arrow on the canvas.
    private const float ArrowLength = 9f;

    private static readonly HudColor Outline = new(10, 8, 12);
    private static readonly HudColor LockGold = new(240, 200, 80);
    private static readonly HudColor LockDark = new(60, 44, 16);

    // Fill and wall of each floor, from the rows of the main palette (assets/palette/hauptpalette.json).
    private static readonly IReadOnlyDictionary<MinimapFloor, (HudColor Fill, HudColor Wall)> Floors =
        new Dictionary<MinimapFloor, (HudColor, HudColor)>
        {
            [MinimapFloor.Floor] = (new(79, 67, 73), new(132, 113, 121)),
            [MinimapFloor.Cleared] = (new(105, 91, 97), new(151, 127, 137)),
            [MinimapFloor.Corridor] = (new(61, 52, 56), new(105, 91, 97)),
            [MinimapFloor.Start] = (new(72, 89, 67), new(140, 148, 115)),
            [MinimapFloor.Boss] = (new(64, 17, 28), new(150, 20, 30)),
            [MinimapFloor.Treasure] = (new(111, 70, 31), new(188, 135, 45)),
            [MinimapFloor.Secret] = (new(58, 30, 88), new(112, 62, 156)),
        };

    // The signs, one letter per pixel; '.' is nothing. Every sign gets a dark outline of one of its pixels around it.
    private static readonly IReadOnlyDictionary<MinimapSign, string[]> Patterns = new Dictionary<MinimapSign, string[]>
    {
        [MinimapSign.Padlock] = ["..ggg..", ".g...g.", ".g...g.", "ggggggg", "gggdggg", "gggdggg", "ggggggg"],
        [MinimapSign.Skull] = [".bbbbb.", "bbbbbbb", "bddbddb", "bddbddb", "bbbdbbb", ".bbbbb.", ".bdbdb."],
        [MinimapSign.IronPlate] = ["ttttttt", "tititit", "ttttttt", "ttttttt", "ttttttt", "tititit", "ttttttt"],
        [MinimapSign.Teleporter] = ["...p...", "..ppp..", ".ppppp.", "ppppppp", ".ppppp.", "..ppp..", "...p..."],
        [MinimapSign.SealedTeleporter] = ["...s...", "..sss..", ".sssss.", "ddddddd", ".sssss.", "..sss..", "...s..."],
        [MinimapSign.Chest] = ["ccccccc", "ccccccc", "kkkkkkk", "ccccccc", "ccccccc"],
        [MinimapSign.LockedChest] = ["ccgggcc", "ccgcgcc", "kgggggk", "ccgdgcc", "ccgggcc"],
        [MinimapSign.Vial] = ["..v..", ".vvv.", "vvvvv", "vvvvv", ".vvv."],
    };

    /// <summary>
    /// Paints the map of <paramref name="data"/> in <paramref name="place"/> into <paramref name="rgba"/>
    /// (<see cref="MinimapPlace.Raster"/> squared, four bytes each): floors and doors, the signs and the player's arrow.
    /// </summary>
    public static void Paint(MinimapData data, MinimapPlace place, bool rotating, Span<byte> rgba)
    {
        ArgumentNullException.ThrowIfNull(data);
        var arrow = new List<MinimapArrowPixel>();
        ArrowPixels(Arrow(data, place, MinimapProjection.Of(data, place, rotating)), arrow);
        Paint(data, place, rotating, rgba, arrow);
    }

    // The same with the pixels of the arrow already at hand (MinimapPicture).
    internal static void Paint(
        MinimapData data, MinimapPlace place, bool rotating, Span<byte> rgba, List<MinimapArrowPixel> arrow)
    {
        var size = place.Raster;
        if (rgba.Length != size * size * 4)
        {
            throw new ArgumentException($"The map of {size} x {size} pixels takes {size * size * 4} bytes.", nameof(rgba));
        }

        var canvas = new Canvas(rgba, place);
        var projection = MinimapProjection.Of(data, place, rotating);
        PaintCells(data, projection, canvas);
        foreach (var sign in MinimapSigns.Of(data, place, projection))
        {
            Stamp(canvas, sign, MinimapSigns.PixelSize(place));
        }

        foreach (var pixel in arrow)
        {
            canvas.Fill(pixel.X, pixel.Y, 1, pixel.Gold ? PlayerColour : Outline);
        }
    }

    /// <summary>
    /// The player's arrow in raster pixels: tip, left corner, notch and right corner - notched at the back, so the tip is
    /// clear even at an angle. On a turning map it stands in the very middle and points straight up, whatever the player
    /// does (issue #1756): else the whole pixels the map moves by would shake it on every turn.
    /// </summary>
    public static (Vector2 Tip, Vector2 Left, Vector2 Notch, Vector2 Right) Arrow(
        MinimapData data, MinimapPlace place, MinimapProjection projection)
    {
        ArgumentNullException.ThrowIfNull(data);
        var centre = projection.PlayerOnMap(data.Player);
        var (sin, cos) = MathF.SinCos(data.YawRadians);
        var forward = projection.Rotating ? -Vector2.UnitY : projection.Axes.ToMap(new Vector2(sin, cos));
        var side = new Vector2(-forward.Y, forward.X);
        var length = ArrowLength * place.PixelsPerCanvas;
        var back = centre - (forward * length * 0.65f);
        return (centre + (forward * length * 0.85f), back - (side * length * 0.62f), centre - (forward * length * 0.2f), back + (side * length * 0.62f));
    }

    private static void PaintCells(MinimapData data, MinimapProjection projection, Canvas canvas)
    {
        var size = canvas.Size;
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                if (canvas.IsInHole(x, y))
                {
                    var point = projection.ToLevelPixels(new Vector2(x + 0.5f, y + 0.5f));
                    PaintCell(data, point, projection.PixelsPerCell, canvas, x, y);
                }
                else
                {
                    canvas.Set(x, y, default, 0);
                }
            }
        }
    }

    // What lies at `point`, in raster pixels of the level; `cell` is the width of one cell in them. All edges are compared
    // in pixels, not in cells: the numbers of a pixel of the level do not change while the map moves (MinimapProjection).
    private static void PaintCell(MinimapData data, Vector2 point, float cell, Canvas canvas, int x, int y)
    {
        var (column, row) = ((int)MathF.Floor(point.X / cell), (int)MathF.Floor(point.Y / cell));
        var code = data.CodeAt(column, row);
        var (u, v) = (point.X - (column * cell), point.Y - (row * cell));
        if (code >= MinimapData.FirstDoorCode)
        {
            var inset = MathF.Min(MapDoorSigns.SquareInset * cell, (cell - canvas.SmallestDoor) / 2f);
            if (u >= inset && u < cell - inset && v >= inset && v < cell - inset)
            {
                canvas.Set(x, y, data.Doors[code - MinimapData.FirstDoorCode].Colour, 255);
                return;
            }
        }
        else if (code > 0)
        {
            var (fill, edge) = Floors[(MinimapFloor)code];
            canvas.Set(x, y, IsWall(data, column, row, u, v, cell) ? edge : fill, 255);
            return;
        }

        canvas.Set(x, y, new HudColor(Ground.R, Ground.G, Ground.B), Ground.A);
    }

    // Floor beside something unknown: the line of a wall, also at an inner corner.
    private static bool IsWall(MinimapData data, int column, int row, float u, float v, float cell)
    {
        // Strict on both sides: a middle exactly a wall width from an edge is outside the line on either side of a cell.
        var dx = u < WallWidth ? -1 : u > cell - WallWidth ? 1 : 0;
        var dz = v < WallWidth ? -1 : v > cell - WallWidth ? 1 : 0;
        return (dx != 0 && data.CodeAt(column + dx, row) == 0)
            || (dz != 0 && data.CodeAt(column, row + dz) == 0)
            || (dx != 0 && dz != 0 && data.CodeAt(column + dx, row + dz) == 0);
    }

    // A sign on whole raster pixels: first its outline, then itself.
    private static void Stamp(Canvas canvas, MinimapSignPlace sign, int pixel)
    {
        var pattern = Patterns[sign.Sign];
        var (width, height) = (pattern[0].Length, pattern.Length);
        var left = (int)MathF.Round(sign.Middle.X - (width * pixel / 2f), MidpointRounding.AwayFromZero);
        var top = (int)MathF.Round(sign.Middle.Y - (height * pixel / 2f), MidpointRounding.AwayFromZero);

        bool Filled(int column, int row) =>
            column >= 0 && row >= 0 && column < width && row < height && pattern[row][column] != '.';

        for (var row = -1; row <= height; row++)
        {
            for (var column = -1; column <= width; column++)
            {
                HudColor colour;
                if (Filled(column, row))
                {
                    colour = ColourOf(pattern[row][column], sign.Tint);
                }
                else if (Filled(column - 1, row) || Filled(column + 1, row) || Filled(column, row - 1) || Filled(column, row + 1))
                {
                    colour = sign.Sign is MinimapSign.Padlock or MinimapSign.LockedChest ? LockDark : Outline;
                }
                else
                {
                    continue;
                }

                canvas.Fill(left + (column * pixel), top + (row * pixel), pixel, colour);
            }
        }
    }

    private static HudColor ColourOf(char letter, HudColor tint) => letter switch
    {
        'g' => LockGold,
        'd' => LockDark,
        'b' => new HudColor(236, 228, 210),
        't' => tint,
        'i' => new HudColor(30, 34, 44),
        'p' => new HudColor(214, 210, 200),
        's' => new HudColor(110, 108, 114),
        'c' => new HudColor(138, 99, 58),
        'k' => new HudColor(52, 27, 34),
        'v' => new HudColor(220, 40, 50),
        _ => throw new ArgumentOutOfRangeException(nameof(letter), letter, "Unknown pixel of a sign."),
    };

    // The pixels of the arrow row by row, into `pixels` (emptied first): the gold ones and the outline around them.
    internal static void ArrowPixels(
        (Vector2 Tip, Vector2 Left, Vector2 Notch, Vector2 Right) arrow, List<MinimapArrowPixel> pixels)
    {
        var (tip, left, notch, right) = arrow;
        bool Within(int x, int y)
        {
            var point = new Vector2(x + 0.5f, y + 0.5f);
            return InTriangle(point, tip, left, notch) || InTriangle(point, tip, notch, right);
        }

        var from = Vector2.Min(Vector2.Min(tip, left), Vector2.Min(notch, right));
        var to = Vector2.Max(Vector2.Max(tip, left), Vector2.Max(notch, right));
        pixels.Clear();
        for (var y = (int)from.Y - 1; y <= (int)to.Y + 1; y++)
        {
            for (var x = (int)from.X - 1; x <= (int)to.X + 1; x++)
            {
                if (Within(x, y))
                {
                    pixels.Add(new MinimapArrowPixel(x, y, true));
                }
                else if (Within(x - 1, y) || Within(x + 1, y) || Within(x, y - 1) || Within(x, y + 1))
                {
                    pixels.Add(new MinimapArrowPixel(x, y, false));
                }
            }
        }
    }

    private static bool InTriangle(Vector2 point, Vector2 a, Vector2 b, Vector2 c)
    {
        static float Side(Vector2 p, Vector2 from, Vector2 to) =>
            ((to.X - from.X) * (p.Y - from.Y)) - ((to.Y - from.Y) * (p.X - from.X));

        var (first, second, third) = (Side(point, a, b), Side(point, b, c), Side(point, c, a));
        return (first >= 0f && second >= 0f && third >= 0f) || (first <= 0f && second <= 0f && third <= 0f);
    }

    // The raster with its octagon: nothing is painted outside it.
    private readonly ref struct Canvas(Span<byte> rgba, MinimapPlace place)
    {
        private readonly Span<byte> _rgba = rgba;
        private readonly (float Half, float Diagonal) _hole = MinimapLayout.Hole(place);

        public int Size { get; } = place.Raster;

        // SmallestDoorSquare in raster pixels.
        public float SmallestDoor { get; } = SmallestDoorSquare * place.PixelsPerCanvas;

        public bool IsInHole(int x, int y)
        {
            var offset = new Vector2(x + 0.5f - (Size / 2f), y + 0.5f - (Size / 2f));
            return MinimapLayout.Inside(offset, _hole.Half, _hole.Diagonal);
        }

        public void Set(int x, int y, HudColor colour, byte alpha)
        {
            var at = ((y * Size) + x) * 4;
            _rgba[at] = colour.R;
            _rgba[at + 1] = colour.G;
            _rgba[at + 2] = colour.B;
            _rgba[at + 3] = alpha;
        }

        // A square of one colour, cut to the octagon.
        public void Fill(int left, int top, int side, HudColor colour)
        {
            for (var y = Math.Max(0, top); y < Math.Min(Size, top + side); y++)
            {
                for (var x = Math.Max(0, left); x < Math.Min(Size, left + side); x++)
                {
                    if (IsInHole(x, y))
                    {
                        Set(x, y, colour, 255);
                    }
                }
            }
        }
    }
}
