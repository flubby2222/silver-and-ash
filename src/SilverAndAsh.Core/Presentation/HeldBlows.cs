using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The blows of the hunter's axe that are still on their way in one player's picture (issue #1541). <c>Core</c>'s rules deal the
/// damage in the tick of the swing; the edge is seen to arrive 8.4 ticks later (<see cref="HitStop.SecondsToImpact"/>). What
/// shows and sounds the hit - the flash, the hit sound, the life bar, the death - waits here until then. The hit-stop, the shake
/// and the hands have a clock of their own for the impact and take the events of the tick itself.
/// <para>
/// Only this player's own melee hits with the axe wait. Every other hit is shown at once, also on a target that a blow is still on
/// its way to. The world is never changed. Call <see cref="Read"/> once per tick, then ask for the rest.
/// </para>
/// </summary>
public sealed class HeldBlows(int playerId)
{
    private sealed record Blow(int TargetId, long Tick, float Share, List<GameEvent> Events)
    {
        public bool Kills { get; set; }
    }

    private readonly List<Blow> _blows = [];
    private readonly List<GameEvent> _shown = [];
    private readonly List<GameEvent> _heard = [];
    private readonly List<int> _doomed = [];

    /// <summary>The events of the last tick for the views of the enemies: without what still waits, with what has just arrived.</summary>
    public IReadOnlyList<GameEvent> Shown => _shown;

    /// <summary>The same for the sounds: a ghoul's death is heard when the edge arrives, though its view knows at once (<see cref="Doomed"/>).</summary>
    public IReadOnlyList<GameEvent> Heard => _heard;

    /// <summary>
    /// The swing of the last tick if its blow lands. It makes no sound of its own: a swing that hits plays only the hit
    /// (<see cref="Audio.SoundBoard.SwingOfHit"/>), and that one is still to come.
    /// </summary>
    public MeleeSwung? SilentSwing { get; private set; }

    /// <summary>
    /// The enemies the blows of the last tick have killed: they stand until the edge arrives (<see cref="HitStop.Stand"/>). The view of a
    /// ghoul gets its death at once, because it falls from the pose it was alive in; the other views get theirs with the edge.
    /// </summary>
    public IReadOnlyList<int> Doomed => _doomed;

    /// <summary>Reads the events of the last tick of <paramref name="world"/>; the edge of a blow that begins now arrives in <paramref name="secondsToImpact"/>.</summary>
    public void Read(GameWorld world, float secondsToImpact)
    {
        ArgumentNullException.ThrowIfNull(world);
        Read(world.Events, world.Ticks, secondsToImpact, id => world.Enemies.FirstOrDefault(enemy => enemy.Id == id)?.MaxHealth ?? 0);
    }

    /// <summary>The same for the <paramref name="events"/> of tick <paramref name="now"/>; <paramref name="maxHealth"/> knows the full health of a target (0: it shows no bar).</summary>
    public void Read(IReadOnlyList<GameEvent> events, long now, float secondsToImpact, Func<int, int> maxHealth)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(maxHealth);
        _shown.Clear();
        _heard.Clear();
        _doomed.Clear();
        SilentSwing = events.Any(IsHeld) ? events.OfType<MeleeSwung>().FirstOrDefault(swung => swung.PlayerId == playerId) : null;
        foreach (var blow in _blows.Where(blow => blow.Tick <= now).ToList())
        {
            Arrive(blow);
        }

        // Rounded down: the tick whose picture reaches the impact, in which the hold of the hit-stop begins as well.
        var due = now + (int)MathF.Floor((secondsToImpact * SimulationClock.TicksPerSecond) + 0.001f);
        for (var i = 0; i < events.Count; i++)
        {
            // The target's own hit event says how much, the one right behind it who and what with.
            if (HitOn(events[i]) is { } hit && i + 1 < events.Count && events[i + 1] is TargetHitBy by && by.TargetId == hit.TargetId && IsHeld(by))
            {
                var full = maxHealth(hit.TargetId);
                _blows.Add(new Blow(hit.TargetId, due, full > 0 ? hit.Damage / (float)full : 0f, [events[i], by]));
                i++;
            }
            else if (DeathOf(events[i]) is { } dead && Waiting(dead) is { } last)
            {
                Die(last, events[i], byTheBlow: LastHitOn(events, i, dead) is { } killer && IsHeld(killer));
            }
            else
            {
                _shown.Add(events[i]);
                _heard.Add(events[i]);
            }
        }
    }

    /// <summary>The <paramref name="bars"/> with the damage still on its way not taken off yet; other hits are off at once.</summary>
    public IReadOnlyList<EnemyLifeBar> Bars(IReadOnlyList<EnemyLifeBar> bars)
    {
        ArgumentNullException.ThrowIfNull(bars);
        return _blows.Count == 0 ? bars : [.. bars.Select(bar => bar with { Share = Before(bar.EnemyId, bar.Share) })];
    }

    /// <summary>The same for the boss's bar in the HUD; <paramref name="bossId"/>: the boss of this fight, null without one.</summary>
    public HudReadout Bars(HudReadout readout, int? bossId)
    {
        ArgumentNullException.ThrowIfNull(readout);
        return readout.Boss is { } bar && bossId is { } id
            ? readout with { Boss = bar with { Health = Before(id, bar.Health) } }
            : readout;
    }

    // What the bar showed before the blows on their way. A target one of them kills has no life left to show.
    private float Before(int targetId, float share)
    {
        var blows = _blows.Where(blow => blow.TargetId == targetId).ToList();
        return blows.Any(blow => blow.Kills) ? share : MathF.Min(1f, share + blows.Sum(blow => blow.Share));
    }

    private void Die(Blow last, GameEvent death, bool byTheBlow)
    {
        if (!byTheBlow)
        {
            // Killed by something else while the blow is on its way: it dies now, so the blow is shown now as well.
            foreach (var blow in _blows.Where(blow => blow.TargetId == last.TargetId).ToList())
            {
                Arrive(blow);
            }

            _shown.Add(death);
            _heard.Add(death);
            return;
        }

        last.Kills = true;
        last.Events.Add(death);
        _doomed.Add(last.TargetId);
        if (death is GhoulDied)
        {
            _shown.Add(death);
        }
    }

    private void Arrive(Blow blow)
    {
        _blows.Remove(blow);
        _shown.AddRange(blow.Events.Where(gameEvent => gameEvent is not GhoulDied));
        _heard.AddRange(blow.Events);
    }

    private bool IsHeld(GameEvent gameEvent) => gameEvent is TargetHitBy { Weapon: Weapon.HuntersAxe } hit && hit.PlayerId == playerId;

    private Blow? Waiting(int targetId) => _blows.LastOrDefault(blow => blow.TargetId == targetId);

    private static TargetHitBy? LastHitOn(IReadOnlyList<GameEvent> events, int before, int targetId)
    {
        for (var i = before - 1; i >= 0; i--)
        {
            if (events[i] is TargetHitBy by && by.TargetId == targetId)
            {
                return by;
            }

            if (HitOn(events[i])?.TargetId == targetId)
            {
                return null;   // burnt: nobody struck it
            }
        }

        return null;
    }

    private static (int TargetId, int Damage)? HitOn(GameEvent gameEvent) => gameEvent switch
    {
        GhoulHit hit => (hit.GhoulId, hit.Damage),
        BatHit hit => (hit.BatId, hit.Damage),
        CryptWardenHit hit => (hit.WardenId, hit.Damage),
        GormHit hit => (hit.GormId, hit.Damage),
        DummyHit hit => (hit.DummyId, hit.Damage),
        _ => null,
    };

    private static int? DeathOf(GameEvent gameEvent) => gameEvent switch
    {
        GhoulDied died => died.GhoulId,
        BatDied died => died.BatId,
        CryptWardenDied died => died.WardenId,
        GormDied died => died.GormId,
        DummyKnockedDown down => down.DummyId,
        _ => null,
    };
}
