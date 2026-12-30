using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The ghouls of one view as they are posed from frame to frame (issue #1481). <see cref="GhoulStrike"/> says how a ghoul looks in its state;
/// when the state breaks off a pose (a stun stops the wind-up, the prey dies, the rest ends), what was shown fades into the new pose over
/// <see cref="FadeTicks"/> ticks instead of jumping. The blow itself is no break: it ends in the first row of the rest. A hit that holds the
/// picture (issue #1019) stands the rest still too, though its clock in Core goes on; let go, what was shown fades into where the rest is by then.
/// </summary>
public sealed class GhoulStrikes
{
    /// <summary>So many ticks a pose that broke off takes to fade out.</summary>
    public const float FadeTicks = 12f;

    private readonly Dictionary<int, Drawn> _drawn = [];

    /// <summary>The pose of <paramref name="ghoul"/> for this frame. Call once per frame and ghoul.</summary>
    /// <param name="ghoul">The ghoul.</param>
    /// <param name="motion">Its crawling.</param>
    /// <param name="seconds">The seconds of this frame that count for it (0 while a hit holds it, issue #1019).</param>
    public GhoulPosture Show(Ghoul ghoul, GhoulMotion motion, float seconds)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        var target = GhoulStrike.Posture(ghoul, motion);
        if (!_drawn.TryGetValue(ghoul.Id, out var drawn))
        {
            drawn = new Drawn(target, ghoul.State) { Falls = Falls(ghoul) };
            _drawn[ghoul.Id] = drawn;
            return target;
        }

        // Held in the rest. Not in the tick the blow lands (the state is new then): the claws hit the floor in the tick that hurts.
        // The leap (issue #1581) likewise.
        if (seconds <= 0f && ghoul.State is GhoulState.Recovering or GhoulState.Leaping && drawn.State == ghoul.State)
        {
            drawn.Held = true;
            return drawn.Posture;
        }

        if (drawn.Held || Breaks(drawn.State, ghoul.State) || drawn.Falls != Falls(ghoul))
        {
            (drawn.BrokeFrom, drawn.BrokeTo, drawn.Ticks, drawn.Held) = (drawn.Posture, target, 0f, false);
        }

        var shown = target;
        if (drawn.BrokeFrom is { } from && drawn.BrokeTo is { } to)
        {
            drawn.Ticks += seconds * SimulationClock.TicksPerSecond;
            var left = 1f - Smooth(drawn.Ticks / FadeTicks);
            shown = target.CarryingOver(from, to, left);
            if (left <= 0f)
            {
                (drawn.BrokeFrom, drawn.BrokeTo) = (null, null);
            }
        }

        (drawn.Posture, drawn.State, drawn.Falls) = (shown, ghoul.State, Falls(ghoul));
        return shown;
    }

    /// <summary>The pose last shown for the ghoul <paramref name="ghoulId"/>, or null when it was never shown.</summary>
    public GhoulPosture? ShownOf(int ghoulId) => _drawn.TryGetValue(ghoulId, out var drawn) ? drawn.Posture : null;

    /// <summary>Forgets the ghoul <paramref name="ghoulId"/>: its body is gone.</summary>
    public void Forget(int ghoulId) => _drawn.Remove(ghoulId);

    // Leaving the wind-up by anything but the blow, and leaving the rest (at its end the poses already meet, after a knockback in it not).
    // A leap (issue #1581) begins in the nearest tick of the stride and may end anywhere.
    private static bool Breaks(GhoulState was, GhoulState now) =>
        was != now && (was is GhoulState.Recovering or GhoulState.Leaping || now == GhoulState.Leaping || (was == GhoulState.WindingUp && now != GhoulState.Recovering));

    // It falls out of a leap that broke off in the air.
    private static bool Falls(Ghoul ghoul) => ghoul.State != GhoulState.Leaping && ghoul.Leap is { IsFalling: true } && !ghoul.AwaitsBlowInTheAir;

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - (2f * x));
    }

    private sealed class Drawn(GhoulPosture posture, GhoulState state)
    {
        public GhoulPosture Posture { get; set; } = posture;

        public GhoulState State { get; set; } = state;

        public bool Falls { get; set; }

        // The pose shown when it broke off and the one it broke to; null when nothing fades.
        public GhoulPosture? BrokeFrom { get; set; }

        public GhoulPosture? BrokeTo { get; set; }

        public float Ticks { get; set; }

        // A hit holds it: what is shown lags behind the state.
        public bool Held { get; set; }
    }
}
