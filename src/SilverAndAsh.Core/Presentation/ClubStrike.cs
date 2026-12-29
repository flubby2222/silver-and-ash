namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The strike of the club as it is seen (issue #1379, the accepted round 9), one per pair of hands. It is heavy: a short cock
/// back, the head tips forward into the hit and speeds up on the way, sinks under its own weight and is dragged back up,
/// slow to start. A charged strike comes straight out of the wind-up. Only the picture: <c>Core</c>'s rules deal the damage
/// in the tick of the swing, as for every melee weapon.
/// </summary>
public sealed class ClubStrike
{
    /// <summary>Until this share of the swing the club stands in the hit and sinks.</summary>
    public const float SunkUntil = 0.50f;

    /// <summary>A quick strike is cocked back until this share of the swing; a charged one is already drawn back.</summary>
    public const float CockedUntil = 0.11f;

    /// <summary>Fully drawn back for a charged strike.</summary>
    public static ArmSwing Drawn { get; } = new(-19.1f, 15.6f, -16.0f, new(0.046f, -0.129f, 0.024f), 1.094f);

    private static readonly ArmSwing Cock = new(-12.9f, 6.9f, -6.2f, new(-0.023f, -0.069f, 0.043f), 0.99f);
    private static readonly ArmSwing Hit = new(24.6f, -23.3f, 0.8f, new(0.053f, 0.067f, 0.06f), 0.978f);
    private static readonly ArmSwing ChargedHit = new(22.3f, -31.1f, -1.7f, new(0.083f, 0.078f, 0.037f), 1.028f);

    private ArmSwing _from = ArmSwing.Rest;
    private float _charged;

    /// <summary>The pose as of the last <see cref="Step"/>.</summary>
    public ArmSwing Pose { get; private set; } = ArmSwing.Rest;

    /// <summary>A swing begins, from the pose the club is in. <paramref name="windUp"/>: how far it is drawn back (0 to 1).</summary>
    public void Begin(float windUp)
    {
        _from = Pose;
        _charged = ArmSwing.Charged(windUp);
    }

    /// <summary>Puts the club where it is when <paramref name="swing"/> of its swing is gone (1 = over) and it is drawn back by <paramref name="windUp"/>.</summary>
    public void Step(float swing, float windUp)
    {
        var rest = ArmSwing.Lerp(ArmSwing.Rest, Drawn, windUp);
        Pose = swing >= 1f ? rest : At(swing, rest);
    }

    private ArmSwing At(float swing, in ArmSwing rest)
    {
        var cocked = CockedUntil * (1f - _charged);
        var cock = ArmSwing.Lerp(Cock, _from, _charged);
        if (swing < cocked)
        {
            return ArmSwing.Lerp(_from, cock, ArmSwing.Soft(swing / cocked));
        }

        var hit = ArmSwing.Lerp(Hit, ChargedHit, _charged);
        if (swing < WeaponPose.StrikeEnd)
        {
            return ArmSwing.Lerp(cock, hit, MathF.Pow((swing - cocked) / (WeaponPose.StrikeEnd - cocked), 1.35f));
        }

        var sunk = hit.Sunk(6f, 0.003f + (0.002f * _charged));
        return swing < SunkUntil
            ? ArmSwing.Lerp(hit, sunk, ArmSwing.Out((swing - WeaponPose.StrikeEnd) / (SunkUntil - WeaponPose.StrikeEnd)))
            : ArmSwing.Lerp(sunk, rest, ArmSwing.Soft(MathF.Pow((swing - SunkUntil) / (1f - SunkUntil), 1.3f)));
    }
}
