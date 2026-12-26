namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// How one part of Gorm is turned (degrees), as in the designer's table: lifted forward (its front end comes up), then
/// spread away from the body (arms and legs: outwards on either side), then turned round the upright axis of its parent.
/// </summary>
public readonly record struct GormJoint(float Lift, float Spread = 0f, float Turn = 0f)
{
    /// <summary>Part of the way from <paramref name="from"/> to <paramref name="to"/> (0: from, 1: to).</summary>
    public static GormJoint Blend(GormJoint from, GormJoint to, float amount) => new(
        from.Lift + ((to.Lift - from.Lift) * amount),
        from.Spread + ((to.Spread - from.Spread) * amount),
        from.Turn + ((to.Turn - from.Turn) * amount));
}

/// <summary>
/// One pose of Gorm's whole body. Here because a rule needs it (issue #1562): where his head is in the charge follows from
/// the turns of his torso, his head and his legs. The picture reads the same poses.
/// </summary>
internal readonly record struct GormBody(
    GormJoint Torso, GormJoint Head, GormJoint Jaw,
    GormJoint ChainUpperArm, GormJoint ChainForearm, GormJoint ClubUpperArm, GormJoint ClubForearm,
    GormJoint ThighChainSide, GormJoint ShinChainSide, GormJoint ThighClubSide, GormJoint ShinClubSide)
{
    /// <summary>Standing, the club hanging forward.</summary>
    public static readonly GormBody Rest = new GormBody() with
    {
        Jaw = new(-6f), ClubForearm = new(14f), ChainForearm = new(10f),
    };

    /// <summary>Phase 2: hunched forward, mouth open, arms out and bent.</summary>
    public static readonly GormBody Phase2Rest = new GormBody() with
    {
        Torso = new(-8f), Head = new(-6f), Jaw = new(-22f),
        ClubUpperArm = new(8f, 18f), ChainUpperArm = new(8f, 18f),
        ClubForearm = new(24f), ChainForearm = new(24f),
    };

    /// <summary>Part of the way from <paramref name="from"/> to <paramref name="to"/> (0: from, 1: to), joint by joint.</summary>
    public static GormBody Blend(GormBody from, GormBody to, float amount) => new(
        GormJoint.Blend(from.Torso, to.Torso, amount),
        GormJoint.Blend(from.Head, to.Head, amount),
        GormJoint.Blend(from.Jaw, to.Jaw, amount),
        GormJoint.Blend(from.ChainUpperArm, to.ChainUpperArm, amount),
        GormJoint.Blend(from.ChainForearm, to.ChainForearm, amount),
        GormJoint.Blend(from.ClubUpperArm, to.ClubUpperArm, amount),
        GormJoint.Blend(from.ClubForearm, to.ClubForearm, amount),
        GormJoint.Blend(from.ThighChainSide, to.ThighChainSide, amount),
        GormJoint.Blend(from.ShinChainSide, to.ShinChainSide, amount),
        GormJoint.Blend(from.ThighClubSide, to.ThighClubSide, amount),
        GormJoint.Blend(from.ShinClubSide, to.ShinClubSide, amount));
}
