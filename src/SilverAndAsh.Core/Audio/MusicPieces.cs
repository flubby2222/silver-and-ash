using System.Collections.Frozen;

namespace SilverAndAsh.Core.Audio;

/// <summary>
/// Where a section may begin (music architecture, section 3): the grid belongs to the section that comes, not to the one
/// that plays - the drop begins on the beat of Gorm's phase change from wherever the piece is, the outro on a bar.
/// </summary>
public enum SectionEntrance
{
    /// <summary>Only at a bar boundary.</summary>
    Bar,

    /// <summary>On every beat - the drop, out of the phase 1 loop, the entry bar or the tension loop alike.</summary>
    Beat,
}

/// <summary>
/// One section of a piece (music architecture, section 3): its name, its first bar (counted from 1), how many bars it
/// has and which section comes after it without a new plan entry (<paramref name="Next"/>: itself for a loop, null for
/// the end of the piece). <paramref name="Entrance"/>: on which grid it begins. <paramref name="CountsAnew"/>: from the
/// start of this section the grid counts anew (the drop).
/// </summary>
public sealed record MusicSection(
    string Name, int FirstBar, int Bars, string? Next, SectionEntrance Entrance = SectionEntrance.Bar, bool CountsAnew = false)
{
    /// <summary>True if the section repeats itself until a plan entry leads out of it.</summary>
    public bool Loops => Next == Name;
}

/// <summary>Why a piece cannot go into the piece table - or <see cref="Fits"/>.</summary>
public enum PieceCheck
{
    /// <summary>The piece fits its grid.</summary>
    Fits,

    /// <summary>It has sections or a combat layer, but no tempo or a bar that is not a whole number of ticks.</summary>
    BarNotWholeTicks,

    /// <summary>It reacts to the beat, but a beat is not a whole number of ticks (96 BPM: 37.5).</summary>
    BeatNotWholeTicks,

    /// <summary>A section lies outside the piece, has no bars or names a next section the piece does not have.</summary>
    SectionOutOfPlace,

    /// <summary>A section begins on the beat, but the piece does not react to the beat.</summary>
    BeatEntranceWithoutBeat,
}

/// <summary>
/// One piece of music (music architecture, section 1): tempo, beats per bar, length in bars and its sections. A piece
/// without tempo (<see cref="Bpm"/> 0, the merchant's) has no grid - it is only ever cross-faded, never joined on.
/// Core counts bars and beats in ticks from these numbers, never from the playback (decision record 0003).
/// </summary>
public sealed record MusicPiece
{
    /// <summary>Ticks in a minute: a beat of <see cref="Bpm"/> lasts this divided by the tempo.</summary>
    public const int TicksPerMinute = SimulationClock.TicksPerSecond * 60;

    /// <summary>The track it is played for.</summary>
    public required MusicTrack Track { get; init; }

    /// <summary>The file under <c>assets/audio/</c>.</summary>
    public required string File { get; init; }

    /// <summary>Beats per minute; 0 = no tempo, no grid.</summary>
    public int Bpm { get; init; }

    /// <summary>Beats in a bar.</summary>
    public int BeatsPerBar { get; init; } = 4;

    /// <summary>Length of one pass in bars (0 without grid).</summary>
    public int Bars { get; init; }

    /// <summary>True if a change of this piece must fall on a beat (today only the boss fight's drop).</summary>
    public bool ReactsToBeat { get; init; }

    /// <summary>True if a combat layer of the same length runs on the same grid with it (music architecture, section 2).</summary>
    public bool HasCombatLayer { get; init; }

    /// <summary>The sections in the order of the file; empty = one pass that loops as a whole.</summary>
    public IReadOnlyList<MusicSection> Sections { get; init; } = [];

    /// <summary>True if the piece has a tempo and a bar is a whole number of ticks: Core can count its bar boundaries.</summary>
    public bool HasGrid => Bpm > 0 && BeatsPerBar > 0 && TicksPerMinute * BeatsPerBar % Bpm == 0;

    /// <summary>Ticks in a bar; 0 if the piece has no grid.</summary>
    public int TicksPerBar => HasGrid ? TicksPerMinute * BeatsPerBar / Bpm : 0;

    /// <summary>Ticks in a beat; 0 if a beat is not a whole number of ticks.</summary>
    public int TicksPerBeat => Bpm > 0 && TicksPerMinute % Bpm == 0 ? TicksPerMinute / Bpm : 0;

    /// <summary>The section called <paramref name="name"/>.</summary>
    /// <exception cref="ArgumentException">The piece has no such section.</exception>
    public MusicSection Section(string name) =>
        Sections.FirstOrDefault(section => section.Name == name)
        ?? throw new ArgumentException($"{File} has no section \"{name}\".", nameof(name));

    /// <summary>
    /// Whether the piece fits the rules of the grid (music architecture, section 1, rule 3): a piece with sections or a
    /// combat layer needs a bar of whole ticks, a piece that reacts to the beat also a beat of whole ticks. Quiet
    /// pieces without either may have any tempo.
    /// </summary>
    public PieceCheck Check()
    {
        if ((Sections.Count > 0 || HasCombatLayer || ReactsToBeat) && !HasGrid)
        {
            return PieceCheck.BarNotWholeTicks;
        }

        if (ReactsToBeat && TicksPerBeat == 0)
        {
            return PieceCheck.BeatNotWholeTicks;
        }

        return CheckSections();
    }

    private PieceCheck CheckSections()
    {
        foreach (var section in Sections)
        {
            var inside = section.Bars > 0 && section.FirstBar >= 1 && section.FirstBar + section.Bars - 1 <= Bars;
            var nextKnown = section.Next is null || Sections.Any(other => other.Name == section.Next);
            if (!inside || !nextKnown)
            {
                return PieceCheck.SectionOutOfPlace;
            }

            if (section.Entrance == SectionEntrance.Beat && !ReactsToBeat)
            {
                return PieceCheck.BeatEntranceWithoutBeat;
            }
        }

        return PieceCheck.Fits;
    }
}

/// <summary>
/// The piece table (issue #1204): every piece the game plays, by track, with its grid. A new piece is a new entry,
/// not a new branch. <see cref="Build"/> rejects a piece that does not fit the rules of the grid.
/// </summary>
public static class MusicPieces
{
    /// <summary>The pieces in the game today (music architecture, section 1, "Bestand").</summary>
    public static FrozenDictionary<MusicTrack, MusicPiece> Table { get; } = Build(
        new MusicPiece { Track = MusicTrack.Title, File = SoundBoard.MusicFile(MusicTrack.Title)!, Bpm = 60, Bars = 18 },
        new MusicPiece
        {
            Track = MusicTrack.Catacombs, File = SoundBoard.MusicFile(MusicTrack.Catacombs)!, Bpm = 60, Bars = 16, HasCombatLayer = true,
        },
        new MusicPiece { Track = MusicTrack.BossFight, File = SoundBoard.MusicFile(MusicTrack.BossFight)!, Bpm = 96, Bars = 16 },
        new MusicPiece { Track = MusicTrack.Merchant, File = SoundBoard.MusicFile(MusicTrack.Merchant)! });

    /// <summary>
    /// The accepted boss piece <c>boss-r43</c> with its cutting plan (music architecture, section 3), not in the game yet
    /// (the mixer of issue #1205 plays it). The entry bar and the tension loop are new bars after the 34 of the file;
    /// their places here are provisional until the audio designer cuts them.
    /// </summary>
    public static MusicPiece BossR43 { get; } = Checked(new MusicPiece
    {
        Track = MusicTrack.BossFight,
        File = "musik-boss-r43.ogg",
        Bpm = 120,
        Bars = 37,
        ReactsToBeat = true,
        Sections =
        [
            new(BossSections.Phase1, 1, 8, BossSections.Phase1),
            new(BossSections.Drop, 17, 8, BossSections.Phase2, SectionEntrance.Beat, CountsAnew: true),
            new(BossSections.Phase2, 25, 8, BossSections.Phase2),
            new(BossSections.Outro, 33, 2, null),
            new(BossSections.Entry, 35, 1, BossSections.Phase1),
            new(BossSections.Tension, 36, 2, BossSections.Tension),
        ],
    });

    /// <summary>
    /// The pieces the world counts its music by (issue #1207, <see cref="WorldMusic"/>): today's, with
    /// <see cref="BossR43"/> in the place of the boss music - Gorm's phase change falls on its beat. The presentation
    /// plays it once the mixer of issue #1205 is in.
    /// </summary>
    public static FrozenDictionary<MusicTrack, MusicPiece> InRun { get; } =
        Build([.. Table.Values.Where(piece => piece.Track != MusicTrack.BossFight), BossR43]);

    /// <summary>The piece for <paramref name="track"/>, or null for <see cref="MusicTrack.None"/>.</summary>
    public static MusicPiece? For(MusicTrack track) => Table.GetValueOrDefault(track);

    /// <summary>The table of <paramref name="pieces"/>, one per track.</summary>
    /// <exception cref="ArgumentException">A piece does not fit the grid, or two pieces share a track.</exception>
    public static FrozenDictionary<MusicTrack, MusicPiece> Build(params MusicPiece[] pieces) =>
        pieces.Select(Checked).ToFrozenDictionary(piece => piece.Track);

    private static MusicPiece Checked(MusicPiece piece)
    {
        var check = piece.Check();
        return check == PieceCheck.Fits
            ? piece
            : throw new ArgumentException($"{piece.File} does not fit the grid: {check}.", nameof(piece));
    }
}

/// <summary>The section names of the boss piece (music architecture, section 3).</summary>
public static class BossSections
{
    /// <summary>One bar with a stroke on the one, for the change from the antechamber.</summary>
    public const string Entry = "entry";

    /// <summary>Phase 1, bars 1-8, loops until the tension.</summary>
    public const string Phase1 = "phase1";

    /// <summary>The tension loop: left after every beat into the drop.</summary>
    public const string Tension = "tension";

    /// <summary>The drop, bars 17-24: phase 2 begins; the grid counts anew from here.</summary>
    public const string Drop = "drop";

    /// <summary>Phase 2, bars 25-32, loops until Gorm falls.</summary>
    public const string Phase2 = "phase2";

    /// <summary>The closing chord, bars 33-34.</summary>
    public const string Outro = "outro";
}
