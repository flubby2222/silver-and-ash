using System.Numerics;

namespace SilverAndAsh.Game.Rendering.Roar;

/// <summary>
/// One block of a ring of the pressure wave: where its centre is in the room, the three directions of its sides (along the
/// ring, away from the ring's axis, along the way of the wave), its size in metres in that order and its step of the stone ramp.
/// </summary>
internal readonly record struct RoarBlock(Vector3 Position, Vector3 Tangent, Vector3 Radial, Vector3 Axis, Vector3 Size, int StoneStep);

/// <summary>
/// The pressure wave of Gorm's roar (issue #1240) as geometry in the room, without a window: a ring is a circle of blocks
/// standing across the way of the wave, centred on that way, so a pillar or a wall hides it by depth like any other object and
/// the weapon in the hand is drawn over it. Per ring: a bright front band, behind it on every second block a veil, behind that
/// on the others a dark shadow band. Presentation only.
/// </summary>
internal static class RoarShell
{
    /// <summary>The blocks of <paramref name="ring"/> made of <paramref name="segments"/> blocks per band.</summary>
    public static IEnumerable<RoarBlock> Blocks(RoarRing ring, int segments, float width)
    {
        var side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, ring.Axis));
        var front = RoarColours.Front[Math.Min((int)(ring.Life * RoarColours.Front.Count), RoarColours.Front.Count - 1)];
        var length = 2f * MathF.PI * ring.Radius / segments * 1.08f;
        for (var i = 0; i < segments; i++)
        {
            var angle = 2f * MathF.PI * i / segments;
            var radial = (MathF.Cos(angle) * Vector3.UnitY) + (MathF.Sin(angle) * side);
            var tangent = (-MathF.Sin(angle) * Vector3.UnitY) + (MathF.Cos(angle) * side);
            var at = ring.Centre + (radial * (ring.Radius - (width / 2f)));

            yield return new RoarBlock(at, tangent, radial, ring.Axis, new Vector3(length, width, ring.Thickness * 0.3f), front);
            if (i % 2 == 0)
            {
                yield return new RoarBlock(at - (ring.Axis * ring.Thickness * 0.3f), tangent, radial, ring.Axis, new Vector3(length, width * 1.3f, ring.Thickness * 0.3f), RoarColours.Veil);
            }
            else
            {
                yield return new RoarBlock(at - (ring.Axis * ring.Thickness * 0.7f), tangent, radial, ring.Axis, new Vector3(length, width * 1.3f, ring.Thickness * 0.3f), RoarColours.Shadow);
            }
        }
    }
}
