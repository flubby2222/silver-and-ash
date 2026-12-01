using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>How the two colours of an outline (<see cref="StatusOutline"/>) alternate along it.</summary>
public enum OutlinePattern
{
    /// <summary>Diagonal stripes three pixels wide that wander round the figure (Marked, probe B of round 2).</summary>
    Stripes,

    /// <summary>A checker of single pixels (Leech, probe b1 of round 3).</summary>
    Checker,
}

/// <summary>
/// A ring round the whole silhouette of an enemy while an effect lasts (issue #890): <paramref name="Colour"/> and
/// <paramref name="Alt"/> alternate after <paramref name="Pattern"/>, the ring is at least <paramref name="MinWidth"/>
/// pixels wide and grows with the figure on screen (pixels per metre divided by <paramref name="WidthDivisor"/>), and an
/// optional dark <paramref name="Contour"/> of one pixel lies outside it.
/// </summary>
public readonly record struct StatusOutline(
    (byte R, byte G, byte B) Colour, (byte R, byte G, byte B) Alt, OutlinePattern Pattern,
    int MinWidth, int WidthDivisor, (byte R, byte G, byte B)? Contour = null);

/// <summary>
/// The rules of the outline of Marked and Leech on an enemy (issue #890): how wide it is at a distance, and where copies of
/// the figure have to be drawn to make it. The trial pieces (issue #616, rounds 2 and 3) draw the ring on the silhouette of
/// the picture; the game has no silhouette to grow, so the figure is drawn again, flat in the ring's colour and shifted by
/// the ring's width in all eight directions across the view, before the figure itself (the game's drawing in
/// <c>StatusOutlineView</c>). What the shifted copies leave outside the figure is the ring.
/// </summary>
public static class OutlineLook
{
    /// <summary>The ring's pixels counted from the bottom of the picture, so the pattern stays still when the camera moves; see <see cref="IsAlt"/>.</summary>
    private const int Bias = 4797;   // a multiple of 9 (the stripes repeat every nine pixels), keeps the sums positive and the pattern's phase fixed

    /// <summary>Pixels per metre at <paramref name="distance"/> metres from the eye - the trial pieces' <c>S</c>.</summary>
    public static float PixelsPerMetre(float distance) => 1f / FlameLook.PixelAt(distance);

    /// <summary>
    /// Width of the ring in whole pixels at <paramref name="distance"/> metres: pixels per metre over
    /// <see cref="StatusOutline.WidthDivisor"/>, rounded up, at least <see cref="StatusOutline.MinWidth"/> - 2 px at 8 m and
    /// 3 px at 4 m for Marked (<c>max(2, ceil(S / 32))</c>), 1 px at 8 m and 2 px at 4 m for Leech (<c>ceil(S / 50)</c>).
    /// </summary>
    public static int WidthOf(StatusOutline outline, float distance) =>
        Math.Max(outline.MinWidth, (int)MathF.Ceiling(PixelsPerMetre(distance) / outline.WidthDivisor));

    /// <summary>
    /// The eight shifts of the figure that make a ring <paramref name="pixels"/> wide: the four sides and the four corners of
    /// a square of that half-width, across the view from <paramref name="eye"/> to <paramref name="middle"/> (in metres, at
    /// the middle's distance). The ring of the trial piece is the same square grown out of the silhouette.
    /// </summary>
    public static IReadOnlyList<Vector3> ShiftsOf(int pixels, Vector3 eye, Vector3 middle)
    {
        var (across, up) = ViewPlane(eye, middle);
        var step = pixels * FlameLook.PixelAt(Vector3.Distance(eye, middle));
        var shifts = new List<Vector3>(8);
        for (var x = -1; x <= 1; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                if (x != 0 || y != 0)
                {
                    shifts.Add(((across * x) + (up * y)) * step);
                }
            }
        }

        return shifts;
    }

    /// <summary>
    /// The picture's pixel (<paramref name="x"/> from the left, <paramref name="yFromBottom"/> from the bottom) takes the
    /// outline's second colour: for the stripes where the diagonal <c>(x - y + phase) / 3</c> is a multiple of three, for the
    /// checker on every second pixel. The same sum stands in <c>assets/shaders/level.fs</c> (a test compares them); the
    /// trial piece counts rows from the top (<c>x + y</c>); with y from the bottom that is <c>x - y</c> plus a constant, so the
    /// stripes lean and wander the same way as in the trial piece.
    /// </summary>
    public static bool IsAlt(OutlinePattern pattern, int x, int yFromBottom, int phase) => pattern switch
    {
        OutlinePattern.Stripes => (((x - yFromBottom + Bias + phase) / 3) % 3) == 0,
        _ => ((x + yFromBottom) % 2) == 1,
    };

    /// <summary>
    /// How far the stripes have wandered at <paramref name="ticks"/>: six pixels a second as in the trial piece
    /// (<c>int(t * 6)</c>), so one every tenth of a second; the checker does not move. The tick count wraps every 90 s (5400 ticks = 540 steps, a whole number of the nine-pixel period), so the stripes do not jump.
    /// </summary>
    public static int PhaseAt(OutlinePattern pattern, long ticks) =>
        pattern == OutlinePattern.Stripes ? (int)((ticks % 5400) * 6 / SimulationClock.TicksPerSecond) : 0;

    /// <summary>Across the view (level) and up in the view, as unit vectors, for the eye looking at <paramref name="middle"/>.</summary>
    internal static (Vector3 Across, Vector3 Up) ViewPlane(Vector3 eye, Vector3 middle)
    {
        var toEye = (eye - middle) with { Y = 0f };
        toEye = toEye.LengthSquared() > 1e-6f ? Vector3.Normalize(toEye) : Vector3.UnitZ;
        return (new Vector3(-toEye.Z, 0f, toEye.X), Vector3.UnitY);
    }
}

/// <summary>
/// Marked on an enemy (issue #890), as version B of round 2 of the effects trial piece draws it (issue #616,
/// design/proben/grafik/statuseffekte-616/r2/effekte_r2.py, <c>marked_r2</c>; chosen on 2026-11-24): a ring of two bone-white
/// steps in diagonal stripes wandering round the figure, a dark contour outside it. All colours steps of the main palette:
/// "Haut/Knochen" 7 and 6 and "Stein" 0.
/// </summary>
public static class MarkedLook
{
    /// <summary>Haut/Knochen 7: the light stripes of the ring, also the colour of the timer.</summary>
    public static (byte R, byte G, byte B) Bright { get; } = (216, 210, 192);

    /// <summary>Haut/Knochen 6: the darker stripes.</summary>
    public static (byte R, byte G, byte B) Wand { get; } = (195, 192, 164);

    /// <summary>Stein 0: the dark contour outside the ring, the darkest step of the palette.</summary>
    public static (byte R, byte G, byte B) Contour { get; } = (16, 11, 20);

    /// <summary>The ring: at least two pixels, one more per 32 pixels per metre; one dark pixel outside.</summary>
    public static StatusOutline Outline { get; } = new(Bright, Wand, OutlinePattern.Stripes, 2, 32, Contour);
}
