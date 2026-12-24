namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The warning before a spit, "cloak" (issue #1482, design of the Animationsdesigner, #1026 round 2, chosen by the
/// human): the bat wraps itself in its wings as in a cloak - wide turns narrow and tall, bright turns dark - lifts its
/// head inside it and rips it wide open as it spits.
/// <para>
/// The pose is a table over <em>pose ticks</em>: 0 the start of the warning, <see cref="ShotTick"/> the spit,
/// <see cref="EndTick"/> back in the wing beat. With the warning of 24 ticks in balance.json pose ticks are game ticks;
/// with another one the warning is stretched over the same way, so the cloak always opens with the shot. The outer
/// wing is never turned around the vertical axis: that tears the skin at the seam of the wing open.
/// </para>
/// </summary>
public static class BatCloakPose
{
    /// <summary>Pose tick of the spit: the last picture of the closed cloak.</summary>
    public const int ShotTick = 24;

    /// <summary>Pose tick from which the bat beats its wings as before.</summary>
    public const int EndTick = 36;

    private const float FadeInTicks = 3f;
    private const float FadeOutFrom = 30f;
    private const float TrembleFrom = 9f;
    private const float TrembleRampTicks = 10f;
    private const float TrembleDegrees = 3f;
    private const float TrembleMetres = 0.01f;

    private static readonly BatAngles Cloak = new(-25f, 35f, -65f, -55f, -20f, -66f, 0f, 20f, 14f);
    private static readonly BatAngles Tight = Cloak with { Body = -30f, Head = 46f, Jaw = -70f, InnerUp = -60f, OuterUp = -14f };

    // The keys between the wing beat at pose tick 0 and the one at EndTick; the ease of a key is the way TO it.
    private static readonly Key[] Keys =
    [
        new(3f, new(20f, -14f, -25f, 42f, 12f, 0f, 0f, 25f), 0.06f, 0f, EaseOut),       // wind back
        new(9f, Cloak with { InnerUp = -62f, InnerBack = -70f }, -0.02f, 0f, EaseOut),  // wrap up
        new(12f, Cloak, 0f, 0f, Smooth),
        new(19f, Cloak with { Head = 42f, Jaw = -52f }, 0.02f, 0f, Smooth),             // the head comes up
        new(23f, Tight, 0.05f, -0.06f, Smooth),                                         // last tension
        new(ShotTick, Tight, 0.05f, -0.06f, Smooth),
        new(27f, new(48f, -40f, -70f, -20f, -18f, 0f, 0f, 40f), 0.02f, 0.10f, EaseOut), // rip open
        new(31f, new(30f, -20f, -35f, -2f, -6f, 0f, 0f, 20f), 0f, 0.04f, Smooth),
    ];

    /// <summary>How far the wing beat moves in one tick (radians).</summary>
    public const float BeatPerTick =
        BatPose.WingBeatsPerSecond * 2f * MathF.PI / SimulationClock.TicksPerSecond;

    /// <summary>
    /// The posture at pose tick <paramref name="tick"/>. <paramref name="startPhase"/> is where the wing beat stood when
    /// the warning began, <paramref name="nowPhase"/> where it stands now; the cloak fades in from the beat and out
    /// into it, so nothing jumps whatever the wings did at the start.
    /// </summary>
    public static BatPosture At(float tick, float startPhase, float nowPhase)
    {
        var beat = BatPose.Posture(BatStance.Hovering, nowPhase);
        if (tick <= 0f || tick >= EndTick)
        {
            return beat;
        }

        var weight = Smooth(tick / FadeInTicks) * (1f - Smooth((tick - FadeOutFrom) / (EndTick - FadeOutFrom)));
        var posture = BatPosture.Blend(beat, FromTable(tick, startPhase), weight);

        // A small tremble in the closed cloak, growing until the shot.
        if (tick < TrembleFrom || tick >= ShotTick)
        {
            return posture;
        }

        var seconds = tick * SimulationClock.SecondsPerTick;
        var strength = MathF.Min(1f, (tick - TrembleFrom) / TrembleRampTicks);
        var wings = posture.Angles.InnerUp + MathF.Sin(seconds * 78f) * TrembleDegrees * strength;
        return posture with
        {
            Angles = posture.Angles with { InnerUp = wings },
            Side = MathF.Sin(seconds * 95f) * TrembleMetres * strength,
        };
    }

    private static BatPosture FromTable(float tick, float startPhase)
    {
        var from = 0f;
        var posture = BatPose.Posture(BatStance.Hovering, startPhase);
        foreach (var key in Keys)
        {
            var next = new BatPosture(key.Angles, key.Rise, key.Forward, 0f);
            if (tick <= key.Tick)
            {
                return BatPosture.Blend(posture, next, key.Ease((tick - from) / (key.Tick - from)));
            }

            (from, posture) = (key.Tick, next);
        }

        var end = BatPose.Posture(BatStance.Hovering, startPhase + (EndTick * BeatPerTick));
        return BatPosture.Blend(posture, end, Smooth((tick - from) / (EndTick - from)));
    }

    /// <summary>0 to 1 with a soft start and end.</summary>
    internal static float Smooth(float amount)
    {
        var x = Math.Clamp(amount, 0f, 1f);
        return x * x * (3f - (2f * x));
    }

    // 0 to 1, fast at first, braking at the end.
    private static float EaseOut(float amount)
    {
        var rest = 1f - Math.Clamp(amount, 0f, 1f);
        return 1f - (rest * rest * rest);
    }

    private readonly record struct Key(float Tick, BatAngles Angles, float Rise, float Forward, Func<float, float> Ease);
}
