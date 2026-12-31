using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the breath before a strike (<see cref="ChestBreath"/>): the cone out of the cells of the rays, and the two trails.
/// Opaque dots with hard edges, no blending: brighter only by more dots or a lighter colour. Call unlit, inside the reveal.
/// </summary>
internal static class ChestBreathView
{
    // Metres between two dots of a trail: a cell of air between them.
    private const float TrailSpacing = 0.05f;

    public static void Draw(Matrix4x4 yaw, Color colour, ItemTier tier, int stage, float progress, Vector3 camera)
    {
        var strength = ChestBreath.Strength(tier, stage);
        Rlgl.Begin(DrawMode.Quads);
        for (var ray = 0; ray < ChestBreath.ConeRays(strength); ray++)
        {
            DrawConeRay(yaw, colour, strength, ray, ChestBreath.Span(tier, stage), progress);
        }

        DrawTrail(yaw, colour, strength, 0, progress, camera);
        DrawTrail(yaw, colour, strength, 1, progress, camera);
        Rlgl.End();
    }

    // One ray of the cone, in the plane of the other rays: like a ray of a strike, with gaps that run down into the chest.
    private static void DrawConeRay(Matrix4x4 yaw, Color colour, int strength, int ray, int span, float progress)
    {
        var angle = ChestBreath.ConeAngle(strength, ray);
        var along = new Vector3(MathF.Sin(angle), MathF.Cos(angle), 0f);
        var across = new Vector3(MathF.Cos(angle), -MathF.Sin(angle), 0f);
        var width = ChestBreath.ConeWidth(strength);
        var columns = Math.Max(1, (int)(width / ChestBreath.Cell));
        var fullRows = ChestBreath.ConeFullRows(strength, ray);
        var rows = (int)(fullRows * ChestBreath.ConeShare(progress));
        var foot = (ray - (ChestBreath.ConeRays(strength) / 2)) * 0.012f;
        var origin = new Vector3(foot, ChestRevealView.PlaneTop + 0.012f, ChestRevealView.RayDepth - (0.008f * ray));
        for (var row = 0; row < rows; row++)
        {
            if (ChestBreath.InGap(span, progress, ray, row))
            {
                continue;
            }

            var density = ChestBreath.ConeDensity(row, rows, fullRows);
            for (var column = 0; column < columns; column++)
            {
                var u = columns == 1 ? 0f : ((column / (float)(columns - 1)) * 2f) - 1f;
                if (density * (1f - (0.35f * MathF.Abs(u))) * 16f <= ChestRevealView.Bayer[row & 3, column & 3])
                {
                    continue;
                }

                var paint = MathF.Abs(u) < 0.35f ? ChestRevealView.Mix(colour, 0.55f) : colour;
                ChestRevealView.Cell2(yaw, origin + (along * ((row + 0.5f) * ChestBreath.Cell)) + (across * (u * width * 0.5f)), paint);
            }
        }
    }

    // A short chain of single cells behind the head of a trail, the head two or three cells wide. Past the end of the path
    // the chain goes into the chest dot by dot.
    private static void DrawTrail(Matrix4x4 yaw, Color colour, int strength, int side, float progress, Vector3 camera)
    {
        var board = Board.Facing(yaw, camera);
        var head = ChestBreath.TrailHead(progress);
        Span<Vector3> dots = stackalloc Vector3[ChestBreath.TrailDots(strength)];
        var count = Chain(yaw, strength, side, head, dots);
        for (var dot = count - 1; dot >= 0; dot--)
        {
            if (head - (dot * 0.045f) >= 1f)
            {
                continue;
            }

            var (column, row, depth) = board.Place(dots[dot]);
            var edge = dot == 0 ? (depth > 0f ? 3 : 2) : (depth > 0f && dot < 4 ? 2 : 1);
            var paint = ChestRevealView.Mix(colour, dot == 0 ? 0.8f : 0.55f);
            for (var x = 0; x < edge; x++)
            {
                for (var y = 0; y < edge; y++)
                {
                    board.Put(column + x - (edge / 2), row + y, depth, paint);
                }
            }
        }
    }

    // The places of the dots on the path behind the head, each TrailSpacing from the one before, the head first.
    private static int Chain(Matrix4x4 yaw, int strength, int side, float head, Span<Vector3> dots)
    {
        Vector3 At(float along)
        {
            var (x, y, z) = ChestBreath.TrailAt(strength, side, along);
            return Vector3.Transform(new Vector3(x, ChestRevealView.PlaneTop + 0.015f + y, 0.04f + z), yaw);
        }

        var along = Math.Min(head, 1f);
        var count = 0;
        dots[count++] = At(along);
        while (count < dots.Length && along > 0f)
        {
            along = Math.Max(0f, along - 0.004f);
            var at = At(along);
            if (Vector3.Distance(at, dots[count - 1]) >= TrailSpacing)
            {
                dots[count++] = at;
            }
        }

        return count;
    }

    // A grid of cells that stands upright over the mouth of the chest, turned to the eye: the trails move on it in whole
    // cells, so their dots never creep when the player walks round the chest.
    private readonly record struct Board(Vector3 Mouth, Vector3 Across, Vector3 Near)
    {
        public static Board Facing(Matrix4x4 yaw, Vector3 camera)
        {
            var mouth = Vector3.Transform(new Vector3(0f, ChestRevealView.PlaneTop + 0.008f, 0.04f), yaw);
            var near = camera - mouth;
            near.Y = 0f;
            near = near.LengthSquared() > 1e-6f ? Vector3.Normalize(near) : Vector3.UnitZ;
            return new Board(mouth, Vector3.Normalize(Vector3.Cross(Vector3.UnitY, near)), near);
        }

        // The cell in column `column` and row `row` (0 at the mouth), `depth` metres towards the eye; both windings.
        public void Put(int column, int row, float depth, Color paint)
        {
            const float Edge = ChestBreath.Cell;
            var centre = Mouth + (Across * (column * Edge)) + new Vector3(0f, (row + 0.5f) * Edge, 0f) + (Near * depth);
            var side = Across * (Edge * 0.5f);
            var up = new Vector3(0f, Edge * 0.5f, 0f);
            Rlgl.Color4ub(paint.R, paint.G, paint.B, paint.A);
            Span<Vector3> corners = [centre - side - up, centre + side - up, centre + side + up, centre - side + up];
            for (var pass = 0; pass < 2; pass++)
            {
                for (var index = 0; index < 4; index++)
                {
                    var corner = corners[pass == 0 ? index : 3 - index];
                    Rlgl.Vertex3f(corner.X, corner.Y, corner.Z);
                }
            }
        }

        // Where a point of the world lies on the grid: column, row and depth (never in the plane of the grid itself).
        public (int Column, int Row, float Depth) Place(Vector3 at)
        {
            var away = at - Mouth;
            var depth = Vector3.Dot(away, Near);
            depth = depth < 0f ? Math.Min(depth, -0.02f) : Math.Max(depth, 0.02f);
            return ((int)MathF.Round(Vector3.Dot(away, Across) / ChestBreath.Cell), (int)MathF.Floor(away.Y / ChestBreath.Cell), depth);
        }
    }
}
