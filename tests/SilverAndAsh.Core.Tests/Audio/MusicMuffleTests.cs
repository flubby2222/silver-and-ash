using SilverAndAsh.Core.Audio;
using SilverAndAsh.Game.Audio.Mixer;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// The music behind the level-up window (issue #1269): quieter and duller while it is open, back when it closes, no
/// jump on the way. Measured on the samples, with the values of <see cref="Balance.Default"/>.
/// </summary>
public class MusicMuffleTests
{
    private const int Rate = 44100;
    private const int Fpt = Rate / 60;
    private const int Block = 4096;

    private static readonly MusicBalance Values = Balance.Default.Music;
    private static readonly int FadeFrames = (int)(Values.BoonWindowFadeSeconds * Rate);

    // ---- the rule ---------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(true, false, false, true)]   // open over a run
    [InlineData(false, false, false, false)] // closed
    [InlineData(true, true, false, false)]   // the run was left with the window open: the title screen
    [InlineData(true, false, true, false)]   // ... or the end screen
    public void The_music_is_muffled_only_while_the_window_is_open_over_a_run(bool open, bool onTitle, bool runOver, bool expected) =>
        Assert.Equal(expected, MusicMuffle.Applies(open, onTitle, runOver));

    // ---- open and closed --------------------------------------------------------------------------------------------

    [Fact]
    public void Without_the_window_the_samples_are_not_touched()
    {
        var muffle = new MusicMuffle(Rate);
        var input = Sine(440, Rate);

        Assert.Equal(input, Processed(muffle, input));
    }

    [Fact]
    public void Opening_the_window_turns_the_music_down_and_takes_the_highs_more_than_the_lows()
    {
        var muffle = new MusicMuffle(Rate) { Wanted = true };
        var low = Sine(100, Rate * 2);
        var high = Sine(4000, Rate * 2);

        var lowRatio = Rms(Processed(muffle, low), Rate) / Rms(low, Rate);
        muffle.Reset();
        var highRatio = Rms(Processed(muffle, high), Rate) / Rms(high, Rate);

        Assert.InRange(lowRatio, Values.BoonWindowVolume * 0.85, Values.BoonWindowVolume * 1.001);
        Assert.True(highRatio < lowRatio * 0.25, $"low {lowRatio}, high {highRatio}");
    }

    [Fact]
    public void Closing_the_window_brings_the_music_back_as_it_was()
    {
        var muffle = new MusicMuffle(Rate) { Wanted = true };
        var input = Sine(440, Rate);
        Processed(muffle, input);

        muffle.Wanted = false;
        var back = Processed(muffle, input);

        // After the fade every sample is the input again, bit for bit.
        Assert.Equal(input.Skip((FadeFrames + 1) * 2), back.Skip((FadeFrames + 1) * 2));
        Assert.Equal(0f, muffle.Amount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_way_there_and_back_takes_the_fade_time(bool opening)
    {
        var muffle = new MusicMuffle(Rate) { Wanted = !opening };
        muffle.Reset();
        muffle.Wanted = opening;

        muffle.Process(new float[FadeFrames]);   // half of the fade: two samples a frame
        Assert.Equal(0.5f, muffle.Amount, 2);
        muffle.Process(new float[FadeFrames + 8]);
        Assert.Equal(opening ? 1f : 0f, muffle.Amount);
    }

    // ---- no jump ----------------------------------------------------------------------------------------------------

    [Fact]
    public void Opening_and_closing_move_the_volume_without_a_jump()
    {
        // A constant passes the low-pass unchanged, so what is heard is the volume itself.
        var muffle = new MusicMuffle(Rate);
        var level = Constant(0.5f, Rate);
        Processed(muffle, level);
        muffle.Wanted = true;
        var down = Processed(muffle, level);
        muffle.Wanted = false;
        var up = Processed(muffle, level);

        // The eased ramp is at most 1.5 times as steep as an even one.
        var largest = 0.5f * (1f - Values.BoonWindowVolume) * 1.5f / FadeFrames;
        Assert.True(BiggestStep([.. down, .. up]) <= largest * 1.05f, $"step {BiggestStep([.. down, .. up])}, allowed {largest}");
        Assert.Equal(0.5f * Values.BoonWindowVolume, down[^1], 4);
        Assert.Equal(0.5f, up[^1], 4);
    }

    [Fact]
    public void Opened_and_closed_in_quick_turns_the_music_never_jumps()
    {
        var muffle = new MusicMuffle(Rate);
        var input = Sine(440, FadeFrames * 4);
        var heard = (float[])input.Clone();
        var amountBefore = 0f;
        var biggestAmountStep = 0f;

        // Pieces much shorter than the fade, open and closed in turn, the way a player taps X.
        var piece = (FadeFrames / 5) * 2;
        for (var k = 0; (k + 1) * piece <= heard.Length; k++)
        {
            muffle.Wanted = k % 2 == 0;
            for (var at = k * piece; at < (k + 1) * piece; at += 2)
            {
                muffle.Process(heard.AsSpan(at, 2));
                biggestAmountStep = Math.Max(biggestAmountStep, Math.Abs(muffle.Amount - amountBefore));
                amountBefore = muffle.Amount;
            }
        }

        Assert.True(biggestAmountStep <= 1.01f / FadeFrames, $"amount step {biggestAmountStep}");
        Assert.True(BiggestStep(heard) <= BiggestStep(input) * 1.02f, $"step {BiggestStep(heard)}, input {BiggestStep(input)}");
    }

    // ---- the player's volume ----------------------------------------------------------------------------------------

    [Theory]
    [InlineData(0f)]     // music off
    [InlineData(0.3f)]
    public void The_players_music_volume_stays_the_base(float setting)
    {
        // The stream's volume comes on top of the samples: muffling scales with it, whatever it is set to.
        var input = Sine(220, Rate);
        var full = Processed(new MusicMuffle(Rate) { Wanted = true }, input);
        var turned = Processed(new MusicMuffle(Rate) { Wanted = true }, [.. input.Select(s => s * setting)]);

        for (var i = 0; i < full.Length; i++)
        {
            Assert.Equal(full[i] * setting, turned[i], 4);
        }
    }

    // ---- in the mixer -----------------------------------------------------------------------------------------------

    [Fact]
    public void The_mixer_muffles_its_blocks_and_lets_the_music_come_back_without_a_jump_between_them()
    {
        var engine = new MusicEngine(Rate);
        engine.Begin(Plan(), null);
        var block = new float[Block * 2];
        var heard = new List<float>();
        for (var k = 0; k < 24; k++)
        {
            engine.Muffle.Wanted = k is >= 4 and < 14;
            engine.Fill(block, Block, 0);
            heard.AddRange(block);
        }

        Assert.Equal(0.5f, heard[(4 * Block * 2) - 1], 4);
        Assert.Equal(0.5f * Values.BoonWindowVolume, heard[(14 * Block * 2) - 1], 4);
        Assert.Equal(0.5f, heard[^1], 4);
        Assert.True(BiggestStep([.. heard]) < 0.0001f, $"step {BiggestStep([.. heard])}");
    }

    [Fact]
    public void A_piece_that_starts_after_the_run_was_left_with_the_window_open_is_clear_from_its_first_frame()
    {
        var engine = new MusicEngine(Rate);
        engine.Muffle.Wanted = MusicMuffle.Applies(true, onTitle: false, runOver: false);
        engine.Begin(Plan(), null);
        var block = new float[Block * 2];
        engine.Fill(block, Block, 0);
        Assert.Equal(1f, engine.Muffle.Amount);
        Assert.Equal(0.5f * Values.BoonWindowVolume, block[^1], 4);

        // On to the title screen, the window still counted as open: the next piece starts clear.
        engine.Muffle.Wanted = MusicMuffle.Applies(true, onTitle: true, runOver: false);
        engine.Begin(Plan(), null);
        engine.Fill(block, Block, 0);

        Assert.Equal(0f, engine.Muffle.Amount);
        Assert.All(block, sample => Assert.Equal(0.5f, sample, 4));
    }

    private static MixPlan Plan() =>
        new([new MixSegment(0, PcmClip.Constant(Fpt * 200, 0.5f, 0.5f), null, 0, Fpt * 200, true)]);

    private static float[] Processed(MusicMuffle muffle, float[] input)
    {
        var samples = (float[])input.Clone();
        for (var at = 0; at < samples.Length; at += Block * 2)
        {
            muffle.Process(samples.AsSpan(at, Math.Min(Block * 2, samples.Length - at)));
        }

        return samples;
    }

    private static float[] Sine(double hertz, int frames)
    {
        var samples = new float[frames * 2];
        for (var frame = 0; frame < frames; frame++)
        {
            samples[frame * 2] = samples[(frame * 2) + 1] = (float)(0.5 * Math.Sin(Math.Tau * hertz * frame / Rate));
        }

        return samples;
    }

    private static float[] Constant(float level, int frames) => [.. Enumerable.Repeat(level, frames * 2)];

    // The loudness of the left channel from a frame on.
    private static double Rms(float[] samples, int fromFrame)
    {
        var sum = 0.0;
        for (var i = fromFrame * 2; i < samples.Length; i += 2)
        {
            sum += (double)samples[i] * samples[i];
        }

        return Math.Sqrt(sum / ((samples.Length / 2) - fromFrame));
    }

    // The biggest step from one frame to the next, on both channels.
    private static float BiggestStep(float[] samples)
    {
        var biggest = 0f;
        for (var i = 2; i < samples.Length; i++)
        {
            biggest = Math.Max(biggest, Math.Abs(samples[i] - samples[i - 2]));
        }

        return biggest;
    }
}
