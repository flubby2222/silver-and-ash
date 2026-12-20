using System.Numerics;
using SilverAndAsh.Game.Rendering.Roar;

namespace SilverAndAsh.Game.Rendering.StoneZone;

/// <summary>One flat three-cornered face of a stone's landing zone.</summary>
internal readonly record struct ZoneTriangle(Vector3 A, Vector3 B, Vector3 C);

/// <summary>
/// How the landing zone of one of Gorm's falling stones looks (issue #1045), without a window: a filled disc on the floor
/// that grows from the middle to the zone's edge as the stone comes down, inside a ring that stands for the zone itself. The
/// size of the zone is the stone's reach and the time is the stone's progress, both read from the game state - nothing
/// here knows a number of the balance. The colours are steps of the series Stein and Werkstein of the main palette
/// (<see cref="RoarColours"/>), never red; the steps change in hard stages, and in the last part of the warning the
/// ring flickers between two steps. Presentation only.
/// </summary>
internal static class StoneZoneLook
{
    /// <summary>The ring is this share of the zone's radius wide - wide enough for a few pixels from the far end of the hall.</summary>
    public const float RimShare = 0.22f;

    /// <summary>The corners of the zone's outline (a polygon with few corners, as the style allows).</summary>
    public const int Segments = 24;

    /// <summary>The disc lies this high over the floor (metres), the ring a little higher, so neither sinks into the floor.</summary>
    public const float DiscLift = 0.03f;

    /// <summary>See <see cref="DiscLift"/>.</summary>
    public const float RimLift = 0.04f;

    // The ring's steps of the series Werkstein (index into RoarColours.Wave: 0 is the lightest), by progress.
    private const float RimDarkUntil = 0.4f;
    private const float RimMiddleUntil = 0.7f;
    private const float RimLightUntil = 0.85f;
    private const float FlickerStep = 0.04f;

    // The disc's steps of the series Stein, dark to light, one for each quarter of the warning.
    private static readonly int[] DiscSteps = [8, 10, 12, 14];

    /// <summary>The radius of the disc: nothing at the start, the zone's full reach when the stone lands.</summary>
    public static float DiscRadius(float reach, float progress) => reach * Math.Clamp(progress, 0f, 1f);

    /// <summary>How wide the ring is (metres), reaching inwards from the zone's edge.</summary>
    public static float RimWidth(float reach) => reach * RimShare;

    /// <summary>The step of <see cref="RoarColours.Wave"/> the ring has: lighter and lighter, flickering at the end.</summary>
    public static int RimStep(float progress)
    {
        var p = Math.Clamp(progress, 0f, 1f);
        if (p < RimDarkUntil)
        {
            return 3;
        }

        if (p < RimMiddleUntil)
        {
            return 2;
        }

        if (p < RimLightUntil)
        {
            return 1;
        }

        return ((int)(p / FlickerStep) & 1) == 0 ? 0 : 1;
    }

    /// <summary>The step of the series Stein (see <see cref="RoarColours.Steps"/>) the disc has.</summary>
    public static int DiscStep(float progress) => DiscSteps[Math.Min((int)(Math.Clamp(progress, 0f, 1f) * DiscSteps.Length), DiscSteps.Length - 1)];

    /// <summary>The disc as a fan of triangles round <paramref name="centre"/>; nothing while it has no size yet.</summary>
    public static IReadOnlyList<ZoneTriangle> Disc(Vector3 centre, float radius)
    {
        if (radius <= 0f)
        {
            return [];
        }

        var middle = centre + new Vector3(0f, DiscLift, 0f);
        var triangles = new List<ZoneTriangle>(Segments);
        for (var i = 0; i < Segments; i++)
        {
            triangles.Add(new ZoneTriangle(middle, Corner(middle, radius, i), Corner(middle, radius, i + 1)));
        }

        return triangles;
    }

    /// <summary>The ring as one closed band of quads: its outer edge lies at <paramref name="reach"/> from <paramref name="centre"/>.</summary>
    public static IReadOnlyList<RoarQuad> Rim(Vector3 centre, float reach)
    {
        var middle = centre + new Vector3(0f, RimLift, 0f);
        var inner = MathF.Max(reach - RimWidth(reach), 0f);
        var quads = new List<RoarQuad>(Segments);
        for (var i = 0; i < Segments; i++)
        {
            quads.Add(new RoarQuad(Corner(middle, reach, i), Corner(middle, reach, i + 1), Corner(middle, inner, i + 1), Corner(middle, inner, i)));
        }

        return quads;
    }

    private static Vector3 Corner(Vector3 middle, float radius, int index)
    {
        var angle = 2f * MathF.PI * (index % Segments) / Segments;
        return middle + new Vector3(MathF.Cos(angle) * radius, 0f, MathF.Sin(angle) * radius);
    }
}
