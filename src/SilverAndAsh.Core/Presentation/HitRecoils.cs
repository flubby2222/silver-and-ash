using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>What the hit reaction of one enemy adds to its picture in one frame.</summary>
/// <param name="Active">False: nothing to add, draw it as ever.</param>
/// <param name="Yaw">Where it is shown to face (radians about the up axis), also when not <paramref name="Active"/>.</param>
/// <param name="Body">How far the pose of the body is, 1 full, a little below 0 as it swings back.</param>
/// <param name="Head">The same for the head.</param>
/// <param name="Kick">The short kick of a further hit, 1 falling to 0.</param>
/// <param name="Side">+1 or -1: to which side that kick goes.</param>
/// <param name="Hop">0..1..0 while it wheels round to the attacker.</param>
/// <param name="Push">The way of the blow in the enemy's own space as shown (x side, z front), length 1.</param>
/// <param name="Took">A hit of this frame was taken by the reaction: the old jerk of <see cref="HitReaction"/> is not wanted.</param>
public readonly record struct RecoilFrame(
    bool Active, float Yaw, float Body, float Head, float Kick, float Side, float Hop, Vector3 Push, bool Took);

/// <summary>
/// The hit reactions of one kind of enemy in one picture (issue #1022): a hit throws the figure into its pose in the same tick,
/// turned to the attacker, with no fading in. Only the picture: hit bodies, damage and behaviour stay those of <c>Core</c>'s rules.
/// An enemy that announces something (a wind-up, a screech, a spit) does not react, and a reaction that is still running when the
/// announcement begins gives way to it within <see cref="HitRecoilProfile.ReleaseTicks"/>. A blow that was struck before the
/// announcement and arrives while it runs was first: its pose shows, without a turn, and gives way like a running one.
/// </summary>
public sealed class HitRecoils(HitRecoilProfile profile)
{
    private readonly Dictionary<int, State> _states = [];

    /// <summary>
    /// How long the pose of a hit holds before it comes back: until the swing of a melee weapon reaches the target
    /// (<paramref name="secondsToImpact"/>). Not at all for a shot, nor for a blow that <see cref="HeldBlows"/> held back
    /// (<paramref name="hasArrived"/>): that one is told when it has arrived.
    /// </summary>
    public static float LeadSeconds(Weapon weapon, bool hasArrived, float secondsToImpact) =>
        HitStopSettings.IsMelee(weapon) && !hasArrived ? secondsToImpact : 0f;

    /// <summary>
    /// A hit on enemy <paramref name="enemyId"/> from a player standing at <paramref name="attacker"/>. The reaction starts with
    /// the next <see cref="Show"/>. <paramref name="leadSeconds"/>: how long until the swing reaches the target (melee).
    /// <paramref name="beforeWarning"/>: it was struck before the target announced anything (<see cref="HeldBlows.CameBeforeWarning"/>).
    /// </summary>
    public void Hit(int enemyId, Weapon weapon, Vector3 attacker, float leadSeconds, bool beforeWarning = false)
    {
        // What only burns (Cleansing Flame) pushes nothing.
        if (DamageKinds.Of(weapon) != DamageKind.Strike)
        {
            return;
        }

        var state = StateOf(enemyId);
        state.Pending = (attacker, leadSeconds, beforeWarning);
    }

    /// <summary>Call once per frame and enemy, when drawing it.</summary>
    /// <param name="enemyId">The enemy.</param>
    /// <param name="position">Where it really stands.</param>
    /// <param name="worldYaw">Where the world says it faces.</param>
    /// <param name="seconds">The seconds of this frame that count for it (0 while a hit holds it, issue #1019).</param>
    /// <param name="free">False while it announces something: no reaction then.</param>
    /// <param name="canTurn">False while it cannot move of its own (stunned).</param>
    /// <param name="dead">It is dead: no reaction, and it stays turned as it was.</param>
    /// <param name="warning">How far the announcement that runs now is (0..1); null: none runs, or one no blow may show over.</param>
    public RecoilFrame Show(
        int enemyId, Vector3 position, float worldYaw, float seconds, bool free, bool canTurn, bool dead, float? warning = null)
    {
        var state = StateOf(enemyId);
        var pending = state.Pending;
        state.Pending = null;
        if (dead)
        {
            state.Clock.Cancel();
            state.Turn.Cancel();
            state.DeadOffset ??= state.Seen ? RecoilTurn.Wrap(state.Yaw - state.World) : 0f;
            return Rest(state, worldYaw + state.DeadOffset.Value, worldYaw);
        }

        var ticks = seconds * SimulationClock.TicksPerSecond;
        state.Clock.Step(ticks);
        if (state.Released > 0f || (!free && (state.Clock.Active || state.Turn.Turning)))
        {
            state.Released += ticks;
        }

        var late = !free && warning is { } now && now < profile.LateGoneAt && pending is { BeforeWarning: true };
        var took = pending is not null && (free || late);
        if (pending is var (attacker, lead, _) && took)
        {
            Start(state, position, attacker, lead, worldYaw, canTurn && !late);
            state.Late = late;
        }
        else if (state.Released > 0f)
        {
            state.Turn.LetGo();
        }

        // Giving way, the pose goes within a few ticks; a turn takes its own, longer way back: half round at once would be a jump.
        var weight = 1f - HitRecoilProfile.Smooth(state.Released / profile.ReleaseTicks);
        if (state.Late && warning is { } done)
        {
            weight *= 1f - HitRecoilProfile.Smooth((done - profile.LateFadeFrom) / (profile.LateGoneAt - profile.LateFadeFrom));
        }

        var yaw = state.Turn.Show(worldYaw, ticks);
        var givenWay = (state.Released > 0f || state.Late) && weight <= 0f;
        if (!state.Turn.Turning && (givenWay || !state.Clock.Active))
        {
            state.Clock.Cancel();
            (state.Released, state.Late) = (0f, false);
            return Rest(state, worldYaw, worldYaw) with { Took = took };
        }

        (state.Yaw, state.World, state.Seen) = (yaw, worldYaw, true);
        var (cos, sin) = (MathF.Cos(yaw), MathF.Sin(yaw));
        var away = state.Away;
        var push = new Vector3((away.X * cos) - (away.Z * sin), 0f, (away.X * sin) + (away.Z * cos));
        return new RecoilFrame(
            true, yaw, weight * state.Clock.Body, weight * state.Clock.Head, weight * state.Clock.Kick, state.Clock.Side,
            weight * state.Turn.Hop, push, took);
    }

    /// <summary>Drops the hit that waits for the next <see cref="Show"/>: something else shows it (the stagger of the ghoul, issue #1089).</summary>
    public void Dismiss(int enemyId) => StateOf(enemyId).Pending = null;

    /// <summary>Forgets the enemy <paramref name="enemyId"/>: it is gone.</summary>
    public void Forget(int enemyId) => _states.Remove(enemyId);

    private void Start(State state, Vector3 position, Vector3 attacker, float leadSeconds, float worldYaw, bool canTurn)
    {
        // A reaction that was just giving way does not come back: the new hit starts from the beginning.
        if (state.Released > 0f)
        {
            state.Clock.Cancel();
            state.Released = 0f;
        }

        var away = (position - attacker) with { Y = 0f };
        state.Away = away.LengthSquared() > 1e-6f ? Vector3.Normalize(away) : -new Vector3(MathF.Sin(worldYaw), 0f, MathF.Cos(worldYaw));
        state.Clock.Hit(leadSeconds * SimulationClock.TicksPerSecond);
        if (canTurn)
        {
            state.Turn.Start(state.Seen ? state.Yaw : worldYaw, MathF.Atan2(-state.Away.X, -state.Away.Z));
        }
    }

    private static RecoilFrame Rest(State state, float yaw, float worldYaw)
    {
        (state.Yaw, state.World, state.Seen) = (yaw, worldYaw, true);
        return new RecoilFrame(false, yaw, 0f, 0f, 0f, 1f, 0f, -Vector3.UnitZ, false);
    }

    private State StateOf(int id)
    {
        if (!_states.TryGetValue(id, out var state))
        {
            state = new State(profile);
            _states[id] = state;
        }

        return state;
    }

    private sealed class State(HitRecoilProfile profile)
    {
        public HitRecoil Clock { get; } = new(profile);

        public RecoilTurn Turn { get; } = new(profile);

        public (Vector3 Attacker, float LeadSeconds, bool BeforeWarning)? Pending { get; set; }

        // The pose now shown came over a warning that already ran.
        public bool Late { get; set; }

        public Vector3 Away { get; set; }

        public float Released { get; set; }

        // What was shown last, what the world said then, and how far off a dead one stays.
        public float Yaw { get; set; }

        public float World { get; set; }

        public bool Seen { get; set; }

        public float? DeadOffset { get; set; }
    }
}
