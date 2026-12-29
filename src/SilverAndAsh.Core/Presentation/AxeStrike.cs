using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The strike of the hunter's axe as it is seen (issue #1103, the accepted round 6), one per pair of hands: up, down onto the
/// crosshair, and then one of two ways. If the blow lands (<see cref="Land"/>) the axe bites, sticks and is torn free; if not it
/// runs on through the air without a stop and swings back. Both are the same up to the impact, so the hit is not given away.
/// <para>
/// The poses are the table of the probe, in 60ths of a second of the axe's own swing (<see cref="SwingTicks"/>). The quick and the
/// fully charged strike are two tables, blended by how far the axe was drawn back when the swing began. Only the picture:
/// <c>Core</c>'s rules deal the damage in the tick of the swing, as for every melee weapon.
/// </para>
/// </summary>
public sealed class AxeStrike
{
    /// <summary>The length of the swing the tables are written for: 0.7 of the 0.8 s cooldown. Another cooldown stretches them.</summary>
    public const float SwingTicks = 33.6f;

    /// <summary>When the edge arrives, in the same ticks (<see cref="WeaponPose.StrikeEnd"/> of the swing).</summary>
    public const float ImpactTick = 8.4f;

    /// <summary>The axe at rest: the accepted pose of issue #1064.</summary>
    public static FistPose Rest { get; } =
        new(new(-0.156f, -0.12630667f, 0.32372937f), 15f, 0f, 0f, 29.8231f, new(-0.21f, -0.135f, -0.125f), 1f);

    /// <summary>Fully drawn back for a charged strike.</summary>
    public static FistPose Drawn { get; } =
        new(new(-0.118f, -0.092f, 0.315f), -13f, -3f, 5f, 17f, new(-0.17f, -0.24f, -0.2f), 0.85f);

    // One stretch of the strike: until when, how the place and the angles go there, and to which pose.
    private readonly record struct Stretch(float Until, Func<float, float> Place, Func<float, float> Turn, FistPose Pose);

    // Torn free and carried back: the same after every blow that landed.
    private static readonly Stretch[] Freed =
    [
        new(17.3f, OutFast, OutFast, new(new(-0.134f, -0.118f, 0.312f), 20f, -3f, 5f, 24f, new(-0.24f, -0.28f, -0.12f), 0.86f)),
        new(19.6f, Soft, Soft, new(new(-0.14f, -0.14f, 0.318f), 31f, -3f, 5f, 25f, new(-0.24f, -0.24f, -0.12f), 0.88f)),
        new(27f, Soft, Soft, new(new(-0.156f, -0.12f, 0.316f), 10f, -1f, 2f, 29f, new(-0.23f, -0.17f, -0.1f), 1f)),
    ];

    // Swung back out of the empty blow.
    private static readonly Stretch[] Returned =
    [
        new(18f, Soft, Soft, new(new(-0.14f, -0.14f, 0.318f), 31f, -3f, 5f, 25f, new(-0.24f, -0.24f, -0.12f), 0.88f)),
        new(27f, Soft, Soft, new(new(-0.156f, -0.12f, 0.316f), 10f, -1f, 2f, 29f, new(-0.23f, -0.17f, -0.1f), 1f)),
    ];

    // Up and down to the impact.
    private static readonly Stretch[] QuickDown =
    [
        new(4.2f, Out, Out, new(new(-0.108f, -0.072f, 0.318f), -8f, -3f, 4f, 16f, new(-0.14f, -0.22f, -0.22f), 0.85f)),
        new(ImpactTick, Fall, FallTurn, new(new(-0.0718f, -0.2179f, 0.4056f), 40f, -2f, 3f, 15f, new(-0.4f, -0.55f, 0.05f), 0.74f)),
    ];

    private static readonly Stretch[] ChargedDown =
    [
        new(4.2f, Out, Out, new(new(-0.112f, -0.092f, 0.302f), -19f, -3f, 4f, 16f, new(-0.14f, -0.22f, -0.22f), 0.85f)),
        new(ImpactTick, Fall, FallTurn, new(new(-0.0726f, -0.2238f, 0.3958f), 44f, -2f, 3f, 15f, new(-0.4f, -0.55f, 0.05f), 0.74f)),
    ];

    // It bites, gives, sticks and is leaned on, then torn free.
    private static readonly Stretch[] QuickHit =
    [
        .. QuickDown,
        new(9.8f, Out, Out, new(new(-0.0741f, -0.2416f, 0.4055f), 51f, -2f, 3f, 15f, new(-0.4f, -0.55f, 0.05f), 0.74f)),
        new(10.9f, Soft, Soft, new(new(-0.0728f, -0.2582f, 0.4185f), 45f, -2f, 3f, 15f, new(-0.4f, -0.55f, 0.05f), 0.74f)),
        new(12f, Soft, Soft, new(new(-0.0733f, -0.2528f, 0.414f), 47f, -2f, 3f, 15f, new(-0.4f, -0.55f, 0.05f), 0.74f)),
        new(15.6f, Pull, Pull, new(new(-0.0745f, -0.2318f, 0.3975f), 53f, -2f, 3f, 15f, new(-0.4f, -0.65f, 0.05f), 0.74f)),
        .. Freed,
    ];

    private static readonly Stretch[] ChargedHit =
    [
        .. ChargedDown,
        new(9.8f, Out, Out, new(new(-0.0749f, -0.2459f, 0.3978f), 55f, -2f, 3f, 15f, new(-0.4f, -0.55f, 0.05f), 0.74f)),
        new(10.9f, Soft, Soft, new(new(-0.0737f, -0.2633f, 0.4096f), 49f, -2f, 3f, 15f, new(-0.4f, -0.55f, 0.05f), 0.74f)),
        new(12f, Soft, Soft, new(new(-0.0741f, -0.2576f, 0.4055f), 51f, -2f, 3f, 15f, new(-0.4f, -0.55f, 0.05f), 0.74f)),
        new(15.6f, Pull, Pull, new(new(-0.0749f, -0.2419f, 0.3938f), 55f, -2f, 3f, 15f, new(-0.4f, -0.65f, 0.05f), 0.74f)),
        .. Freed,
    ];

    // It meets nothing and runs on.
    private static readonly Stretch[] QuickMiss =
    [
        .. QuickDown,
        new(11.4f, Out, Out, new(new(-0.0726f, -0.2766f, 0.3636f), 64f, -2f, 3f, 15f, new(-0.3f, -0.8f, 0.05f), 0.74f)),
        .. Returned,
    ];

    private static readonly Stretch[] ChargedMiss =
    [
        .. ChargedDown,
        new(11.4f, Out, Out, new(new(-0.0734f, -0.2794f, 0.3587f), 68f, -2f, 3f, 15f, new(-0.3f, -0.8f, 0.05f), 0.74f)),
        .. Returned,
    ];

    private FistPose _from = Rest;
    private float _charged;

    /// <summary>True once the blow of this swing has met something; a new swing clears it.</summary>
    public bool Landed { get; private set; }

    /// <summary>The pose as of the last <see cref="Step"/>.</summary>
    public FistPose Pose { get; private set; } = Rest;

    /// <summary>A swing begins, from the pose the axe is in. <paramref name="windUp"/>: how far it is drawn back (0 to 1).</summary>
    public void Begin(float windUp)
    {
        _from = Pose;
        _charged = Soft(Math.Clamp((windUp - 0.3f) / 0.6f, 0f, 1f));
        Landed = false;
    }

    /// <summary>The blow of this swing meets something. Known from the start of the swing on; it shows from the impact on.</summary>
    public void Land() => Landed = true;

    /// <summary>Puts the axe where it is when <paramref name="swing"/> of its swing is gone (1 = over) and it is drawn back by <paramref name="windUp"/>.</summary>
    public void Step(float swing, float windUp)
    {
        var rest = FistPose.Lerp(Rest, Drawn, windUp, windUp);
        Pose = swing >= 1f ? rest : At(swing * SwingTicks, rest);
    }

    private FistPose At(float tick, in FistPose rest)
    {
        var (quick, charged) = Landed ? (QuickHit, ChargedHit) : (QuickMiss, ChargedMiss);
        var before = _from;
        var begin = 0f;
        for (var i = 0; i < quick.Length; i++)
        {
            var stretch = quick[i];
            var pose = FistPose.Lerp(stretch.Pose, charged[i].Pose, _charged, _charged);
            if (tick < stretch.Until)
            {
                var way = (tick - begin) / (stretch.Until - begin);
                return FistPose.Lerp(before, pose, stretch.Place(way), stretch.Turn(way));
            }

            before = pose;
            begin = stretch.Until;
        }

        var back = Soft((tick - begin) / (SwingTicks - begin));
        return FistPose.Lerp(before, rest, back, back);
    }

    // How a stretch is gone through, 0 to 1.
    private static float Out(float u) => 1f - ((1f - u) * (1f - u));

    private static float OutFast(float u) => 1f - ((1f - u) * (1f - u) * (1f - u));

    private static float Soft(float u) => u * u * (3f - (2f * u));

    private static float Fall(float u) => MathF.Pow(u, 1.6f);

    private static float FallTurn(float u) => MathF.Pow(u, 2.2f);

    private static float Pull(float u) => MathF.Pow(u, 1.5f);
}
