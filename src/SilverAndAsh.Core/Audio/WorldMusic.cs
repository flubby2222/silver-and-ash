using System.Collections.Frozen;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Audio;

/// <summary>
/// The music clock of a world (issues #1207 and #1226, music architecture, sections 4 and 6): part of the game state
/// and stepped once at the end of every running tick, so Gorm's phase change falls on the drop of the boss music. It
/// follows the events of the tick (the boss fight begins, Gorm falls) and Gorm's health (the tension threshold),
/// reports <see cref="BossTensionReached"/> as an event once the boss piece plays and lets <see cref="MusicConductor"/>
/// plan the riser and the drop after it on the grid of <see cref="MusicPieces.InRun"/>. The game waits for the music:
/// on the tick the drop begins (P, the riser's start plus its 16 s) it lets Gorm begin his phase 2, whatever his health.
/// <para>
/// Only ticks count, no chance and no static state (decision record 0003): every computer of a co-op game comes to
/// the same P. After the fight the boss piece plays its outro and stays silent; the level music comes back once the
/// outro is over and no player stands in the boss room any more (issue #1219, music architecture, section 5).
/// </para>
/// </summary>
public sealed class WorldMusic
{
    /// <summary>Which event makes which piece wanted: a new part of a run is a new entry.</summary>
    private static readonly FrozenDictionary<Type, MusicTrack> TrackAfter = new Dictionary<Type, MusicTrack>
    {
        [typeof(BossFightStarted)] = MusicTrack.BossFight,
    }.ToFrozenDictionary();

    private readonly MusicBalance _balance;
    private readonly MusicConductor _conductor;
    private MusicTrack _wanted = MusicTrack.Catacombs;
    private bool _tensionDue;
    private bool _tensionReported;
    private bool _fallReported;
    private bool _fightOver;
    private bool _returning;
    private long? _outroBegins;

    /// <summary>The music of a world that starts with the level music at tick <paramref name="start"/>.</summary>
    public WorldMusic(MusicBalance balance, long start)
    {
        ArgumentNullException.ThrowIfNull(balance);
        _balance = balance;
        _conductor = new MusicConductor(balance, MusicTrack.Catacombs, start, MusicPieces.InRun);
        Score = _conductor.Step(start, _wanted, false, []);
    }

    /// <summary>The score after the latest step: the piece, its section and the plan still to come.</summary>
    public MusicScore Score { get; private set; }

    /// <summary>
    /// The tick Gorm's phase 2 begins at (P): the drop of the boss music, known as soon as its riser is planned; null
    /// before. Without a boss piece that plays or is coming when he reaches the tension threshold (Gorm hurt before his
    /// room sealed), P is V ticks plus the length of the riser after that, without music (provisional, issue #1226).
    /// </summary>
    public long? PhaseChangeTick { get; private set; }

    /// <summary>
    /// The step at the end of tick <paramref name="now"/>: the cues of <paramref name="gorm"/> and the events of the tick
    /// go to the conductor; the cues join <paramref name="events"/>, and on P Gorm begins his phase 2 (its events too).
    /// <paramref name="aPlayerIsInTheBossRoom"/> says whether any player stands in the boss room this tick (online co-op:
    /// one is enough); the level music waits for the last one to leave. A caller that does not know leaves it true: the
    /// boss piece then stays silent after its outro.
    /// </summary>
    public void Step(long now, Gorm? gorm, List<GameEvent> events, bool aPlayerIsInTheBossRoom = true)
    {
        ArgumentNullException.ThrowIfNull(events);
        foreach (var happened in events)
        {
            if (TrackAfter.TryGetValue(happened.GetType(), out var track))
            {
                _wanted = track;
            }
        }

        TurnBackIfTheBossPieceNeverBegan(events);
        ReturnToTheLevelAfterTheOutro(now, events, aPlayerIsInTheBossRoom);
        var cues = CuesOf(now, gorm, events);
        Score = _conductor.Step(now, _wanted, false, [.. events, .. cues]);
        RememberTheOutro();
        if (cues.OfType<BossTensionReached>().Any())
        {
            // The threshold is reported only while the boss piece plays, once, and only the cleared boss room ends the
            // fight: no change of piece is planned then and no riser has been, so the drop is always planned here.
            PhaseChangeTick = _conductor.PlannedAt(BossSections.Drop);
        }

        // A fall read from his state is for the music alone: his death sound belongs to the blow that killed him.
        events.AddRange(cues.Where(cue => cue is not GormDied));
        if (gorm is not null && PhaseChangeTick == now)
        {
            gorm.BeginPhase2(events);
        }
    }

    /// <summary>
    /// The fight ends before the boss piece has begun (it waits for a bar of the level music): there is no outro to play,
    /// so the level music is wanted again - the planned change goes the way a player who turns back takes it (struck
    /// out at least V ahead, else a way back with its own lead). Otherwise the boss piece plays its outro.
    /// </summary>
    private void TurnBackIfTheBossPieceNeverBegan(List<GameEvent> events)
    {
        if (Score.Track != MusicTrack.BossFight && events.OfType<BossFightEnded>().Any())
        {
            _wanted = MusicTrack.Catacombs;
        }
    }

    /// <summary>
    /// The fight is over and the boss piece plays its outro (issue #1219): once the outro has run out - the change is
    /// planned V ticks ahead, so on its last V ticks - and no player stands in the boss room, the level music is wanted
    /// again; the conductor plans it on the first bar boundary from then on and it is cross-faded in. A player who stays
    /// keeps the room silent. Once wanted, the level music stays wanted. A fight that never reached its outro is
    /// <see cref="TurnBackIfTheBossPieceNeverBegan"/>.
    /// </summary>
    private void ReturnToTheLevelAfterTheOutro(long now, List<GameEvent> events, bool aPlayerIsInTheBossRoom)
    {
        if (events.OfType<BossFightStarted>().Any())
        {
            _fightOver = false;
            _returning = false;
            _outroBegins = null;
        }

        _fightOver |= events.OfType<BossFightEnded>().Any();
        var boss = MusicPieces.InRun[MusicTrack.BossFight];
        if (_fightOver && _outroBegins is { } begins && !aPlayerIsInTheBossRoom
            && now + _conductor.Lead >= begins + (boss.Section(BossSections.Outro).Bars * boss.TicksPerBar))
        {
            _returning = true;
        }

        if (_returning)
        {
            _wanted = MusicTrack.Catacombs;
        }
    }

    /// <summary>The tick the outro of the boss piece begins at, as soon as the conductor has planned it.</summary>
    private void RememberTheOutro()
    {
        var planned = Score.Plan.FirstOrDefault(entry => entry.Kind == MusicChangeKind.Section && entry.Section == BossSections.Outro);
        _outroBegins = planned?.Tick ?? _outroBegins;
    }

    /// <summary>
    /// What Gorm's health says this tick: the tension threshold once, and nothing more for a Gorm who has fallen. The
    /// riser waits until the boss piece plays (it begins on a bar of the level music), so it never falls on the tick the
    /// piece begins; if no boss piece plays or is coming, his phase change comes without it. His fall is
    /// read from his state as well, once: a blow whose events did not reach the tick (his death by any other way than a
    /// hit of the tick) still ends the boss music.
    /// </summary>
    private List<GameEvent> CuesOf(long now, Gorm? gorm, List<GameEvent> events)
    {
        var cues = new List<GameEvent>();
        if (gorm is null || _fallReported)
        {
            return cues;
        }

        if (gorm.IsDead)
        {
            _fallReported = true;
            if (!events.OfType<GormDied>().Any())
            {
                cues.Add(new GormDied(gorm.Id));
            }

            return cues;
        }

        _tensionDue |= gorm.Health <= gorm.MaxHealth * _balance.TensionHealth;
        if (!_tensionDue || _tensionReported)
        {
            return cues;
        }

        if (Score.Track == MusicTrack.BossFight)
        {
            _tensionReported = true;
            cues.Add(new BossTensionReached(gorm.Id));
        }
        else if (_wanted != MusicTrack.BossFight)
        {
            _tensionReported = true;
            PhaseChangeTick = now + _conductor.Lead + RiserTicks;
        }

        return cues;
    }

    /// <summary>The length of the riser of the boss piece in ticks (16 s).</summary>
    private static int RiserTicks
    {
        get
        {
            var boss = MusicPieces.InRun[MusicTrack.BossFight];
            return boss.Section(BossSections.Riser).Bars * boss.TicksPerBar;
        }
    }
}
