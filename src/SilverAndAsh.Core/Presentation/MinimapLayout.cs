using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The minimap in the window, in whole window pixels: the frame at (<see cref="Left"/>, <see cref="Top"/>),
/// <see cref="Side"/> pixels wide, and the map under it, <see cref="Raster"/> x <see cref="Raster"/> raster pixels of
/// <see cref="Block"/> window pixels each.
/// </summary>
/// <param name="Scale">Window pixels of one pixel of the HUD canvas.</param>
/// <param name="CellSize">
/// The scale of the map: canvas pixels of one map cell. <see cref="MinimapLayout.Place"/> takes
/// <see cref="MinimapLayout.CellSize"/>.
/// </param>
public readonly record struct MinimapPlace(
    float Scale, int Left, int Top, int Side, int Block, int Raster, int RasterLeft, int RasterTop, int CellSize)
{
    /// <summary>Raster pixels of one canvas pixel.</summary>
    public float PixelsPerCanvas => Scale / Block;

    /// <summary>Raster pixels of one map cell.</summary>
    public float PixelsPerCell => CellSize * PixelsPerCanvas;

    /// <summary>The middle of the frame in the window.</summary>
    public Vector2 Centre => new(Left + (Side / 2f), Top + (Side / 2f));
}

/// <summary>
/// The axes of the minimap in the level: <see cref="Right"/> and <see cref="Down"/> are the directions (x, z) that point
/// right and down in the picture.
/// </summary>
public readonly record struct MinimapAxes(Vector2 Right, Vector2 Down)
{
    /// <summary>
    /// Rotating: the view direction (yaw 0 is +Z) points up. Else north stays up as on the big map: +X right, +Z down.
    /// </summary>
    public static MinimapAxes For(float yawRadians, bool rotating)
    {
        if (!rotating)
        {
            return new MinimapAxes(Vector2.UnitX, Vector2.UnitY);
        }

        var (sin, cos) = MathF.SinCos(yawRadians);

        // Looking along an axis of the level is looking exactly along it: the cosine of a quarter turn in floats is not
        // quite 0, and that rest would decide differently from row to row about a pixel on the edge of a line.
        if (MathF.Abs(sin) < Straight)
        {
            (sin, cos) = (0f, MathF.Sign(cos));
        }
        else if (MathF.Abs(cos) < Straight)
        {
            (sin, cos) = (MathF.Sign(sin), 0f);
        }

        return new MinimapAxes(new Vector2(-cos, sin), new Vector2(-sin, -cos));
    }

    // Sine or cosine below this is no turn at all.
    private const float Straight = 1e-5f;

    /// <summary>A direction of the level (x, z) as it lies in the picture (right, down).</summary>
    public Vector2 ToMap(Vector2 world) => new(Vector2.Dot(world, Right), Vector2.Dot(world, Down));

    /// <summary>A direction of the picture (right, down) in the level (x, z).</summary>
    public Vector2 ToWorld(Vector2 map) => (Right * map.X) + (Down * map.Y);
}

/// <summary>
/// Where the minimap stands (issue #1463): bottom left of the HUD, an octagon as approved in the probe (variant C of
/// #992). Its place is in whole window pixels, so no line of it flickers while it turns.
/// </summary>
public static class MinimapLayout
{
    /// <summary>Width and height of the frame on the HUD canvas.</summary>
    public const int Size = 124;

    /// <summary>The length of the frame's cut corners, along each edge, on the canvas.</summary>
    public const int Cut = 36;

    /// <summary>How far inside the frame the map ends on the canvas; the rim lies over its edge.</summary>
    public const int Inset = 2;

    /// <summary>
    /// Canvas pixels of one map cell: the scale of the minimap, set here and nowhere else (issue #1806). A cell is two
    /// metres wide; the smaller this number, the further the map shows. 8, 6 and 4 are drawn cleanly; the frame, the north
    /// mark, the arrow and the signs keep their size.
    /// </summary>
    public const int CellSize = 6;

    // The middle of the rim, where the north mark runs.
    private const float RimMiddle = 2.5f;

    // What the frame's own pixels leave open (tools/hud/hud_minimap.py): the rim reaches 5 canvas pixels in, its eight
    // rivets 7; the cut sides as they are drawn. Canvas pixels from the middle.
    private const float OpenHalf = 55f;
    private const float OpenDiagonal = 82f;

    // How far the disc of the north mark reaches from its middle.
    private const float NorthReach = 8f;

    // The line the silver and keys field ends on with its ornament: its body of 28 lines and 3 of rivets under it.
    private const int CurrencyBottom = HudLayout.Spacing + 28 + 3;

    /// <summary>The top of the frame on <paramref name="canvas"/>.</summary>
    public static int Top(HudCanvas canvas, FreeCorner free = default) => Bounds(canvas, free).Y;

    /// <summary>
    /// The frame of the minimap on <paramref name="canvas"/>: bottom left, and with that corner free for a camera (issue
    /// #1278) top right under the silver and keys, or (second arrangement) above the camera.
    /// </summary>
    public static HudRect Bounds(HudCanvas canvas, FreeCorner free = default)
    {
        var home = new HudRect(HudLayout.Spacing, canvas.Height - HudLayout.Spacing - Size, Size, Size);
        if (free.Corner != HudCorner.BottomLeft || free.Area(canvas) is not { } area)
        {
            return home;
        }

        return free.Second
            ? home with { Y = area.Y - HudLayout.Spacing - Size }
            : home with { X = canvas.Width - HudLayout.Spacing - Size, Y = CurrencyBottom + HudLayout.Spacing };
    }

    /// <summary>
    /// The minimap in the window, for a HUD canvas <paramref name="canvas"/> lying in <paramref name="screen"/>.
    /// </summary>
    public static MinimapPlace Place(ScreenRect screen, HudCanvas canvas, FreeCorner free = default)
    {
        var scale = screen.Width / canvas.Width;
        var side = Whole(Size * scale);
        var bounds = Bounds(canvas, free);
        var left = Whole(screen.X + (bounds.X * scale));
        var top = Whole(screen.Y + (bounds.Y * scale));

        // One raster pixel is as many window pixels as the canvas pixel is at least: crisp, and never more than a few
        // ten thousand of them however large the window is.
        var block = Math.Max(1, (int)scale);
        var raster = (int)MathF.Ceiling((Size - (2 * Inset)) * scale / block);
        return new MinimapPlace(
            scale, left, top, side, block, raster,
            left + ((side - (raster * block)) / 2), top + ((side - (raster * block)) / 2), CellSize);
    }

    /// <summary>
    /// Whether <paramref name="offset"/> from the middle lies in the octagon whose straight sides are
    /// <paramref name="half"/> from the middle and whose cut sides hold |x| + |y| = <paramref name="diagonal"/>.
    /// </summary>
    public static bool Inside(Vector2 offset, float half, float diagonal)
    {
        var (x, y) = (MathF.Abs(offset.X), MathF.Abs(offset.Y));
        return x <= half && y <= half && x + y <= diagonal;
    }

    /// <summary>
    /// The point on the edge of that octagon (see <see cref="Inside"/>) in the direction of <paramref name="offset"/>; the
    /// middle for no direction.
    /// </summary>
    public static Vector2 OnRim(Vector2 offset, float half, float diagonal)
    {
        var (x, y) = (MathF.Abs(offset.X), MathF.Abs(offset.Y));
        if (x + y <= 0f)
        {
            return Vector2.Zero;
        }

        var factor = MathF.Min(diagonal / (x + y), half / MathF.Max(x, y));
        return offset * factor;
    }

    /// <summary>
    /// The map's octagon in raster pixels: the straight sides <c>Half</c> from the middle, the cut ones at
    /// |x| + |y| = <c>Diagonal</c>.
    /// </summary>
    public static (float Half, float Diagonal) Hole(MinimapPlace place) => Octagon(Inset, place.PixelsPerCanvas);

    /// <summary>
    /// The octagon in raster pixels around the middle of the frame that no pixel of the frame lies on (see
    /// <see cref="Inside"/>): a sign that is to be seen whole stays in it.
    /// </summary>
    public static (float Half, float Diagonal) Opening(MinimapPlace place) =>
        (OpenHalf * place.PixelsPerCanvas, OpenDiagonal * place.PixelsPerCanvas);

    /// <summary>
    /// The disc of the north mark in raster pixels of the map: where its middle lies and how far it reaches.
    /// </summary>
    public static (Vector2 Middle, float Radius) NorthDisc(MinimapPlace place, MinimapAxes axes)
    {
        var (x, y) = North(place, axes);
        var middle = new Vector2(x - place.RasterLeft, y - place.RasterTop) / place.Block;
        return (middle, NorthReach * place.PixelsPerCanvas);
    }

    /// <summary>
    /// Where the middle of the north mark stands in the window: on the rim, towards north (-Z) as it lies in the picture.
    /// </summary>
    public static (int X, int Y) North(MinimapPlace place, MinimapAxes axes)
    {
        var (half, diagonal) = Octagon(RimMiddle, place.Scale);
        var offset = OnRim(axes.ToMap(-Vector2.UnitY), half, diagonal);
        return (Whole(place.Centre.X + offset.X), Whole(place.Centre.Y + offset.Y));
    }

    /// <summary>
    /// The left of something drawn at <paramref name="x"/> at the bottom of a window <paramref name="windowHeight"/> pixels
    /// high, moved right of the minimap if it would lie on it (the number of a heal).
    /// </summary>
    public static int ClearOfMinimap(int x, int windowHeight) =>
        Math.Max(x, Whole((HudLayout.Spacing + Size + HudLayout.Spacing) * windowHeight / (float)HudCanvas.DesignHeight));

    // The frame's octagon, `inset` canvas pixels inside its outer edge, `scale` times as large.
    private static (float Half, float Diagonal) Octagon(float inset, float scale)
    {
        var half = (Size / 2f) - inset;
        var diagonal = Size - Cut - (inset * MathF.Sqrt(2f));
        return (half * scale, diagonal * scale);
    }

    private static int Whole(float value) => (int)MathF.Round(value, MidpointRounding.AwayFromZero);
}
