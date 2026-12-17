using System.Numerics;

namespace SilverAndAsh.Game.Rendering.Roar;

/// <summary>One flat four-cornered face of a ring of the pressure wave, corners in order round the face.</summary>
internal readonly record struct RoarQuad(Vector3 A, Vector3 B, Vector3 C, Vector3 D);

/// <summary>
/// The pressure wave of Gorm's roar (issue #1240) as geometry in the room, without a window: one ring is ONE closed body,
/// a flat band (a polygon with few corners, as the style allows) standing across the way of the wave and centred on that way.
/// It is built from faces that meet exactly at their edges and are drawn in one colour, so no single pieces or joints show.
/// A pillar or a wall hides it by depth like any other object and the weapon in the hand is drawn over it. Presentation only.
/// </summary>
internal static class RoarShell
{
    /// <summary>
    /// The step of the wave colours (<see cref="RoarColours.Wave"/>) a ring has at its age: it darkens as the wave dies.
    /// </summary>
    public static int StepOf(RoarRing ring) =>
        RoarColours.Front[Math.Min((int)(ring.Life * RoarColours.Front.Count), RoarColours.Front.Count - 1)];

    /// <summary>
    /// The faces of the band of <paramref name="ring"/>: <paramref name="segments"/> corners round, <paramref name="width"/>
    /// metres reaching inwards from the ring's radius, as deep along the way as a fifth of the ring's thickness, but never deeper than wide. Four faces
    /// per corner: front, back, outer wall, inner wall.
    /// </summary>
    public static IReadOnlyList<RoarQuad> Band(RoarRing ring, int segments, float width)
    {
        var side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, ring.Axis));
        var half = MathF.Min(ring.Thickness * 0.1f, width / 2f);
        var outer = ring.Radius;
        var inner = MathF.Max(ring.Radius - width, 0f);
        Vector3 Point(int index, float radius, float depth)
        {
            var angle = 2f * MathF.PI * (index % segments) / segments;
            var radial = (MathF.Cos(angle) * Vector3.UnitY) + (MathF.Sin(angle) * side);
            return ring.Centre + (radial * radius) + (ring.Axis * depth);
        }

        var quads = new List<RoarQuad>(segments * 4);
        for (var i = 0; i < segments; i++)
        {
            quads.Add(new RoarQuad(Point(i, outer, half), Point(i + 1, outer, half), Point(i + 1, inner, half), Point(i, inner, half)));
            quads.Add(new RoarQuad(Point(i, outer, -half), Point(i + 1, outer, -half), Point(i + 1, inner, -half), Point(i, inner, -half)));
            quads.Add(new RoarQuad(Point(i, outer, -half), Point(i + 1, outer, -half), Point(i + 1, outer, half), Point(i, outer, half)));
            quads.Add(new RoarQuad(Point(i, inner, -half), Point(i + 1, inner, -half), Point(i + 1, inner, half), Point(i, inner, half)));
        }

        return quads;
    }
}
