using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// What a crypt warden asks of the world for its third attack (issue #1567): it does not know the room, the other bodies in
/// it or the chance of the run. The world answers (<c>GameWorld.Summons.cs</c>).
/// </summary>
internal interface IGhoulCaller
{
    /// <summary>True if a call of <paramref name="warden"/> would bring at least one ghoul right now.</summary>
    bool CanCall(CryptWarden warden);

    /// <summary>Lets the ghouls <paramref name="warden"/> calls rise. Their ids: as many as may and can come, maybe none.</summary>
    IReadOnlyList<int> Call(CryptWarden warden);
}

// Issue #1567: the third attack of the crypt warden - it calls ghouls out of the floor of its room. Announced for
// SummonWindUpTime, always the same, then up to SummonMax of them rise in a ring round it, evenly spread. It fills up: only
// as many come as are missing from SummonMax living ones it called before. At most every SummonInterval, and only where the
// world has a place for one. What breaks the ring off breaks this off, too: a stun, a counter, the death of the player it goes
// after, its own death. A stagger only keeps it from beginning. Broken off, it did not call - so it tries again.
public sealed partial class CryptWarden
{
    private IGhoulCaller? _caller;

    // Counted like _ticksSinceRing: from when it first goes after someone, while it is awake; a call sets it back to 0.
    private int _ticksSinceSummon;

    /// <summary>How far the announcement of the call has come: 0 at its start, 1 when the ghouls rise. 0 in every other state. For drawing.</summary>
    public float SummonProgress => State == CryptWardenState.WindingUpSummon ? 1f - ((float)_stateTicksLeft / SummonWindUpTicks) : 0f;

    /// <summary>True while it announces the call and is alive.</summary>
    public bool IsAnnouncingSummon => !IsDead && State == CryptWardenState.WindingUpSummon;

    private int SummonWindUpTicks => SimulationClock.SecondsToTicks(_values.SummonWindUpTime);

    // The pause first: looking for a place costs more.
    private bool SummonIsDue() =>
        _caller is not null && _ticksSinceSummon >= SimulationClock.SecondsToTicks(_values.SummonInterval) && _caller.CanCall(this);

    private void BeginSummon(Level level, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        State = CryptWardenState.WindingUpSummon;
        _stateTicksLeft = SummonWindUpTicks;
        events.Add(new CryptWardenSummonWindUp(Id) { Place = Position, TicksToCall = _stateTicksLeft });
        Stand(level, obstacles);
    }

    // Says so if the announcement of a call is what breaks off now: whoever heard or saw it start must know.
    private void SaySummonBroken(ICollection<GameEvent> events)
    {
        if (State == CryptWardenState.WindingUpSummon)
        {
            events.Add(new CryptWardenSummonBroken(Id) { Place = Position });
        }
    }

    private void WindUpSummon(Level level, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        Stand(level, obstacles);
        if (--_stateTicksLeft > 0)
        {
            return;
        }

        // The last place may be gone since it began: then nobody comes, and it goes on all the same.
        events.Add(new CryptWardenSummoned(Id, _caller?.Call(this) ?? []) { Place = Position });
        _ticksSinceSummon = 0;
        State = CryptWardenState.Recovering;
        _stateTicksLeft = _recoverTicks;
    }
}
