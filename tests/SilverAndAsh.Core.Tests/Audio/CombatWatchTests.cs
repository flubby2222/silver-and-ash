using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// When a fight begins and ends for the music (issue #1204, music architecture, section 2), tick by tick with the
/// after-time of <see cref="Balance.Default"/>, and the music values of the balance file.
/// </summary>
public class CombatWatchTests
{
    private static readonly MusicBalance Music = Balance.Default.Music;

    [Fact]
    public void A_fight_begins_with_the_first_sign_and_ends_after_the_after_time_without_one()
    {
        var watch = new CombatWatch(Music);
        var started = new List<long>();
        var ended = new List<long>();
        for (var tick = 0L; tick < 100 + Music.CombatAfterTicks + 60; tick++)
        {
            GameEvent[] events = tick is 50 or 100 ? [new GhoulNoticed(1, 0)] : tick == 70 ? [new BossFightEnded()] : [];
            foreach (var cue in watch.Step(tick, events))
            {
                (cue is CombatStarted ? started : ended).Add(tick);
            }
        }

        Assert.Equal([50L], started);
        Assert.Equal([100L + Music.CombatAfterTicks], ended);
        Assert.False(watch.Fighting);
    }

    [Fact]
    public void A_sign_after_the_end_begins_a_new_fight()
    {
        var watch = new CombatWatch(Music);
        watch.Step(0, [new GhoulNoticed(1, 0)]);
        for (var tick = 1L; tick <= Music.CombatAfterTicks; tick++)
        {
            watch.Step(tick, []);
        }

        Assert.False(watch.Fighting);
        Assert.IsType<CombatStarted>(Assert.Single(watch.Step(Music.CombatAfterTicks + 1, [new GhoulNoticed(2, 0)])));
        Assert.True(watch.Fighting);
    }

    [Fact]
    public void Events_that_are_no_sign_of_a_fight_begin_none()
    {
        var watch = new CombatWatch(Music);

        Assert.Empty(watch.Step(0, [new BossFightEnded(), new GhoulDied(1)]));
        Assert.False(watch.Fighting);
        Assert.Throws<ArgumentNullException>(() => watch.Step(1, null!));
        Assert.Throws<ArgumentNullException>(() => new CombatWatch(null!));
    }

    [Fact]
    public void The_balance_file_reads_the_music_values_and_refuses_none()
    {
        var read = BalanceFile.Parse("""{ "music": { "leadTicks": 20, "combatAfterTicks": 600 } }""");
        Assert.Equal(20, read.Balance.Music.LeadTicks);
        Assert.Equal(600, read.Balance.Music.CombatAfterTicks);

        var none = BalanceFile.Parse("""{ "music": { "leadTicks": 0 } }""");
        Assert.Equal(Balance.Default.Music.LeadTicks, none.Balance.Music.LeadTicks);
        Assert.Contains(none.Warnings, w => w.Contains("music.leadTicks"));
    }

    [Fact]
    public void The_music_values_of_the_file_are_the_standard_ones()
    {
        var file = BalanceFile.Load(RepositoryFiles.Find("assets/balance.json"));

        Assert.Equal(Balance.Default.Music, file.Balance.Music);
    }
}
