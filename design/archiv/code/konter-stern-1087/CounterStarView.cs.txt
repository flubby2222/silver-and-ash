using System.Numerics;
using Raylib_cs;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the star in the eyes of an enemy that can be countered (issue #1087; when and how big:
/// <see cref="Core.Presentation.CounterStar"/>): a flat star that faces the viewer, pale inside, with a blood-red rim - pale
/// against the dark, red against a wall in bright candlelight. Hard edges, two colours of the main palette, no halo; it
/// glows by itself. Call between BeginFigures and EndFigures.
/// </summary>
internal static class CounterStarView
{
    // From the middle to a tip: as wide as this share of the distance, so it looks the same from 8 m as from 3 m, but
    // never smaller than this many metres (near by it then grows with the enemy).
    private const float ReachPerMetre = 0.055f;
    private const float LeastReach = 0.17f;

    // Rows of assets/palette/hauptpalette.json: "Blutrot" 7 of 8, "Messing/Gold" 8 of 8.
    private static readonly Color Rim = new(225, 58, 48, 255);
    private static readonly Color Heart = new(238, 228, 160, 255);

    // The outlines, as shares of the reach: the four long tips (up, down, sides), the four short ones between, the notches.
    private static readonly Vector2[] RimOutline = Outline(1f, 0.56f, 0.3f);
    private static readonly Vector2[] HeartOutline = Outline(0.78f, 0.34f, 0.17f);

    /// <summary>
    /// Draws the star at <paramref name="size"/> (0: none) over the point <paramref name="eyes"/>, moved
    /// <paramref name="clear"/> metres towards the viewer so that the head it belongs to does not cover it.
    /// Without a <paramref name="shader"/> (the placeholders) the light of the room falls on it.
    /// </summary>
    public static void Draw(LevelShader? shader, Vector3 eyes, float size, float clear)
    {
        if (size <= 0f)
        {
            return;
        }

        // The camera as raylib has set it: the rows of the view are its axes (raylib keeps them as columns the other way round).
        var view = Rlgl.GetMatrixModelview();
        var right = new Vector3(view.M11, view.M12, view.M13);
        var up = new Vector3(view.M21, view.M22, view.M23);
        var back = new Vector3(view.M31, view.M32, view.M33);
        var viewer = -((right * view.M14) + (up * view.M24) + (back * view.M34));

        var way = viewer - eyes;
        var distance = way.Length();
        if (distance <= clear)
        {
            return;
        }

        var towards = way / distance;
        var centre = eyes + (towards * clear);
        var reach = MathF.Max(LeastReach, distance * ReachPerMetre) * size;
        shader?.SetGlow(1f);
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableBackfaceCulling();
        Fan(centre, right * reach, up * reach, RimOutline, Rim);
        Fan(centre + (towards * 0.01f), right * reach, up * reach, HeartOutline, Heart);
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableBackfaceCulling();
        shader?.SetGlow(0f);
    }

    private static Vector2[] Outline(float tip, float between, float notch) =>
        [.. Enumerable.Range(0, 16).Select(i =>
        {
            var (sin, cos) = MathF.SinCos(i * MathF.Tau / 16f);
            return new Vector2(cos, sin) * (i % 4 == 0 ? tip : i % 2 == 0 ? between : notch);
        })];

    private static void Fan(Vector3 centre, Vector3 right, Vector3 up, Vector2[] outline, Color colour)
    {
        Rlgl.Begin(DrawMode.Triangles);
        Rlgl.Color4ub(colour.R, colour.G, colour.B, colour.A);
        for (var i = 0; i < outline.Length; i++)
        {
            Corner(centre);
            Corner(At(outline[i]));
            Corner(At(outline[(i + 1) % outline.Length]));
        }

        Rlgl.End();

        Vector3 At(Vector2 point) => centre + (right * point.X) + (up * point.Y);
    }

    private static void Corner(Vector3 point) => Rlgl.Vertex3f(point.X, point.Y, point.Z);
}
