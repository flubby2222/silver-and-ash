using SilverAndAsh.Core.Audio;
using SilverAndAsh.Game.Audio.Mixer;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// The one place where the mixer gets its plan (issue #1205): Core's conductor and score, translated into segments the
/// mixer plays. Run with the real <see cref="MusicConductor"/>, as the game steps it.
/// </summary>
public class MusicPlanAdapterTests
{
    private const int Rate = 44100;
    private const int Fpt = Rate / 60;
    private static readonly MusicBalance Music = Balance.Default.Music;
    private static readonly MusicSource Source = new(PcmClip.Constant(Fpt, 0.1f, 0.1f), null);
    private static readonly System.Collections.Frozen.FrozenDictionary<MusicTrack, MusicPiece> WithBossR43 = MusicPieces.Build(
        MusicPieces.For(MusicTrack.Catacombs)!, MusicPieces.For(MusicTrack.Merchant)!, MusicPieces.BossR43);

    [Fact]
    public void A_piece_without_sections_is_one_looping_segment_from_its_start_tick()
    {
        var adapter = new MusicPlanAdapter(Rate, _ => Source);

        var plan = adapter.Begin(new WorldMusic(Music, 100).Score, 100);

        var segment = Assert.Single(plan.Segments);
        Assert.Equal(100, segment.StartTick);
        Assert.True(segment.Loops);
        Assert.Equal(MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar, segment.GridTicks);
    }

    [Fact]
    public void A_section_leads_on_to_its_follower_without_a_plan_entry_and_the_looping_one_stays()
    {
        var entries = new List<MusicEntry> { new(960, MusicChangeKind.Section, MusicTrack.BossFight, BossSections.Drop) };

        var plan = MusicPlanAdapter.Translate(MusicTrack.BossFight, 0, entries, _ => Source, Fpt, WithBossR43);

        var bar = MusicPieces.BossR43.TicksPerBar;
        Assert.Equal([0L, 960L, 960L + (8 * bar)], plan.Segments.Select(segment => segment.StartTick).ToArray());
        Assert.Equal([true, false, true], plan.Segments.Select(segment => segment.Loops).ToArray());

        // The drop counts its grid anew from its own start; its first frame is the first bar of its place in the file.
        Assert.Equal(960, plan.Segments[1].GridOrigin);
        Assert.Equal(16 * bar * Fpt, plan.Segments[1].FirstFrame);
        Assert.Equal(8 * bar * Fpt, plan.Segments[1].Frames);
    }

    [Fact]
    public void A_fight_becomes_a_ramp_of_the_layer_over_one_bar_at_the_planned_tick()
    {
        var adapter = new MusicPlanAdapter(Rate, _ => new MusicSource(Source.Base, Source.Base));
        var world = new WorldMusic(Music, 0);
        adapter.Begin(world.Score, 0);
        world.Step(5, null, [new CombatStarted()]);

        var plan = adapter.Step(5, world.Score);

        var bar = MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar;
        Assert.NotNull(plan);
        var segment = plan.Segments[0];
        var ramp = Assert.Single(segment.Ramps!);
        Assert.Equal(new LayerRamp(bar, 1f, bar), ramp);
        Assert.Equal(0f, MixRenderer.LayerLevel(segment, Fpt, (bar - 1L) * Fpt));
        Assert.Equal(0.5f, MixRenderer.LayerLevel(segment, Fpt, (bar + (bar / 2L)) * Fpt), 3);
        Assert.Equal(1f, MixRenderer.LayerLevel(segment, Fpt, 2L * bar * Fpt));
    }

    [Fact]
    public void A_step_that_changes_nothing_gives_no_new_plan()
    {
        var adapter = new MusicPlanAdapter(Rate, _ => Source);
        var world = new WorldMusic(Music, 0);
        adapter.Begin(world.Score, 0);

        world.Step(1, null, []);
        Assert.Null(adapter.Step(1, world.Score));
        world.Step(2, null, []);
        Assert.Null(adapter.Step(2, world.Score));
    }

    [Fact]
    public void A_section_change_in_a_piece_the_table_gives_no_sections_does_not_restart_its_loop()
    {
        // The game plays the files it has: its boss file is one loop until the cut one (R43) lands, so the world's section
        // changes of the fight must not cut it into pieces.
        var entries = new List<MusicEntry> { new(960, MusicChangeKind.Section, MusicTrack.BossFight, BossSections.Drop) };

        var plan = MusicPlanAdapter.Translate(MusicTrack.BossFight, 0, entries, _ => Source, Fpt, MusicPieces.Table);

        var segment = Assert.Single(plan.Segments);
        Assert.True(segment.Loops);
    }

    [Fact]
    public void A_piece_without_a_file_is_silent()
    {
        var adapter = new MusicPlanAdapter(Rate, _ => null);

        Assert.Empty(adapter.Begin(new WorldMusic(Music, 0).Score, 0).Segments);
    }

    [Fact]
    public void A_piece_change_after_the_merchant_is_faded_over_a_bar_of_the_new_piece()
    {
        // The merchant's piece has no grid (no bar length): the fade must not fall back to a hard cut.
        var entries = new List<MusicEntry> { new(500, MusicChangeKind.Track, MusicTrack.Catacombs) };

        var plan = MusicPlanAdapter.Translate(MusicTrack.Merchant, 0, entries, _ => Source, Fpt);

        Assert.Equal(2, plan.Segments.Count);
        Assert.Equal(MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar, plan.Segments[1].CrossFadeTicks);
    }
}
