using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the wave of light of a crypt warden's ring that has just gone out (issue #1566): a low wall of light in a fine
/// checkerboard, so that what lies behind shows through, and the sparks off its front. When and how big comes from
/// <see cref="CryptWardenRingWave"/> in Core - this only draws. Between BeginFigures and EndFigures.
/// </summary>
internal static class CryptWardenRingWaveView
{
    private const float CellLength = 0.06f;

    // From the floor up: the colours of the probe (issue #1332, variant I).
    private static readonly RingShade[] Rows = [RingShade.Foot, RingShade.Foot, RingShade.Middle, RingShade.Middle, RingShade.Light];

    public static void Draw(LevelShader levelShader, IEnumerable<CryptWarden> wardens)
    {
        ArgumentNullException.ThrowIfNull(levelShader);
        foreach (var warden in wardens)
        {
            if (warden.LastRelease is { } release && CryptWardenRingWave.IsActive(release.Age))
            {
                levelShader.SetGlow(1f);
                DrawWall(release.Age, release.Place, warden.RingRadius);
                DrawSparks(release.Age, release.Place, warden.RingRadius);
                levelShader.SetGlow(0f);
            }
        }
    }

    // The wall has an outer and an inner face; their checkerboards are a cell apart, so it looks like a body of light.
    private static void DrawWall(int age, Vector3 centre, float ringRadius)
    {
        var height = CryptWardenRingWave.Height(age);
        var outer = CryptWardenRingWave.Radius(age, ringRadius);
        if (height <= 0.01f || outer <= CryptWardenRingWave.Thickness)
        {
            return;
        }

        // Seen from both sides: no face is left out.
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableBackfaceCulling();
        DrawFace(centre, outer, height, shift: 0);
        DrawFace(centre, outer - CryptWardenRingWave.Thickness, height, shift: 1);
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableBackfaceCulling();
    }

    private static void DrawFace(Vector3 centre, float radius, float height, int shift)
    {
        // An even number, so that the checkerboard closes round the circle.
        var cells = Math.Max(16, (int)(MathF.Tau * radius / CellLength) / 2 * 2);
        var rowHeight = height / Rows.Length;
        for (var row = 0; row < Rows.Length; row++)
        {
            var colour = ColourOf(Rows[row]);
            var low = centre.Y + 0.01f + (row * rowHeight);
            Rlgl.Begin(DrawMode.Quads);
            Rlgl.Color4ub(colour.R, colour.G, colour.B, colour.A);
            for (var cell = (row + shift) % 2; cell < cells; cell += 2)
            {
                var (fromX, fromZ) = On(centre, radius, cell * MathF.Tau / cells);
                var (toX, toZ) = On(centre, radius, (cell + 1) * MathF.Tau / cells);
                Rlgl.Vertex3f(fromX, low, fromZ);
                Rlgl.Vertex3f(toX, low, toZ);
                Rlgl.Vertex3f(toX, low + rowHeight, toZ);
                Rlgl.Vertex3f(fromX, low + rowHeight, fromZ);
            }

            Rlgl.End();
        }
    }

    private static (float X, float Z) On(Vector3 centre, float radius, float angle) =>
        (centre.X + (MathF.Cos(angle) * radius), centre.Z + (MathF.Sin(angle) * radius));

    private static void DrawSparks(int age, Vector3 centre, float ringRadius)
    {
        Span<RingSpark> sparks = stackalloc RingSpark[CryptWardenRingWave.MostSparks];
        var count = CryptWardenRingWave.Sparks(age, centre, ringRadius, sparks);
        for (var index = 0; index < count; index++)
        {
            var spark = sparks[index];
            ShadedBox.DrawGlowing(Matrix4x4.CreateTranslation(spark.Centre), new Vector3(spark.Size), ColourOf(spark.Shade));
        }
    }

    private static Color ColourOf(RingShade shade)
    {
        var (r, g, b) = CryptWardenRingWave.Colour(shade);
        return new Color(r, g, b, (byte)255);
    }
}
