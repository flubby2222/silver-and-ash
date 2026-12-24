using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>What the hit reaction adds to the bat's figure: turned about its long axis (degrees) and moved in its own space.</summary>
public readonly record struct BatRecoil(float RollDegrees, Vector3 Move);

/// <summary>
/// PROBE (issue #1022, not for main): the hit reaction of the bat, on top of the angles it has anyway (the wing beat goes on
/// underneath). A: the wings flip like an umbrella in a gust, nose up. B: it half rolls away with the wing of that side folded.
/// </summary>
public static class BatRecoilPose
{
    private static readonly BatAngles Umbrella = new(35f, 25f, -35f, 55f, -60f, 15f, 10f);
    private static readonly BatAngles Folded = new(10f, -10f, -25f, -45f, -55f, 35f, 30f);
    private static readonly BatAngles Flung = new(10f, -10f, -25f, 50f, 15f, -5f, 0f);

    /// <summary>
    /// Writes the turns of the parts and returns the roll and move of the figure. <paramref name="push"/> points away from the
    /// attacker in the bat's own space.
    /// </summary>
    public static BatRecoil Pose(BatAngles angles, HitRecoil recoil, RecoilVariant variant, Vector3 push, Span<Matrix4x4> turns)
    {
        ArgumentNullException.ThrowIfNull(recoil);
        var e = recoil.Body(variant);
        var h = recoil.Head(variant);
        var k = recoil.Kick;
        var side = recoil.Side;
        var p = push.LengthSquared() > 1e-8f ? Vector3.Normalize(push) : new Vector3(0f, 0f, -1f);
        BatAngles left;
        BatAngles right;
        float roll;
        Vector3 move;
        if (variant == RecoilVariant.A)
        {
            var peak = BatAngles.Blend(angles, Umbrella, e) with { Head = float.Lerp(angles.Head, Umbrella.Head, h) };
            var kicked = peak with { InnerUp = peak.InnerUp + (k * 20f), Head = peak.Head + (k * 15f) };
            left = right = kicked;
            roll = (-25f * p.X * e) + (18f * side * k);
            move = (p * (0.07f * e)) + new Vector3(0f, (-0.04f * e) - (0.03f * k), 0f);
        }
        else
        {
            var way = MathF.Abs(p.X) > 0.4f ? MathF.Sign(p.X) : side;
            roll = (-45f * way * e) - (14f * way * k);
            // Negative roll lowers the +x side: that wing folds.
            var foldPositive = way > 0f;
            left = BatAngles.Blend(angles, foldPositive ? Flung : Folded, e);
            right = BatAngles.Blend(angles, foldPositive ? Folded : Flung, e);
            left = left with { Head = float.Lerp(angles.Head, Folded.Head, h), InnerUp = left.InnerUp + (k * 14f) };
            right = right with { InnerUp = right.InnerUp + (k * 14f) };
            move = (p * (0.06f * e)) + new Vector3(0f, (-0.08f * e) - (0.02f * k), 0f);
        }

        Span<Matrix4x4> other = stackalloc Matrix4x4[BatPose.Parts.Count];
        BatPose.Turns(left, turns);
        BatPose.Turns(right with { Split = left.Split }, other);
        turns[4] = other[4];
        turns[6] = other[6];
        return new BatRecoil(roll, move);
    }
}
