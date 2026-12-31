using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the flash in the eyes of an enemy that can be countered (issue #1087; when: <see cref="CounterStar"/>, its form:
/// <see cref="CounterStarShape"/>, the eyes: <see cref="EnemyEyes"/>): in every eye a small core with thin rays that faces the
/// viewer, all blood red (issue #1798): a darker rim, so it stands out against a pale head in bright light, and a brighter
/// heart, so it stands out against the dark. Hard edges, two colours of the main palette, no halo; it glows by itself. Call
/// between BeginFigures and EndFigures.
/// </summary>
internal static class CounterStarView
{
    // Both of the row "Blutrot" of assets/palette/hauptpalette.json: 5 of 8 and 7 of 8.
    private static readonly Color Rim = new(175, 25, 35, 255);
    private static readonly Color Heart = new(225, 58, 48, 255);

    /// <summary>
    /// Draws the flash at <paramref name="size"/> (0: none) in <paramref name="eyes"/>, given from the pivot of the head,
    /// whose place and turn is <paramref name="head"/>. It is moved <paramref name="clear"/> metres towards the viewer so that
    /// neither the head nor a raised arm covers it, and made smaller by as much: in the picture it stays on the eye.
    /// Without a <paramref name="shader"/> (the placeholders) the light of the room falls on it.
    /// </summary>
    public static void Draw(LevelShader? shader, EnemyEyes eyes, Matrix4x4 head, float size, float clear)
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

        // How big the figure itself is drawn (the stronger ghoul): part of the turn of its head.
        var scale = eyes.Scale * new Vector3(head.M21, head.M22, head.M23).Length();
        Span<Vector2> heart = stackalloc Vector2[CounterStarShape.Corners];
        Span<Vector2> rim = stackalloc Vector2[CounterStarShape.Corners];
        shader?.SetGlow(1f);
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableBackfaceCulling();
        for (var i = 0; i < eyes.Points.Count; i++)
        {
            var eye = Vector3.Transform(eyes.Points[i], head) - viewer;
            var other = Vector3.Transform(eyes.Points[eyes.Points.Count - 1 - i], head) - viewer;
            var distance = eye.Length();
            if (distance <= clear)
            {
                continue;
            }

            CounterStarShape.Outline(Seen(eye), Seen(other), distance, scale, size, heart, rim);
            var depth = Vector3.Dot(eye, back);
            var nearer = (distance - clear) / distance;
            Fan(eye, rim, depth, nearer, Rim);
            Fan(eye, heart, depth, nearer - 0.004f, Heart);
        }

        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableBackfaceCulling();
        shader?.SetGlow(0f);

        Vector2 Seen(Vector3 point) => new(Vector3.Dot(point, right), Vector3.Dot(point, up));

        // Round the eye, in the plane through it that faces the viewer, all of it then pulled towards the viewer.
        void Fan(Vector3 eye, ReadOnlySpan<Vector2> outline, float depth, float nearer, Color colour)
        {
            Rlgl.Begin(DrawMode.Triangles);
            Rlgl.Color4ub(colour.R, colour.G, colour.B, colour.A);
            for (var i = 0; i < outline.Length; i++)
            {
                Corner(eye);
                Corner(At(outline[i], depth));
                Corner(At(outline[(i + 1) % outline.Length], depth));
            }

            Rlgl.End();

            void Corner(Vector3 point)
            {
                var place = viewer + (point * nearer);
                Rlgl.Vertex3f(place.X, place.Y, place.Z);
            }
        }

        Vector3 At(Vector2 point, float depth) => (right * point.X) + (up * point.Y) + (back * depth);
    }
}
