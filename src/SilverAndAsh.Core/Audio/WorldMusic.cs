using System.Collections.Frozen;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Audio;

/// <summary>
/// The music clock of a world (issue #1207, music architecture, sections 4 and 6): part of the game state and stepped
/// once at the end of every running tick, so Gorm's phase change can fall on the beat of the boss music. It follows
/// the events of the tick (the boss fight begins, Gorm falls) and Gorm's health (the tension threshold, half his
/// health), reports <see cref="BossTensionReached"/> and <see cref="BossPhaseDue"/> as events and lets
/// <see cref="MusicConductor"/> plan them on the grid of <see cref="MusicPieces.InRun"/>. On the tick the drop begins
/// (P, the first beat at least V after Gorm reached half his health) it lets Gorm begin his phase 2.
/// <para>
/// Only ticks count, no chance and no static state (decision record 0003): every computer of a co-op game comes to
/// the same P. The level music comes back after the fight only with the transitions (music architecture, section 5);
/// until then the boss piece plays its outro and then stays silent.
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
    private bool _tensionReported;
    private bool _phaseReported;
    private bool _fallReported;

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
    /// The tick Gorm's phase 2 begins at (P), once he has reached half his health; null before. Without a boss piece
    /// that could take the drop then (Gorm hurt before his room sealed), P is simply V ticks after that.
    /// </summary>
    public long? PhaseChangeTick { get; private set; }

    /// <summary>
    /// The step at the end of tick <paramref name="now"/>: the cues of <paramref name="gorm"/> and the events of the tick
    /// go to the conductor; the cues join <paramref name="events"/>, and on P Gorm begins his phase 2 (its events too).
    /// </summary>
    public void Step(long now, Gorm? gorm, List<GameEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        var cues = CuesOf(gorm, events);
        foreach (var happened in events)
        {
            if (TrackAfter.TryGetValue(happened.GetType(), out var track))
            {
                _wanted = track;
            }
        }

        TurnBackIfTheBossPieceNeverBegan(events);
        Score = _conductor.Step(now, _wanted, false, [.. events, .. cues]);
        if (cues.OfType<BossPhaseDue>().Any())
        {
            PhaseChangeTick = _conductor.PlannedAt(BossSections.Drop) ?? now + _conductor.Lead;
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
    /// What Gorm's health says this tick: each threshold once, and nothing more for a Gorm who has fallen. His fall is
    /// read from his state as well, once: a blow whose events did not reach the tick (his death by any other way than a
    /// hit of the tick) still ends the boss music.
    /// </summary>
    private List<GameEvent> CuesOf(Gorm? gorm, List<GameEvent> events)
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

        if (!_tensionReported && gorm.Health <= gorm.MaxHealth * _balance.TensionHealth)
        {
            _tensionReported = true;
            cues.Add(new BossTensionReached(gorm.Id));
        }

        if (!_phaseReported && gorm.IsPhase2Due)
        {
            _phaseReported = true;
            cues.Add(new BossPhaseDue(gorm.Id));
        }

        return cues;
    }
}
