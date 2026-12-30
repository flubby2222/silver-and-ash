using System.Collections.Frozen;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Audio;

/// <summary>
/// Decides when a fight begins and ends (issues #1204 and #1208, music architecture, section 2): a fight begins with
/// the first sign of one and is over after <see cref="MusicBalance.CombatAfterTicks"/> without a sign. A sign is an
/// enemy that is after a player (the world says so tick by tick, see <see cref="GameWorld"/>) or one of the events of
/// <see cref="Signs"/> - a table, a new sign is a new entry. A blow alone is no sign: an enemy that dies of the first
/// one never noticed anybody, and one that survives it is after the player from then on. The begin of the boss fight is
/// none either: it has its own piece. Core decides, not the presentation.
/// </summary>
public sealed class CombatWatch
{
    /// <summary>The events that show a fight: an enemy noticing or winding up, an arena sealing.</summary>
    public static FrozenSet<Type> Signs { get; } = new[]
    {
        typeof(GhoulNoticed), typeof(GhoulWindUp), typeof(BatScreeched), typeof(BatSpitWindUp),
        typeof(CryptWardenWindUp), typeof(CryptWardenRingWindUp), typeof(CrossbowSkeletonWindUp), typeof(GormWindUp), typeof(RoomSealed),
    }.ToFrozenSet();

    private readonly int _afterTicks;
    private bool _fighting;
    private long _lastSign;

    /// <summary>A watch with the after-time of <paramref name="balance"/>.</summary>
    public CombatWatch(MusicBalance balance)
    {
        ArgumentNullException.ThrowIfNull(balance);
        _afterTicks = balance.CombatAfterTicks;
    }

    /// <summary>True while a fight goes on.</summary>
    public bool Fighting => _fighting;

    /// <summary>
    /// The events of tick <paramref name="now"/> and whether an enemy is after a player in it
    /// (<paramref name="anEnemyIsAfterAPlayer"/>): <see cref="CombatStarted"/> on the first sign, <see cref="CombatEnded"/>
    /// once the last sign lies <see cref="MusicBalance.CombatAfterTicks"/> back; otherwise none.
    /// </summary>
    public IReadOnlyList<GameEvent> Step(long now, IEnumerable<GameEvent> events, bool anEnemyIsAfterAPlayer = false)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (anEnemyIsAfterAPlayer || events.Any(happened => Signs.Contains(happened.GetType())))
        {
            _lastSign = now;
            if (!_fighting)
            {
                _fighting = true;
                return [new CombatStarted()];
            }

            return [];
        }

        if (_fighting && now - _lastSign >= _afterTicks)
        {
            _fighting = false;
            return [new CombatEnded()];
        }

        return [];
    }
}

/// <summary>
/// The music of a run as Core plans it (issue #1204): reads each tick of a world once, lets <see cref="CombatWatch"/>
/// turn its events into fights and <see cref="MusicConductor"/> plan the changes on the grid. The presentation still
/// plays <see cref="MusicMixer"/> today; the mixer of issue #1205 plays this plan. A different world (a new run, the
/// level started again) begins a new plan - nothing carries over.
/// </summary>
public sealed class RunScore
{
    private GameWorld? _world;
    private CombatWatch? _watch;
    private MusicConductor? _conductor;
    private MusicScore? _score;
    private long _tick;

    /// <summary>
    /// The score of <paramref name="world"/> after its latest tick, for the piece <paramref name="wish"/> asks for. Called
    /// again in the same tick (several frames, the pause) it plans nothing new.
    /// </summary>
    public MusicScore Read(GameWorld world, MusicWish wish)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!ReferenceEquals(world, _world))
        {
            _world = world;
            _watch = new CombatWatch(world.Balance.Music);
            _conductor = new MusicConductor(world.Balance.Music, wish.Track, world.Ticks);
            _score = null;
        }

        if (_score is null || world.Ticks != _tick)
        {
            _tick = world.Ticks;
            var cues = _watch!.Step(world.Ticks, world.Events);
            _score = _conductor!.Step(world.Ticks, wish.Track, wish.Paused, cues);
        }

        return _score with { Paused = wish.Paused };
    }
}
