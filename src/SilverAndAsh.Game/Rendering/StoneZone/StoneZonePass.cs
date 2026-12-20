using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Game.Rendering.Roar;

namespace SilverAndAsh.Game.Rendering.StoneZone;

/// <summary>
/// Draws the landing zones of Gorm's falling stones on the floor (issue #1045): for each stone one disc that fills up and
/// one ring at the edge of the zone, in the colours of <see cref="StoneZoneLook"/>. They shine by themselves, so the lantern
/// does not darken them on the dark floor (only the fog far away does). Real flat geometry with depth: pillars and walls hide
/// it. Where, how big and how far along comes from <see cref="Gorm.Stones"/> and <see cref="Gorm.StoneReach"/>; this class
/// only draws. Needs the window and the camera set.
/// </summary>
internal static class StoneZonePass
{
    public static void Draw(Gorm gorm, LevelShader levelShader)
    {
        ArgumentNullException.ThrowIfNull(gorm);
        ArgumentNullException.ThrowIfNull(levelShader);
        var stones = gorm.Stones.ToList();
        if (stones.Count == 0)
        {
            return;
        }

        // The zones are seen from both sides and raylib draws the collected triangles only at the next flush, so the batch
        // is flushed before culling goes off and again before it goes on (as in RoarPass).
        levelShader.SetGlow(1f);
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableBackfaceCulling();
        foreach (var stone in stones)
        {
            var disc = PaletteColour.Opaque(RoarColours.Of(StoneZoneLook.DiscStep(stone.Progress)));
            Rlgl.Begin(DrawMode.Triangles);
            Rlgl.Color4ub(disc.R, disc.G, disc.B, disc.A);
            foreach (var triangle in StoneZoneLook.Disc(stone.At, StoneZoneLook.DiscRadius(gorm.StoneReach, stone.Progress)))
            {
                Rlgl.Vertex3f(triangle.A.X, triangle.A.Y, triangle.A.Z);
                Rlgl.Vertex3f(triangle.B.X, triangle.B.Y, triangle.B.Z);
                Rlgl.Vertex3f(triangle.C.X, triangle.C.Y, triangle.C.Z);
            }

            Rlgl.End();

            var rim = PaletteColour.Opaque(RoarColours.OfWave(StoneZoneLook.RimStep(stone.Progress)));
            Rlgl.Begin(DrawMode.Quads);
            Rlgl.Color4ub(rim.R, rim.G, rim.B, rim.A);
            foreach (var quad in StoneZoneLook.Rim(stone.At, gorm.StoneReach))
            {
                Rlgl.Vertex3f(quad.A.X, quad.A.Y, quad.A.Z);
                Rlgl.Vertex3f(quad.B.X, quad.B.Y, quad.B.Z);
                Rlgl.Vertex3f(quad.C.X, quad.C.Y, quad.C.Z);
                Rlgl.Vertex3f(quad.D.X, quad.D.Y, quad.D.Z);
            }

            Rlgl.End();
        }

        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableBackfaceCulling();
        levelShader.SetGlow(0f);
    }
}
