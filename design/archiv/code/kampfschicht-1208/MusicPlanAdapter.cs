using System.Collections.Frozen;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;

namespace SilverAndAsh.Game.Audio.Mixer;

/// <summary>The decoded files of one piece: the base and, for a piece with a combat layer, the layer.</summary>
internal sealed record MusicSource(PcmClip Base, PcmClip? Layer);

/// <summary>
/// The combat layer as it is heard when a new world takes over a running piece (a restart in the middle of a fight,
/// issue #1208): <paramref name="Level"/> (0 to 1) at tick <paramref name="Tick"/> of the new world. It fades out from
/// there instead of breaking off.
/// </summary>
internal sealed record LayerCarry(long Tick, float Level);

/// <summary>
/// The ONE place where the mixer gets its plan (issue #1205): it reads the <see cref="MusicScore"/> of the world
/// (<c>GameWorld.Music</c>, Core's <see cref="MusicConductor"/> with the events of the run, issue #1207) and translates
/// it into a <see cref="MixPlan"/> the mixer plays - sections as segments (followers through <c>Next</c> chained,
/// loops repeating), the combat layer as volume ramps, a piece change as a cross-fade. It decides nothing itself:
/// where a change falls (a piece, the drop of Gorm's phase 2) Core says, and the mixer plays it on that frame.
/// <para>
/// Without a world (the title screen) the caller makes a score of one piece with <see cref="Idle"/>.
/// </para>
/// </summary>
internal sealed class MusicPlanAdapter
{
    /// <summary>A layer carried into a new world fades out over the time the music itself needs to fade out.</summary>
    private static readonly int CarryTicks = SimulationClock.SecondsToTicks(SoundBoard.MusicFadeOutSeconds);

    /// <summary>How far ahead sections that follow each other in a circle are planned: half an hour at 60 ticks a second.</summary>
    private const int EndlessChainTicks = 30 * 60 * 60;

    private readonly int framesPerTick;
    private readonly Func<MusicTrack, MusicSource?> sources;
    private readonly FrozenDictionary<MusicTrack, MusicPiece> pieces;
    private MusicTrack track;
    private string? section;
    private long startTick;
    private bool begun;
    private List<MusicEntry> known = [];
    private string? signature;
    private bool planned;
    private LayerCarry? carried;

    /// <summary>An adapter for a stream of <paramref name="sampleRate"/>; <paramref name="sources"/> hands out the decoded files of a piece.</summary>
    public MusicPlanAdapter(
        int sampleRate, Func<MusicTrack, MusicSource?> sources, FrozenDictionary<MusicTrack, MusicPiece>? pieces = null)
    {
        this.pieces = pieces ?? MusicPieces.InRun;
        framesPerTick = sampleRate / 60;
        this.sources = sources;
    }

    /// <summary>The balancing the volume of each piece comes from (<c>music.bossVolume</c>, issue #1229); the standard until the game hands over its own.</summary>
    public MusicBalance Music { get; set; } = Balance.Default.Music;

    /// <summary>The tick the plan being played is counted from.</summary>
    public long StartTick => startTick;

    /// <summary>The piece the plan began with (None before <see cref="Begin"/>).</summary>
    public MusicTrack Track => track;

    /// <summary>The score of <paramref name="piece"/> alone, with no plan: what the title screen plays.</summary>
    public static MusicScore Idle(MusicTrack piece, long start) =>
        new(piece, false, MusicClock.Of(MusicPieces.InRun.GetValueOrDefault(piece), start), null, 0f, null, []);

    /// <summary>The piece playing at tick <paramref name="now"/>: the one the plan began with, or the latest change to a piece before it.</summary>
    public MusicTrack TrackAt(long now) =>
        known.LastOrDefault(entry => entry.Kind == MusicChangeKind.Track && entry.Tick <= now)?.Track ?? track;

    /// <summary>
    /// Starts the plan of <paramref name="score"/> at tick <paramref name="start"/> and returns it. <paramref name="planned"/>:
    /// the world plans the music (the mixer then fades the run in and out as one piece, <see cref="MusicMixer.PlannedGain"/>),
    /// so each piece of the plan brings its own volume. <paramref name="carry"/>: the combat layer the stream is still
    /// playing, when the plan takes over a piece that runs on.
    /// </summary>
    public MixPlan Begin(MusicScore score, long start, bool planned = false, LayerCarry? carry = null)
    {
        this.planned = planned;
        carried = carry;
        track = score.Track;
        section = score.Section;
        startTick = start;
        begun = true;
        known = [];
        signature = null;
        return Step(start, score) ?? MixPlan.Empty;
    }

    /// <summary>
    /// One step at tick <paramref name="now"/> with the <paramref name="score"/> of the world after its latest tick.
    /// Returns the new plan if it changed since the last step, else null.
    /// </summary>
    public MixPlan? Step(long now, MusicScore score)
    {
        if (!begun)
        {
            return null;
        }

        known = [.. known.Where(entry => entry.Tick <= now).Union(score.Plan)];
        var key = string.Join(';', known.Select(entry => $"{entry.Tick}:{entry.Kind}:{entry.Track}:{entry.Section}"));
        if (key == signature)
        {
            return null;
        }

        signature = key;
        return Translate(track, startTick, known, sources, framesPerTick, pieces, section, planned ? Music : null, carried);
    }

    /// <summary>
    /// Translates the start of a piece and its entries (earliest first) into the mixer's plan. A piece without a file
    /// (<paramref name="sources"/> gives null) is silent. With <paramref name="plannedMusic"/> (the world plans the music) each
    /// piece gets its volume from it, relative to the one piece the mixer is wished (issue #1294); without, every piece plays at 1.
    /// A change of the combat layer falls on a bar line of the piece: Core's tick is one, unless a new world took over a
    /// piece that runs on (its ticks start from 0, the piece does not) - then the next bar line of the music counts.
    /// <paramref name="carry"/> is the layer the first piece still plays at that moment.
    /// </summary>
    public static MixPlan Translate(
        MusicTrack track0, long start, IReadOnlyList<MusicEntry> entries, Func<MusicTrack, MusicSource?> sources, int framesPerTick,
        FrozenDictionary<MusicTrack, MusicPiece>? pieces = null, string? section0 = null, MusicBalance? plannedMusic = null,
        LayerCarry? carry = null)
    {
        pieces ??= MusicPieces.InRun;
        var starts = new List<MusicEntry> { new(start, MusicChangeKind.Track, track0, section0) };
        starts.AddRange(WithoutSectionsOfPiecesThatHaveNone(entries, track0, pieces));
        var layers = entries.Where(entry => entry.Kind is MusicChangeKind.CombatLayerIn or MusicChangeKind.CombatLayerOut).ToList();

        var segments = new List<MixSegment>();
        var pieceStart = start;
        var piece = (MusicPiece?)null;
        var pieceTrack = track0;
        var source = (MusicSource?)null;
        var ramps = new List<LayerRamp>();
        var layerStart = 0f;
        for (var i = 0; i < starts.Count; i++)
        {
            var entry = starts[i];
            var until = i + 1 < starts.Count ? starts[i + 1].Tick : long.MaxValue;
            var crossFade = 0;
            if (entry.Kind == MusicChangeKind.Track)
            {
                var previous = piece;
                pieceStart = entry.Tick;
                pieceTrack = entry.Track;
                piece = pieces.GetValueOrDefault(entry.Track);
                source = sources(entry.Track);
                var nextTrack = starts.Skip(i + 1).FirstOrDefault(next => next.Kind == MusicChangeKind.Track)?.Tick ?? long.MaxValue;
                ramps = [.. layers.Where(layer => layer.Tick >= pieceStart && layer.Tick < nextTrack).Select(layer => Ramp(layer, piece, pieceStart))];
                layerStart = i == 0 && carry is not null ? carry.Level : 0f;
                if (layerStart > 0f)
                {
                    ramps.Insert(0, new LayerRamp(carry!.Tick, 0f, CarryTicks));
                }

                crossFade = i > 0 ? FadeTicks(previous, piece) : 0;
            }

            if (source is null)
            {
                continue;
            }

            var gain = plannedMusic is null ? 1f : MusicMixer.PlannedGain(pieceTrack, plannedMusic);
            var first = segments.Count;
            AddSegments(segments, piece, source, entry.Section, entry.Tick, until, pieceStart, crossFade, ramps, framesPerTick, gain);
            for (var k = first; layerStart > 0f && k < segments.Count; k++)
            {
                segments[k] = segments[k] with { LayerStart = layerStart };
            }
        }

        return new MixPlan(segments);
    }

    /// <summary>
    /// The piece and section changes of <paramref name="entries"/>, earliest first, without the section changes that fall in
    /// a piece the table gives no sections: its file is one loop, and a section change would restart it.
    /// </summary>
    private static IEnumerable<MusicEntry> WithoutSectionsOfPiecesThatHaveNone(
        IReadOnlyList<MusicEntry> entries, MusicTrack track0, FrozenDictionary<MusicTrack, MusicPiece> pieces)
    {
        var current = track0;
        foreach (var entry in entries.Where(entry => entry.Kind is MusicChangeKind.Track or MusicChangeKind.Section).OrderBy(entry => entry.Tick))
        {
            if (entry.Kind == MusicChangeKind.Track)
            {
                current = entry.Track;
            }
            else if (pieces.GetValueOrDefault(current) is not { Sections.Count: > 0 })
            {
                continue;
            }

            yield return entry;
        }
    }

    /// <summary>One bar of the piece before; a piece without a grid (the merchant) has none, so the new piece's bar.</summary>
    private static int FadeTicks(MusicPiece? previous, MusicPiece? next) =>
        previous is { TicksPerBar: > 0 } before ? before.TicksPerBar : next?.TicksPerBar ?? 0;

    private static LayerRamp Ramp(MusicEntry layer, MusicPiece? piece, long pieceStart)
    {
        var bar = piece?.TicksPerBar ?? 0;
        var tick = bar > 0 ? pieceStart + ((layer.Tick - pieceStart + bar - 1) / bar * bar) : layer.Tick;
        return new(tick, layer.Kind == MusicChangeKind.CombatLayerIn ? 1f : 0f, bar);
    }

    private static void AddSegments(
        List<MixSegment> segments, MusicPiece? piece, MusicSource source, string? section, long begin, long until,
        long pieceStart, int crossFade, List<LayerRamp> ramps, int framesPerTick, float gain)
    {
        if (piece is null || piece.Sections.Count == 0)
        {
            segments.Add(new MixSegment(begin, source.Base, source.Layer, 0, source.Base.Frames, true, crossFade,
                pieceStart, piece?.TicksPerBar ?? 0, 0f, ramps, pieceStart, gain));
            return;
        }

        var name = section ?? piece.Sections[0].Name;
        var tick = begin;
        // Sections that follow each other in a circle (phase 1 and the percussion, issue #1254) never end: the plan
        // holds them for a long time ahead, then the last one loops.
        var limit = until == long.MaxValue ? begin + EndlessChainTicks : until;
        while (tick < limit)
        {
            var found = piece.Section(name);
            segments.Add(SegmentOf(piece, found, source, tick, crossFade, pieceStart, ramps, framesPerTick, found.Loops, gain));
            if (found.Next is null || found.Loops)
            {
                return;
            }

            tick += found.Bars * piece.TicksPerBar;
            name = found.Next;
            crossFade = 0;
        }

        if (until == long.MaxValue)
        {
            segments.Add(SegmentOf(piece, piece.Section(name), source, tick, 0, pieceStart, ramps, framesPerTick, true, gain));
        }
    }

    private static MixSegment SegmentOf(
        MusicPiece piece, MusicSection section, MusicSource source, long tick, int crossFade, long pieceStart,
        List<LayerRamp> ramps, int framesPerTick, bool loops, float gain) =>
        new(
            tick, source.Base, source.Layer,
            (section.FirstBar - 1) * piece.TicksPerBar * framesPerTick,
            section.Bars * piece.TicksPerBar * framesPerTick,
            loops,
            crossFade,
            section.CountsAnew ? tick : pieceStart,
            piece.TicksPerBar,
            0f,
            ramps,
            pieceStart,
            gain);
}
