using SilverAndAsh.Game.Audio.Mixer;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// The music mixer without a sound device (issue #1205): layers without offset, sections without a gap, catching up
/// after a stall, hold and go on. The engine is fed the way the stream does it: blocks of 4096 frames, behind the
/// first one a block waits unplayed, and Core's clock is read at every fill.
/// </summary>
public class MusicEngineTests
{
    private const int Rate = 44100;
    private const int Fpt = Rate / 60;
    private const int Block = 4096;

    // ---- layers ----------------------------------------------------------------------------------------------------

    [Fact]
    public void A_layer_plays_without_offset_to_its_base_also_after_a_stall()
    {
        // A click every 1000 frames: in the base on the left, in the layer on the right.
        var plan = new MixPlan([new MixSegment(
            0, PcmClip.Clicks(Rate, 1000, 0), PcmClip.Clicks(Rate, 1000, 1), 0, Rate, true, GridTicks: 60, LayerStart: 1f)]);
        var engine = new MusicEngine(Rate);
        engine.Begin(plan, new CoreReading(0, 0f, this));

        var heard = Run(engine, blocks: 24, stallAfter: 10, stallFrames: 13230);

        Assert.Equal(1, engine.Jumps);
        var left = Clicks(heard, 0);
        var right = Clicks(heard, 1);
        Assert.True(left.Count > 80);
        Assert.Equal(left, right);
    }

    // ---- sections --------------------------------------------------------------------------------------------------

    [Fact]
    public void A_section_change_leaves_no_gap_and_no_overlap()
    {
        var first = new MixSegment(0, PcmClip.Constant(Fpt * 40, 0.5f, 0.5f), null, 0, Fpt * 40, false);
        var second = new MixSegment(40, PcmClip.Constant(Fpt * 40, 0.25f, 0.25f), null, 0, Fpt * 40, false);
        var engine = new MusicEngine(Rate);
        engine.Begin(new MixPlan([first, second]), null);

        var heard = Run(engine, blocks: 15, stallAfter: -1, stallFrames: 0);

        var changeAt = Fpt * 40;
        for (var frame = 0; frame < Fpt * 80; frame++)
        {
            var expected = frame < changeAt ? 0.5f : 0.25f;
            Assert.Equal(expected, heard[frame * 2], 3);
            Assert.Equal(expected, heard[(frame * 2) + 1], 3);
        }
    }

    [Fact]
    public void A_piece_change_fades_the_old_piece_out_while_the_new_one_fades_in()
    {
        var old = new MixSegment(0, PcmClip.Constant(Fpt * 100, 0.5f, 0.5f), null, 0, Fpt * 100, true);
        var next = new MixSegment(20, PcmClip.Constant(Fpt * 100, 0.5f, 0.5f), null, 0, Fpt * 100, true, CrossFadeTicks: 10);
        var engine = new MusicEngine(Rate);
        engine.Begin(new MixPlan([old, next]), null);

        var heard = Run(engine, blocks: 6, stallAfter: -1, stallFrames: 0);

        // Equal volume both ways: the sum stays whole all along the fade - one stream with a volume would dip to 0.25.
        for (var frame = Fpt * 20; frame < Fpt * 30; frame++)
        {
            Assert.Equal(0.5f, heard[frame * 2], 3);
        }
    }

    [Fact]
    public void A_piece_planned_for_only_a_few_ticks_is_crossfaded_without_a_click_and_the_next_one_takes_over()
    {
        // The player turned back inside the lead: the merchant's piece is planned for 4 ticks only, then the next one starts
        // - each with a fade of 10 ticks, longer than the piece before it plays.
        var first = new MixSegment(0, PcmClip.Constant(Fpt * 100, 0.2f, 0.2f), null, 0, Fpt * 100, true);
        var short4 = new MixSegment(4, PcmClip.Constant(Fpt * 100, 0.6f, 0.6f), null, 0, Fpt * 100, true, CrossFadeTicks: 10);
        var last = new MixSegment(8, PcmClip.Constant(Fpt * 100, 0.4f, 0.4f), null, 0, Fpt * 100, true, CrossFadeTicks: 10);
        var engine = new MusicEngine(Rate);
        engine.Begin(new MixPlan([first, short4, last]), null);

        var heard = Run(engine, blocks: 6, stallAfter: -1, stallFrames: 0);

        var biggestStep = 0f;
        for (var frame = 1; frame < Fpt * 30; frame++)
        {
            Assert.True(float.IsFinite(heard[frame * 2]));
            biggestStep = Math.Max(biggestStep, Math.Abs(heard[frame * 2] - heard[(frame - 1) * 2]));
        }

        // A fade of 4 ticks changes by 0.4 over 2940 frames; a hanging fade would jump by 0.24 at once.
        Assert.True(biggestStep < 0.001f, $"step {biggestStep}");
        Assert.Equal(0.6f, heard[Fpt * 8 * 2], 3);
        Assert.Equal(0.4f, heard[Fpt * 25 * 2], 3);
    }

    [Fact]
    public void A_piece_that_begins_late_in_the_game_sounds_from_its_first_frame_without_a_jump()
    {
        // The game starts a piece at whatever tick Core is at, with a fraction of a tick on top (here 6 hours of play).
        const long Now = 1_296_000;
        var plan = new MixPlan([new MixSegment(
            Now, PcmClip.Clicks(Rate, 1000, 0), PcmClip.Clicks(Rate, 1000, 1), 0, Rate, true, GridTicks: 60, LayerStart: 1f)]);
        var engine = new MusicEngine(Rate);
        engine.Begin(plan, new CoreReading(Now, 0.5f, this));

        var heard = new float[8 * Block * 2];
        var block = new float[Block * 2];
        for (var k = 0; k < 8; k++)
        {
            var frame = k == 0 ? 0L : (long)(k - 1) * Block;
            var total = (long)((Now + 0.5) * Fpt) + frame;
            engine.Follow(new CoreReading(total / Fpt, (total % Fpt) / (float)Fpt, this));
            engine.Fill(block, Block, k == 0 ? 0 : Block);
            Array.Copy(block, 0, heard, k * Block * 2, Block * 2);
        }

        Assert.Equal(0, engine.Jumps);
        var left = Clicks(heard, 0);
        Assert.True(left.Count > 25, $"only {left.Count} clicks: the start was silent");
        Assert.True(left[0] < 1000, $"first click at {left[0]}");
        Assert.Equal(left, Clicks(heard, 1));
    }

    [Fact]
    public void A_new_world_under_the_same_piece_goes_on_where_the_music_is_and_follows_the_new_clock()
    {
        static MixPlan PlanFrom(long start) => new([new MixSegment(
            start, PcmClip.Clicks(Rate, 1050, 0), null, 0, Rate, true, GridTicks: 60)]);
        var engine = new MusicEngine(Rate);
        engine.Begin(PlanFrom(0), new CoreReading(0, 0f, this));
        var first = Run(engine, blocks: 6, stallAfter: -1, stallFrames: 0);
        var lastClick = Clicks(first, 0)[^1];

        // The player died: a new world, Core's ticks start from 0 again. Then the same fill as before goes on.
        var world = new object();
        engine.Rebase(PlanFrom, new CoreReading(0, 0f, world), 0, Block);
        var heard = new float[8 * Block * 2];
        var block = new float[Block * 2];
        for (var k = 0; k < 8; k++)
        {
            var total = (long)k * Block;
            engine.Follow(new CoreReading(total / Fpt, (total % Fpt) / (float)Fpt, world));
            engine.Fill(block, Block, Block);
            Array.Copy(block, 0, heard, k * Block * 2, Block * 2);
        }

        Assert.Equal(0, engine.Jumps);
        var clicks = Clicks(heard, 0);
        Assert.True(clicks.Count > 25);

        // The click spacing is unbroken over the join: the piece did not restart and did not jump.
        var all = Starts(Clicks(first, 0)).Concat(Starts(clicks).Select(c => c + (6L * Block))).ToList();
        Assert.True(lastClick > 0);
        for (var i = 1; i < all.Count; i++)
        {
            Assert.Equal(1050, all[i] - all[i - 1]);
        }
    }

    [Fact]
    public void A_piece_change_just_after_a_section_is_faded_over_the_length_the_new_piece_asks_for()
    {
        // Piece A: 0.2, its second section from tick 100 on; piece B (0.6) begins at tick 102 with a fade of 240 ticks.
        var first = new MixSegment(0, PcmClip.Constant(Fpt * 400, 0.2f, 0.2f), null, 0, Fpt * 400, true, PieceStart: 0);
        var section = new MixSegment(100, PcmClip.Constant(Fpt * 400, 0.2f, 0.2f), null, 0, Fpt * 400, true, PieceStart: 0);
        var next = new MixSegment(102, PcmClip.Constant(Fpt * 400, 0.6f, 0.6f), null, 0, Fpt * 400, true, CrossFadeTicks: 240, PieceStart: 102);
        var plan = new MixPlan([first, section, next]);

        var block = new float[2];
        MixRenderer.Add(plan, Fpt, (102 + 51) * (long)Fpt, 1, block, 0, 1f, 1f);

        // Half way through the 102 ticks the piece has played: not the 2 ticks since the section began.
        Assert.Equal(0.4f, block[0], 2);
    }

    // ---- stall -----------------------------------------------------------------------------------------------------

    [Fact]
    public void After_a_stall_the_mixer_jumps_on_the_next_bar_line_and_is_back_inside_the_tolerance()
    {
        var engine = new MusicEngine(Rate);
        engine.Begin(new MixPlan([new MixSegment(0, PcmClip.Clicks(Rate * 4, 5000, 0), null, 0, Rate * 4, true, GridTicks: 60)]), new CoreReading(0, 0f, this));

        Run(engine, blocks: 24, stallAfter: 10, stallFrames: 13230);

        Assert.Equal(1, engine.Jumps);
        Assert.Equal(0, engine.LastJumpFrame % (60 * Fpt));
        Assert.True(Math.Abs(Deviation(engine, 24)) <= new EngineTuning().ToleranceFrames);
    }

    [Fact]
    public void A_deviation_inside_the_tolerance_is_not_followed()
    {
        var engine = new MusicEngine(Rate);
        engine.Begin(new MixPlan([new MixSegment(0, PcmClip.Constant(Rate, 0.1f, 0.1f), null, 0, Rate, true, GridTicks: 60)]), new CoreReading(0, 0f, this));

        Run(engine, blocks: 12, stallAfter: 5, stallFrames: new EngineTuning().ToleranceFrames - 100);

        Assert.Equal(0, engine.Jumps);
    }

    [Fact]
    public void Without_a_clock_the_mixer_runs_free_and_never_jumps()
    {
        var engine = new MusicEngine(Rate);
        engine.Begin(new MixPlan([new MixSegment(0, PcmClip.Constant(Rate, 0.1f, 0.1f), null, 0, Rate, true, GridTicks: 60)]), null);

        Run(engine, blocks: 12, stallAfter: 5, stallFrames: 30000, follow: false);

        Assert.Equal(0, engine.Jumps);
    }

    // ---- pause -----------------------------------------------------------------------------------------------------

    [Fact]
    public void Held_music_goes_on_at_the_same_place()
    {
        var plan = new MixPlan([new MixSegment(0, PcmClip.Clicks(Rate * 4, 997, 0), null, 0, Rate * 4, true, GridTicks: 60)]);
        var straight = new MusicEngine(Rate);
        straight.Begin(plan, null);
        var held = new MusicEngine(Rate);
        held.Begin(plan, null);
        var a = new float[Block * 2];
        var b = new float[Block * 2];

        for (var block = 0; block < 8; block++)
        {
            straight.Fill(a, Block, 0);
            held.Fill(b, Block, 0);
            if (block == 3)
            {
                // The pause: the stream is not fed, wall time passes - the engine is not asked anything.
                Assert.Equal(straight.ContentFrame, held.ContentFrame);
            }

            Assert.Equal(a, b);
        }

        Assert.Equal(8L * Block, held.ContentFrame);
    }

    // ---- helpers ---------------------------------------------------------------------------------------------------

    /// <summary>
    /// Runs <paramref name="blocks"/> blocks the way the stream does and returns what was heard. Core's clock stands
    /// where the device is: at fill k (k from 1) it has played (k - 1) blocks; after block <paramref name="stallAfter"/>
    /// the game stalls and Core's clock jumps ahead by <paramref name="stallFrames"/>.
    /// </summary>
    private float[] Run(MusicEngine engine, int blocks, int stallAfter, int stallFrames, bool follow = true)
    {
        var heard = new float[blocks * Block * 2];
        var block = new float[Block * 2];
        for (var k = 0; k < blocks; k++)
        {
            if (follow)
            {
                engine.Follow(Reading(k, stallAfter, stallFrames));
            }

            engine.Fill(block, Block, k == 0 ? 0 : Block);
            Array.Copy(block, 0, heard, k * Block * 2, Block * 2);
        }

        return heard;
    }

    private CoreReading Reading(int k, int stallAfter, int stallFrames)
    {
        var frame = k == 0 ? 0L : (long)(k - 1) * Block;
        if (stallAfter >= 0 && k > stallAfter)
        {
            frame += stallFrames;
        }

        return new CoreReading(frame / Fpt, (frame % Fpt) / (float)Fpt, this);
    }

    private long Deviation(MusicEngine engine, int blocks) =>
        engine.ContentFrame - (((long)(blocks - 1) * Block) + 13230 + Block);

    /// <summary>The first frame of each click (a click is a few frames wide).</summary>
    private static List<long> Starts(List<int> frames) =>
        [.. frames.Where((frame, i) => i == 0 || frame - frames[i - 1] > 1).Select(frame => (long)frame)];

    private static List<int> Clicks(float[] heard, int channel)
    {
        var frames = new List<int>();
        for (var frame = 0; frame < heard.Length / 2; frame++)
        {
            if (heard[(frame * 2) + channel] > 0.5f)
            {
                frames.Add(frame);
            }
        }

        return frames;
    }
}
