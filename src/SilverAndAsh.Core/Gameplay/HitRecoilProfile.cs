namespace SilverAndAsh.Core.Gameplay;

/// <summary>How the body comes back from the full pose of a hit.</summary>
public enum RecoilFall
{
    /// <summary>Fast at first, then settling (the ghoul's head snapping back).</summary>
    Snapping,

    /// <summary>Held, then eased both ways (the bat's wings flipping back).</summary>
    Eased,
}

/// <summary>
/// The hit reaction of one kind of enemy as far as time goes (issue #1022), in ticks of 1/60 s: the pose is there at once, holds,
/// comes back and swings a little past rest. Every kind of enemy that reacts is one entry here; its pose is in a class of its own
/// (<see cref="Presentation.GhoulRecoilPose"/>, <see cref="Presentation.BatRecoilPose"/>, <see cref="WardenRecoilPose"/>,
/// <see cref="Presentation.SkeletonRecoilPose"/>). It moves no body: the rules ask it only where the wound on the
/// back of a crypt warden is (<see cref="WardenWound"/>).
/// </summary>
/// <param name="HoldTicks">So long the pose stays at full.</param>
/// <param name="FallEndTicks">Then it is back at rest by this tick.</param>
/// <param name="Fall">How it gets there.</param>
/// <param name="SwingFromTicks">From here it swings past rest ...</param>
/// <param name="SwingToTicks">... until here ...</param>
/// <param name="SwingDepth">... by this share of the pose.</param>
/// <param name="HeadLagTicks">The head follows the body so much later.</param>
public sealed record HitRecoilProfile(
    float HoldTicks,
    float FallEndTicks,
    RecoilFall Fall,
    float SwingFromTicks,
    float SwingToTicks,
    float SwingDepth,
    float HeadLagTicks)
{
    /// <summary>The ghoul: its head is thrown back (variant B of the probe, judged on 2026-12-24).</summary>
    public static HitRecoilProfile Ghoul { get; } = new(2f, 9f, RecoilFall.Snapping, 8f, 12f, 0.22f, 3f);

    /// <summary>The bat: its wings flip over like an umbrella in a gust (variant A of the probe, judged on 2026-12-24).</summary>
    public static HitRecoilProfile Bat { get; } = new(3f, 14f, RecoilFall.Eased, 10f, 16f, 0.12f, 0f);

    /// <summary>
    /// The crypt warden: heavy, he braces himself on his staff and comes back slowly (issue #1686, variant B of the probe, judged on
    /// 2026-12-26). A further hit throws him anew only once the first blow has worn off a little.
    /// </summary>
    public static HitRecoilProfile Warden { get; } = new(4f, 26f, RecoilFall.Eased, 22f, 36f, 0.16f, 9f) { RestartAfterTicks = 12f, KickTicks = 10f };

    /// <summary>
    /// The crossbow skeleton: a stiff board, thrown back in one piece, held briefly and back without a swing (issue #1686, judged
    /// on 2026-12-26). Its tremble (issue #1529) is the only shake.
    /// </summary>
    public static HitRecoilProfile Skeleton { get; } = new(7f, 16f, RecoilFall.Eased, 16f, 16f, 0f, 2f) { RestartAfterTicks = 8f, KickTicks = 8f };

    /// <summary>A further hit throws the body anew only after so many ticks, so quick hits do not freeze the figure.</summary>
    public float RestartAfterTicks { get; init; } = 6f;

    /// <summary>The short kick that every further hit gives on top, to one side and the other in turn.</summary>
    public float KickTicks { get; init; } = 7f;

    /// <summary>How strong the pose is when a hit throws a body that is still reacting.</summary>
    public float FollowUpStrength { get; init; } = 0.75f;

    /// <summary>A warning of the enemy that begins during the reaction takes over within so many ticks.</summary>
    public float ReleaseTicks { get; init; } = 4f;

    /// <summary>
    /// A blow struck before a warning that runs by the time it arrives still throws the body. Its pose is gone by
    /// <see cref="LateGoneAt"/> of the warning at the latest, held or not, and fades from <see cref="LateFadeFrom"/> on: the second half
    /// of every warning reads as ever.
    /// </summary>
    public float LateFadeFrom { get; init; } = 0.35f;

    public float LateGoneAt { get; init; } = 0.5f;

    /// <summary>The enemy starts to turn to the attacker so many ticks after the hit.</summary>
    public float TurnStartTicks { get; init; } = 3f;

    /// <summary>A turn takes so long, plus <see cref="TurnTicksPerHalfTurn"/> in the share of half a turn it goes.</summary>
    public float TurnTicks { get; init; } = 6f;

    public float TurnTicksPerHalfTurn { get; init; } = 6f;

    /// <summary>Then it lets go back to where the world says it faces within so many ticks.</summary>
    public float TurnBackTicks { get; init; } = 8f;

    /// <summary>Below this angle it does not turn.</summary>
    public float TurnFromDegrees { get; init; } = 30f;

    /// <summary>The tick after a hit from which the body and the head are at rest again.</summary>
    public float EndTicks => MathF.Max(FallEndTicks, SwingToTicks) + HeadLagTicks;

    /// <summary>How far the pose is <paramref name="ticks"/> after the hit: 1 at once, 0 at rest, a little below 0 as it swings past.</summary>
    public float Envelope(float ticks)
    {
        if (ticks < 0f)
        {
            return 0f;
        }

        var left = 1f - ((ticks - HoldTicks) / (FallEndTicks - HoldTicks));
        var value = ticks <= HoldTicks ? 1f
            : ticks >= FallEndTicks ? 0f
            : Fall == RecoilFall.Snapping ? left * left
            : Smooth(left);
        if (ticks > SwingFromTicks && ticks < SwingToTicks)
        {
            value -= SwingDepth * MathF.Sin(MathF.PI * (ticks - SwingFromTicks) / (SwingToTicks - SwingFromTicks));
        }

        return value;
    }

    /// <summary>0..1 with a soft start and end.</summary>
    internal static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - (2f * x));
    }
}
