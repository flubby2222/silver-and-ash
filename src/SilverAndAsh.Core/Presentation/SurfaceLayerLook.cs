using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How moss, earth, soot and water look on the stone (issues #1545 and #1414): decided per texel of the world, 64 to the
/// metre like the stone's own pixels, in steps of the main palette. Moss sits in the joints, hangs from them and thickens
/// at the foot of walls; earth drifts against walls and columns; soot and water only darken the stone by steps of its own
/// row, water on a wall as on a floor: damp stone, no puddle, nothing shines. assets/shaders/level.fs draws it with the same formulas and numbers, here they are tested - change both together.
/// </summary>
public static class SurfaceLayerLook
{
    /// <summary>Texels of the world per metre, those of the stone textures.</summary>
    public const float TexelsPerMetre = 64f;

    /// <summary>
    /// From here on single texels give way to an even patch: so many texels of the world fall into one pixel of the
    /// picture (the root of the area). Below one, every texel has a pixel of its own and nothing can shimmer.
    /// </summary>
    public const float CalmFrom = 0.8f;

    /// <summary>With this many texels in a pixel the first step is done: the even patch counts by <see cref="CalmFirst"/>, a rest of the texels still shows.</summary>
    public const float CalmTo = 1.5f;

    /// <summary>How much the even patch counts after the first step. More, and moss on the floor a few metres off is a green fog; less, and it shimmers.</summary>
    public const float CalmFirst = 0.6f;

    /// <summary>From here on the rest of the texels goes too ...</summary>
    public const float CalmFarFrom = 1.8f;

    /// <summary>... and with this many texels in a pixel only the even patch is left.</summary>
    public const float CalmFarTo = 3.6f;

    /// <summary>A streak lies this far behind its wall face at most (metres, negative: into niches and joints) ...</summary>
    public const float StreakBehind = -0.7f;

    /// <summary>... and this far before it (pillars and arches in front of the wall).</summary>
    public const float StreakBefore = 1.6f;

    /// <summary>The strength at which a patch grows as its place says; less thins it out, more thickens it.</summary>
    public const float EvenStrength = 0.62f;

    // A damp patch with a smaller reach (metres) has less and less of the noise at its border.
    private const float DampEvenBelow = 0.5f;

    // How far the dot pattern spreads the border between two steps of soot or water.
    private const float DotsWide = 0.3f;

    /// <summary>The row "Moos" of the main palette, dark to light.</summary>
    public static IReadOnlyList<(byte R, byte G, byte B)> Moss { get; } =
        [(30, 34, 18), (41, 47, 22), (55, 62, 28), (71, 80, 35), (90, 99, 43), (112, 118, 55)];

    /// <summary>The row "Erde" of the main palette, dark to light.</summary>
    public static IReadOnlyList<(byte R, byte G, byte B)> Earth { get; } =
        [(34, 26, 25), (47, 36, 33), (60, 48, 40), (73, 59, 47), (87, 72, 56), (118, 101, 78)];

    /// <summary>The row "Stein" of the main palette, dark to light: soot and water take the stone down in it.</summary>
    public static IReadOnlyList<(byte R, byte G, byte B)> Stone { get; } =
    [
        (16, 11, 20), (38, 34, 40), (45, 40, 47), (52, 46, 54), (61, 52, 56), (71, 61, 66), (79, 67, 73), (86, 74, 80),
        (95, 81, 88), (105, 91, 97), (113, 97, 104), (123, 105, 113), (132, 113, 121), (140, 120, 129), (151, 127, 137),
    ];

    /// <summary>The steps of soot: where its strength passes one of these, the stone is one step darker.</summary>
    public static IReadOnlyList<float> SootSteps { get; } = [-0.05f, 0.18f, 0.38f, 0.62f];

    /// <summary>The steps of water (the fourth is never reached).</summary>
    public static IReadOnlyList<float> WaterSteps { get; } = [-0.05f, 0.25f, 0.55f, 9f];

    /// <summary>The steps of a damp patch: a narrow border of three, the fourth where it is wettest.</summary>
    public static IReadOnlyList<float> DampSteps { get; } = [-0.1f, 0.02f, 0.16f, 0.6f];

    /// <summary>The way out of the wall on <paramref name="side"/> of a room and the way along it (x, z).</summary>
    public static (Vector2 Front, Vector2 Along) Facing(RoomSide side)
    {
        var front = side switch
        {
            RoomSide.North => new Vector2(0f, 1f),
            RoomSide.East => new Vector2(-1f, 0f),
            RoomSide.South => new Vector2(0f, -1f),
            _ => new Vector2(1f, 0f),
        };
        return (front, new Vector2(-front.Y, front.X));
    }

    /// <summary>How calm the picture of the layers is (0: every texel, 1: even patches) where <paramref name="texels"/> of them fall into one pixel.</summary>
    public static float Calm(float texels) =>
        (CalmFirst * SmoothStep(CalmFrom, CalmTo, texels)) + ((1f - CalmFirst) * SmoothStep(CalmFarFrom, CalmFarTo, texels));

    /// <summary>How much of a round patch counts at <paramref name="point"/>: 1 in its middle, 0 from its reach on.</summary>
    public static float Share(SurfaceLayer patch, Vector3 point)
    {
        var away = (point - patch.Position) * new Vector3(1f, patch.HeightWeight, 1f);
        return 1f - SmoothStep(0.35f, 1f, away.Length() / patch.Reach);
    }

    /// <summary>
    /// How damp the stone is at <paramref name="point"/> of a damp patch, to be measured with
    /// <see cref="DampSteps"/>; null outside of it. It ends at about four fifths of the reach, with a border as uneven as
    /// the noise makes it; a drop beside it (a patch with a small reach) has a clearer one. A joint (<paramref name="inJoint"/>) draws water.
    /// </summary>
    public static float? DampAt(SurfaceLayer patch, Vector3 point, bool inJoint)
    {
        var away = ((point - patch.Position) * new Vector3(1f, patch.HeightWeight, 1f)).Length();
        if (away >= patch.Reach)
        {
            return null;
        }

        var uneven = (((SurfaceNoise.Value(point / 0.4f, 61) * 2f) - 1f) * 0.95f) + (((SurfaceNoise.Value(point / 0.14f, 62) * 2f) - 1f) * 0.55f);
        uneven *= MathF.Min(patch.Reach / DampEvenBelow, 1f);
        var damp = MathF.Min(((0.8f * patch.Reach) - away) / 0.13f, 1.35f) + uneven;
        return MathF.Min(damp - ((1f - patch.Strength) * 1.5f) + (inJoint ? 0.12f : 0f), ((patch.Reach - away) / 0.05f) - 0.35f);
    }

    /// <summary>
    /// How strong soot or water is at <paramref name="point"/>, to be measured with <see cref="SootSteps"/> or
    /// <see cref="WaterSteps"/>; null where it cannot be. <paramref name="calm"/> takes most of the fine grain away.
    /// </summary>
    public static float? StreakAt(SurfaceLayer streak, Vector3 point, float calm = 0f)
    {
        var to = point - streak.Position;
        var (front, along) = Facing(streak.Side ?? throw new ArgumentException("A round patch is no streak.", nameof(streak)));
        var before = (to.X * front.X) + (to.Z * front.Y);
        var u = (to.X * along.X) + (to.Z * along.Y);
        if (before < StreakBehind || before > StreakBefore)
        {
            return null;
        }

        var fine = (SurfaceNoise.Value(point / 0.11f, 53) - 0.5f) * (1f - (0.7f * calm));
        var weaker = 1f - streak.Strength;
        if (streak.Kind == SurfaceLayerKind.Soot)
        {
            if (to.Y <= 0f)
            {
                return null;
            }

            var sway = (SurfaceNoise.Value(point / 0.5f, 54) - 0.5f) * 0.25f * to.Y;
            var half = (0.16f + (0.34f * to.Y)) * streak.Width;
            return 1f - (MathF.Abs(u + sway) / half) - (to.Y / streak.Reach) - (MathF.Max(before - 0.3f, 0f) * 0.8f) + (fine * 0.9f) - weaker;
        }

        if (to.Y > 0.3f)
        {
            return null;
        }

        var down = MathF.Max(-to.Y, 0f);
        var wind = (SurfaceNoise.Value(point / 0.45f, 51) - 0.5f) * 0.22f;
        var wide = streak.Width * 0.725f * Math.Clamp(1f - (0.5f * down / streak.Reach), 0f, 1f);
        return MathF.Min(1f - (MathF.Abs(u + wind) / MathF.Max(wide, 0.001f)), Math.Clamp((streak.Reach - down) / 0.35f, -1f, 1f)) + (fine * 0.8f) - weaker;
    }

    /// <summary>
    /// How many steps darker the stone is where a streak has the strength <paramref name="value"/>. The dot pattern
    /// (<paramref name="dots"/>, 0..1) breaks the borders up; from afar (<paramref name="calm"/> 1) they run softly instead.
    /// </summary>
    public static float Darker(float value, float dots, IReadOnlyList<float> steps, float calm)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var w = value + ((float.Lerp(dots, 0.5f, calm) - 0.5f) * DotsWide);
        var soft = MathF.Max(DotsWide * calm, 0.0001f);
        return steps.Sum(step => Math.Clamp(((w - step) / soft) + 0.5f, 0f, 1f));
    }

    /// <summary>Metres to each side of its middle a streak can darken the stone: what <see cref="SurfaceLayerGrid"/> sorts it by.</summary>
    public static float HalfWidth(SurfaceLayer streak)
    {
        // The value has to pass the first step with the grain and the dots at their most.
        const float Room = 1f + 0.05f + (DotsWide / 2f) + 0.45f;
        if (streak.Kind == SurfaceLayerKind.Water)
        {
            return (streak.Width * 0.725f * Room) + 0.11f;
        }

        var most = 0f;
        for (var up = 0f; up < streak.Reach * Room; up += 0.05f)
        {
            most = MathF.Max(most, ((0.16f + (0.34f * (up + 0.05f))) * streak.Width * (Room - (up / streak.Reach))) + (0.125f * (up + 0.05f)));
        }

        return most;
    }

    /// <summary>How much moss wants to grow at a texel: above 0 the first joints fill, near 1 it covers the stone.</summary>
    public static float MossGrowth(SurfaceTexel texel, float strength)
    {
        var grow = (SurfaceNoise.Value(texel.Centre / 0.9f, 1) * 0.65f) + (SurfaceNoise.Value(texel.Centre / 0.3f, 2) * 0.35f);
        var s = ((grow - 0.5f) * 2.6f) + ((strength - EvenStrength) * 1.7f);
        return texel.IsWall
            ? s + (0.55f * (1f - SmoothStep(0f, 1f, texel.AboveFloor))) + (0.3f * Math.Clamp(1f - (texel.Second / 0.5f), 0f, 1f))
            : s + (0.4f * Math.Clamp(1f - (texel.First / 0.6f), 0f, 1f)) + (texel.IsLedge ? 0.35f : 0f);
    }

    /// <summary>
    /// Whether moss covers the texel <paramref name="up"/> texels above <paramref name="texel"/>, whose stone has the
    /// number <paramref name="joint"/> (<see cref="StoneJoints"/>).
    /// </summary>
    public static bool MossCovers(SurfaceTexel texel, int up, float growth, int joint)
    {
        var d = growth + texel.Ragged(up);
        if (d <= 0f)
        {
            return false;
        }

        if (texel.IsWall)
        {
            // The foot of the wall: a ragged seam growing from the floor.
            var foot = (0.02f + (0.2f * growth)) * (0.3f + (1.4f * SurfaceNoise.Value(texel.Centre / 0.11f, 5)));
            if (texel.AboveFloor + (up / TexelsPerMetre) < foot)
            {
                return true;
            }
        }

        // Tufts: a finer noise decides where the growth is thick, thin or gone, so the joints do not light up as a grid.
        var tuft = SurfaceNoise.Value(texel.Centre / 0.13f, 6) - 0.5f;
        if (d > (texel.IsFloor ? 1.15f : 0.95f) - (tuft * 0.5f) || (texel.IsLedge && d > 0.3f))
        {
            return true;                        // the stone itself is overgrown; the tops of steps and sills sooner
        }

        d += tuft * 1.3f;
        if ((joint & StoneJoints.Level) != 0 && d > (texel.IsFloor ? 0.12f : 0.02f))
        {
            return true;
        }

        if ((joint & StoneJoints.Steep) != 0)
        {
            return d > (texel.IsFloor ? 0.12f : 0.55f);     // up a wall only where much grows: no painted grid
        }

        if (d > 0.5f && tuft > 0.08f && (joint & StoneJoints.Clump) != 0)
        {
            return true;                        // a thick clump round the joint
        }

        if (texel.IsWall && d > 0.2f)
        {
            // Hanging from the joint above, in uneven strands two texels wide.
            var hang = joint / StoneJoints.HangUnit;
            var strand = SurfaceNoise.Hash((texel.X + 4096) / 2, (texel.Y + up) / 16, texel.Plane, 9);
            return hang > 0 && hang <= 1 + (int)(Math.Clamp(d, 0f, 1f) * StoneJoints.MostHang * strand);
        }

        return texel.IsFloor && d > 0.55f && (joint & StoneJoints.Beside) != 0;
    }

    /// <summary>How much earth lies at a texel.</summary>
    public static float EarthGrowth(SurfaceTexel texel, float strength)
    {
        var grow = (SurfaceNoise.Value(texel.Centre / 1.1f, 31) * 0.65f) + (SurfaceNoise.Value(texel.Centre / 0.29f, 32) * 0.35f);
        return ((grow - 0.5f) * 2.4f) + ((strength - EvenStrength) * 1.7f)
            + (texel.IsFloor ? 0.45f * Math.Clamp(1f - (texel.First / 0.8f), 0f, 1f) : 0f);
    }

    /// <summary>Whether earth covers the texel <paramref name="up"/> texels above <paramref name="texel"/>.</summary>
    public static bool EarthCovers(SurfaceTexel texel, int up, float growth, int joint)
    {
        var ragged = texel.Ragged(up);
        var d = growth + (ragged * 0.6f);
        if (texel.IsFloor)
        {
            // Drifts against whatever stands there, more in the corners; else trodden patches, thin ones in the joints.
            var drift = (0.08f + (0.3f * Math.Clamp(growth + 0.6f, 0f, 1.4f))) * (0.35f + (1.3f * SurfaceNoise.Value(texel.Centre / 0.23f, 21)));
            var closest = texel.First - (MathF.Max(0f, 0.5f - texel.Second) * 0.8f);
            return (closest + (ragged * 0.35f) < drift && growth > -0.75f)
                || d > 0.55f
                || (d > 0.05f && (joint & (StoneJoints.Level | StoneJoints.Steep)) != 0);
        }

        // A bank at the foot of the wall, heaped up in the corners, and splashes just above it.
        var height = texel.AboveFloor + (up / TexelsPerMetre);
        var corner = Math.Clamp(1f - (texel.Second / 0.8f), 0f, 1f);
        var bank = ((MathF.Max(0f, growth + 0.55f) * 0.17f) + (MathF.Max(0f, growth + 0.1f) * 0.2f) + (corner * corner * 0.3f * Math.Clamp(growth + 0.8f, 0f, 1f)))
            * (0.35f + (1.3f * SurfaceNoise.Value(new Vector3(texel.Centre.X, 0f, texel.Centre.Z) / 0.35f, 22)));
        return height + (ragged * 0.12f) < bank
            || (height < bank + 0.22f && growth > -0.4f
                && SurfaceNoise.Hash((texel.X + 4096) / 2, (texel.Y + up + 4096) / 2, texel.Plane, 23) < 0.16f * Math.Clamp(growth + 0.5f, 0f, 1f));
    }

    /// <summary>
    /// How readily a texel with the number <paramref name="joint"/> is overgrown, seen from afar: 1 in the band of a joint
    /// (wide enough not to shimmer), a half beside the joints that run up a wall, 0 on the stones.
    /// </summary>
    public static float Readiness(bool isFloor, int joint)
    {
        const int Any = StoneJoints.Steep | StoneJoints.Beside;
        var hang = joint / StoneJoints.HangUnit;
        var band = (joint & StoneJoints.Level) != 0 || hang is 1 or 2 || (isFloor && (joint & Any) != 0);
        return band ? 1f : (joint & Any) != 0 ? 0.5f : 0f;
    }

    /// <summary>
    /// How much of the stone moss covers on average (0..1), for the calm picture from afar: the joints fill long before the
    /// stones, so it still reads as moss and not as a green haze.
    /// </summary>
    public static float MossCovered(SurfaceTexel texel, float growth, int joint)
    {
        var late = 0.5f * (1f - Readiness(texel.IsFloor, joint));
        return SmoothStep(late - 0.1f, late + 0.7f, growth) * 0.8f;
    }

    /// <summary>How much of the stone earth covers on average; on a wall only its foot.</summary>
    public static float EarthCovered(SurfaceTexel texel, float growth, int joint)
    {
        var late = 0.35f * (1f - Readiness(texel.IsFloor, joint));
        return SmoothStep(late - 0.15f, late + 0.45f, growth) * 0.85f * (texel.IsWall ? 1f - SmoothStep(0.1f, 0.5f, texel.AboveFloor) : 1f);
    }

    private static float SmoothStep(float from, float to, float value)
    {
        var t = Math.Clamp((value - from) / (to - from), 0f, 1f);
        return t * t * (3f - (2f * t));
    }
}
