using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the spark strikes of bullets in stone (issue #858, probe C "Funkenschlag"): the flat flash and the hole lying on the
/// surface, and the sparks, dust and splinters as small squares turned to the eye. All of it stands in the world where the
/// bullet hit and does not move with the player. Pure presentation - Core calculates the squares (<see cref="BulletStrikes"/>).
/// The squares shine with their own palette colour (no lantern, no light of the shot or of a strike on them); the fog still
/// covers them far away, and the depth test hides what is behind a wall or a floor.
/// </summary>
internal sealed class BulletStrikeView
{
    private readonly BulletStrikes _strikes = new();

    /// <summary>See <see cref="BulletStrikes.OnEvent(GameEvent, IReadOnlyList{Door}, Func{Door, DrawnSurface})"/>.</summary>
    public MarkPlace? OnEvent(GameEvent gameEvent, IReadOnlyList<Door> doors, Func<Door, DrawnSurface> drawnOf) =>
        _strikes.OnEvent(gameEvent, doors, drawnOf);

    public void Update(float frameSeconds) => _strikes.Step(frameSeconds);

    /// <summary>The place and the strength of the strongest light of the strikes now, for <see cref="LevelShader.SetStrikeLight"/>.</summary>
    public (Vector3 Position, float Strength) Light() => _strikes.Light();

    /// <summary>Draws all strikes. Call between BeginMode3D and EndMode3D, with the level shader active.</summary>
    public void Draw(LevelShader levelShader, Vector3 eye, Vector3 forward)
    {
        ArgumentNullException.ThrowIfNull(levelShader);
        if (_strikes.Strikes.Count == 0)
        {
            return;
        }

        var f = Vector3.Normalize(forward);
        var right = Vector3.Normalize(Vector3.Cross(f, Vector3.UnitY));
        var up = Vector3.Cross(right, f);
        Span<StrikeSquare> squares = stackalloc StrikeSquare[BulletStrike.ParticleCount];
        Span<StrikeSquare> hole = stackalloc StrikeSquare[BulletStrike.HoleSquareCount];
        Span<Vector3> corners = stackalloc Vector3[4];

        Rlgl.DrawRenderBatchActive();
        levelShader.SuspendMuzzleLight();
        levelShader.SetGlow(1f);

        // The holes and the flashes lie flat on the surface; they write depth, so that what lies behind them stays hidden.
        foreach (var strike in _strikes.Strikes)
        {
            var holeCount = strike.HoleSquares(hole);
            for (var index = 0; index < holeCount; index++)
            {
                var square = hole[index];
                var place = new Matrix4x4(
                    strike.Across.X, strike.Across.Y, strike.Across.Z, 0f,
                    strike.Up.X, strike.Up.Y, strike.Up.Z, 0f,
                    strike.Normal.X, strike.Normal.Y, strike.Normal.Z, 0f,
                    square.Centre.X, square.Centre.Y, square.Centre.Z, 1f);
                ShadedBox.DrawGlowing(place, new Vector3(square.Size, square.Size, 0.0001f), ColourOf(square.Shade));
            }

            for (var layer = 0; layer < 2; layer++)
            {
                if (strike.FlashLayer(layer, eye, corners) is { } shade)
                {
                    DrawFlatPolygon(corners, ColourOf(shade));
                }
            }
        }

        // The moving squares are painted in order over one another, without writing depth.
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableDepthMask();
        var facing = new Matrix4x4(
            right.X, right.Y, right.Z, 0f,
            up.X, up.Y, up.Z, 0f,
            f.X, f.Y, f.Z, 0f,
            0f, 0f, 0f, 1f);
        foreach (var strike in _strikes.Strikes)
        {
            var count = strike.Squares(eye, squares);
            for (var index = 0; index < count; index++)
            {
                var square = squares[index];
                var place = facing;
                place.Translation = square.Centre;
                ShadedBox.DrawGlowing(place, new Vector3(square.Size, square.Size, 0.0001f), ColourOf(square.Shade));
            }
        }

        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
        levelShader.SetGlow(0f);
        levelShader.ResumeMuzzleLight();
    }

    private static Color ColourOf(StrikeShade shade)
    {
        var (r, g, b) = BulletStrike.Colour(shade);
        return new Color(r, g, b, (byte)255);
    }

    // A flat convex polygon in one colour: a fan of triangles, each drawn from both sides so the winding does not matter.
    private static void DrawFlatPolygon(ReadOnlySpan<Vector3> points, Color colour)
    {
        Rlgl.Begin(DrawMode.Triangles);
        Rlgl.Color4ub(colour.R, colour.G, colour.B, colour.A);
        for (var corner = 1; corner < points.Length - 1; corner++)
        {
            Rlgl.Vertex3f(points[0].X, points[0].Y, points[0].Z);
            Rlgl.Vertex3f(points[corner].X, points[corner].Y, points[corner].Z);
            Rlgl.Vertex3f(points[corner + 1].X, points[corner + 1].Y, points[corner + 1].Z);
            Rlgl.Vertex3f(points[0].X, points[0].Y, points[0].Z);
            Rlgl.Vertex3f(points[corner + 1].X, points[corner + 1].Y, points[corner + 1].Z);
            Rlgl.Vertex3f(points[corner].X, points[corner].Y, points[corner].Z);
        }

        Rlgl.End();
    }
}
