using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the healing signs of a crypt warden's ring (issue #1608): flat crosses that face the viewer and small sparks, both
/// glowing by themselves. What and where comes from <see cref="CryptWardenHealSigns"/> in Core - this only draws. Between
/// BeginFigures and EndFigures.
/// </summary>
internal static class CryptWardenHealSignView
{
    /// <summary>What the body of a healed enemy brightens towards for a moment (<see cref="CryptWardenHealSigns.FlashOf"/>).</summary>
    public static Color Tint
    {
        get
        {
            var (r, g, b) = CryptWardenHealSigns.Colour(HealShade.Light);
            return new Color(r, g, b, (byte)255);
        }
    }

    public static void Draw(LevelShader levelShader, CryptWardenHealSigns signs, Vector3 viewDirection)
    {
        ArgumentNullException.ThrowIfNull(levelShader);
        ArgumentNullException.ThrowIfNull(signs);
        if (signs.Count == 0)
        {
            return;
        }

        var right = Right(viewDirection);
        levelShader.SetGlow(1f);
        foreach (var particle in signs.Particles(right))
        {
            var (r, g, b) = CryptWardenHealSigns.Colour(particle.Shade);
            var colour = new Color(r, g, b, (byte)255);
            if (particle.IsCross)
            {
                DrawCross(particle.Centre, particle.Size, right, colour);
            }
            else
            {
                ShadedBox.DrawGlowing(Matrix4x4.CreateTranslation(particle.Centre), new Vector3(particle.Size), colour);
            }
        }

        levelShader.SetGlow(0f);
    }

    // The level direction to the right of a viewer looking along `viewDirection`.
    private static Vector3 Right(Vector3 viewDirection)
    {
        var right = Vector3.Cross(viewDirection, Vector3.UnitY);
        return right.LengthSquared() > 1e-6f ? Vector3.Normalize(right) : Vector3.UnitX;
    }

    // A lying bar and the upright one, a third as thick as long.
    private static void DrawCross(Vector3 centre, float size, Vector3 right, Color colour)
    {
        var half = size / 2f;
        var thick = size / 6f;
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableBackfaceCulling();
        Rlgl.Begin(DrawMode.Quads);
        Rlgl.Color4ub(colour.R, colour.G, colour.B, colour.A);
        Bar(centre, right * half, Vector3.UnitY * thick);
        Bar(centre, right * thick, Vector3.UnitY * half);
        Rlgl.End();
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableBackfaceCulling();
    }

    private static void Bar(Vector3 centre, Vector3 across, Vector3 up)
    {
        Corner(centre - across - up);
        Corner(centre + across - up);
        Corner(centre + across + up);
        Corner(centre - across + up);
    }

    private static void Corner(Vector3 point) => Rlgl.Vertex3f(point.X, point.Y, point.Z);
}
