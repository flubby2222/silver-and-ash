using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>Which picture one texel of a teleporter shows while it opens (issue #1808).</summary>
public enum TeleporterTexel
{
    /// <summary>As on the dormant model: blind silver, unlit stone.</summary>
    Blind,

    /// <summary>As on the model of a found teleporter.</summary>
    Clear,

    /// <summary>As on the model of a teleporter in use: the way in the glass, the stone lit by high flames.</summary>
    Way,

    /// <summary>The bright edge of the opening way.</summary>
    Edge,

    /// <summary>The softer line behind that edge.</summary>
    EdgeSoft,
}

/// <summary>
/// The rule by which a teleporter's texture passes from one model to the next (issue #1808), texel by texel, so it keeps
/// the hard pixels of the texture and nothing is blended: blind silver clears from the top down, then the way opens from
/// the door in the middle outwards as the pointed arches of the picture in the glass grow, a bright edge at its front.
/// The stone turns its light over in a fixed dot pattern. Every texel changes only once on the way up, so nothing
/// flickers. <paramref name="stage"/> is that of <see cref="TeleporterOpenings"/>.
/// </summary>
public static class TeleporterOpeningLook
{
    /// <summary>Width of the bright edge and of the softer line behind it, as a share of the way's whole reach.</summary>
    public const float EdgeWidth = 0.05f;

    // The arches of the picture in the glass, as design/proben/grafik/teleporter-1575/spiegelkreis.py paints them: in
    // metres on the glass of an unstretched mirror.
    private const float ArchHalfWidth = 0.285f;
    private const float ArchMiddle = 1.10f;
    private const float ArchBelow = 0.80f;
    private const float ArchAbove = 0.60f;
    private const float ArchPoint = 0.34f;

    // 4 x 4 ordered pattern, as in level.fs.
    private static readonly int[] Dots = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

    /// <summary>The threshold (above 0, below 1) of the dot pattern at texel (x, y).</summary>
    public static float Dot(int x, int y) => (Dots[((y & 3) * 4) + (x & 3)] + 0.5f) / Dots.Length;

    /// <summary>
    /// The mirror a point of the glass belongs to, seen from above: across it in metres from its middle, its height on it,
    /// and how much that mirror is stretched.
    /// </summary>
    public static (float Across, float Up, float Stretch) OnGlass(Vector3 point)
    {
        var (degrees, stretch) = TeleporterFlames.Mirrors
            .MinBy(mirror => MathF.Abs(MathF.IEEERemainder((MathF.Atan2(point.X, point.Z) * 180f / MathF.PI) - mirror.Degrees, 360f)));
        var angle = degrees * MathF.PI / 180f;
        var across = (point.X * MathF.Cos(angle)) - (point.Z * MathF.Sin(angle));
        return (across, point.Y / MathF.Cos(TeleporterFlames.Lean * MathF.PI / 180f), stretch);
    }

    /// <summary>
    /// The size of the smallest arch of the picture that holds the point (<see cref="OnGlass"/>): 0 in the door, 1 at the
    /// outermost painted arch, more in the corners of the glass. The way opens in this order.
    /// </summary>
    public static float ArchOrder(float across, float up, float stretch)
    {
        var (low, high) = (0f, 4f);
        for (var i = 0; i < 24; i++)
        {
            var size = (low + high) / 2f;
            if (Holds(size, MathF.Abs(across), up, stretch))
            {
                high = size;
            }
            else
            {
                low = size;
            }
        }

        return high;
    }

    /// <summary>
    /// What a texel of the glass shows at <paramref name="stage"/>. <paramref name="height"/>: its height on the glass, 0 at
    /// the foot, 1 at the tip. <paramref name="order"/>: its <see cref="ArchOrder"/> as a share of the largest on the glass.
    /// </summary>
    public static TeleporterTexel Glass(int stage, float height, float order, float dot)
    {
        if (stage <= TeleporterOpenings.Clear)
        {
            var wake = (float)stage / TeleporterOpenings.WakeTicks;
            return (0.65f * (1f - Math.Clamp(height, 0f, 1f))) + (0.35f * dot) < wake ? TeleporterTexel.Clear : TeleporterTexel.Blind;
        }

        var open = (float)(stage - TeleporterOpenings.Clear) / TeleporterOpenings.OpenTicks;
        if (open >= 1f)
        {
            return TeleporterTexel.Way;
        }

        if (order > open)
        {
            return TeleporterTexel.Clear;
        }

        return order > open - EdgeWidth ? TeleporterTexel.Edge
            : order > open - (2f * EdgeWidth) ? TeleporterTexel.EdgeSoft
            : TeleporterTexel.Way;
    }

    /// <summary>What a texel of the stone shows at <paramref name="stage"/>.</summary>
    public static TeleporterTexel Stone(int stage, float dot)
    {
        if (stage <= TeleporterOpenings.Clear)
        {
            return dot < (float)stage / TeleporterOpenings.WakeTicks ? TeleporterTexel.Clear : TeleporterTexel.Blind;
        }

        return dot < (float)(stage - TeleporterOpenings.Clear) / TeleporterOpenings.OpenTicks ? TeleporterTexel.Way : TeleporterTexel.Clear;
    }

    /// <summary>How much the glass shines by itself at <paramref name="stage"/> (0 lit as stone .. 1 as a found mirror).</summary>
    public static float Shine(int stage) => Math.Clamp((float)stage / TeleporterOpenings.WakeTicks, 0f, 1f);

    private static bool Holds(float size, float across, float up, float stretch)
    {
        var halfWidth = ArchHalfWidth * size;
        var middle = ArchMiddle * stretch;
        if (across > halfWidth || up < middle - (ArchBelow * stretch * size))
        {
            return false;
        }

        var shoulder = middle + (ArchAbove * stretch * size);
        return up <= shoulder + (ArchPoint * size * MathF.Sqrt(Math.Clamp(1f - (across / MathF.Max(halfWidth, 1e-6f)), 0f, 1f)));
    }
}
