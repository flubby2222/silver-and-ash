using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The tone of one cell of a combo mark.</summary>
public enum ComboMarkShade
{
    /// <summary>The dark edge around the mark, so it reads on a bright ground.</summary>
    Rim,

    /// <summary>Pale gold, the upper half: light from above like the rest of the HUD.</summary>
    Light,

    /// <summary>The deeper gold of the lower half.</summary>
    Shade,

    /// <summary>Nearly white: the moment the mark appears and the flare of a landed combo.</summary>
    Hot,
}

/// <summary>
/// One hard pixel of a combo mark: its top left corner in screen pixels from the middle of the screen (y downwards), a
/// square of <see cref="ComboMarkShape.CellPx"/> pixels a side.
/// </summary>
public readonly record struct ComboMarkCell(int X, int Y, ComboMarkShade Shade);

/// <summary>
/// The pixels of a mark beside the crosshair (issue #1017). The shape is defined in the units of the HUD canvas, like the
/// crosshair's dot, and laid on a grid of square screen pixels, so it grows with the window and stays hard. It never
/// reaches the line of the hints under the crosshair.
/// </summary>
public static class ComboMarkShape
{
    /// <summary>
    /// The largest scale of the marks: beyond it (1440p and more) they no longer grow with the crosshair, or they would
    /// reach down to the hint line, which hangs a fixed number of screen pixels under the middle.
    /// </summary>
    public const float MaxScale = 2.5f;

    /// <summary>How long a new mark is bright and stands a little outwards.</summary>
    public const int OnsetTicks = 6;

    // HUD units from the middle of the dot. The dot with its dark halo has a radius of 2.2.
    private const float ArcRadius = 9.5f;
    private const float ArcHalfSpanDegrees = 58f;
    private const float ArcShortestDegrees = 9f;
    private const float ArcHalfThickness = 1.3f;
    private const float StrokeStart = 6f;
    private const float StrokeLength = 13f;
    private const float StrokeShortest = 2f;
    private const float StrokeHalfAtDot = 1.7f;
    private const float StrokeHalfAtEnd = 0.55f;
    private const float OnsetPush = 3f;

    /// <summary>The side of a cell in screen pixels at <paramref name="scale"/> screen pixels per HUD unit.</summary>
    public static int CellPx(float scale) => Math.Max(1, (int)MathF.Min(scale, MaxScale));

    /// <summary>The cells of <paramref name="mark"/> in <paramref name="style"/>, the dark edge first.</summary>
    public static IReadOnlyList<ComboMarkCell> Cells(ComboMarkStyle style, ComboMark mark, float scale)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        var used = MathF.Min(scale, MaxScale);
        var cell = CellPx(scale);
        var side = mark.Hand == WeaponHand.Melee ? -1 : 1;

        // Outwards only, never up or down: it keeps clear of the lines over and under the crosshair.
        var push = mark.Fired ? 1f + (mark.Age * 0.6f)
            : mark.Age < OnsetTicks ? OnsetPush * (1f - ((float)mark.Age / OnsetTicks))
            : 0f;
        var share = mark.Fired ? 1f : Math.Clamp(mark.Left, 0f, 1f);
        var reach = (int)MathF.Ceiling((StrokeStart + StrokeLength + OnsetPush + (ComboCrosshair.FireTicks * 0.6f) + 2f) * used / cell);

        var filled = new HashSet<(int I, int J)>();
        for (var j = -reach; j < reach; j++)
        {
            for (var i = -reach; i < reach; i++)
            {
                var x = ((side * (i + 0.5f) * cell) / used) - push;
                var y = (j + 0.5f) * cell / used;
                if (style == ComboMarkStyle.Arc ? InArc(x, y, share) : InStroke(x, y, share))
                {
                    filled.Add((i, j));
                }
            }
        }

        var rim = new HashSet<(int I, int J)>();
        foreach (var (i, j) in filled)
        {
            for (var dj = -1; dj <= 1; dj++)
            {
                for (var di = -1; di <= 1; di++)
                {
                    if (!filled.Contains((i + di, j + dj)))
                    {
                        rim.Add((i + di, j + dj));
                    }
                }
            }
        }

        var hot = mark.Fired || mark.Age < OnsetTicks / 2;
        return
        [
            .. rim.OrderBy(at => at.J).ThenBy(at => at.I).Select(at => new ComboMarkCell(at.I * cell, at.J * cell, ComboMarkShade.Rim)),
            .. filled.OrderBy(at => at.J).ThenBy(at => at.I).Select(at => new ComboMarkCell(
                at.I * cell, at.J * cell, hot ? ComboMarkShade.Hot : at.J < 0 ? ComboMarkShade.Light : ComboMarkShade.Shade)),
        ];
    }

    // x points away from the dot on the mark's side. The arc is thickest in its middle and draws in from both ends.
    private static bool InArc(float x, float y, float share)
    {
        var span = float.DegreesToRadians(MathF.Max(ArcShortestDegrees, ArcHalfSpanDegrees * share));
        var angle = MathF.Abs(MathF.Atan2(y, x));
        if (angle > span)
        {
            return false;
        }

        var towardsTheEnd = angle / span;
        var half = ArcHalfThickness * (1f - (0.55f * towardsTheEnd * towardsTheEnd));
        return MathF.Abs(MathF.Sqrt((x * x) + (y * y)) - ArcRadius) <= half;
    }

    // A wedge, broad at the dot and pointed outwards; its outer end comes back towards the dot.
    private static bool InStroke(float x, float y, float share)
    {
        var length = MathF.Max(StrokeShortest, StrokeLength * share);
        var along = (x - StrokeStart) / length;
        return along is >= 0f and <= 1f
            && MathF.Abs(y) <= StrokeHalfAtDot + ((StrokeHalfAtEnd - StrokeHalfAtDot) * along);
    }
}
