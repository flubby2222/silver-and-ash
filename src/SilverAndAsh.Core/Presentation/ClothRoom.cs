using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How far the cloth at the hips of the crossbow skeleton has to swing out of the way of its legs (issue #334): seen from
/// the cloth's seam, the leg bones may not stand farther out than the cloth hangs.
/// </summary>
internal static class ClothRoom
{
    // Half the thickness of a leg bone with its knee, and the length of the cloth.
    private const float BoneRadius = 0.062f;
    private const float ClothLength = 0.55f;
    private const int Samples = 8;

    /// <summary>Degrees the apron has to swing forward.</summary>
    public static float Apron(ReadOnlySpan<BonePlacement> bones) => MathF.Max(
        0f,
        MathF.Max(
            Widest(bones, CrossbowSkeletonBones.ThighRight, CrossbowSkeletonBones.Apron, Vector3.UnitZ),
            Widest(bones, CrossbowSkeletonBones.ThighLeft, CrossbowSkeletonBones.Apron, Vector3.UnitZ)));

    /// <summary>Degrees the flap at the side has to swing outwards.</summary>
    public static float Flap(ReadOnlySpan<BonePlacement> bones, bool left) => left
        ? MathF.Max(0f, Widest(bones, CrossbowSkeletonBones.ThighLeft, CrossbowSkeletonBones.FlapLeft, Vector3.UnitX))
        : MathF.Max(0f, Widest(bones, CrossbowSkeletonBones.ThighRight, CrossbowSkeletonBones.FlapRight, -Vector3.UnitX));

    private static float Widest(ReadOnlySpan<BonePlacement> bones, int thigh, int cloth, Vector3 outwards)
    {
        var back = Quaternion.Conjugate(bones[CrossbowSkeletonBones.Hips].Turn);
        var seam = bones[cloth].Place;
        var widest = float.NegativeInfinity;
        for (var bone = thigh; bone <= thigh + 1; bone++)
        {
            for (var i = 0; i <= Samples; i++)
            {
                var point = Vector3.Transform(Vector3.Lerp(bones[bone].Place, bones[bone + 1].Place, (float)i / Samples) - seam, back);
                var distance = MathF.Sqrt((point.Y * point.Y) + MathF.Pow(Vector3.Dot(point, outwards), 2f));
                if (distance is < 0.06f or > ClothLength)
                {
                    continue;
                }

                // The bone is a round bar: from the seam it reaches out by its half thickness.
                var angle = MathF.Atan2(Vector3.Dot(point, outwards), -point.Y) + MathF.Asin(MathF.Min(1f, BoneRadius / distance));
                widest = MathF.Max(widest, angle * 180f / MathF.PI);
            }
        }

        return widest;
    }
}
