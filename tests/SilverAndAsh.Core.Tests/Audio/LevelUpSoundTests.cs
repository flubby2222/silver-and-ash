using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// Issue #1333: the level up and the skill point it brings are heard - set J-b of the listening test of issue #1262.
/// The level up plays its sound at once, the skill point's sound follows when the first has ended and never plays over
/// it; a level up without a point stays with the first sound, and a jump over several levels gives one sequence.
/// Played the way the game plays it: tick by tick, with <see cref="Balance.Default"/>, the experience added through
/// <c>Player.AddExperience</c>.
/// </summary>
public class LevelUpSoundTests
{
    private const string LevelUpFile = "levelaufstieg.wav";
    private const string SkillPointFile = "skillpunkt-erhalten.wav";
    private const int SampleRate = 44_100;
    private const int WavHeaderBytes = 44;
    private const int BytesPerSample = 2;

    private static int Step => Balance.Default.Skills.LevelsPerPoint;

    private static GameWorld Hall() => new(LevelParser.Parse("#####\n#.P.#\n#####"), 1, Balance.Default);

    private static bool IsLevelSound(SoundCue cue) => cue.Kind is SoundKind.LevelUp or SoundKind.SkillPoint;

    /// <summary>
    /// The level sounds heard in each of <paramref name="ticks"/> ticks: in the first the <paramref name="first"/> events
    /// of the level up, then the events of an idle world.
    /// </summary>
    private static List<(int Tick, SoundCue Cue)> Heard(SoundCues cues, GameWorld world, IReadOnlyList<GameEvent> first, int ticks)
    {
        var heard = new List<(int, SoundCue)>();
        for (var tick = 0; tick < ticks; tick++)
        {
            IEnumerable<GameEvent> events = first;
            if (tick > 0)
            {
                world.Tick(PlayerInput.None);
                events = world.Events;
            }

            heard.AddRange(cues.For(events, SoundPack.Default, SoundListener.Of(world.Player), world.Balance.Hearing)
                .Where(IsLevelSound).Select(cue => (tick, cue)));
        }

        return heard;
    }

    /// <summary>The events of a player climbing to <paramref name="level"/> (from a fresh player) in one go.</summary>
    private static List<GameEvent> ClimbTo(GameWorld world, int level)
    {
        var events = new List<GameEvent>();
        var probe = new Player(LevelParser.Parse("P"), new Random(0));
        var needed = 0;
        while (probe.Level < level)
        {
            var cost = probe.ExperienceToNextLevel;
            needed += cost;
            probe.AddExperience(cost, []);
        }

        world.Player.AddExperience(needed, events);
        Assert.Equal(level, world.Player.Level);
        return events;
    }

    private static double Seconds(string file)
    {
        var bytes = File.ReadAllBytes(Path.Combine(RepositoryFiles.Find("assets/audio"), file));
        return (bytes.Length - WavHeaderBytes) / (double)BytesPerSample / SampleRate;
    }

    [Fact]
    public void A_level_up_plays_its_own_sound_and_no_longer_the_old_strike_with_choir()
    {
        Assert.Equal(SoundKind.LevelUp, SoundBoard.KindFor(new LevelUp(0, 2)));
        Assert.Equal(SoundKind.SkillPoint, SoundBoard.KindFor(new SkillPointGained(0, 1)));
        Assert.Equal([LevelUpFile], SoundPack.Default.Variants(SoundKind.LevelUp).ToArray());
        Assert.Equal([SkillPointFile], SoundPack.Default.Variants(SoundKind.SkillPoint).ToArray());
    }

    [Fact]
    public void A_level_up_without_a_point_plays_only_the_first_sound_and_nothing_follows()
    {
        var world = Hall();
        var events = ClimbTo(world, 2);
        Assert.DoesNotContain(events, e => e is SkillPointGained);

        var heard = Heard(new SoundCues(1), world, events, 5 * SimulationClock.TicksPerSecond);

        var only = Assert.Single(heard);
        Assert.Equal((0, LevelUpFile), (only.Tick, only.Cue.File));
    }

    [Fact]
    public void A_level_up_with_a_point_plays_the_second_sound_after_the_first_has_ended()
    {
        var world = Hall();
        var events = ClimbTo(world, Step);
        Assert.Contains(events, e => e is SkillPointGained);

        var heard = Heard(new SoundCues(1), world, events, 5 * SimulationClock.TicksPerSecond);

        Assert.Equal(2, heard.Count);
        Assert.Equal((0, LevelUpFile), (heard[0].Tick, heard[0].Cue.File));
        Assert.Equal(SkillPointFile, heard[1].Cue.File);
        var firstEnds = (int)Math.Ceiling(Seconds(LevelUpFile) * SimulationClock.TicksPerSecond);
        Assert.True(heard[1].Tick >= firstEnds, $"the point sounds at tick {heard[1].Tick}, the level up runs {firstEnds} ticks");
        Assert.Equal(firstEnds, heard[1].Tick);
    }

    [Fact]
    public void The_wait_covers_the_whole_first_sound_but_not_much_more()
    {
        var seconds = Seconds(LevelUpFile);

        Assert.InRange(SoundBoard.LevelUpSoundSeconds, seconds - 1e-4, seconds + 0.05);
        Assert.Equal(0, SoundBoard.FollowUpDelayTicks(SoundKind.LevelUp));
    }

    [Fact]
    public void A_jump_over_several_levels_gives_one_sequence_and_no_pile_of_sounds()
    {
        var world = Hall();
        var events = ClimbTo(world, 2 * Step + 1);
        Assert.Equal(2, events.OfType<SkillPointGained>().Count());
        Assert.True(events.OfType<LevelUp>().Count() > 2);

        var heard = Heard(new SoundCues(1), world, events, 5 * SimulationClock.TicksPerSecond);

        Assert.Equal([LevelUpFile, SkillPointFile], heard.Select(h => h.Cue.File));
    }

    [Fact]
    public void A_level_up_that_comes_while_the_point_waits_moves_the_one_point_sound_behind_its_own()
    {
        var world = Hall();
        var cues = new SoundCues(1);
        const int secondAt = 20;
        var heard = Heard(cues, world, ClimbTo(world, Step), secondAt);
        var laterEvents = new List<GameEvent>();
        for (var i = 0; i < Step; i++)
        {
            world.Player.AddExperience(world.Player.ExperienceToNextLevel, laterEvents);
        }

        Assert.Single(laterEvents.OfType<SkillPointGained>());

        heard.AddRange(Heard(cues, world, laterEvents, 5 * SimulationClock.TicksPerSecond).Select(h => (h.Tick + secondAt, h.Cue)));

        Assert.Equal(2, heard.Count(h => h.Cue.File == LevelUpFile));
        var point = Assert.Single(heard, h => h.Cue.File == SkillPointFile);
        var secondLevelUp = Assert.Single(heard, h => h.Cue.File == LevelUpFile && h.Tick == secondAt);
        var ends = secondLevelUp.Tick + (int)Math.Ceiling(Seconds(LevelUpFile) * SimulationClock.TicksPerSecond);
        Assert.Equal(ends, point.Tick);
    }

    [Fact]
    public void A_level_up_without_a_point_that_comes_while_the_point_waits_moves_the_point_sound_behind_its_own()
    {
        var world = Hall();
        var cues = new SoundCues(1);
        const int secondAt = 20;
        var heard = Heard(cues, world, ClimbTo(world, Step), secondAt);
        var laterEvents = new List<GameEvent>();
        world.Player.AddExperience(world.Player.ExperienceToNextLevel, laterEvents);
        Assert.Single(laterEvents.OfType<LevelUp>());
        Assert.DoesNotContain(laterEvents, e => e is SkillPointGained);

        heard.AddRange(Heard(cues, world, laterEvents, 5 * SimulationClock.TicksPerSecond).Select(h => (h.Tick + secondAt, h.Cue)));

        Assert.Equal(2, heard.Count(h => h.Cue.File == LevelUpFile));
        var point = Assert.Single(heard, h => h.Cue.File == SkillPointFile);
        var ends = secondAt + (int)Math.Ceiling(Seconds(LevelUpFile) * SimulationClock.TicksPerSecond);
        Assert.Equal(ends, point.Tick);
    }

    [Fact]
    public void A_new_run_forgets_the_point_that_still_waits()
    {
        var world = Hall();
        var cues = new SoundCues(1);
        var heard = Heard(cues, world, ClimbTo(world, Step), 10);
        Assert.Equal([LevelUpFile], heard.Select(h => h.Cue.File));

        cues.StopCharges();

        Assert.Empty(Heard(cues, world, [], 5 * SimulationClock.TicksPerSecond));
    }

    [Fact]
    public void A_pack_without_the_files_stays_silent_and_does_not_keep_the_plan()
    {
        var world = Hall();
        var cues = new SoundCues(1);
        var events = ClimbTo(world, Step);

        var heardInOld = cues.For(events, SoundPack.Old, SoundListener.Of(world.Player), world.Balance.Hearing).ToList();
        for (var tick = 0; tick < 5 * SimulationClock.TicksPerSecond; tick++)
        {
            heardInOld.AddRange(cues.For([], SoundPack.Old, SoundListener.Of(world.Player), world.Balance.Hearing));
        }

        Assert.DoesNotContain(heardInOld, IsLevelSound);
        Assert.Empty(Heard(cues, world, [], SimulationClock.TicksPerSecond));
    }
}
