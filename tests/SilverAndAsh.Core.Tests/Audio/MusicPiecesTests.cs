using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// The piece table and the music clock (issue #1204, music architecture, section 1): a piece that reacts to the beat
/// needs whole ticks per beat, a piece with sections or a combat layer whole ticks per bar; quiet pieces may have any
/// tempo.
/// </summary>
public class MusicPiecesTests
{
    [Fact]
    public void Every_piece_of_the_table_fits_the_grid_and_every_track_but_none_has_one()
    {
        Assert.All(MusicPieces.Table.Values, piece => Assert.Equal(PieceCheck.Fits, piece.Check()));
        Assert.Equal(PieceCheck.Fits, MusicPieces.BossR43.Check());
        Assert.All(
            Enum.GetValues<MusicTrack>().Where(track => track != MusicTrack.None),
            track => Assert.Equal(SoundBoard.MusicFile(track), MusicPieces.For(track)!.File));
        Assert.Null(MusicPieces.For(MusicTrack.None));
    }

    [Theory]
    [InlineData(60, 60, 240)]
    [InlineData(90, 40, 160)]
    [InlineData(120, 30, 120)]
    public void A_piece_that_reacts_to_the_beat_fits_at_60_90_and_120_bpm(int bpm, int ticksPerBeat, int ticksPerBar)
    {
        var piece = Piece(bpm) with { ReactsToBeat = true };

        Assert.Equal(PieceCheck.Fits, piece.Check());
        Assert.Equal(ticksPerBeat, piece.TicksPerBeat);
        Assert.Equal(ticksPerBar, piece.TicksPerBar);
    }

    [Fact]
    public void A_piece_that_reacts_to_the_beat_at_96_bpm_is_refused_its_beat_is_no_whole_tick()
    {
        // 96 BPM: 150 ticks per bar, but 37.5 per beat.
        var piece = Piece(96) with { ReactsToBeat = true };

        Assert.Equal(PieceCheck.BeatNotWholeTicks, piece.Check());
        Assert.Throws<ArgumentException>(() => MusicPieces.Build(piece));
    }

    [Fact]
    public void A_piece_with_a_combat_layer_or_sections_at_92_bpm_is_refused_a_quiet_one_fits()
    {
        Assert.Equal(PieceCheck.BarNotWholeTicks, (Piece(92) with { HasCombatLayer = true }).Check());
        Assert.Equal(PieceCheck.BarNotWholeTicks, (Piece(92) with { Sections = [new("a", 1, 4, "a")] }).Check());
        Assert.Equal(PieceCheck.Fits, Piece(92).Check());
        Assert.Equal(0, Piece(92).TicksPerBar);
        Assert.Equal(PieceCheck.BarNotWholeTicks, (Piece(0) with { HasCombatLayer = true }).Check());
    }

    [Fact]
    public void A_section_outside_the_piece_or_with_an_unknown_next_one_is_refused()
    {
        Assert.Equal(PieceCheck.SectionOutOfPlace, (Piece(60) with { Sections = [new("a", 15, 4, null)] }).Check());
        Assert.Equal(PieceCheck.SectionOutOfPlace, (Piece(60) with { Sections = [new("a", 0, 4, null)] }).Check());
        Assert.Equal(PieceCheck.SectionOutOfPlace, (Piece(60) with { Sections = [new("a", 1, 0, null)] }).Check());
        Assert.Equal(PieceCheck.SectionOutOfPlace, (Piece(60) with { Sections = [new("a", 1, 4, "b")] }).Check());
        Assert.Equal(PieceCheck.Fits, (Piece(60) with { Sections = [new("a", 13, 4, null)] }).Check());
    }

    [Fact]
    public void A_section_that_begins_on_the_beat_needs_a_piece_that_reacts_to_the_beat()
    {
        MusicSection loop = new("loop", 1, 2, "loop", SectionEntrance.Beat);

        Assert.Equal(PieceCheck.BeatEntranceWithoutBeat, (Piece(120) with { Sections = [loop] }).Check());
        Assert.Equal(PieceCheck.Fits, (Piece(120) with { Sections = [loop], ReactsToBeat = true }).Check());
    }

    [Fact]
    public void Two_pieces_for_one_track_and_an_unknown_section_are_refused()
    {
        Assert.Throws<ArgumentException>(() => MusicPieces.Build(Piece(60), Piece(90)));
        Assert.Throws<ArgumentException>(() => MusicPieces.BossR43.Section("nowhere"));
        Assert.Equal(BossSections.Phase2, MusicPieces.BossR43.Section(BossSections.Drop).Next);
    }

    [Fact]
    public void The_clock_finds_the_next_bar_and_beat_at_or_after_a_tick_and_counts_from_its_start()
    {
        var clock = MusicClock.Of(MusicPieces.BossR43, 1000);

        Assert.Equal(1000, clock.NextBar(1000));
        Assert.Equal(1120, clock.NextBar(1001));
        Assert.Equal(1000, clock.NextBar(400));
        Assert.Equal(1030, clock.NextBeat(1001));
        Assert.Equal(1030, clock.Next(1030, SectionEntrance.Beat));
        Assert.Equal(1240, clock.Next(1121, SectionEntrance.Bar));
        Assert.Equal(2, clock.BarsAt(1240));
        Assert.Equal(0, clock.BarsAt(900));
    }

    [Fact]
    public void A_piece_without_grid_changes_at_the_tick_itself()
    {
        var clock = MusicClock.Of(MusicPieces.For(MusicTrack.Merchant), 1000);

        Assert.Equal(1017, clock.NextBar(1017));
        Assert.Equal(1017, clock.NextBeat(1017));
        Assert.Equal(1017, MusicClock.Of(null, 0).NextBar(1017));
    }

    private static MusicPiece Piece(int bpm) => new() { Track = MusicTrack.Title, File = "probe.ogg", Bpm = bpm, Bars = 16 };
}
