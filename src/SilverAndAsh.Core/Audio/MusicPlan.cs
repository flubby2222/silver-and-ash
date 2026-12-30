using System.Collections.Frozen;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Audio;

/// <summary>
/// The music clock (issue #1204, music architecture, section 1): a piece started at tick <paramref name="Start"/> has
/// its bar boundaries at Start + k x <paramref name="TicksPerBar"/> and its beats at Start + k x
/// <paramref name="TicksPerBeat"/>. Counted from Core's own ticks, never from the playback (decision record 0003).
/// 0 ticks per bar (or beat) = no grid: every tick is a boundary.
/// </summary>
public readonly record struct MusicClock(long Start, int TicksPerBar, int TicksPerBeat)
{
    /// <summary>The clock of <paramref name="piece"/> started at <paramref name="start"/> (no grid for no piece).</summary>
    public static MusicClock Of(MusicPiece? piece, long start) =>
        new(start, piece?.TicksPerBar ?? 0, piece?.TicksPerBeat ?? 0);

    /// <summary>The first bar boundary at or after <paramref name="tick"/>.</summary>
    public long NextBar(long tick) => Next(tick, TicksPerBar);

    /// <summary>The first beat at or after <paramref name="tick"/>; a bar boundary if a beat is not whole ticks.</summary>
    public long NextBeat(long tick) => TicksPerBeat > 0 ? Next(tick, TicksPerBeat) : NextBar(tick);

    /// <summary>The first boundary at or after <paramref name="tick"/> where a section with <paramref name="entrance"/> may begin.</summary>
    public long Next(long tick, SectionEntrance entrance) => entrance == SectionEntrance.Beat ? NextBeat(tick) : NextBar(tick);

    /// <summary>Whole bars from the start to <paramref name="tick"/> (0 before the start or without grid).</summary>
    public long BarsAt(long tick) => TicksPerBar > 0 && tick > Start ? (tick - Start) / TicksPerBar : 0;

    private long Next(long tick, int step)
    {
        if (step <= 0 || tick <= Start)
        {
            return Math.Max(tick, Start);
        }

        var steps = (tick - Start + step - 1) / step;
        return Start + steps * step;
    }
}

/// <summary>What a plan entry changes.</summary>
public enum MusicChangeKind
{
    /// <summary>Another piece begins (its grid starts at the entry's tick).</summary>
    Track,

    /// <summary>The next section of the piece begins.</summary>
    Section,

    /// <summary>The combat layer fades in over one bar.</summary>
    CombatLayerIn,

    /// <summary>The combat layer fades out over one bar.</summary>
    CombatLayerOut,
}

/// <summary>
/// One entry of the music plan: at <paramref name="Tick"/>, <paramref name="Kind"/> happens. A piece that
/// <paramref name="Resumes"/> goes on where it would stand had it not been left (the combat music taken up while its
/// ending plays) instead of beginning anew. <paramref name="FadeTicks"/>: how long the cross-fade into the piece takes;
/// null = a bar of the piece before. <paramref name="LetsEnd"/>: the piece before is not faded out but plays to its own
/// end under the new one (the ending of the combat music, issue #1208).
/// </summary>
public sealed record MusicEntry(
    long Tick, MusicChangeKind Kind, MusicTrack Track = MusicTrack.None, string? Section = null, bool Resumes = false,
    int? FadeTicks = null, bool LetsEnd = false);

/// <summary>
/// The music wish with layers and plan (issue #1204, music architecture, section 4): the piece now, its clock, the
/// section now, the volume of the combat layer now (0 or 1; it fades over one bar from <see cref="LayerChange"/>),
/// and every planned change still to come. The presentation plays by it and decides no change itself.
/// </summary>
public sealed record MusicScore(
    MusicTrack Track,
    bool Paused,
    MusicClock Clock,
    string? Section,
    float CombatLayer,
    MusicEntry? LayerChange,
    IReadOnlyList<MusicEntry> Plan);

/// <summary>
/// "A fight begins" (issue #1204): an enemy noticed a player or a fight sign came after a quiet time. Reported by
/// <see cref="CombatWatch"/>, not by the world.
/// </summary>
public sealed record CombatStarted : GameEvent;

/// <summary>"The fight is over": no sign of a fight for <see cref="MusicBalance.CombatAfterTicks"/>.</summary>
public sealed record CombatEnded : GameEvent;

/// <summary>
/// Gorm (<paramref name="GormId"/>) has fallen to the tension threshold (<see cref="MusicBalance.TensionHealth"/>, issues
/// #1207 and #1226): the riser of the boss music begins at the first bar boundary at least V later and runs once into
/// the drop, on which Gorm begins his phase 2. Reported once per fight by <see cref="WorldMusic"/>, as soon as the boss
/// piece plays.
/// </summary>
public sealed record BossTensionReached(int GormId) : GameEvent;

/// <summary>
/// Forms the music plan (issue #1204, music architecture, sections 1, 2, 3 and 6). Every change triggered at tick T lies
/// at the first boundary of the grid at or after T + V (<see cref="MusicBalance.LeadTicks"/>). A planned entry may only
/// be struck out while it lies at least V ahead of the tick of the change; closer, it stays, and the counter-move is a
/// new entry with its own lead. One per run, no static state.
/// </summary>
public sealed class MusicConductor
{
    /// <summary>
    /// What a music event does to the plan: the table the events of <see cref="CombatWatch"/> and of the boss fight
    /// (riser and drop, Gorm falling, issues #1207 and #1226) go into - a new event is a new entry.
    /// </summary>
    private static readonly FrozenDictionary<Type, Action<MusicConductor, long>> Reactions =
        new Dictionary<Type, Action<MusicConductor, long>>
        {
            [typeof(CombatStarted)] = (conductor, now) => conductor.Combat(true, now),
            [typeof(CombatEnded)] = (conductor, now) => conductor.Combat(false, now),
            [typeof(BossTensionReached)] = (conductor, now) => conductor.Rise(now),
            [typeof(GormDied)] = (conductor, now) => conductor.Fall(now),
        }.ToFrozenDictionary();

    private readonly int _lead;
    private readonly int _combatFadeIn;
    private readonly int _levelFadeIn;
    private readonly int _barsOfTheEndingAlone;
    private long _combatStart;
    private long _combatHeardUntil = long.MinValue;
    private readonly FrozenDictionary<MusicTrack, MusicPiece> _pieces;
    private readonly List<MusicEntry> _plan = [];
    private MusicTrack _track;
    private MusicClock _clock;
    private string? _section;
    private long _sectionStart;
    private bool _layerOn;
    private bool _fighting;
    private MusicEntry? _layerChange;
    private long _now;

    /// <summary>A conductor that starts <paramref name="track"/> at tick <paramref name="start"/>.</summary>
    public MusicConductor(MusicBalance balance, MusicTrack track, long start, FrozenDictionary<MusicTrack, MusicPiece>? pieces = null)
    {
        ArgumentNullException.ThrowIfNull(balance);
        _lead = balance.LeadTicks;
        _combatFadeIn = balance.CombatFadeInTicks;
        _levelFadeIn = balance.AfterCombatFadeInTicks;
        _barsOfTheEndingAlone = balance.AfterCombatBars;
        _pieces = pieces ?? MusicPieces.Table;
        _now = start - 1;
        Begin(track, start);
    }

    /// <summary>The lead V in ticks.</summary>
    public int Lead => _lead;

    /// <summary>The entries still to come, earliest first.</summary>
    public IReadOnlyList<MusicEntry> Plan => _plan;

    /// <summary>
    /// One step at tick <paramref name="now"/> (the world's ticks; they stand still in the pause): first what was due by
    /// now happens, then <paramref name="events"/> go through the table and a <paramref name="wanted"/> piece other than
    /// the planned one is planned. A step at the same tick again changes nothing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="now"/> lies before the last step.</exception>
    public MusicScore Step(long now, MusicTrack wanted, bool paused, IEnumerable<GameEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentOutOfRangeException.ThrowIfLessThan(now, _now);
        if (now > _now)
        {
            _now = now;
            Play(now);
            foreach (var happened in events)
            {
                if (Reactions.TryGetValue(happened.GetType(), out var react))
                {
                    react(this, now);
                }
            }

            ChangeTrack(wanted, now);
        }

        var section = Follow(_pieces.GetValueOrDefault(_track), _section, _sectionStart, _now);
        return new MusicScore(_track, paused, _clock, section, _layerOn ? 1f : 0f, _layerChange, [.. _plan]);
    }

    /// <summary>
    /// A fight begins (<paramref name="fighting"/> true) or ends at <paramref name="now"/>. The conductor keeps it in mind:
    /// the combat layer follows the fight and the piece that plays (or is planned last) - see <see cref="FitLayer"/>.
    /// </summary>
    public void Combat(bool fighting, long now)
    {
        _fighting = fighting;
        FitLayer(now);
    }

    /// <summary>
    /// The piece <paramref name="wanted"/> shall play: on a grid it begins at the first bar boundary from now + V, without
    /// one (the merchant) at now + V. The combat music waits for no bar: it begins at now + V, a fight does not wait
    /// (issue #1208). Out of the combat music into the level music leads its ending, see <see cref="EndTheFight"/>. A
    /// change the other way at least V ahead is struck out instead (a player turns back); entries after the change belong
    /// to the old piece and go with it.
    /// </summary>
    public void ChangeTrack(MusicTrack wanted, long now)
    {
        var pending = _plan.LastOrDefault(entry => entry.Kind == MusicChangeKind.Track);
        var willPlay = pending?.Track ?? _track;
        if (willPlay == wanted)
        {
            return;
        }

        if (pending is not null && pending.Tick >= now + _lead && TrackAt(pending.Tick - 1) == wanted)
        {
            StrikeFrom(pending.Tick);
            if (wanted == MusicTrack.Combat)
            {
                LeaveTheEnding(now);
            }
        }
        else if (wanted == MusicTrack.Catacombs && TrackAt(now + _lead - 1) == MusicTrack.Combat)
        {
            EndTheFight(now);
        }
        else
        {
            // A change planned for the same tick is replaced, not joined: it would never sound.
            var tick = wanted == MusicTrack.Combat ? now + _lead : Align(now + _lead, SectionEntrance.Bar);
            StrikeFrom(tick);
            Add(ChangeAt(tick, wanted));
        }

        FitLayer(now);
    }

    /// <summary>
    /// The entry that changes to <paramref name="wanted"/> at <paramref name="tick"/>: the combat music has a cross-fade of
    /// its own and is taken up where it is while it is still heard, every other change begins its piece anew.
    /// </summary>
    private MusicEntry ChangeAt(long tick, MusicTrack wanted)
    {
        var entry = new MusicEntry(tick, MusicChangeKind.Track, wanted);
        if (wanted == MusicTrack.Combat)
        {
            return entry with { Resumes = tick < _combatHeardUntil, FadeTicks = _combatFadeIn };
        }

        if (TrackAt(tick) == MusicTrack.Combat)
        {
            _combatHeardUntil = tick + (_pieces.GetValueOrDefault(MusicTrack.Combat)?.TicksPerBar ?? 0);
        }

        return entry;
    }

    /// <summary>
    /// The fight is over at <paramref name="now"/> (issue #1208): the ending of the combat music begins on its first bar
    /// line from now + V, and <see cref="MusicBalance.AfterCombatBars"/> bars into it the level music begins anew and
    /// fades in while the ending plays to its end. If the ending plays already (the player looked into the antechamber
    /// and turned back), it goes on and the level music comes on the next bar line. A combat piece without an ending is
    /// left like any other piece.
    /// </summary>
    private void EndTheFight(long now)
    {
        StrikeFrom(now + _lead);
        var begins = EndingAt(now + _lead);
        if (begins is null && TryPlanSection(CombatSections.Ending, now, out var planned))
        {
            begins = planned;
        }

        if (begins is not { } ending)
        {
            Add(ChangeAt(Align(now + _lead, SectionEntrance.Bar), MusicTrack.Catacombs));
            return;
        }

        var piece = _pieces[MusicTrack.Combat];
        _combatHeardUntil = ending + ((long)piece.Section(CombatSections.Ending).Bars * piece.TicksPerBar);
        var back = Align(Math.Max(now + _lead, ending + ((long)_barsOfTheEndingAlone * piece.TicksPerBar)), SectionEntrance.Bar);
        Add(new MusicEntry(back, MusicChangeKind.Track, MusicTrack.Catacombs, null, false, _levelFadeIn, LetsEnd: true));
    }

    /// <summary>
    /// A fight begins at <paramref name="now"/> while the combat music still plays, its change to another piece just struck
    /// out: an ending at least V ahead is struck out too, and one that plays (or is too close) is cross-faded back into
    /// the loop, which stands where it would without the ending - on the same beat.
    /// </summary>
    private void LeaveTheEnding(long now)
    {
        if (!CancelSection(CombatSections.Ending, now) && EndingAt(now + _lead) is not null)
        {
            Add(new MusicEntry(now + _lead, MusicChangeKind.Track, MusicTrack.Combat, null, Resumes: true, _combatFadeIn));
        }
    }

    /// <summary>The tick the ending of the combat music began at if it is the section at <paramref name="tick"/>, else null.</summary>
    private long? EndingAt(long tick)
    {
        long? begins = _section == CombatSections.Ending ? _sectionStart : null;
        foreach (var entry in _plan.TakeWhile(planned => planned.Tick <= tick))
        {
            begins = entry is { Kind: MusicChangeKind.Section, Section: CombatSections.Ending } ? entry.Tick : null;
        }

        return begins;
    }

    /// <summary>The tick the clock of the piece of <paramref name="entry"/> counts from.</summary>
    private long StartOf(MusicEntry entry) => entry.Resumes ? _combatStart : entry.Tick;

    /// <summary>
    /// Section <paramref name="name"/> of the piece shall begin: at the first boundary from now + V of its entrance (on
    /// the beat for the drop, else at a bar boundary), on the grid that counts then.
    /// </summary>
    /// <returns>The tick it begins at.</returns>
    /// <exception cref="ArgumentException">
    /// The piece playing then has no such section - or it ends on that very boundary, because another piece is planned
    /// to begin there.
    /// </exception>
    public long PlanSection(string name, long now) =>
        TryPlanSection(name, now, out var tick)
            ? tick
            : throw new ArgumentException($"No piece with the section \"{name}\" plays then.", nameof(name));

    /// <summary>
    /// Like <see cref="PlanSection"/>, but without a throw: false (and the plan unchanged) if the piece playing then has
    /// no such section or a planned change of piece falls on the boundary it would begin at - it would never sound
    /// (review of PR #1211: Gorm falls while the change back to the level music is planned).
    /// A section planned for the tick of another one replaces it: both on one tick, the first would never sound.
    /// </summary>
    public bool TryPlanSection(string name, long now, out long tick)
    {
        var earliest = now + _lead;
        var piece = _pieces.GetValueOrDefault(TrackAt(earliest));
        var section = piece?.Sections.FirstOrDefault(candidate => candidate.Name == name);
        tick = section is null ? 0 : Align(earliest, section.Entrance);
        if (section is null || TrackAt(tick) != piece!.Track)
        {
            tick = 0;
            return false;
        }

        var at = tick;
        _plan.RemoveAll(entry => entry.Tick > at || (entry.Tick == at && entry.Kind == MusicChangeKind.Section));
        Add(new MusicEntry(tick, MusicChangeKind.Section, piece.Track, name));
        return true;
    }

    /// <summary>The tick the planned start of section <paramref name="name"/> lies at; null if none is planned.</summary>
    public long? PlannedAt(string name) =>
        _plan.FirstOrDefault(entry => entry.Kind == MusicChangeKind.Section && entry.Section == name)?.Tick;

    /// <summary>
    /// Strikes out the planned start of section <paramref name="name"/> if it lies at least V after
    /// <paramref name="now"/> (a section no longer wanted).
    /// </summary>
    /// <returns>False if no such entry is planned or it lies closer than V: then it stays.</returns>
    public bool CancelSection(string name, long now)
    {
        var entry = _plan.FirstOrDefault(planned => planned.Kind == MusicChangeKind.Section && planned.Section == name);
        if (entry is null || entry.Tick < now + _lead)
        {
            return false;
        }

        StrikeFrom(entry.Tick);
        return true;
    }

    /// <summary>
    /// Gorm has fallen to the tension threshold at <paramref name="now"/> (issue #1226, music architecture, section 4):
    /// the riser begins at the first bar boundary from now + V and runs once, all its bars; the drop is planned right
    /// after it (the riser's start plus its length), so Gorm's phase change has a tick from now on. Nothing happens once
    /// the riser is planned or has begun, or if the piece playing then has no riser. A drop is only ever planned with
    /// its riser, which is then planned or playing: the guard needs no check of its own for the drop. Phase 2 follows
    /// the drop without a plan entry, so the section last entered stays the drop while phase 2 plays.
    /// </summary>
    /// <returns>The tick the drop begins at; null if no riser was planned.</returns>
    public long? Rise(long now)
    {
        if (PlannedAt(BossSections.Riser) is not null
            || _section is BossSections.Riser or BossSections.Drop or BossSections.Outro
            || !TryPlanSection(BossSections.Riser, now, out var riser))
        {
            return null;
        }

        var piece = _pieces[TrackAt(riser)];
        var drop = riser + (piece.Section(BossSections.Riser).Bars * piece.TicksPerBar);
        Add(new MusicEntry(drop, MusicChangeKind.Section, piece.Track, BossSections.Drop));
        return drop;
    }

    /// <summary>
    /// Gorm falls at <paramref name="now"/> (music architecture, section 4, point 5): a riser or drop still at least V
    /// ahead is struck out, a closer one stays (it is in the mixer's buffer already); the outro begins at the first bar
    /// boundary from now + V. Planning the outro does the striking: a riser or drop at least V ahead lies on a bar at
    /// or after the outro's, and <see cref="TryPlanSection"/> strikes out everything from its tick on.
    /// </summary>
    public void Fall(long now) => TryPlanSection(BossSections.Outro, now, out _);

    private static bool IsLayer(MusicEntry entry) =>
        entry.Kind is MusicChangeKind.CombatLayerIn or MusicChangeKind.CombatLayerOut;

    /// <summary>
    /// Brings the combat layer of the last planned piece in line with the fight: on while a fight goes on and the piece
    /// has a layer, else off. A new piece begins without layer, so a fight that runs on into it fades the layer in on
    /// the tick the piece begins. A move the other way at least V ahead is struck out; otherwise the change lies on the
    /// first bar boundary from now + V - never before the last planned piece begins.
    /// </summary>
    private void FitLayer(long now)
    {
        var lastPiece = _plan.FindLastIndex(entry => entry.Kind == MusicChangeKind.Track);
        var wanted = _fighting && _pieces.GetValueOrDefault(TrackAt(long.MaxValue))?.HasCombatLayer == true;
        if (LayerAtEnd() == wanted)
        {
            return;
        }

        var pending = _plan.Skip(lastPiece + 1).LastOrDefault(IsLayer);
        if (pending is not null && pending.Tick >= now + _lead)
        {
            _plan.Remove(pending);
            return;
        }

        var tick = lastPiece >= 0 && _plan[lastPiece].Tick >= now + _lead
            ? _plan[lastPiece].Tick
            : Align(now + _lead, SectionEntrance.Bar);
        Add(new MusicEntry(tick, wanted ? MusicChangeKind.CombatLayerIn : MusicChangeKind.CombatLayerOut));
    }

    /// <summary>Whether the combat layer plays once the whole plan has been played: a new piece begins without it.</summary>
    private bool LayerAtEnd()
    {
        var on = _layerOn;
        foreach (var entry in _plan)
        {
            on = entry.Kind switch
            {
                MusicChangeKind.Track => false,
                MusicChangeKind.CombatLayerIn => true,
                MusicChangeKind.CombatLayerOut => false,
                _ => on,
            };
        }

        return on;
    }

    private void Begin(MusicTrack track, long start)
    {
        _track = track;
        if (track == MusicTrack.Combat)
        {
            _combatStart = start;
        }

        var piece = _pieces.GetValueOrDefault(track);
        _clock = MusicClock.Of(piece, start);
        _section = piece?.Sections.Count > 0 ? piece.Sections[0].Name : null;
        _sectionStart = start;
        _layerOn = false;
        _layerChange = null;
    }

    private void Play(long now)
    {
        while (_plan.Count > 0 && _plan[0].Tick <= now)
        {
            var entry = _plan[0];
            _plan.RemoveAt(0);
            Apply(entry);
        }
    }

    private void Apply(MusicEntry entry)
    {
        switch (entry.Kind)
        {
            case MusicChangeKind.Track:
                Begin(entry.Track, StartOf(entry));
                break;
            case MusicChangeKind.Section:
                _section = entry.Section;
                _sectionStart = entry.Tick;
                if (_pieces[_track].Section(entry.Section!).CountsAnew)
                {
                    _clock = _clock with { Start = entry.Tick };
                }

                break;
            default:
                _layerOn = entry.Kind == MusicChangeKind.CombatLayerIn;
                _layerChange = entry;
                break;
        }
    }

    private void Add(MusicEntry entry)
    {
        var at = _plan.FindLastIndex(planned => planned.Tick <= entry.Tick) + 1;
        _plan.Insert(at, entry);
    }

    /// <summary>Strikes out every entry at or after <paramref name="tick"/> - only ever called with a tick at least V ahead.</summary>
    private void StrikeFrom(long tick) => _plan.RemoveAll(entry => entry.Tick >= tick);

    private MusicTrack TrackAt(long tick) =>
        _plan.LastOrDefault(entry => entry.Kind == MusicChangeKind.Track && entry.Tick <= tick)?.Track ?? _track;

    /// <summary>The clock that counts at <paramref name="tick"/>: the last piece or anew-counting section begun by then.</summary>
    private MusicClock ClockAt(long tick)
    {
        var clock = _clock;
        var track = _track;
        foreach (var entry in _plan.TakeWhile(planned => planned.Tick <= tick))
        {
            if (entry.Kind == MusicChangeKind.Track)
            {
                track = entry.Track;
                clock = MusicClock.Of(_pieces.GetValueOrDefault(track), StartOf(entry));
            }
            else if (entry.Kind == MusicChangeKind.Section && _pieces[track].Section(entry.Section!).CountsAnew)
            {
                clock = clock with { Start = entry.Tick };
            }
        }

        return clock;
    }

    /// <summary>
    /// The first boundary at or after <paramref name="earliest"/> on the grid that counts then. If the grid changes before
    /// that boundary (a planned piece or drop), the change itself is the first boundary of the new grid.
    /// </summary>
    private long Align(long earliest, SectionEntrance entrance)
    {
        var boundary = ClockAt(earliest).Next(earliest, entrance);
        var gridChange = _plan.FirstOrDefault(entry =>
            entry.Tick > earliest && entry.Tick <= boundary && ChangesGrid(entry));
        return gridChange?.Tick ?? boundary;
    }

    private bool ChangesGrid(MusicEntry entry) =>
        entry.Kind == MusicChangeKind.Track
        || (entry.Kind == MusicChangeKind.Section && _pieces.GetValueOrDefault(entry.Track)?.Section(entry.Section!).CountsAnew == true);

    private static string? Follow(MusicPiece? piece, string? section, long start, long tick)
    {
        if (piece is null || section is null || piece.TicksPerBar == 0)
        {
            return section;
        }

        var bars = (tick - start) / piece.TicksPerBar;
        var current = piece.Section(section);
        while (!current.Loops && current.Next is not null && bars >= current.Bars)
        {
            bars -= current.Bars;
            current = piece.Section(current.Next);
        }

        return current.Name;
    }
}
