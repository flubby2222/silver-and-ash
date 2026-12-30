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

    private static readonly SoundMix Full = new(0f, 1f);

    // As the game asks it: first the events of a tick, then the sounds of those that began in it. One ghoul after the other, a tick each:
    // never do two announce a leap at a player in the same tick (AttackTurns).
    private static List<SoundCue> Announce(GhoulLeapSounds sounds, params int[] ghouls)
    {
        var cues = new List<SoundCue>();
        Assert.All(ghouls, ghoul =>
        {
            Assert.True(sounds.Begins(new GhoulLeapAnnounced(ghoul), Full));
            sounds.Start(SoundPack.Default, files => files[0], cues);
        });
        sounds.Start(SoundPack.Default, files => files[0], cues);
        return cues;
    }

    private static List<SoundCue> End(GhoulLeapSounds sounds, GameEvent gameEvent)
    {
        var cues = new List<SoundCue>();
        sounds.End(gameEvent, cues);
        return cues;
    }

    [Fact]
    public void Each_ghoul_has_a_voice_and_ends_only_its_own()
    {
        var sounds = new GhoulLeapSounds();
        Assert.False(sounds.Begins(new GhoulLeapBrokenOff(1), Full));
        var began = Announce(sounds, 1, 2);
        Assert.Equal([0, 1], began.Select(cue => cue.Voice));
        Assert.Empty(Announce(sounds));   // each sounds once
        var stop = Assert.Single(End(sounds, new GhoulLeapBrokenOff(2)));
        Assert.Equal((1, true), (stop.Voice, stop.Stop));
        Assert.Empty(End(sounds, new GhoulLeapBrokenOff(2)));
        Assert.Equal(0, Assert.Single(End(sounds, new GhoulDied(1))).Voice);
        Assert.Empty(sounds.Files);
    }

    [Fact]
    public void With_every_voice_taken_the_oldest_makes_way_and_no_longer_ends_the_one_after_it()
    {
        var sounds = new GhoulLeapSounds();
        var voices = SoundVoices.Of(SoundKind.GhoulLeapAnnounced);
        Announce(sounds, [.. Enumerable.Range(1, voices)]);
        Assert.Equal(0, Assert.Single(Announce(sounds, 99)).Voice);
        Assert.Empty(End(sounds, new GhoulLeapBrokenOff(1)));
        Assert.All(Enumerable.Range(2, voices - 1), ghoul => Assert.Single(End(sounds, new GhoulLeapBrokenOff(ghoul))));
        Assert.Single(End(sounds, new GhoulLeapBrokenOff(99)));
    }

    [Fact]
    public void Broken_off_in_the_tick_it_began_in_or_with_the_run_it_is_not_heard_at_all()
    {
        var sounds = new GhoulLeapSounds();
        sounds.Begins(new GhoulLeapAnnounced(1), Full);
        sounds.Begins(new GhoulLeapAnnounced(2), Full);
        Assert.Empty(End(sounds, new GhoulLeapBrokenOff(1)));
        Assert.Single(Announce(sounds));   // the other one
        Assert.Single(End(sounds, new GhoulLeapBrokenOff(2)));

        Assert.Single(Announce(sounds, 2));
        sounds.Begins(new GhoulLeapAnnounced(3), Full);
        var ended = new List<SoundCue>();
        sounds.EndAll(ended);
        Assert.Single(ended);
        Assert.Empty(Announce(sounds));
    }

    [Fact]
    public void Without_its_file_it_stays_silent()
    {
        var sounds = new GhoulLeapSounds();
        sounds.Begins(new GhoulLeapAnnounced(1), Full);
        var cues = new List<SoundCue>();
        sounds.Start(SoundPack.Old, files => files[0], cues);
        Assert.Empty(cues);
    }
}
