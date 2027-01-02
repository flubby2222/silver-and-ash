using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Who may begin an attack, and when (issue #1403): the attacks on one player land at least
/// <see cref="AttackTurnsBalance.Gap"/> apart, so there is time to get out of the way of each. An enemy that wants to begin
/// asks <see cref="TryTake"/> first and says how long its attack takes to land - the warnings are of different lengths, and a
/// bolt flies. An attack that has begun is never held up or drawn out: the time is kept free before it begins.
/// <para>
/// Nobody waits for good: a free time goes to the enemy whose last attack is the longest ago, and one that loses its reach
/// for a moment keeps its place. One a player cannot see waits
/// <see cref="AttackTurnsBalance.BehindDelay"/> longer before it takes part. No chance is rolled here, so the same seed and
/// the same inputs give the same turns. One for each world; it knows the players only as they come in (online co-op).
/// </para>
/// </summary>
internal sealed class AttackTurns
{
    private const float Rad = MathF.PI / 180f;

    private readonly int _gapTicks;
    private readonly int _behindTicks;

    // An enemy that could not ask for so long (the player walked out of its reach) has not begun to wait anew, and keeps its
    // place before the others (AttackTurnsBalance.KeepPlaceTime).
    private readonly int _keepTicks;
    private readonly float _viewCosine;

    private readonly List<Turn> _turns = [];
    private readonly Dictionary<int, Wait> _waits = [];
    private readonly Dictionary<int, long> _lastTurn = [];
    private long _now;

    public AttackTurns(AttackTurnsBalance values)
    {
        ArgumentNullException.ThrowIfNull(values);
        _gapTicks = SimulationClock.SecondsToTicks(values.Gap);
        _behindTicks = SimulationClock.SecondsToTicks(values.BehindDelay);
        _keepTicks = Math.Max(1, SimulationClock.SecondsToTicks(values.KeepPlaceTime)); // one that asks in every tick last asked in the one before
        _viewCosine = MathF.Cos(values.ViewHalfAngle * Rad);
        WaitPace = values.WaitPace;
        WaitSlack = values.WaitSlack;
        WaitSideTicks = SimulationClock.SecondsToTicks(values.WaitSideTime);
    }

    /// <summary>How fast an enemy on the floor goes round its target while it waits: this share of its speed.</summary>
    public float WaitPace { get; }

    /// <summary>Metres a ghoul that waits may be pushed out of its reach without walking in again (issue #1816).</summary>
    public float WaitSlack { get; }

    /// <summary>For so many ticks at least it keeps to one side meanwhile, before it turns round.</summary>
    public int WaitSideTicks { get; }

    /// <summary>
    /// A new tick, before the enemies act: every turn is put to where its attack stands now. One that was broken off (a
    /// counter, a stun, a death) is given back at once; one that a push holds up lands later. What has landed still counts
    /// until the gap after it is over.
    /// </summary>
    public void Begin(long now)
    {
        _now = now;
        for (var i = _turns.Count - 1; i >= 0; i--)
        {
            var turn = _turns[i];
            if (turn.LandsAt >= now && !turn.OnItsOwn)
            {
                // The last tick counts as well: its own tick comes after this one.
                turn.LandsAt = turn.Enemy.TicksToImpact is { } ticks ? now + ticks - 1 : long.MinValue;
            }

            if (turn.LandsAt == long.MinValue || turn.LandsAt + _gapTicks <= now)
            {
                _turns.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// True if <paramref name="enemy"/> may begin an attack in this tick that lands on <paramref name="targets"/> in
    /// <paramref name="ticksToImpact"/> ticks (1: in the next one) - it then must begin it. False: not now; it asks again in
    /// every tick in which it still wants to.
    /// </summary>
    public bool TryTake(IEnemy enemy, IReadOnlyList<Player> targets, int ticksToImpact)
    {
        if (TryTakeNow(enemy, targets, ticksToImpact))
        {
            return true;
        }

        _waits[enemy.Id] = WaitOf(enemy, targets, ticksToImpact);
        return false;
    }

    /// <summary>
    /// As <see cref="TryTake"/>, for an attack that comes now or not at all (the leap of the stronger ghoul, issue #1581): if it may not, it
    /// does not begin to wait, and so keeps nobody else from a turn. Behind a player's back it therefore never comes.
    /// </summary>
    public bool TryTakeNow(IEnemy enemy, IReadOnlyList<Player> targets, int ticksToImpact)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(targets);
        var wait = WaitOf(enemy, targets, ticksToImpact);
        var landsAt = _now + ticksToImpact;
        if (!wait.IsReady || IsTooClose(landsAt, targets) || SomebodyIsFirst(enemy.Id, wait, landsAt))
        {
            return false;
        }

        _turns.Add(new Turn(enemy, targets) { LandsAt = landsAt });
        _waits.Remove(enemy.Id);
        _lastTurn[enemy.Id] = _now;
        return true;
    }

    /// <summary>
    /// The attack of <paramref name="enemy"/> is due, but there is no way to the target yet (a bat by the mirrors of a
    /// teleporter, issue #1694): what it holds back out of sight counts from now on, not only from the moment it asks - the
    /// way may be free for no longer than that. It takes no turn and keeps nobody else from one.
    /// </summary>
    public void IsDue(IEnemy enemy)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        var since = SinceOf(enemy.Id, out var before);
        if (before?.AskedAt != _now)
        {
            _waits[enemy.Id] = new Wait(enemy, [], since, _now, 0, IsReady: false);
        }
    }

    /// <summary>The attack of <paramref name="enemy"/> has left it (a bolt flies) and lands in <paramref name="ticks"/> ticks, whatever becomes of the enemy.</summary>
    public void LetGo(IEnemy enemy, int ticks)
    {
        if (_turns.Find(turn => ReferenceEquals(turn.Enemy, enemy) && !turn.OnItsOwn && turn.LandsAt >= _now) is { } turn)
        {
            turn.LandsAt = _now + ticks;
            turn.OnItsOwn = true;
        }
    }

    private Wait WaitOf(IEnemy enemy, IReadOnlyList<Player> targets, int ticksToImpact)
    {
        var since = SinceOf(enemy.Id, out var before);

        // Two attacks in one tick (a bat's spit and dive): the quicker one is the one to keep room for.
        var ticks = before?.AskedAt == _now ? Math.Min(before.Value.TicksToImpact, ticksToImpact) : ticksToImpact;
        var ready = _now - since >= _behindTicks || targets.Any(target => Sees(target, enemy.ShownPosition));
        return new Wait(enemy, targets, since, _now, ticks, ready);
    }

    // Since when it waits; the wait it goes on with, if it does.
    private long SinceOf(int id, out Wait? goesOn)
    {
        goesOn = _waits.TryGetValue(id, out var before) && _now - before.AskedAt <= _keepTicks ? before : null;
        return goesOn?.Since ?? _now;
    }

    private bool IsTooClose(long landsAt, IReadOnlyList<Player> targets) =>
        _turns.Any(turn => Math.Abs(turn.LandsAt - landsAt) < _gapTicks && turn.Targets.Any(targets.Contains));

    // An enemy that waits as well, attacked longer ago than this one, and would have to wait longer because of it.
    private bool SomebodyIsFirst(int id, Wait own, long landsAt)
    {
        foreach (var (otherId, other) in _waits)
        {
            if (otherId != id && other.IsReady && !other.Enemy.IsDead && _now - other.AskedAt <= _keepTicks
                && landsAt > _now + other.TicksToImpact - _gapTicks
                && other.Targets.Any(own.Targets.Contains)
                && Order(otherId, other).CompareTo(Order(id, own)) < 0)
            {
                return true;
            }
        }

        return false;
    }

    // The longest without an attack first; of those that never attacked the one that waits longest; then the lower number.
    private (long LastTurn, long Since, int Id) Order(int id, Wait wait) => (_lastTurn.GetValueOrDefault(id, -1), wait.Since, id);

    // On the ground plane, whatever the height: a bat over the player's head is as far to the side as its feet would be.
    private bool Sees(Player player, Vector3 place)
    {
        var way = (place - player.Position) with { Y = 0f };
        return way.LengthSquared() < 0.0001f || Vector3.Dot(Vector3.Normalize(way), player.View.FlatForward) >= _viewCosine;
    }

    // The time one attack takes for itself, until the gap after it is over.
    private sealed class Turn(IEnemy enemy, IReadOnlyList<Player> targets)
    {
        public IEnemy Enemy { get; } = enemy;

        public IReadOnlyList<Player> Targets { get; } = targets;

        public long LandsAt { get; set; }

        // A bolt in the air: no longer the enemy's.
        public bool OnItsOwn { get; set; }
    }

    // An enemy that asked and may not yet. IsReady: seen, or unseen for long enough.
    private readonly record struct Wait(IEnemy Enemy, IReadOnlyList<Player> Targets, long Since, long AskedAt, int TicksToImpact, bool IsReady);
}
