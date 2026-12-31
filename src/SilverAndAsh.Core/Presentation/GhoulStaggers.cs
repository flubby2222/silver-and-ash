using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>What the stagger of a ghoul adds to its picture in one frame (<see cref="GhoulStaggerPose"/>); the default adds nothing.</summary>
/// <param name="Active">False: nothing to add.</param>
/// <param name="Took">The blow of this frame shows as the stagger: no hit reaction and no jerk on top of it.</param>
/// <param name="Body">How far trunk and figure are in the pose, 0..1.</param>
/// <param name="Head">The same for head and jaw, which follow a little later.</param>
/// <param name="Out">How far the claws are on their way to where they stand in the pose, 0..1.</param>
/// <param name="Back">How far they are on their way back, 0..1.</param>
/// <param name="Side">The struck side: -1 left, +1 right.</param>
/// <param name="Front">The part of the blow's way along the ghoul's facing: -1 struck from the front, +1 from behind.</param>
/// <param name="Weight">What is left of all that while an announcement takes over, 1..0.</param>
public readonly record struct GhoulStaggerFrame(
    bool Active, bool Took, float Body, float Head, float Out, float Back, float Side, float Front, float Weight);

/// <summary>
/// The staggering ghouls of one picture (issue #1089, variant B of the probe, chosen on 2026-12-23): the blow tears the ghoul round, it
/// hangs there and comes back. How long that takes, how far it is and where the blow came from are those of <see cref="Stagger"/> in
/// <c>Core</c>; this only fits them to what the picture shows. The stagger begins in the tick of the swing, but axe and blade are seen
/// to arrive ticks later (<see cref="HeldBlows"/>), and then the hit-stop holds the picture: the pose begins when the blow is
/// shown, hurries through its hang and comes back at its own pace, so it may end a few ticks after the rule. It is never ahead of the
/// rule - pushed, pulled or hurled away it hangs until it stands again - and an attack that is announced takes over at once. Struck in the air
/// of a leap, it staggers when it has landed, and so does the picture.
/// </summary>
public sealed class GhoulStaggers
{
    /// <summary>In this tick after the blow the pose is full.</summary>
    internal const float StruckTicks = 2f;

    // The pose swings back by this share while it hangs; the head follows the body so many ticks later.
    private const float SpringBack = 0.08f;
    private const float HeadLag = 2f;

    // An announced attack takes over within so many ticks: a quarter of the wind-up, so that its second half reads as ever.
    private const float ReleaseTicks = 9f;

    // Behind the rule, the hang goes by this many times faster.
    private const float Hurry = 3f;

    private readonly Dictionary<int, State> _states = [];

    /// <summary>A melee blow on the ghoul <paramref name="ghoulId"/> shows in the next <see cref="Show"/>.</summary>
    public void Hit(int ghoulId, Weapon weapon)
    {
        if (HitStopSettings.IsMelee(weapon))
        {
            StateOf(ghoulId).Struck = true;
        }
    }

    /// <summary>Call once per frame and ghoul, when drawing it.</summary>
    /// <param name="ghoul">The ghoul.</param>
    /// <param name="yaw">Where it faces in the world by the rules, radians about the up axis; not where a hit reaction shows it.</param>
    /// <param name="seconds">The seconds of this frame that count for it (0 while a hit holds it, issue #1019).</param>
    /// <param name="frameSeconds">The real seconds of this frame: the blow itself runs through the hold, or it would hang half struck.</param>
    public GhoulStaggerFrame Show(Ghoul ghoul, float yaw, float seconds, float frameSeconds)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        var state = StateOf(ghoul.Id);
        var stagger = ghoul.Stagger;
        var free = GhoulRecoilPose.Reacts(ghoul) || StaggersFromTheLanding(ghoul);
        var struck = state.Struck || (state.Waiting == stagger.Begun && !Stun.Holds(ghoul.Status));
        var took = struck && !state.Runs && free && stagger.IsActive;
        state.Struck = false;
        state.Waiting = struck && stagger.IsActive && ((IEnemy)ghoul).StaggerWaits ? stagger.Begun : null;
        if (took)
        {
            Begin(state, stagger, yaw);
        }

        if (!state.Runs || ghoul.IsDead)
        {
            state.Runs = false;
            return default;
        }

        var ticks = seconds * SimulationClock.TicksPerSecond;
        state.Tick = Next(state, stagger, ticks, frameSeconds * SimulationClock.TicksPerSecond);
        state.Released += free && state.Released <= 0f ? 0f : ticks;
        var weight = 1f - HitRecoilProfile.Smooth(state.Released / ReleaseTicks);
        if (state.Tick >= state.Ticks || weight <= 0f)
        {
            state.Runs = false;
            return default(GhoulStaggerFrame) with { Took = took };
        }

        var back = HangsUntil(state.Ticks);
        var body = Envelope(state.Tick, state.Ticks);
        var head = Envelope(state.Tick - HeadLag, state.Ticks - HeadLag);
        return new GhoulStaggerFrame(
            true, took, weight * body, weight * head, Math.Clamp((state.Tick + 1f) / (StruckTicks + 1f), 0f, 1f),
            Math.Clamp((state.Tick - back) / (state.Ticks - back), 0f, 1f), state.Side, state.Front, weight);
    }

    /// <summary>Forgets the ghoul <paramref name="ghoulId"/>: its body is gone.</summary>
    public void Forget(int ghoulId) => _states.Remove(ghoulId);

    /// <summary>
    /// How far the pose is <paramref name="tick"/> ticks after the blow of a stagger of <paramref name="ticks"/>: there in three ticks, half
    /// of the time it hangs, then it comes back and is at rest when the stagger ends.
    /// </summary>
    internal static float Envelope(float tick, float ticks)
    {
        if (tick <= -1f || tick >= ticks)
        {
            return 0f;
        }

        if (tick < StruckTicks)
        {
            var left = 1f - ((tick + 1f) / (StruckTicks + 1f));
            return 1f - (left * left);
        }

        var until = HangsUntil(ticks);
        return tick <= until
            ? 1f - (SpringBack * MathF.Sin(MathF.PI / 2f * (tick - StruckTicks) / MathF.Max(until - StruckTicks, 1f)))
            : (1f - SpringBack) * Back(tick, ticks);
    }

    private static float Back(float tick, float ticks) => 1f - HitRecoilProfile.Smooth((tick - HangsUntil(ticks)) / (ticks - HangsUntil(ticks)));

    private static float HangsUntil(float ticks) => MathF.Round(ticks * 0.5f);

    // Struck in the air it staggers when it has landed (issue #1581), from the tick of the landing on. Only the next one ends its leap.
    private static bool StaggersFromTheLanding(Ghoul ghoul) =>
        !ghoul.IsDead && ghoul is { State: GhoulState.Leaping, Leap.Phase: GhoulLeapPhase.Landing, Stagger.IsActive: true };

    private static void Begin(State state, Stagger stagger, float yaw)
    {
        var way = stagger.Way;
        var (cos, sin) = (MathF.Cos(yaw), MathF.Sin(yaw));
        (state.Runs, state.Released, state.Tick, state.Ticks) = (true, 0f, -1f, stagger.Ticks);
        // The attacker stands where the blow came from: that shoulder is the one it strikes back.
        state.Side = (way.X * cos) - (way.Z * sin) > 0f ? -1f : 1f;
        state.Front = way == Vector3.Zero ? -1f : (way.X * sin) + (way.Z * cos);
    }

    private static float Next(State state, Stagger stagger, float ticks, float frameTicks)
    {
        var tick = state.Tick;
        if (tick < StruckTicks)
        {
            return MathF.Min(tick + frameTicks, StruckTicks);
        }

        var until = HangsUntil(state.Ticks);
        var next = tick + ticks;
        if (next < until && next < stagger.Elapsed)
        {
            next = MathF.Min(MathF.Min(tick + (Hurry * ticks), until), stagger.Elapsed);
        }

        // Never ahead of the rule: while a push still moves it, it hangs.
        return stagger.IsActive ? MathF.Max(tick, MathF.Min(next, stagger.Elapsed)) : next;
    }

    private State StateOf(int id)
    {
        if (!_states.TryGetValue(id, out var state))
        {
            state = new State();
            _states[id] = state;
        }

        return state;
    }

    private sealed class State
    {
        public bool Struck { get; set; }

        // Which stagger waits for the landing (Stagger.Begun); null: none. Nothing is left of that blow if the ghoul dies, is stunned or staggers from
        // another one before.
        public int? Waiting { get; set; }

        public bool Runs { get; set; }

        // Where the picture is in the stagger, and how long that is.
        public float Tick { get; set; }

        public float Ticks { get; set; }

        public float Side { get; set; }

        public float Front { get; set; }

        public float Released { get; set; }
    }
}
