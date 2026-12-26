using System.Collections.Immutable;
using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Where the middle of Gorm's drawn head is while he attacks with hammer, chain or hook (issue #1534) and while he roars
/// (issue #1548): support points measured from the poses of the picture, so that the rules need not know the picture
/// (issue #704). A test plays every attack and roar and holds this table and the drawn head together - change a pose, and
/// it says where to measure again. The charge needs no table: its poses lie in the rule part (<see cref="GormChargePose"/>, issue #1562).
/// Places are metres from the middle of his feet: X towards his club side (his left), Y up, Z in front.
/// Where a state has a length the support points lie over its progress (so phase 2 runs through them faster), slamming
/// and throwing count ticks since their start; the first ticks of a roar count them too.
/// </summary>
internal static class GormHeadTrack
{
    /// <summary>
    /// Ticks over which the picture brings him out of a blow that the roar (or his death) broke off; the head of the
    /// rules takes the same time to get from where that blow had it into the roar.
    /// </summary>
    public const int FadeTicks = 18;

    /// <summary>
    /// The moment asked for. <paramref name="Ticks"/>: ticks since the hammer came down or the hook left his hand; in
    /// the pause after the throw, how long the hook flew; while he roars, since the roar began.
    /// <paramref name="FromStuck"/>: the pause follows the stuck club. <paramref name="BrokenOff"/>: while he roars, where
    /// his head was in the blow the roar broke off - null when it broke off none.
    /// </summary>
    internal readonly record struct Moment(
        GormAttack? Attack, GormState State, bool Phase2, float Progress, float Ticks, bool FromStuck, Vector3? BrokenOff = null);

    private readonly record struct Point(float At, float X, float Y, float Z)
    {
        public Vector3 Place => new(X, Y, Z);
    }

    // At rest he stands taller in phase 1; in phase 2 his head hangs lower and further forward. What winds up starts
    // there and the pause ends there.
    private static readonly Vector3 Phase2Rest = new(0f, -0.13f, 0.26f);

    private static readonly ImmutableArray<Point> HammerWindUp =
    [
        new(0f, 0f, 2.86f, 0.63f), new(0.125f, 0.23f, 2.58f, 0.91f), new(0.188f, 0.3f, 2.51f, 0.96f), new(0.271f, 0.22f, 2.6f, 0.85f),
        new(0.396f, 0.08f, 2.79f, 0.5f), new(0.5f, 0.03f, 2.85f, 0.24f), new(0.563f, 0.02f, 2.85f, 0.18f), new(0.688f, -0.29f, 2.89f, 0.05f),
        new(0.792f, -0.35f, 2.88f, 0.02f), new(0.875f, -0.31f, 2.88f, 0.26f), new(0.938f, -0.18f, 2.76f, 0.67f), new(1f, 0.05f, 2.51f, 1.13f),
    ];

    private static readonly ImmutableArray<Point> HammerSlam =
    [
        new(0f, 0.11f, 2.43f, 1.22f), new(2f, 0.12f, 2.29f, 1.29f), new(5f, 0.12f, 2.21f, 1.33f), new(15f, 0.1f, 2.5f, 1.15f),
        new(73f, 0.11f, 2.41f, 1.25f), new(90f, 0.11f, 2.45f, 1.2f),
    ];

    private static readonly ImmutableArray<Point> HammerStuck =
    [
        new(0f, 0.11f, 2.43f, 1.22f), new(0.092f, 0.1f, 2.06f, 1.39f), new(0.233f, 0.1f, 2.06f, 1.39f), new(0.308f, 0.09f, 2.1f, 1.15f),
        new(0.358f, 0.09f, 2.1f, 1.18f), new(0.425f, 0.1f, 2.06f, 1.39f), new(0.517f, 0.1f, 2.06f, 1.39f), new(0.592f, 0.09f, 2.1f, 1.15f),
        new(0.633f, 0.09f, 2.1f, 1.17f), new(0.7f, 0.1f, 2.06f, 1.39f), new(0.8f, 0.1f, 2.06f, 1.39f), new(0.883f, 0.09f, 2.09f, 1.2f),
        new(1f, 0.09f, 2.1f, 1.15f),
    ];

    private static readonly ImmutableArray<Point> HammerPause =
    [
        new(0f, 0.11f, 2.43f, 1.22f), new(0.194f, 0.11f, 2.26f, 1.27f), new(0.5f, 0.1f, 2.37f, 1.1f), new(0.681f, 0.1f, 2.38f, 1.09f),
        new(0.889f, 0.02f, 2.76f, 0.75f), new(1f, 0f, 2.86f, 0.63f),
    ];

    private static readonly ImmutableArray<Point> HammerWrench =
    [
        new(0f, 0.09f, 2.1f, 1.15f), new(0.028f, 0.13f, 2.49f, 0.8f), new(0.056f, 0.12f, 2.71f, 0.49f), new(0.083f, 0.08f, 2.83f, 0.26f),
        new(0.125f, 0.04f, 2.86f, 0.12f), new(0.181f, 0.06f, 2.84f, 0.22f), new(0.319f, 0.11f, 2.48f, 0.96f), new(0.375f, 0.1f, 2.38f, 1.09f),
        new(0.542f, 0.09f, 2.47f, 1.02f), new(0.722f, 0.09f, 2.4f, 1.07f), new(0.903f, 0.01f, 2.77f, 0.74f), new(1f, 0f, 2.86f, 0.63f),
    ];

    private static readonly ImmutableArray<Point> SwingWindUp =
    [
        new(0f, 0f, 2.86f, 0.63f), new(0.056f, 0.08f, 2.82f, 0.66f), new(0.167f, 0.5f, 2.6f, 0.76f), new(0.222f, 0.6f, 2.55f, 0.77f),
        new(0.25f, 0.56f, 2.57f, 0.76f), new(0.306f, 0.33f, 2.66f, 0.71f), new(0.417f, -0.17f, 2.84f, 0.43f), new(0.5f, -0.48f, 2.8f, 0.38f),
        new(0.556f, -0.37f, 2.84f, 0.42f), new(0.639f, -0.07f, 2.87f, 0.4f), new(0.667f, -0.04f, 2.88f, 0.38f), new(0.75f, -0.18f, 2.83f, 0.37f),
        new(0.861f, 0.45f, 2.71f, 0.64f), new(1f, 0.51f, 2.69f, 0.7f),
    ];

    // The whirl of the chain ends a fixed number of ticks before the sweep, so in the shorter wind-up of phase 2 the
    // sway lies elsewhere.
    private static readonly ImmutableArray<Point> SwingWindUpPhase2 =
    [
        new(0f, 0f, 2.73f, 0.89f), new(0.038f, 0.05f, 2.72f, 0.89f), new(0.192f, 0.58f, 2.56f, 0.78f), new(0.231f, 0.6f, 2.55f, 0.77f),
        new(0.308f, 0.32f, 2.67f, 0.71f), new(0.385f, -0.06f, 2.8f, 0.52f), new(0.462f, -0.41f, 2.81f, 0.39f), new(0.5f, -0.36f, 2.84f, 0.42f),
        new(0.577f, -0.04f, 2.88f, 0.39f), new(0.615f, -0.09f, 2.87f, 0.34f), new(0.654f, -0.26f, 2.85f, 0.33f), new(0.692f, -0.19f, 2.84f, 0.38f),
        new(0.731f, -0.08f, 2.83f, 0.46f), new(0.846f, 0.45f, 2.71f, 0.66f), new(1f, 0.51f, 2.69f, 0.7f),
    ];

    private static readonly ImmutableArray<Point> SwingSweep =
    [
        new(0f, 0.51f, 2.69f, 0.7f), new(0.194f, 0.44f, 2.66f, 0.78f), new(0.444f, 0.1f, 2.65f, 0.89f), new(0.722f, -0.35f, 2.66f, 0.83f),
        new(1f, -0.51f, 2.69f, 0.7f),
    ];

    private static readonly ImmutableArray<Point> SwingPause =
    [
        new(0f, -0.51f, 2.69f, 0.7f), new(0.083f, -1f, 2.4f, 0.78f), new(0.167f, -1.15f, 2.29f, 0.78f), new(0.333f, -0.66f, 2.32f, 1.1f),
        new(0.486f, -0.62f, 2.44f, 1.02f), new(0.667f, -0.64f, 2.33f, 1.1f), new(0.792f, -0.36f, 2.56f, 0.97f), new(0.889f, -0.11f, 2.76f, 0.76f),
        new(1f, 0f, 2.86f, 0.63f),
    ];

    private static readonly ImmutableArray<Point> ThrowWindUp =
    [
        new(0f, 0f, 2.86f, 0.63f), new(0.167f, -0.23f, 2.68f, 0.69f), new(0.367f, -0.43f, 2.76f, 0.17f), new(0.7f, -0.42f, 2.76f, -0.01f),
        new(0.767f, -0.37f, 2.78f, 0.14f), new(0.8f, -0.31f, 2.79f, 0.3f), new(0.867f, -0.07f, 2.77f, 0.74f), new(1f, 0.45f, 2.52f, 1.12f),
    ];

    private static readonly ImmutableArray<Point> ThrowFlight =
    [
        new(0f, 0.52f, 2.49f, 1.15f), new(3f, 0.76f, 2.27f, 1.27f), new(6f, 0.84f, 2.19f, 1.3f), new(20f, 0.57f, 2.42f, 1.18f),
    ];

    // In the pause after the throw he first hauls the chain back: from wherever the flight left him to the first point
    // of ThrowPause. How much of that way each axis has gone (side, up, front) - the side goes first.
    private static readonly ImmutableArray<Point> ThrowHaulShare =
    [
        new(0f, 0f, 0f, 0f), new(0.042f, 0.69f, 0.59f, 0.3f), new(0.083f, 0.99f, 0.87f, 0.6f), new(0.111f, 1.03f, 0.95f, 0.78f),
        new(0.15f, 1.02f, 1f, 0.92f), new(0.2f, 1f, 1f, 1f),
    ];

    private static readonly ImmutableArray<Point> ThrowPause =
    [
        new(0.2f, -0.07f, 2.77f, -0.07f), new(0.333f, -0.16f, 2.75f, 0.11f), new(0.403f, -0.23f, 2.63f, 0.61f), new(0.444f, -0.19f, 2.5f, 0.93f),
        new(0.486f, -0.14f, 2.4f, 1.12f), new(0.708f, -0.12f, 2.42f, 1.11f), new(0.875f, -0.03f, 2.74f, 0.79f), new(1f, 0f, 2.86f, 0.63f),
    ];

    // The roar (issue #1241): he crouches, rears up with his head thrown back behind his middle, roars trembling (the
    // table goes through the middle of the shaking) and comes back to the rest of phase 2.
    private static readonly ImmutableArray<Point> Roar =
    [
        new(0f, 0f, 2.73f, 0.89f), new(0.05f, 0.04f, 2.61f, 1.05f), new(0.092f, 0.12f, 2.33f, 1.28f), new(0.125f, 0.19f, 2.08f, 1.4f),
        new(0.15f, 0.22f, 1.99f, 1.44f), new(0.158f, 0.17f, 2.23f, 1.29f), new(0.167f, 0.11f, 2.56f, 0.97f), new(0.183f, 0.02f, 2.79f, 0.35f),
        new(0.2f, 0f, 2.75f, -0.1f), new(0.225f, 0f, 2.68f, -0.46f), new(0.258f, 0f, 2.64f, -0.57f), new(0.283f, 0f, 2.65f, -0.55f),
        new(0.333f, 0f, 2.75f, -0.36f), new(0.867f, 0f, 2.75f, -0.35f), new(0.9f, 0f, 2.83f, -0.15f), new(0.917f, 0f, 2.87f, 0.06f),
        new(0.942f, 0f, 2.87f, 0.41f), new(0.967f, 0f, 2.81f, 0.72f), new(1f, 0f, 2.73f, 0.89f),
    ];

    /// <summary>
    /// Whether his head is off the top of his round body: while he attacks in a way that takes it there
    /// (<see cref="Strikes"/>) and while he roars.
    /// </summary>
    public static bool Handles(GormAttack? attack, GormState state) => state == GormState.Roaring || Strikes(attack, state);

    /// <summary>
    /// Whether he attacks in a way that takes his head off the top of his round body: hammer, swing and throw, from the
    /// wind-up to the end of the pause.
    /// </summary>
    public static bool Strikes(GormAttack? attack, GormState state) =>
        attack is GormAttack.Hammer or GormAttack.Swing or GormAttack.Throw
        && state is GormState.WindingUp or GormState.Slamming or GormState.Stuck or GormState.Swinging or GormState.Throwing
            or GormState.Recovering;

    /// <summary>The middle of his head at <paramref name="moment"/>, which <see cref="Handles"/> must say yes to.</summary>
    public static Vector3 At(Moment moment) => (moment.Attack, moment.State) switch
    {
        (GormAttack.Hammer, GormState.WindingUp) => FromRest(HammerWindUp, moment, 0.17f),
        (GormAttack.Hammer, GormState.Slamming) => Along(HammerSlam, moment.Ticks),
        (GormAttack.Hammer, GormState.Stuck) => Along(HammerStuck, moment.Progress),
        (GormAttack.Hammer, GormState.Recovering) when moment.FromStuck => ToRest(HammerWrench, moment, 0.68f),
        (GormAttack.Hammer, GormState.Recovering) => ToRest(HammerPause, moment, 0.66f),
        (GormAttack.Swing, GormState.WindingUp) => Along(moment.Phase2 ? SwingWindUpPhase2 : SwingWindUp, moment.Progress),
        (GormAttack.Swing, GormState.Swinging) => Along(SwingSweep, moment.Progress),
        (GormAttack.Swing, GormState.Recovering) => ToRest(SwingPause, moment, 0.64f),
        (GormAttack.Throw, GormState.WindingUp) => FromRest(ThrowWindUp, moment, 0.18f),
        (GormAttack.Throw, GormState.Throwing) => Along(ThrowFlight, moment.Ticks),
        (GormAttack.Throw, GormState.Recovering) when moment.Progress < ThrowPause[0].At => Hauled(moment),
        (GormAttack.Throw, GormState.Recovering) => ToRest(ThrowPause, moment, 0.66f),
        (_, GormState.Roaring) => Roared(moment),
        _ => throw new ArgumentOutOfRangeException(nameof(moment), moment, "No head track for this moment."),
    };

    // Out of a blow he broke off he does not jump: as the picture (GormAnimator), eased over the first ticks of the roar.
    private static Vector3 Roared(Moment moment)
    {
        var roar = Along(Roar, moment.Progress);
        return moment.BrokenOff is { } from && moment.Ticks < FadeTicks
            ? Vector3.Lerp(from, roar, Smooth((moment.Ticks + 1f) / (FadeTicks + 1f)))
            : roar;
    }

    private static Vector3 Hauled(Moment moment)
    {
        var from = Along(ThrowFlight, moment.Ticks);
        return from + ((ThrowPause[0].Place - from) * Along(ThrowHaulShare, moment.Progress));
    }

    // Phase 2's lower rest at the start of a wind-up: gone once he has reached its first pose (at `reached`).
    private static Vector3 FromRest(ImmutableArray<Point> track, Moment moment, float reached) =>
        Along(track, moment.Progress) + (moment.Phase2 ? Phase2Rest * (1f - Smooth(moment.Progress / reached)) : Vector3.Zero);

    // ... and at the end of a pause: from where he leaves its last pose (at `left`).
    private static Vector3 ToRest(ImmutableArray<Point> track, Moment moment, float left) =>
        Along(track, moment.Progress) + (moment.Phase2 ? Phase2Rest * Smooth((moment.Progress - left) / (1f - left)) : Vector3.Zero);

    private static float Smooth(float u)
    {
        var bound = Math.Clamp(u, 0f, 1f);
        return bound * bound * (3f - (2f * bound));
    }

    // In straight lines between the support points; before the first and after the last it stays there.
    private static Vector3 Along(ImmutableArray<Point> track, float at)
    {
        for (var i = 1; i < track.Length; i++)
        {
            if (at <= track[i].At)
            {
                var u = Math.Clamp((at - track[i - 1].At) / (track[i].At - track[i - 1].At), 0f, 1f);
                return Vector3.Lerp(track[i - 1].Place, track[i].Place, u);
            }
        }

        return track[^1].Place;
    }
}
