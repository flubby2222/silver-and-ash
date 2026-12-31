using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The hit reaction of the crossbow skeleton (issue #1686, picture only): a stiff board. Pelvis and chest tip as one piece on
/// straight legs, the crossbow swings aside with them, the skull lolls after and the jaw clacks. It has no swing of its own:
/// the tremble of issue #1529 is its only shake. Amounts only; when and how far says <see cref="HitRecoilProfile.Skeleton"/>.
/// </summary>
public static class SkeletonRecoilPose
{
    /// <summary>A heavy blow or a shot of the rifle throws it this much further.</summary>
    public const float HeavyStrength = 1.4f;

    /// <summary>What the pose of <paramref name="r"/> changes, without the kick of a further hit (<see cref="Kick"/>).</summary>
    public static SkeletonPosture Change(in RecoilFrame r, float strength)
    {
        if (!r.Active)
        {
            return default;
        }

        var b = r.Body * strength;
        var h = r.Head * strength;
        var (px, pz) = (r.Push.X, r.Push.Z);
        var s = r.Side * (1f - MathF.Min(1f, MathF.Abs(px)));     // from the front or behind: one side or the other
        var fold = MathF.Abs(px);                                  // from the side: bent back rigidly
        return new SkeletonPosture
        {
            Hip = new(px * 0.055f * b, -0.012f * MathF.Abs(b), pz * 0.055f * b),
            HipTurn = new((((pz < 0f ? 14f : 16f) * pz) - (19f * fold)) * b, ((-14f * px) + (20f * s)) * b, ((-15f * px) - (10f * s)) * b),
            ChestTurn = new(((4f * pz) - (13f * fold)) * b, ((-6f * px) + (12f * s)) * b, -4f * s * b),
            HeadTurn = new(((pz < 0f ? -34f : -30f) + (-12f * fold)) * h, -26f * s * h, ((26f * px) + (24f * s)) * h),
            Jaw = 24f * MathF.Max(0f, b),
            Stock = new(((px * 0.03f) + (s * 0.06f)) * b, ((0.09f * fold) - 0.02f) * b, pz * 0.04f * b),
            StockTurn = new((-10f - (22f * fold)) * h, ((6f * px) + (10f * s)) * h, ((-14f * px) - (26f * s)) * h),
            StockWithChest = MathF.Max(0f, b),                     // the crossbow goes with the chest it is thrown with
            LeftHand = new(px * 0.12f * h, 0f, pz * 0.14f * h),
        };
    }

    /// <summary>The short kick every further hit gives on top: the skull to one side and the other in turn, the jaw clacks.</summary>
    public static SkeletonPosture Kick(in RecoilFrame r, float strength) => r.Active
        ? new SkeletonPosture { HeadTurn = new(0f, 0f, 14f * r.Side * r.Kick * strength), Jaw = 14f * r.Kick * strength }
        : default;
}
