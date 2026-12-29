using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Gorm's dead body as his view draws it (issue #1530): the last pose of his death on the model's triangles, moved out
/// of the stone as the view moves it.
/// </summary>
internal static class GormDeadBody
{
    private static readonly IReadOnlyDictionary<string, Vector3[]> Mesh =
        GlbVertices.TrianglesOfParts(File.ReadAllBytes(RepositoryFiles.Find("assets/models/gorm.glb")));

    /// <summary>The corners of the body in the world, three per triangle, for a Gorm who died at <paramref name="at"/>.</summary>
    public static Vector3[] Triangles(Level level, Vector3 at, Vector3 facing) =>
        LyingAt(at + GormCorpse.Slide(level, null, at, facing), facing);

    /// <summary>The same for a dead <paramref name="gorm"/> of a world, moved as his view moves him: by <see cref="Gorm.CorpseSlide"/>.</summary>
    public static Vector3[] Drawn(Gorm gorm) => LyingAt(gorm.Position + gorm.CorpseSlide, gorm.Facing);

    private static Vector3[] LyingAt(Vector3 lies, Vector3 facing)
    {
        var frames = new Matrix4x4[GormPose.BodyPartCount];
        GormDeath.Frames(GormDeath.LastTick, frames);
        var place = Matrix4x4.CreateRotationY(MathF.Atan2(facing.X, facing.Z)) * Matrix4x4.CreateTranslation(lies);
        return
        [
            .. Enumerable.Range(0, GormPose.BodyPartCount)
                .SelectMany(part => Mesh[GormPose.Parts[part].Name].Select(corner => Vector3.Transform(corner, frames[part] * place))),
        ];
    }

    /// <summary>True if, seen from above, any of the body lies over the square of half width <paramref name="half"/> round <paramref name="place"/>.</summary>
    public static bool LiesOver(Vector3[] body, Vector3 place, float half)
    {
        var centre = new Vector2(place.X, place.Z);
        for (var i = 0; i + 2 < body.Length; i += 3)
        {
            var (a, b, c) = (Flat(body[i]), Flat(body[i + 1]), Flat(body[i + 2]));
            if (!Apart(Vector2.UnitX, a, b, c, centre, half) && !Apart(Vector2.UnitY, a, b, c, centre, half)
                && !Apart(Across(a, b), a, b, c, centre, half) && !Apart(Across(b, c), a, b, c, centre, half)
                && !Apart(Across(c, a), a, b, c, centre, half))
            {
                return true;
            }
        }

        return false;

        static Vector2 Flat(Vector3 point) => new(point.X, point.Z);

        static Vector2 Across(Vector2 from, Vector2 to) => new(to.Y - from.Y, from.X - to.X);
    }

    // True if triangle and square do not overlap when both are projected onto the axis (separating axis).
    private static bool Apart(Vector2 axis, Vector2 a, Vector2 b, Vector2 c, Vector2 centre, float half)
    {
        if (axis == Vector2.Zero)
        {
            return false;
        }

        var (first, second, third) = (Vector2.Dot(a, axis), Vector2.Dot(b, axis), Vector2.Dot(c, axis));
        var middle = Vector2.Dot(centre, axis);
        var reach = half * (MathF.Abs(axis.X) + MathF.Abs(axis.Y));
        return MathF.Max(first, MathF.Max(second, third)) <= middle - reach
            || MathF.Min(first, MathF.Min(second, third)) >= middle + reach;
    }
}
