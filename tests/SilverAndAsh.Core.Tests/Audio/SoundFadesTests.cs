using SilverAndAsh.Core.Audio;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>A sound broken off fades out instead of stopping in the middle of its wave, which clicks (issue #1559).</summary>
public class SoundFadesTests
{
    private const float Frame = 1f / 60f;

    [Fact]
    public void A_fade_goes_down_step_by_step_to_silence_and_stops_once()
    {
        var fades = new SoundFades();
        fades.Start("a.wav", 2, 0.5f, 0.08f);

        var steps = Enumerable.Range(0, 20).SelectMany(_ => fades.Step(Frame)).ToList();

        Assert.InRange(steps.Count, 5, 6);
        Assert.All(steps, step => Assert.Equal(("a.wav", 2), (step.File, step.Voice)));
        Assert.All(steps.Zip(steps.Prepend(new FadeStep("a.wav", 2, 0.5f, false))), pair => Assert.True(pair.First.Volume < pair.Second.Volume));
        Assert.Equal([steps[^1]], steps.Where(step => step.Done));
        Assert.Equal(0f, steps[^1].Volume);
    }

    [Fact]
    public void A_long_frame_does_not_cut_the_sound_off_in_one_step()
    {
        var fades = new SoundFades();
        fades.Start("a.wav", 0, 1f, 0.08f);

        var steps = Enumerable.Range(0, 20).SelectMany(_ => fades.Step(1f)).ToList();

        Assert.Equal(SoundFades.MinimumSteps, steps.Count);
        Assert.Equal(1f - (1f / SoundFades.MinimumSteps), steps[0].Volume, 3);
    }

    [Fact]
    public void A_voice_that_plays_again_is_not_faded_any_more()
    {
        var fades = new SoundFades();
        fades.Start("a.wav", 0, 1f, 0.08f);
        fades.Start("a.wav", 1, 1f, 0.08f);

        fades.Forget("a.wav", 0);

        Assert.Equal([1], fades.Step(Frame).Select(step => step.Voice));
    }
}
