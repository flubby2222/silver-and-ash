using System.Collections.Frozen;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// The rows of the transition table (music architecture, section 5, issue #1209) that no other test covers, and the rule
/// that Core strikes nothing when a player dies (section 6). Every test steps tick by tick with the values the plan really
/// has. The other rows are tested in <c>MusicPlanTests</c>, <c>MusicTests</c> and <c>MusicDirectorTests</c>.
/// </summary>
public class MusicTransitionsTests
{
    private static readonly MusicBalance Music = Balance.Default.Music;
    private static readonly int V = Music.LeadTicks;
    private static readonly int CatacombsBar = MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar;
    private static readonly int BossBar = MusicPieces.BossR43.TicksPerBar;
    private static readonly FrozenDictionary<MusicTrack, MusicPiece> WithBossR43 = MusicPieces.Build(
        MusicPieces.For(MusicTrack.Catacombs)!, MusicPieces.For(MusicTrack.Merchant)!, MusicPieces.BossR43);

    [Fact]
    public void Merchant_to_catacombs_begins_the_catacombs_from_the_start_at_the_wish_plus_V()
    {
        var conductor = new MusicConductor(Music, MusicTrack.Merchant, 0);
        Steps(conductor, 0, 99, MusicTrack.Merchant);

        var score = conductor.Step(100, MusicTrack.Catacombs, false, []);

        // The merchant has no grid, so the change does not wait for a bar: it lies V ticks after the wish.
        Assert.Equal([new MusicEntry(100 + V, MusicChangeKind.Track, MusicTrack.Catacombs)], score.Plan);
        Assert.Equal(MusicTrack.Merchant, Steps(conductor, 101, 100 + V - 1, MusicTrack.Catacombs).Track);
        var begun = conductor.Step(100 + V, MusicTrack.Catacombs, false, []);
        Assert.Equal(MusicTrack.Catacombs, begun.Track);
        Assert.Equal(new MusicClock(100 + V, CatacombsBar, MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBeat), begun.Clock);
        Assert.Equal(0f, begun.CombatLayer);
    }

    [Fact]
    public void Boss_fight_to_victory_the_outro_on_a_bar_then_the_older_boss_piece_and_no_level_music()
    {
        var music = new WorldMusic(Music, 0);
        for (var tick = 1; tick < 10; tick++)
        {
            music.Step(tick, null, []);
        }

        music.Step(10, null, [new BossFightStarted()]);
        var bossBegins = music.Score.Plan.Single().Tick;
        Assert.Equal(CatacombsBar, bossBegins);
        for (var tick = 11; tick <= 600; tick++)
        {
            music.Step(tick, null, []);
        }

        // Gorm falls at 601: the outro lies on the first bar of the boss piece at or after 600 + V.
        music.Step(601, null, [new GormDied(1), new BossFightEnded()]);
        var outro = bossBegins + (((601 + V - bossBegins + BossBar - 1) / BossBar) * BossBar);
        Assert.Equal([new MusicEntry(outro, MusicChangeKind.Section, MusicTrack.BossFight, BossSections.Outro)], music.Score.Plan);

        for (var tick = 602; tick < outro; tick++)
        {
            music.Step(tick, null, []);
            Assert.Equal(BossSections.Phase1, music.Score.Section);
        }

        music.Step(outro, null, []);
        Assert.Equal(BossSections.Outro, music.Score.Section);
        var end = outro + (MusicPieces.BossR43.Section(BossSections.Outro).Bars * BossBar);
        for (var tick = outro + 1; tick < end - V; tick++)
        {
            music.Step(tick, null, [], aPlayerIsInTheBossRoom: true);
        }

        // Until the outro has run out nothing is planned (issue #1254: the player stays in the boss room).
        Assert.Equal(BossSections.Outro, music.Score.Section);
        Assert.Empty(music.Score.Plan);

        // V ticks before its end the older boss piece is planned for the end of the outro, not the level music.
        music.Step(end - V, null, [], aPlayerIsInTheBossRoom: true);
        Assert.Equal([new MusicEntry(end, MusicChangeKind.Track, MusicTrack.Antechamber)], music.Score.Plan);
        for (var tick = end - V + 1; tick < end + 6000; tick++)
        {
            music.Step(tick, null, [], aPlayerIsInTheBossRoom: true);
        }

        Assert.Equal(MusicTrack.Antechamber, music.Score.Track);
        Assert.Empty(music.Score.Plan);

        // The outro itself does not loop and has no section after it: the older piece follows by a change of piece.
        Assert.Null(MusicPieces.InRun[MusicTrack.BossFight].Section(BossSections.Outro).Next);
    }

    [Fact]
    public void A_boss_fight_that_ends_before_the_boss_piece_began_strikes_it_out_and_the_level_music_goes_on()
    {
        var music = new WorldMusic(Music, 0);
        for (var tick = 1; tick < 10; tick++)
        {
            music.Step(tick, null, []);
        }

        music.Step(10, null, [new BossFightStarted()]);
        Assert.Single(music.Score.Plan);
        for (var tick = 11; tick < 30; tick++)
        {
            music.Step(tick, null, []);
        }

        music.Step(30, null, [new BossFightEnded()]);
        Assert.Empty(music.Score.Plan);
        for (var tick = 31; tick <= 2 * CatacombsBar; tick++)
        {
            music.Step(tick, null, []);
            Assert.Equal(MusicTrack.Catacombs, music.Score.Track);
        }
    }

    [Fact]
    public void The_death_of_a_player_strikes_nothing_out_of_the_plan_and_the_pause_changes_nothing()
    {
        var conductor = new MusicConductor(Music, MusicTrack.Catacombs, 0);
        Steps(conductor, 0, 99, MusicTrack.Catacombs);
        var planned = conductor.Step(100, MusicTrack.Merchant, false, []).Plan;
        Assert.Equal(CatacombsBar, planned[0].Tick);

        // The player dies one tick after the wish: the change lies a bar away, far more than V ahead, and it stays.
        var afterDeath = conductor.Step(101, MusicTrack.Merchant, false, [new PlayerDied(1)]);
        var held = conductor.Step(101, MusicTrack.Merchant, true, []);

        Assert.Equal(planned, afterDeath.Plan);
        Assert.Equal(planned, held.Plan);
        Assert.Equal(MusicTrack.Merchant, Steps(conductor, 102, CatacombsBar, MusicTrack.Merchant).Track);
    }

    [Fact]
    public void The_death_of_a_player_strikes_nothing_out_of_the_plan_a_planned_riser_and_its_drop_stay()
    {
        // A section is not wished again every tick like a piece: only the plan keeps it.
        var conductor = new MusicConductor(Music, MusicTrack.BossFight, 0, WithBossR43);
        Steps(conductor, 0, 49, MusicTrack.BossFight);
        var planned = conductor.Step(50, MusicTrack.BossFight, false, [new BossTensionReached(1)]).Plan;
        var riser = planned[0].Tick;
        var drop = riser + (MusicPieces.BossR43.Section(BossSections.Riser).Bars * BossBar);

        var score = conductor.Step(51, MusicTrack.BossFight, false, [new PlayerDied(1)]);

        Assert.Equal(
            [
                new MusicEntry(riser, MusicChangeKind.Section, MusicTrack.BossFight, BossSections.Riser),
                new MusicEntry(drop, MusicChangeKind.Section, MusicTrack.BossFight, BossSections.Drop),
            ],
            score.Plan);
        Assert.Equal(BossSections.Riser, Steps(conductor, 52, riser, MusicTrack.BossFight).Section);
    }

    [Fact]
    public void A_riser_still_planned_is_struck_out_with_its_drop_when_gorm_falls_before_it()
    {
        // Issue #1226: the riser lies on the bar at 120; Gorm falls at 60, so the riser is more than V ahead and goes,
        // its drop with it, and the outro takes the first bar at or after 60 + V.
        var conductor = new MusicConductor(Music, MusicTrack.BossFight, 0, WithBossR43);
        Steps(conductor, 0, 49, MusicTrack.BossFight);
        var riser = conductor.Step(50, MusicTrack.BossFight, false, [new BossTensionReached(1)]).Plan[0].Tick;
        Assert.Equal(BossBar, riser);
        Steps(conductor, 51, 59, MusicTrack.BossFight);

        var plan = conductor.Step(60, MusicTrack.BossFight, false, [new GormDied(1)]).Plan;

        Assert.Equal([new MusicEntry(BossBar, MusicChangeKind.Section, MusicTrack.BossFight, BossSections.Outro)], plan);
    }

    private static MusicScore Steps(MusicConductor conductor, long from, long to, MusicTrack wanted)
    {
        MusicScore? score = null;
        for (var tick = from; tick <= to; tick++)
        {
            score = conductor.Step(tick, wanted, false, []);
        }

        return score ?? conductor.Step(to, wanted, false, []);
    }
}
