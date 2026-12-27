using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the impacts of counters (issue #1087, <see cref="CounterSparks"/>): the flash turned to the eye and the sparks as hard squares.
/// They shine with their own palette colour; walls hide them, the body they come from does not.
/// </summary>
internal static class CounterSparksView
{
    // So much closer to the eye than they are, and as much smaller, so that the body does not cover them.
    private const float Clear = 0.4f;

    /// <summary>Call between BeginFigures and EndFigures, before the weapons.</summary>
    public static void Draw(CounterSparks sparks, LevelShader levelShader, Vector3 eye, Vector3 forward)
    {
        if (sparks.Count == 0)
        {
            return;
        }

        var f = Vector3.Normalize(forward);
        var right = Vector3.Normalize(Vector3.Cross(f, Vector3.UnitY));
        var up = Vector3.Cross(right, f);
        Span<Vector2> corners = stackalloc Vector2[CounterSparks.FlashCorners];
        Span<CounterSpark> squares = stackalloc CounterSpark[CounterSparks.SquareCount];
        Rlgl.DrawRenderBatchActive();
        levelShader.SuspendMuzzleLight();
        levelShader.SetGlow(1f);
        Rlgl.DisableBackfaceCulling();
        Rlgl.DisableDepthMask();
        for (var i = 0; i < sparks.Count; i++)
        {
            for (var layer = 0; layer < CounterSparks.FlashLayers; layer++)
            {
                if (sparks.FlashLayer(i, layer, corners, out var place) is { } shade)
                {
                    DrawFlash(place, corners, shade);
                }
            }

            foreach (var square in squares[..sparks.Squares(i, squares)])
            {
                DrawSquare(square);
            }
        }

        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
        Rlgl.EnableBackfaceCulling();
        levelShader.SetGlow(0f);
        levelShader.ResumeMuzzleLight();

        void DrawFlash(Vector3 place, ReadOnlySpan<Vector2> outline, CounterShade shade)
        {
            Begin(shade);
            for (var corner = 0; corner < outline.Length; corner++)
            {
                Vertex(place);
                Vertex(At(place, outline[corner]));
                Vertex(At(place, outline[(corner + 1) % outline.Length]));
            }

            Rlgl.End();
        }

        void DrawSquare(CounterSpark spark)
        {
            var half = spark.Size / 2f;
            Begin(spark.Shade);
            foreach (var (x, y) in (ReadOnlySpan<(float, float)>)[(-half, -half), (half, -half), (half, half), (-half, -half), (half, half), (-half, half)])
            {
                Vertex(At(spark.Centre, new Vector2(x, y)));
            }

            Rlgl.End();
        }

        Vector3 At(Vector3 place, Vector2 step) => place + (right * step.X) + (up * step.Y);

        void Vertex(Vector3 point)
        {
            var away = point - eye;
            var distance = away.Length();
            var drawn = eye + (away * (MathF.Max(distance - Clear, distance * 0.4f) / distance));
            Rlgl.Vertex3f(drawn.X, drawn.Y, drawn.Z);
        }
    }

    private static void Begin(CounterShade shade)
    {
        var (r, g, b) = CounterSparks.Colour(shade).Colour;
        Rlgl.Begin(DrawMode.Triangles);
        Rlgl.Color4ub(r, g, b, 255);
    }
}
