using System.Collections.Frozen;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Game.Audio.Mixer;

/// <summary>The decoded files of one piece: the base and, for a piece with a combat layer, the layer.</summary>
internal sealed record MusicSource(PcmClip Base, PcmClip? Layer);

/// <summary>
/// The ONE place where the mixer gets its plan (issue #1205): it runs Core's <see cref="MusicConductor"/> beside the
/// playing piece and translates the <see cref="MusicScore"/> into a <see cref="MixPlan"/> the mixer plays - sections
/// as segments (followers through <c>Next</c> chained, loops repeating), the combat layer as volume ramps, a piece
/// change as a cross-fade. It decides nothing itself.
/// <para>
/// To re-hang once #1207 is merged (the music clock and the conductor live in the world and the music changes come
/// as events): replace <see cref="Begin"/> and <see cref="Step"/>, which build and step a conductor here, by a read of
/// the world's <see cref="MusicScore"/>; <see cref="Translate"/> stays as it is.
/// </para>
/// </summary>
internal sealed class MusicPlanAdapter
{
    private static readonly IReadOnlyList<GameEvent> NoEvents = [];

    private readonly MusicBalance balance;
    private readonly int framesPerTick;
    private readonly Func<MusicTrack, MusicSource?> sources;
    private readonly FrozenDictionary<MusicTrack, MusicPiece> pieces;
    private MusicConductor? conductor;
    private MusicTrack track;
    private long startTick;
    private List<MusicEntry> known = [];
    private string? signature;

    /// <summary>An adapter for a stream of <paramref name="sampleRate"/>; <paramref name="sources"/> hands out the decoded files of a piece.</summary>
    public MusicPlanAdapter(
        MusicBalance balance, int sampleRate, Func<MusicTrack, MusicSource?> sources, FrozenDictionary<MusicTrack, MusicPiece>? pieces = null)
    {
        this.pieces = pieces ?? MusicPieces.Table;
        this.balance = balance;
        framesPerTick = sampleRate / 60;
        this.sources = sources;
    }

    /// <summary>The tick the piece being played began at (its plan is counted from here).</summary>
    public long StartTick => startTick;

    /// <summary>The piece being played (None before <see cref="Begin"/>).</summary>
    public MusicTrack Track => track;

    /// <summary>Starts <paramref name="newTrack"/> at tick <paramref name="start"/> and returns the plan for it.</summary>
    public MixPlan Begin(MusicTrack newTrack, long start)
    {
        track = newTrack;
        startTick = start;
        known = [];
        signature = null;
        conductor = new MusicConductor(balance, newTrack, start, pieces);
        return Step(start, false, NoEvents) ?? MixPlan.Empty;
    }

    /// <summary>
    /// One step at tick <paramref name="now"/> with the music <paramref name="events"/> of the world. Returns the new
    /// plan if it changed since the last step, else null.
    /// </summary>
    public MixPlan? Step(long now, bool paused, IEnumerable<GameEvent> events)
    {
        if (conductor is null)
        {
            return null;
        }

        var score = conductor.Step(Math.Max(now, startTick), track, paused, events);
        known = [.. known.Where(entry => entry.Tick <= now), .. score.Plan];
        var key = string.Join(';', known.Select(entry => $"{entry.Tick}:{entry.Kind}:{entry.Track}:{entry.Section}"));
        if (key == signature)
        {
            return null;
        }

        signature = key;
        return Translate(track, startTick, known, sources, framesPerTick, pieces);
    }

    /// <summary>
    /// Translates the start of a piece and its entries (earliest first) into the mixer's plan. A piece without a file
    /// (<paramref name="sources"/> gives null) is silent.
    /// </summary>
    public static MixPlan Translate(
        MusicTrack track0, long start, IReadOnlyList<MusicEntry> entries, Func<MusicTrack, MusicSource?> sources, int framesPerTick,
        FrozenDictionary<MusicTrack, MusicPiece>? pieces = null)
    {
        pieces ??= MusicPieces.Table;
        var starts = new List<MusicEntry> { new(start, MusicChangeKind.Track, track0) };
        starts.AddRange(entries.Where(entry => entry.Kind is MusicChangeKind.Track or MusicChangeKind.Section).OrderBy(entry => entry.Tick));
        var layers = entries.Where(entry => entry.Kind is MusicChangeKind.CombatLayerIn or MusicChangeKind.CombatLayerOut).ToList();

        var segments = new List<MixSegment>();
        var pieceStart = start;
        var piece = (MusicPiece?)null;
        var source = (MusicSource?)null;
        var ramps = new List<LayerRamp>();
        for (var i = 0; i < starts.Count; i++)
        {
            var entry = starts[i];
            var until = i + 1 < starts.Count ? starts[i + 1].Tick : long.MaxValue;
            var crossFade = 0;
            if (entry.Kind == MusicChangeKind.Track)
            {
                var previous = piece;
                pieceStart = entry.Tick;
                piece = pieces.GetValueOrDefault(entry.Track);
                source = sources(entry.Track);
                var nextTrack = starts.Skip(i + 1).FirstOrDefault(next => next.Kind == MusicChangeKind.Track)?.Tick ?? long.MaxValue;
                ramps = [.. layers.Where(layer => layer.Tick >= pieceStart && layer.Tick < nextTrack).Select(layer => Ramp(layer, piece))];
                crossFade = i > 0 ? FadeTicks(previous, piece) : 0;
            }

            if (source is null)
            {
                continue;
            }

            AddSegments(segments, piece, source, entry.Section, entry.Tick, until, pieceStart, crossFade, ramps, framesPerTick);
        }

        return new MixPlan(segments);
    }

    /// <summary>One bar of the piece before; a piece without a grid (the merchant) has none, so the new piece's bar.</summary>
    private static int FadeTicks(MusicPiece? previous, MusicPiece? next) =>
        previous is { TicksPerBar: > 0 } before ? before.TicksPerBar : next?.TicksPerBar ?? 0;

    private static LayerRamp Ramp(MusicEntry layer, MusicPiece? piece) =>
        new(layer.Tick, layer.Kind == MusicChangeKind.CombatLayerIn ? 1f : 0f, piece?.TicksPerBar ?? 0);

    private static void AddSegments(
        List<MixSegment> segments, MusicPiece? piece, MusicSource source, string? section, long begin, long until,
        long pieceStart, int crossFade, List<LayerRamp> ramps, int framesPerTick)
    {
        if (piece is null || piece.Sections.Count == 0)
        {
            segments.Add(new MixSegment(begin, source.Base, source.Layer, 0, source.Base.Frames, true, crossFade,
                pieceStart, piece?.TicksPerBar ?? 0, 0f, ramps, pieceStart));
            return;
        }

        var name = section ?? piece.Sections[0].Name;
        var tick = begin;
        while (tick < until)
        {
            var found = piece.Section(name);
            var ticksPerBar = piece.TicksPerBar;
            segments.Add(new MixSegment(
                tick, source.Base, source.Layer,
                (found.FirstBar - 1) * ticksPerBar * framesPerTick,
                found.Bars * ticksPerBar * framesPerTick,
                found.Loops,
                crossFade,
                found.CountsAnew ? tick : pieceStart,
                ticksPerBar,
                0f,
                ramps,
                pieceStart));
            if (found.Next is null || found.Loops)
            {
                return;
            }

            tick += found.Bars * ticksPerBar;
            name = found.Next;
            crossFade = 0;
        }
    }
}
