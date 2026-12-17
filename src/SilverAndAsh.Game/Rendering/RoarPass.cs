using System.Numerics;
using SilverAndAsh.Game.Rendering.Roar;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the roar of Gorm (issue #1240) in the world's figure pass: the falling dust, chips and floor dust as flat
/// stone-coloured cubes, and the rings of the pressure wave as thin grey-white dashed blocks (<see cref="RoarShell"/>). Everything is real geometry with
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
        levelShader.SetGlow(1f);
        foreach (var ring in roar.Rings)
        {
            // Thinner as it dies and thinner where it is close to the eye, so a near ring does not look like a stone hoop.
            var profile = RoarProfile.Phase2;
            var near = Math.Clamp(Vector3.Distance(ring.Centre, eye) / profile.RingNearMetres, profile.RingNearShare, 1f);
            var width = profile.RingWidth * near * (1f - (profile.RingThinning * ring.Life));
            foreach (var block in RoarShell.Blocks(ring, profile.RingSegments, width))
            {
                ShadedBox.DrawGlowing(Placed(block), block.Size, PaletteColour.Opaque(RoarColours.OfWave(block.Step)));
            }
        }

        levelShader.SetGlow(0f);
    }

    // Local x along the ring, y away from the axis, z along the way. The box is the same from both sides, so the axis is turned
    // round when the three directions would mirror it.
    private static Matrix4x4 Placed(RoarBlock block)
    {
        var axis = Vector3.Dot(Vector3.Cross(block.Tangent, block.Radial), block.Axis) < 0f ? -block.Axis : block.Axis;
        return new Matrix4x4(
            block.Tangent.X, block.Tangent.Y, block.Tangent.Z, 0f,
            block.Radial.X, block.Radial.Y, block.Radial.Z, 0f,
            axis.X, axis.Y, axis.Z, 0f,
            block.Position.X, block.Position.Y, block.Position.Z, 1f);
    }
}
