using System.Collections.Immutable;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The tone of one cell of the arc.</summary>
public enum ComboArcShade
{
    /// <summary>The dark edge around the arc, so it reads on a bright ground.</summary>
    Rim,

    /// <summary>Light bone, the upper half: a combo that gives no bonus yet.</summary>
    BoneLight,

    /// <summary>The lower half of it.</summary>
    BoneShade,

    /// <summary>Pale gold, the upper half, from the first tier on: light from above like the rest of the HUD.</summary>
    GoldLight,

    /// <summary>The deeper gold of the lower half.</summary>
    GoldShade,

    /// <summary>Nearly white: the moment a hit counts and the flash of a new tier.</summary>
    Hot,
}

/// <summary>
/// One hard pixel of the arc: its top left corner in screen pixels from the middle of the screen (y downwards), a square of
/// <see cref="ComboArcShape.CellPx"/> pixels a side.
/// </summary>
public readonly record struct ComboArcCell(int X, int Y, ComboArcShade Shade);

/// <summary>
/// The pixels of the arc beside the crosshair (issue #1017). The shape is defined in the units of the HUD canvas, like the
/// crosshair's dot, and laid on a grid of square screen pixels, so it grows with the window and stays hard. It leaves the
/// middle free, where the enemy a player aims at stands, and never reaches the line of the hints under the crosshair
/// (<see cref="HudTextLines"/>).
/// </summary>
public static class ComboArcShape
{
    /// <summary>
    /// The largest scale of the arc: beyond it (1440p and more) it no longer grows with the crosshair.
    /// </summary>
    public const float MaxScale = 2.5f;

    /// <summary>How long the arc stands a little outwards after a hit; it is bright for the first half of that.</summary>
    public const int OnsetTicks = 6;

    // HUD units from the middle of the dot. The dot with its dark halo has a radius of 2.2.
    private const float Radius = 14.25f;
    private const float HalfSpanDegrees = 54f;
    private const float ShortestDegrees = 7f;
    private const float OnsetPush = 4.5f;

    // Below this share of the time the arc gets thinner, too, so what is left at the end is no second dot.
    private const float ThinsBelow = 0.25f;

    // Half the thickness in the middle of the arc, by tier. Strong from the first hit on: a combo that gives no bonus yet
    // must be seen, too; the colour tells it from one that does.
    private static readonly ImmutableArray<float> HalfThickness = [2f, 2.6f, 3.3f, 4.05f];

    /// <summary>The side of a cell in screen pixels at <paramref name="scale"/> screen pixels per HUD unit.</summary>
    public static int CellPx(float scale) => Math.Max(1, (int)MathF.Min(scale, MaxScale));

    /// <summary>The cells of <paramref name="mark"/>, the dark edge first.</summary>
    public static IReadOnlyList<ComboArcCell> Cells(ComboMark mark, float scale)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        var used = MathF.Min(scale, MaxScale);
        var cell = CellPx(scale);
        var side = mark.Hand == WeaponHand.Melee ? -1 : 1;

        // Outwards only, never up or down: it keeps clear of the lines over and under the crosshair.
        var push = OnsetPush * MathF.Max(mark.Flash, 1f - MathF.Min(1f, (float)mark.Age / OnsetTicks));
        var share = Math.Clamp(mark.Left, 0f, 1f);
        var span = float.DegreesToRadians(MathF.Max(ShortestDegrees, HalfSpanDegrees * share));
        var half = HalfThickness[Math.Clamp(mark.Tier, 0, HalfThickness.Length - 1)] * (0.5f + (0.5f * MathF.Min(1f, share / ThinsBelow)));

        // Never thinner than a row of cells, wherever the grid lies: while the combo runs, there is something to see.
        half = MathF.Max(half, 0.7f * cell / used);
        var reach = (int)MathF.Ceiling((Radius + HalfThickness[^1] + OnsetPush + 1f) * used / cell);

        var filled = new HashSet<(int I, int J)>();
        for (var j = -reach; j < reach; j++)
        {
            for (var i = -reach; i < reach; i++)
            {
                if (IsInside((side * (i + 0.5f) * cell / used) - push, (j + 0.5f) * cell / used, span, half))
                {
                    filled.Add((i, j));
                }
            }
        }

        return
        [
            .. RimOf(filled).OrderBy(at => at.J).ThenBy(at => at.I).Select(at => new ComboArcCell(at.I * cell, at.J * cell, ComboArcShade.Rim)),
            .. filled.OrderBy(at => at.J).ThenBy(at => at.I).Select(at => new ComboArcCell(at.I * cell, at.J * cell, ShadeOf(mark, at.J < 0))),
        ];
    }

    // x points away from the dot on the arc's side. The arc is thickest in its middle and draws in from both ends.
    private static bool IsInside(float x, float y, float span, float half)
    {
        var towardsTheEnd = MathF.Abs(MathF.Atan2(y, x)) / span;
        return towardsTheEnd <= 1f
            && MathF.Abs(MathF.Sqrt((x * x) + (y * y)) - Radius) <= half * (1f - (0.55f * towardsTheEnd * towardsTheEnd));
    }

    private static HashSet<(int I, int J)> RimOf(HashSet<(int I, int J)> filled)
    {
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

        return rim;
    }

    private static ComboArcShade ShadeOf(ComboMark mark, bool isUpper)
    {
        if (mark.Flash > 0f || mark.Age < OnsetTicks / 2)
        {
            return ComboArcShade.Hot;
        }

        return (mark.Tier > 0, isUpper) switch
        {
            (true, true) => ComboArcShade.GoldLight,
            (true, false) => ComboArcShade.GoldShade,
            (false, true) => ComboArcShade.BoneLight,
            (false, false) => ComboArcShade.BoneShade,
        };
    }
}
