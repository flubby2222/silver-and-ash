using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.BotRun;

/// <summary>
/// The wait for a turn to attack (the core's AttackTurns, issue #1403), followed tick by tick for the bot mode "stuck"
/// (issue #1889): several enemies on one player attack one after the other, so one may stand in reach longer than any
/// pause of its own attack and still not hang. It is believed only while the turns really go round. One instance watches
/// one stay (no static state).
/// </summary>
internal sealed class TurnQueue
{
    // Per enemy the ticks in which it got a turn.
    private readonly Dictionary<int, List<long>> _given = [];
    private Dictionary<int, long> _waiting = [];
    private long _now;

    /// <summary>Takes in the tick just played.</summary>
    public void Note(GameWorld world)
    {
        _now = world.Ticks;
        _waiting = CoreInternals.Waiting(world);
        foreach (var id in CoreInternals.TurnsGiven(world))
        {
            if (!_given.TryGetValue(id, out var ticks))
            {
                _given[id] = ticks = [];
            }

            ticks.Add(_now);
        }
    }

    /// <summary>
    /// Whether the enemy <paramref name="id"/>, without an attack since <paramref name="since"/>, waits for its turn
    /// (<see cref="MayStillCome"/>).
    /// </summary>
    public bool Awaits(int id, long since, int within) =>
        _waiting.TryGetValue(id, out var waitingSince) && MayStillCome(id, since, waitingSince, _now, within, _given);

    /// <summary>
    /// Whether the turn of an enemy that asks for one may still come, by the turns given (<paramref name="given"/>: per
    /// enemy the ticks in which it got one). Not if it got one itself after <paramref name="since"/> - then it should have
    /// attacked. Not if another one got two since it waits (<paramref name="waitingSince"/>): the core gives a free time to
    /// the one that attacked longest ago, so nobody comes twice before it. And not if nobody else got one in the last
    /// <paramref name="within"/> ticks before <paramref name="now"/>: then the turns do not go round at all.
    /// </summary>
    internal static bool MayStillCome(
        int id, long since, long waitingSince, long now, int within, IReadOnlyDictionary<int, List<long>> given)
    {
        if (given.TryGetValue(id, out var own) && own.Exists(tick => tick > since))
        {
            return false;
        }

        var others = given.Where(turns => turns.Key != id).Select(turns => turns.Value).ToList();
        return others.TrueForAll(ticks => ticks.Count(tick => tick >= waitingSince) < 2)
            && others.Exists(ticks => ticks.Exists(tick => tick > now - within));
    }
}
