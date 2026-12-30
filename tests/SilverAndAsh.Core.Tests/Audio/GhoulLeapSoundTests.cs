using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.GhoulLeapTests;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// The rattle that announces the leap of the stronger ghoul (issue #1581, "B Rasseln"), over the real ticks of a world as the game runs them: it
/// begins with the announcement, rings out with the take-off and is faded out when the leap comes to nothing before.
/// </summary>
public class GhoulLeapSoundTests
{
    private const string Rattle = "ghul-sprung-ansage.wav";

    private sealed class Heard
    {
        private readonly SoundCues _cues = new(1);
        private readonly HeldBlows _blows;

        public Heard() => (World, Ghoul, _blows) = Create();

        public GameWorld World { get; }

        public Ghoul Ghoul { get; }

        public IReadOnlyList<string> Held => _cues.PlayingChargeFiles;

        public List<SoundCue> Tick()
        {
            Gameplay.GhoulLeapTests.Tick(World, Ghoul);
            _blows.Read(World, 0.15f);
            return [.. _cues.For(World, _blows, SoundPack.Default, SoundListener.Of(World.Player)).Where(cue => cue.File == Rattle)];
        }

        /// <summary>Ticks until the leap is <paramref name="tick"/> ticks old; what was heard of the rattle on the way.</summary>
        public List<SoundCue> RunTo(int tick)
        {
            var heard = new List<SoundCue>();
            for (var i = 0; i < 1200; i++)
            {
                heard.AddRange(Tick());
                if (Ghoul.State == GhoulState.Leaping && Ghoul.Leap!.Ticks == tick)
                {
                    return heard;
                }
            }

            throw new Xunit.Sdk.XunitException("It never came to that tick of a leap.");
        }

        public IReadOnlyList<SoundCue> NewRun() => [.. _cues.StopCharges().Where(cue => cue.File == Rattle)];

        private static (GameWorld World, Ghoul Ghoul, HeldBlows Blows) Create()
        {
            var (world, ghoul) = Arena();
            return (world, ghoul, new HeldBlows(world.Player.Id));
        }
    }

    [Fact]
    public void It_sounds_from_the_ghoul_when_the_leap_is_announced_and_rings_out_after_the_take_off()
    {
        var heard = new Heard();
        var cue = Assert.Single(heard.RunTo(0));
        Assert.False(cue.Stop);
        Assert.Equal(SoundKind.GhoulLeapAnnounced, cue.Kind);
        Assert.InRange(cue.Volume, 0.01f, SoundBoard.VolumeOf(SoundKind.GhoulLeapAnnounced));

        Assert.Empty(heard.RunTo(GhoulLeapMotion.TakesOffAt - 1));
        Assert.Contains(Rattle, heard.Held);
        Assert.Empty(heard.RunTo(GhoulLeapMotion.EndsAt));
        Assert.DoesNotContain(Rattle, heard.Held);
        Assert.Empty(heard.NewRun());
    }

    [Theory]
    [InlineData("stun")]
    [InlineData("stagger")]
    [InlineData("death")]
    [InlineData("new run")]
    public void Broken_off_it_fades_out_on_the_voice_it_began_on(string by)
    {
        var heard = new Heard();
        var began = Assert.Single(heard.RunTo(0));
        heard.RunTo(20);
        switch (by)
        {
            case "stun":
                Assert.True(heard.World.ApplyStatus(heard.Ghoul, StatusKind.Stun, heard.World.Player));
                break;
            case "stagger":
                heard.Ghoul.Stagger.Start(Reeling, 0);
                break;
            case "death":
                heard.Ghoul.TakeDamage(int.MaxValue / 2, []);
                break;
        }

        var stop = Assert.Single(by == "new run" ? heard.NewRun() : [.. heard.Tick(), .. heard.Tick(), .. heard.Tick()]);
        Assert.True(stop.Stop);
        Assert.Equal((began.Voice, began.Volume, GhoulLeapSounds.FadeSeconds), (stop.Voice, stop.Volume, stop.FadeSeconds));
        Assert.DoesNotContain(Rattle, heard.Held);
    }

    [Fact]
    public void It_ends_with_the_take_off()
    {
        // The recording is as long as the announcement of the rules and a breath to ring out; longer, it would sound into the strike.
        var bytes = File.ReadAllBytes(RepositoryFiles.Find("assets/audio/" + Rattle));
        var seconds = (bytes.Length - 44) / (float)BitConverter.ToInt32(bytes, 28);
        Assert.InRange(
            seconds, GhoulLeapMotion.TakesOffAt * SimulationClock.SecondsPerTick, GhoulLeapMotion.StrikesAt * SimulationClock.SecondsPerTick);
    }
}
