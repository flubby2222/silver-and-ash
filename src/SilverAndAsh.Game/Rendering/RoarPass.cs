using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Game.Rendering.Roar;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the roar of Gorm (issue #1240) in the world's figure pass: the falling dust, chips and floor dust as flat
/// stone-coloured cubes, and the rings of the pressure wave as thin grey-white closed bands, one body per ring (<see cref="RoarShell"/>). Everything is real geometry with
/// depth: pillars and walls hide it, and the weapon in the hand, drawn later with a depth of its own, lies over it. What and
/// when comes from <see cref="RoarEffect"/>; this class only draws. Needs the window and the camera set.
/// </summary>
internal static class RoarPass
{
    public static void Draw(RoarEffect roar, LevelShader levelShader, Vector3 eye)
    {
        ArgumentNullException.ThrowIfNull(roar);
        foreach (var piece in roar.Debris)
        {
            var colour = PaletteColour.Opaque(RoarColours.Of(piece.StoneStep));
            ShadedBox.DrawGlowing(Matrix4x4.CreateTranslation(piece.Position), new Vector3(piece.Size), colour);
        }

        // The wave shines by itself: the lantern does not darken it, only the fog far away does (it keeps its grey-white).
        // Every ring is one body in one colour; its faces are seen from both sides, so no face is culled.
        levelShader.SetGlow(1f);
        Rlgl.DisableBackfaceCulling();
        foreach (var ring in roar.Rings)
        {
            // Thinner as it dies and thinner where it is close to the eye, so a near ring does not look like a stone hoop.
            var profile = RoarProfile.Phase2;
            var near = Math.Clamp(Vector3.Distance(ring.Centre, eye) / profile.RingNearMetres, profile.RingNearShare, 1f);
            var width = profile.RingWidth * near * (1f - (profile.RingThinning * ring.Life));
            var colour = PaletteColour.Opaque(RoarColours.OfWave(RoarShell.StepOf(ring)));
            Rlgl.Begin(DrawMode.Quads);
            Rlgl.Color4ub(colour.R, colour.G, colour.B, colour.A);
            foreach (var quad in RoarShell.Band(ring, profile.RingSegments, width))
            {
                Rlgl.Vertex3f(quad.A.X, quad.A.Y, quad.A.Z);
                Rlgl.Vertex3f(quad.B.X, quad.B.Y, quad.B.Z);
                Rlgl.Vertex3f(quad.C.X, quad.C.Y, quad.C.Z);
                Rlgl.Vertex3f(quad.D.X, quad.D.Y, quad.D.Z);
            }

            Rlgl.End();
        }

        Rlgl.EnableBackfaceCulling();
        levelShader.SetGlow(0f);
    }
}
