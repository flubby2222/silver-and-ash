using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>How an enemy stood when it was last alive: where it was drawn, its health and how far its status timers lift its life bar (metres).</summary>
public readonly record struct LastStand(Vector3 Place, int Health, float TimerLift);

/// <summary>
/// The blows of the hunter's axe (issue #1541) and the silver blade (issue #1583) that are still on their way in one player's picture
/// (<see cref="HitStopSettings.ShowsWithTheImpact"/>). <c>Core</c>'s rules deal the damage in the tick of the swing; the edge is seen to
/// arrive 8.4 ticks later, the point of the blade 9.2 (<see cref="HitStop.SecondsToImpact"/>). What
/// shows and sounds the hit - the flash, the hit sound, the life bar, the death, and the sparks and the clang of a blow that bounces
/// off (issue #1618) or lands on a guarded front (issue #1802) - waits here until then. What a kill brings - loot, experience, its messages, Gorm's fall - waits
/// with the killing blow (issue #1558, <c>HeldBlows.Rewards.cs</c>). The hit-stop, the shake
/// and the hands have a clock of their own for the impact and take the events of the tick itself.
/// <para>
/// Only this player's own hits with these two wait, and with every other weapon the ones that counter (issue #1087): their flash comes
/// with the flight (<see cref="CounterLanded"/>). Every other hit is shown at once, also on a target that a blow is still on
/// its way to. The world is never changed. Call <see cref="Read"/> once per tick, then ask for the rest.
/// </para>
/// </summary>
public sealed partial class HeldBlows(int playerId)
{
    private sealed record Blow(int TargetId, long Tick, List<GameEvent> Events)
    {
        /// <summary>What the blow takes off the bar (0 to 1).</summary>
        public float Share { get; set; }

        public bool Kills { get; set; }

        /// <summary>The hit of this blow, if it was struck before its target announced anything (issue #1022).</summary>
        public TargetHitBy? Early { get; init; }

        /// <summary>What the kill brings: it waits for the impact as well.</summary>
        public List<GameEvent> Rewards { get; } = [];

        /// <summary>The progress the HUD goes on showing until then; null: the blow brings no experience.</summary>
        public Progress? Before { get; set; }
    }

    private readonly List<Blow> _blows = [];
    private readonly List<GameEvent> _shown = [];
    private readonly List<GameEvent> _heard = [];
    private readonly List<int> _doomed = [];
    private readonly Dictionary<int, LastStand> _lastStands = [];
    private readonly HashSet<int> _announcing = [];   // the enemies that announced something at the end of the last tick read
    private readonly HashSet<GameEvent> _countering = new(ReferenceEqualityComparer.Instance);   // the hits that counter, from the swing until they have arrived
    private readonly HashSet<GameEvent> _early = new(ReferenceEqualityComparer.Instance);

    /// <summary>The events of the last tick for the views of the enemies and the sparks: without what still waits, with what has just arrived.</summary>
    public IReadOnlyList<GameEvent> Shown => _shown;

    /// <summary>The same for the sounds: a ghoul's death is heard when the edge arrives, though its view knows at once (<see cref="Doomed"/>).</summary>
    public IReadOnlyList<GameEvent> Heard => _heard;

    /// <summary>
    /// The swing of the last tick if its blow lands. It makes no sound of its own: a swing that hits plays only the hit
    /// (<see cref="Audio.SoundBoard.SwingOfHit"/>), and that one is still to come.
    /// </summary>
    public MeleeSwung? SilentSwing { get; private set; }

    /// <summary>
    /// The enemies the blows of the last tick have killed. The rules let them die in this tick; in the picture ghoul, crypt warden and dummy
    /// stand (<see cref="HitStop.Stand"/>) and a bat hangs where it was (<see cref="BatMotion.Doom"/>) until the edge arrives, their life
    /// bars with them (<see cref="StandOf"/>). Gorm stands as well (<see cref="ShowsDead"/>). The view of a ghoul gets its death in this
    /// tick already, because it falls from the pose it was alive in; the other views get theirs with the edge.
    /// </summary>
    public IReadOnlyList<int> Doomed => _doomed;

    /// <summary>
    /// How enemy <paramref name="enemyId"/> stood before the blow that has killed it, as long as that blow is on its way; null for every
    /// other enemy. For its life bar (<see cref="EnemyLifeBarLayout"/>).
    /// </summary>
    public LastStand? StandOf(int enemyId) =>
        _blows.Any(blow => blow.Kills && blow.TargetId == enemyId) && _lastStands.TryGetValue(enemyId, out var stand) ? stand : null;

    /// <summary>
    /// The part of a frame's <paramref name="frameSeconds"/> that counts for the hands and the hit-stop: none while the world stands still
    /// (<paramref name="worldStands"/>: a menu is open) with a blow on its way. The blow arrives in ticks, so the weapon waits for it.
    /// </summary>
    public float SecondsOnTheWay(float frameSeconds, bool worldStands) => worldStands && _blows.Count > 0 ? 0f : frameSeconds;

    /// <summary>
    /// How many ticks after the swing a blow shows whose edge arrives in <paramref name="secondsToImpact"/>. Rounded down: the tick
    /// whose picture reaches the impact, in which the hold of the hit-stop begins as well.
    /// </summary>
    public static int TicksToImpact(float secondsToImpact) => SwingTiming.TicksToImpact(secondsToImpact);

    /// <summary>Whether <paramref name="hit"/> is one that waits for its weapon to arrive: when <see cref="Shown"/> has it, it has arrived.</summary>
    public bool Waits(TargetHitBy hit) => IsHeld(hit);

    /// <summary>
    /// Whether <paramref name="hit"/>, one of <see cref="Shown"/>, was struck before its target announced anything (issue #1022): the rules
    /// let the player act first, so a wind-up or screech that began in the tick of the swing or later came after the blow. Its hit reaction
    /// shows even if the announcement runs by the time the blow arrives.
    /// </summary>
    public bool CameBeforeWarning(TargetHitBy hit) => _early.Contains(hit);

    /// <summary>Reads the events of the last tick of <paramref name="world"/>; the edge of a blow that begins now arrives in <paramref name="secondsToImpact"/>.</summary>
    public void Read(GameWorld world, float secondsToImpact)
    {
        ArgumentNullException.ThrowIfNull(world);
        Read(
            world.Events, world.Ticks, secondsToImpact, id => world.Enemies.FirstOrDefault(enemy => enemy.Id == id)?.MaxHealth ?? 0,
            id => _lastStands.TryGetValue(id, out var stand) ? stand.Health : null, _announcing.Contains);
        _announcing.Clear();
        _announcing.UnionWith(world.Enemies.Where(Announces).Select(enemy => enemy.Id));
        foreach (var enemy in world.Enemies.Where(enemy => !enemy.IsDead))
        {
            _lastStands[enemy.Id] = new LastStand(enemy.ShownPosition, enemy.Health, EnemyStatusReadout.TimerLiftOf(enemy));
        }

        RememberForTheHud(world);
    }

    /// <summary>
    /// The same for the <paramref name="events"/> of tick <paramref name="now"/>; <paramref name="maxHealth"/> knows the full health of a target
    /// (0: it shows no bar), <paramref name="healthBefore"/> its health before this tick (null: not known, then the damage counts in full),
    /// <paramref name="announcing"/> whether it announced something before this tick (null: none did).
    /// </summary>
    public void Read(
        IReadOnlyList<GameEvent> events, long now, float secondsToImpact, Func<int, int> maxHealth, Func<int, int?>? healthBefore = null,
        Func<int, bool>? announcing = null)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(maxHealth);
        _shown.Clear();
        _heard.Clear();
        _doomed.Clear();
        _early.Clear();
        FindCounters(events);
        SilentSwing = events.Any(IsHeld) ? events.OfType<MeleeSwung>().FirstOrDefault(swung => swung.PlayerId == playerId) : null;
        foreach (var blow in _blows.Where(blow => blow.Tick <= now).ToList())
        {
            Arrive(blow);
        }

        var due = now + TicksToImpact(secondsToImpact);
        for (var i = 0; i < events.Count; i++)
        {
            // The target's own hit event says how much, the one right behind it who and what with.
            if (HitOn(events[i]) is { } hit && i + 1 < events.Count && events[i + 1] is TargetHitBy by && by.TargetId == hit.TargetId && IsHeld(by))
            {
                var full = maxHealth(hit.TargetId);
                var early = announcing?.Invoke(hit.TargetId) == true ? null : by;
                _blows.Add(new Blow(hit.TargetId, due, [events[i], by]) { Share = full > 0 ? hit.Damage / (float)full : 0f, Early = early });
                i++;
            }
            else if (BouncesOff(events[i]) is { } off)
            {
                _blows.Add(new Blow(off.TargetId, due, [off]));
            }
            else if (events[i] is HitGuarded guarded && _blows.LastOrDefault(blow => blow.Tick == due && Wards(guarded, blow)) is { } warded)
            {
                warded.Events.Add(guarded);
            }
            else if (DeathOf(events[i]) is { } dead && Waiting(dead) is { } last)
            {
                var byTheBlow = LastHitOn(events, i, dead) is { } killer && IsHeld(killer);
                if (byTheBlow && maxHealth(dead) is > 0 and var full && healthBefore?.Invoke(dead) is { } before)
                {
                    // It took no more than was left: a heavy blow must not fill the bar up. Other hits of this tick are off already.
                    last.Share = Math.Max(0, before - DamageBefore(events, i, last)) / (float)full;
                }

                Die(last, events[i], byTheBlow);
            }
            else
            {
                if (events[i] is TargetHitBy shownNow && announcing?.Invoke(shownNow.TargetId) != true)
                {
                    _early.Add(shownNow);
                }

                _shown.Add(events[i]);
                _heard.Add(events[i]);
            }
        }

        HoldRewards(events);
    }

    /// <summary>The <paramref name="bars"/> with the damage still on its way not taken off yet; other hits are off at once.</summary>
    public IReadOnlyList<EnemyLifeBar> Bars(IReadOnlyList<EnemyLifeBar> bars)
    {
        ArgumentNullException.ThrowIfNull(bars);
        return _blows.Count == 0 ? bars : [.. bars.Select(bar => bar with { Share = Before(bar.EnemyId, bar.Share) })];
    }

    /// <summary>
    /// The same for the HUD: the boss's bar (<paramref name="bossId"/>: the boss of this fight, null without one), which also stays
    /// until the blow that kills him arrives, and the experience, level and boon signs a kill brings (issue #1558).
    /// </summary>
    public HudReadout Bars(HudReadout readout, int? bossId)
    {
        ArgumentNullException.ThrowIfNull(readout);
        return ProgressBefore(BossBar(readout, bossId));
    }

    // What the bar showed before the blows on their way, also of a target one of them kills.
    private float Before(int targetId, float share) =>
        MathF.Min(1f, share + _blows.Where(blow => blow.TargetId == targetId).Sum(blow => blow.Share));

    // What the hits before the death at index `death` took off its target in this tick, without the blow that killed it.
    private static int DamageBefore(IReadOnlyList<GameEvent> events, int death, Blow blow) =>
        events.Take(death).Where(gameEvent => !ReferenceEquals(gameEvent, blow.Events[0])).Sum(gameEvent => HitOn(gameEvent) is { } hit && hit.TargetId == blow.TargetId ? hit.Damage : 0);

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
        if (blow.Early is { } early)
        {
            _early.Add(early);
        }

        _shown.AddRange(blow.Events.Where(gameEvent => gameEvent is not GhoulDied));
        _shown.AddRange(blow.Rewards);
        _heard.AddRange(blow.Events);
        _heard.AddRange(blow.Rewards);
    }

    // A wind-up, a screech, a dive, a spit on its way or a crossbow being spanned: what a hit reaction leaves alone. Every
    // kind whose reaction asks CameBeforeWarning needs its line here, or a blow struck during its warning counts as one from
    // before it.
    private static bool Announces(IEnemy enemy) => enemy switch
    {
        Ghoul ghoul => ghoul.IsAnnouncingBlow,
        Bat bat => !bat.IsDead && (bat.State is BatState.Screeching or BatState.Diving || bat.SpitWindUpProgress > 0f),
        CrossbowSkeleton skeleton => !skeleton.IsDead && skeleton.State == CrossbowSkeletonState.Announcing,
        _ => false,
    };

    private bool IsHeld(GameEvent gameEvent) =>
        gameEvent is TargetHitBy hit && hit.PlayerId == playerId && (HitStopSettings.ShowsWithTheImpact(hit.Weapon) || _countering.Contains(hit));

    // The rules say what counters right after the hits of the swing (EnemyCountered). What arrives in this tick still counts as held.
    private void FindCounters(IReadOnlyList<GameEvent> events)
    {
        _countering.RemoveWhere(hit => !_blows.Exists(blow => blow.Events.Contains(hit)));
        foreach (var countered in events.OfType<EnemyCountered>().Where(countered => countered.PlayerId == playerId))
        {
            _countering.UnionWith(events.OfType<TargetHitBy>().Where(
                hit => hit.PlayerId == playerId && hit.TargetId == countered.TargetId && hit.Weapon == Weapons.ForDamage(countered.Weapon)));
        }
    }

    // Such a blow bounces off its target (issue #1618): sparks and clang come with the weapon as well. The swing is heard at
    // once, because no hit sound takes its place.
    private AttackDeflected? BouncesOff(GameEvent gameEvent) =>
        gameEvent is AttackDeflected off && off.PlayerId == playerId && HitStopSettings.ShowsWithTheImpact(Weapons.ForDamage(off.Weapon)) ? off : null;

    // The sparks of a hit on a guarded front (issue #1802) come with the hit itself.
    private static bool Wards(HitGuarded guarded, Blow blow) => blow.Events.OfType<TargetHitBy>().Any(
        hit => hit.TargetId == guarded.TargetId && hit.PlayerId == guarded.PlayerId && hit.Weapon == Weapons.ForDamage(guarded.Weapon));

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
        CrossbowSkeletonHit hit => (hit.SkeletonId, hit.Damage),
        GormHit hit => (hit.GormId, hit.Damage),
        DummyHit hit => (hit.DummyId, hit.Damage),
        _ => null,
    };

    private static int? DeathOf(GameEvent gameEvent) => gameEvent switch
    {
        GhoulDied died => died.GhoulId,
        BatDied died => died.BatId,
        CryptWardenDied died => died.WardenId,
        CrossbowSkeletonDied died => died.SkeletonId,
        GormDied died => died.GormId,
        DummyKnockedDown down => down.DummyId,
        _ => null,
    };
}
