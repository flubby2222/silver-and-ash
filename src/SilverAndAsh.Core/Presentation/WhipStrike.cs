namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The arm's part of a whip strike (issue #1379, the accepted round 9), one per pair of hands: the whip is light, the arm cocks,
/// throws, jerks back at the crack and then hangs after the falling lash. The lash itself: <see cref="WhipLash"/>. Only the
/// picture: <c>Core</c>'s rules deal the damage in the tick of the swing, as for every melee weapon.
/// </summary>
public sealed class WhipStrike
{
    // One stretch of the strike: until which share of the swing, how it is gone through, and to which pose.
    private readonly record struct Stretch(float Until, Func<float, float> Way, ArmSwing Pose);

    private const float CockedUntil = 0.16f;

    /// <summary>Fully drawn back for a charged strike.</summary>
    public static ArmSwing Drawn { get; } = new(-12.8f, 15.1f, -19.3f, new(0.024f, -0.135f, 0.08f), 0.961f);

    private static readonly ArmSwing Cock = new(-17.8f, 5.3f, -9.3f, new(-0.016f, -0.104f, 0.107f), 0.968f);
    private static readonly ArmSwing Throw = new(19.4f, -8.7f, 7.3f, new(0.031f, 0.051f, 0.026f), 1.043f);
    private static readonly ArmSwing Crack = new(8.1f, -10.5f, -2.8f, new(0.041f, 0.019f, 0.036f), 1.024f);
    private static readonly ArmSwing Drop = new(22.4f, -18.3f, -0.5f, new(-0.005f, 0.009f, 0.135f), 0.839f);

    // After the cocking: thrown, held a moment, the crack where the wrist stops dead at HoldEnd and jerks back, then dropped.
    private static readonly Stretch[] Thrown =
    [
        new(0.32f, u => u * u, Throw),
        new(WeaponPose.HoldEnd, ArmSwing.Soft, ArmSwing.Lerp(Throw, Crack, 0.25f)),
        new(0.46f, ArmSwing.Out, Crack),
        new(0.68f, ArmSwing.Soft, Drop),
    ];

    private ArmSwing _from = ArmSwing.Rest;
    private float _charged;

    /// <summary>The pose as of the last <see cref="Step"/>.</summary>
    public ArmSwing Pose { get; private set; } = ArmSwing.Rest;

    /// <summary>A swing begins, from the pose the arm is in. <paramref name="windUp"/>: how far it is drawn back (0 to 1).</summary>
    public void Begin(float windUp)
    {
        _from = Pose;
        _charged = ArmSwing.Charged(windUp);
    }

    /// <summary>Puts the arm where it is when <paramref name="swing"/> of the swing is gone (1 = over) and it is drawn back by <paramref name="windUp"/>.</summary>
    public void Step(float swing, float windUp)
    {
        var rest = ArmSwing.Lerp(ArmSwing.Rest, Drawn, windUp);
        Pose = swing >= 1f ? rest : At(swing, rest);
    }

    private ArmSwing At(float swing, in ArmSwing rest)
    {
        var before = ArmSwing.Lerp(Cock, _from, _charged);
        if (swing < CockedUntil)
        {
            return ArmSwing.Lerp(_from, before, ArmSwing.Soft(swing / CockedUntil));
        }

        var begin = CockedUntil;
        foreach (var stretch in Thrown)
        {
            if (swing < stretch.Until)
            {
                return ArmSwing.Lerp(before, stretch.Pose, stretch.Way((swing - begin) / (stretch.Until - begin)));
            }

            (before, begin) = (stretch.Pose, stretch.Until);
        }

        return ArmSwing.Lerp(before, rest, ArmSwing.Soft((swing - begin) / (1f - begin)));
    }
}
