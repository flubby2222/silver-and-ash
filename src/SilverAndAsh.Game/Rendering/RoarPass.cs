using System.Numerics;
using SilverAndAsh.Game.Rendering.Roar;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the roar of Gorm (issue #1240) in the world's figure pass: the falling dust, chips and floor dust as flat
/// stone-coloured cubes, and the rings of the pressure wave as blocks (<see cref="RoarShell"/>). Everything is real geometry with
/// depth: pillars and walls hide it, and the weapon in the hand, drawn later with a depth of its own, lies over it. What and
/// when comes from <see cref="RoarEffect"/>; this class only draws. Needs the window and the camera set.
/// </summary>
internal static class RoarPass
{
    public static void Draw(RoarEffect roar)
    {
        ArgumentNullException.ThrowIfNull(roar);
        foreach (var piece in roar.Debris)
        {
            var colour = PaletteColour.Opaque(RoarColours.Of(piece.StoneStep));
            ShadedBox.DrawGlowing(Matrix4x4.CreateTranslation(piece.Position), new Vector3(piece.Size), colour);
        }

        foreach (var ring in roar.Rings)
        {
            foreach (var block in RoarShell.Blocks(ring, RoarProfile.Phase2.RingSegments, RoarProfile.Phase2.RingWidth))
            {
                ShadedBox.DrawGlowing(Placed(block), block.Size, PaletteColour.Opaque(RoarColours.Of(block.StoneStep)));
            }
        }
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
