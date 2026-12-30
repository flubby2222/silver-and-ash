using System.Collections.Frozen;

namespace SilverAndAsh.Core.Audio;

/// <summary>
/// Where a section may begin (music architecture, section 3): the grid belongs to the section that comes, not to the one
/// that plays. Every section of the boss piece begins at a bar boundary (issue #1226); a section on the beat stays
/// possible for a piece that needs it.
/// </summary>
public enum SectionEntrance
{
    /// <summary>Only at a bar boundary.</summary>
    Bar,

    /// <summary>On every beat, from wherever the piece is.</summary>
    Beat,
}

/// <summary>
/// One section of a piece (music architecture, section 3): its name, its first bar (counted from 1), how many bars it
/// has and which section comes after it without a new plan entry (<paramref name="Next"/>: itself for a loop, null for
/// the end of the piece). <paramref name="Entrance"/>: on which grid it begins. <paramref name="CountsAnew"/>: from the
/// start of this section the grid counts anew (for a section that may begin off the bar grid).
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

    /// <summary>
    /// A second file under <c>assets/audio/</c> with the bars from <see cref="EndBar"/> on, null for a piece in one file
    /// (issue #1208: the accepted loop and its ending stay as they are, neither is encoded anew to join them).
    /// </summary>
    public string? EndFile { get; init; }

    /// <summary>The first bar of <see cref="EndFile"/>, counted from 1.</summary>
    public int EndBar { get; init; }

    /// <summary>Beats per minute; 0 = no tempo, no grid.</summary>
    public int Bpm { get; init; }

    /// <summary>Beats in a bar.</summary>
    public int BeatsPerBar { get; init; } = 4;

    /// <summary>Length of one pass in bars (0 without grid).</summary>
    public int Bars { get; init; }

    /// <summary>True if a change of this piece must fall on a beat (no piece of the game since issue #1226).</summary>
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
    /// <summary>
    /// The accepted boss piece <c>boss-r43</c> (issue #907) with its cutting plan (issue #1226, music architecture,
    /// section 3): one file of 42 bars at 120 BPM, its sections are jump marks on bar boundaries. Phase 1 (bars 1-8) runs
    /// once in full; then, until the riser, the percussion section (bars 35-42: bars 25-32 without the pumping low tone, issue #1591) and the loop
    /// over bars 3-8 (bars 1-2 lack the plucker) take turns (issue #1254: the table above is the order, no branch); the
    /// riser (9-16) runs once, from either of them, and leads into the drop (17-24), on which Gorm begins his phase 2;
    /// phase 2 (25-32) loops until Gorm falls; the outro (33-34) ends the piece. The pumping low tone and the
    /// riser are heard from phase 2 on only: no section of phase 1 touches bars 9-34.
    /// </summary>
    public static MusicPiece BossR43 { get; } = Checked(new MusicPiece
    {
        Track = MusicTrack.BossFight,
        File = SoundBoard.MusicFile(MusicTrack.BossFight)!,
        Bpm = 120,
        Bars = 42,
        Sections =
        [
            new(BossSections.Phase1, 1, 8, BossSections.Percussion),
            new(BossSections.Phase1Loop, 3, 6, BossSections.Percussion),
            new(BossSections.Percussion, 35, 8, BossSections.Phase1Loop),
            new(BossSections.Riser, 9, 8, BossSections.Drop),
            new(BossSections.Drop, 17, 8, BossSections.Phase2),
            new(BossSections.Phase2, 25, 8, BossSections.Phase2),
            new(BossSections.Outro, 33, 2, null),
        ],
    });

    /// <summary>
    /// The older boss piece <c>musik-boss</c> (issue #1254, "b - Basspuls" from issue #548): 16 bars at 96 BPM (a bar is
    /// 150 ticks), one loop without sections. It plays in the boss's antechamber and, after the fight, in the boss room.
    /// </summary>
    public static MusicPiece Antechamber { get; } = Checked(new MusicPiece
    {
        Track = MusicTrack.Antechamber,
        File = SoundBoard.MusicFile(MusicTrack.Antechamber)!,
        Bpm = 96,
        Bars = 16,
    });

    /// <summary>
    /// The combat music (issue #1208, Astra's version A of round 12): 32 bars at 120 BPM that loop as long as the fight
    /// goes on, then an ending of 3 bars in a file of its own - bar 1 without drums, bar 2 without bass, bar 3 only choir
    /// and room. The ending brings its own fall in volume, so nothing fades it out.
    /// </summary>
    public static MusicPiece Combat { get; } = Checked(new MusicPiece
    {
        Track = MusicTrack.Combat,
        File = SoundBoard.MusicFile(MusicTrack.Combat)!,
        EndFile = SoundBoard.CombatEndingMusic,
        EndBar = 33,
        Bpm = 120,
        Bars = 35,
        Sections =
        [
            new(CombatSections.Loop, 1, 32, CombatSections.Loop),
            new(CombatSections.Ending, 33, 3, null),
        ],
    });

    /// <summary>The pieces in the game (music architecture, section 1, "Bestand"); the boss fight plays <see cref="BossR43"/>.</summary>
    public static FrozenDictionary<MusicTrack, MusicPiece> Table { get; } = Build(
        new MusicPiece { Track = MusicTrack.Title, File = SoundBoard.MusicFile(MusicTrack.Title)!, Bpm = 60, Bars = 18 },
        new MusicPiece
        {
            Track = MusicTrack.Catacombs, File = SoundBoard.MusicFile(MusicTrack.Catacombs)!, Bpm = 60, Bars = 16, HasCombatLayer = true,
        },
        BossR43,
        Antechamber,
        new MusicPiece { Track = MusicTrack.Merchant, File = SoundBoard.MusicFile(MusicTrack.Merchant)! },
        Combat);

    /// <summary>
    /// The pieces the world counts its music by (issue #1207, <see cref="WorldMusic"/>): since issue #1226 the very same
    /// table the presentation plays (<see cref="Table"/>), so the drop Core plans is the drop that sounds.
    /// </summary>
    public static FrozenDictionary<MusicTrack, MusicPiece> InRun => Table;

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

/// <summary>The section names of the combat music (issue #1208).</summary>
public static class CombatSections
{
    /// <summary>Bars 1-32, over and over while the fight goes on.</summary>
    public const string Loop = "loop";

    /// <summary>Bars 33-35, once, when the fight is over.</summary>
    public const string Ending = "ending";
}

/// <summary>The section names of the boss piece (music architecture, section 3, issue #1226).</summary>
public static class BossSections
{
    /// <summary>Phase 1, bars 1-8, once in full; then <see cref="Percussion"/>.</summary>
    public const string Phase1 = "phase1";

    /// <summary>Phase 1 again from bar 3 (bars 3-8); the percussion section follows, and so on until the riser.</summary>
    public const string Phase1Loop = "phase1-loop";

    /// <summary>
    /// The percussion section, bars 35-42 behind the outro - <see cref="Phase2"/> without its pumping low tone (issues
    /// #1254 and #1591): in phase 1 it alternates with <see cref="Phase1Loop"/>.
    /// </summary>
    public const string Percussion = "percussion";

    /// <summary>The riser, bars 9-16 (16 s): once, from Gorm's tension threshold on; it leads into the drop.</summary>
    public const string Riser = "riser";

    /// <summary>The drop, bars 17-24: Gorm begins his phase 2 on its first tick.</summary>
    public const string Drop = "drop";

    /// <summary>Phase 2, bars 25-32, loops until Gorm falls.</summary>
    public const string Phase2 = "phase2";

    /// <summary>The closing chord, bars 33-34.</summary>
    public const string Outro = "outro";
}
