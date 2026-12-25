using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// The tension threshold, the riser and Gorm's phase change on the drop (issues #1207 and #1226, music architecture,
/// sections 4 and 6): the conductor plans riser, drop and outro from the events of the fight, every step under
/// <see cref="LeadRule"/>; the world lets Gorm begin his phase 2 on the tick of the drop. The game waits for the music.
/// All values from <see cref="Balance.Default"/>.
/// </summary>
public class BossMusicTests
{
    private static readonly MusicBalance Music = Balance.Default.Music;
    private static readonly int V = Music.LeadTicks;
    private static readonly int Bar = MusicPieces.BossR43.TicksPerBar;
    private static readonly int RiserTicks = MusicPieces.BossR43.Section(BossSections.Riser).Bars * Bar;
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private const MusicTrack Boss = MusicTrack.BossFight;

    /// <summary>A player Gorm cannot kill and nothing else that drops: the fight lasts as long as the test says.</summary>
    private static readonly Balance Tough = Balance.Default with
    {
        Player = Balance.Default.Player with { MaxHealth = 1_000_000 },
    };

    // ---- riser and drop, planned from the events of the fight ----------------------------------------------------

    [Fact]
    public void The_riser_begins_on_the_first_bar_at_least_V_after_the_threshold_and_the_drop_16_seconds_later()
    {
        Assert.Equal(16 * Second, RiserTicks);
        var rule = BossPiece(0);
        rule.Steps(0, Bar - V - 1, Boss);
        rule.Step(Bar - V, Boss, new BossTensionReached(1));
        Assert.Equal(
            [
                new MusicEntry(Bar, MusicChangeKind.Section, Boss, BossSections.Riser),
                new MusicEntry(Bar + RiserTicks, MusicChangeKind.Section, Boss, BossSections.Drop),
            ],
            rule.Conductor.Plan);

        // One tick later the bar is closer than V: the next one, and the drop with it.
        var later = BossPiece(0);
        later.Steps(0, Bar - V, Boss);
        later.Step(Bar - V + 1, Boss, new BossTensionReached(1));
        Assert.Equal([2L * Bar, (2L * Bar) + RiserTicks], later.Conductor.Plan.Select(entry => entry.Tick).ToArray());
    }

    [Fact]
    public void The_riser_plays_once_all_its_bars_then_the_drop_and_phase_2_loops()
    {
        var rule = BossPiece(0);
        rule.Steps(0, Bar - V - 1, Boss);
        rule.Step(Bar - V, Boss, new BossTensionReached(1));
        Assert.Equal(BossSections.Phase1, rule.Steps(Bar - V + 1, Bar - 1, Boss).Section);

        for (var tick = (long)Bar; tick < Bar + RiserTicks; tick++)
        {
            Assert.Equal(BossSections.Riser, rule.Step(tick, Boss).Section);
        }

        var drop = Bar + RiserTicks;
        Assert.Equal(BossSections.Drop, rule.Step(drop, Boss).Section);
        Assert.Empty(rule.Conductor.Plan);
        var dropBars = MusicPieces.BossR43.Section(BossSections.Drop).Bars;
        Assert.Equal(BossSections.Drop, rule.Steps(drop + 1, drop + (dropBars * Bar) - 1, Boss).Section);
        Assert.Equal(BossSections.Phase2, rule.Step(drop + (dropBars * Bar), Boss).Section);

        // Phase 2 loops until Gorm falls: three times its length later it still plays.
        Assert.Equal(BossSections.Phase2, rule.Steps(drop + (dropBars * Bar) + 1, drop + (4 * dropBars * Bar), Boss).Section);
        Assert.Equal(0, rule.Struck);
    }

    [Fact]
    public void Without_the_threshold_phase_1_never_plays_a_bar_of_the_drop_or_of_phase_2()
    {
        // Issue #1591: whatever follows phase 1 on its own lies before the drop's first bar - bars 17 to 24 are the
        // drop, 25 to 32 the loop of phase 2.
        var boss = MusicPieces.BossR43;
        var drop = boss.Section(BossSections.Drop);
        var phase2 = boss.Section(BossSections.Phase2);
        var reached = new HashSet<string>();
        for (var name = BossSections.Phase1; name is not null && reached.Add(name); name = boss.Section(name).Next)
        {
            var section = boss.Section(name);
            var end = section.FirstBar + section.Bars - 1;
            Assert.True(end < drop.FirstBar && end < phase2.FirstBar, $"'{name}' plays up to bar {end}");
        }

        Assert.Contains(BossSections.Percussion, reached);
        Assert.Contains(BossSections.Phase1Loop, reached);
    }

    [Fact]
    public void Phase_1_runs_once_through_and_then_the_percussion_and_the_loop_from_bar_3_take_turns()
    {
        // Issue #1254 replaced the rule "phase 1 runs once and then loops from bar 3": after the first eight bars the
        // percussion section and the loop over bars 3-8 take turns until the riser. Since issue #1591 the percussion
        // section is bars 9-16 (before: 25-32, the loop of phase 2).
        var boss = MusicPieces.BossR43;
        var loop = boss.Section(BossSections.Phase1Loop);
        Assert.Equal((3, 6, false), (loop.FirstBar, loop.Bars, loop.Loops));
        var percussion = boss.Section(BossSections.Percussion);
        Assert.Equal((9, 8, false), (percussion.FirstBar, percussion.Bars, percussion.Loops));
        Assert.Equal(BossSections.Percussion, boss.Section(BossSections.Phase1).Next);
        Assert.Equal(BossSections.Phase1Loop, percussion.Next);
        Assert.Equal(BossSections.Percussion, loop.Next);

        // The order and the lengths of the table, tick by tick: 8 bars, then 8 and 6 in turns.
        var order = new (string Section, int Bars)[]
        {
            (BossSections.Phase1, 8), (BossSections.Percussion, 8), (BossSections.Phase1Loop, 6),
            (BossSections.Percussion, 8), (BossSections.Phase1Loop, 6), (BossSections.Percussion, 8),
            (BossSections.Phase1Loop, 6),
        };
        var rule = BossPiece(0);
        var begin = 0L;
        foreach (var (section, bars) in order)
        {
            var end = begin + (bars * Bar);
            for (var tick = begin; tick < end; tick++)
            {
                Assert.Equal(section, rule.Step(tick, Boss).Section);
            }

            begin = end;
        }

        Assert.Equal(0, rule.Struck);
    }

    [Theory]
    [InlineData(BossSections.Percussion, 9)]
    [InlineData(BossSections.Phase1Loop, 17)]
    public void The_riser_follows_from_either_section_of_phase_1_on_the_next_bar_at_least_V_ahead(string during, int bar)
    {
        // The threshold is reached a quarter into bar `bar` (counted from 0), while `during` plays: the riser begins on
        // the first bar at least V ahead, and the section that plays ends where the riser begins.
        var tension = (bar * (long)Bar) + (Bar / 4);
        var rule = BossPiece(0);
        rule.Steps(0, tension - 1, Boss);
        Assert.Equal(during, rule.Step(tension, Boss, new BossTensionReached(1)).Section);
        var riser = (tension + V + Bar - 1) / Bar * Bar;
        Assert.Equal(
            [
                new MusicEntry(riser, MusicChangeKind.Section, Boss, BossSections.Riser),
                new MusicEntry(riser + RiserTicks, MusicChangeKind.Section, Boss, BossSections.Drop),
            ],
            rule.Conductor.Plan.Where(entry => entry.Tick >= riser).ToArray());
        Assert.Equal(during, rule.Steps(tension + 1, riser - 1, Boss).Section);
        Assert.Equal(BossSections.Riser, rule.Step(riser, Boss).Section);
        Assert.Equal(BossSections.Riser, rule.Steps(riser + 1, riser + RiserTicks - 1, Boss).Section);
        Assert.Equal(BossSections.Drop, rule.Step(riser + RiserTicks, Boss).Section);
        Assert.Equal(0, rule.Struck);
    }

    [Fact]
    public void The_threshold_reported_again_changes_nothing()
    {
        var rule = BossPiece(0);
        rule.Steps(0, 49, Boss);
        rule.Step(50, Boss, new BossTensionReached(1));
        var plan = rule.Conductor.Plan.ToList();

        // Planned, begun, past the drop: no second riser.
        rule.Step(51, Boss, new BossTensionReached(1));
        Assert.Equal(plan, rule.Conductor.Plan);
        rule.Steps(52, Bar + 10, Boss);
        rule.Step(Bar + 11, Boss, new BossTensionReached(1));
        Assert.Equal([plan[1]], rule.Conductor.Plan);
        rule.Steps(Bar + 12, Bar + RiserTicks + 10, Boss);
        rule.Step(Bar + RiserTicks + 11, Boss, new BossTensionReached(1));
        Assert.Empty(rule.Conductor.Plan);
        Assert.Equal(0, rule.Struck);
    }

    [Fact]
    public void Rise_plans_nothing_while_a_riser_waits_close_or_once_riser_drop_phase_2_or_outro_play()
    {
        // Review of PR #1227: every part of the guard in Rise, each on a case only that part catches.
        // A riser planned and closer than V: a second one would move it (and strike its drop) inside the lead.
        var close = BossPiece(0);
        close.Steps(0, Bar - V - 1, Boss);
        close.Step(Bar - V, Boss, new BossTensionReached(1));
        var plan = close.Conductor.Plan.ToList();
        close.Step(Bar - V + 1, Boss, new BossTensionReached(1));
        Assert.Equal(plan, close.Conductor.Plan);
        Assert.Null(close.Conductor.Rise(Bar - V + 1));
        Assert.Equal(plan, close.Conductor.Plan);
        Assert.Equal(0, close.Struck);

        // In the riser after his fall struck the drop: nothing planned but the outro, and still no riser.
        var fallen = BossPiece(0);
        fallen.Steps(0, Bar - V - 1, Boss);
        fallen.Step(Bar - V, Boss, new BossTensionReached(1));
        fallen.Steps(Bar - V + 1, 419, Boss);
        fallen.Step(420, Boss, new GormDied(1));
        var outro = Assert.Single(fallen.Conductor.Plan);
        Assert.Equal(BossSections.Riser, fallen.Step(421, Boss).Section);
        Assert.Null(fallen.Conductor.Rise(421));
        Assert.Equal(outro, Assert.Single(fallen.Conductor.Plan));

        // In phase 2, and in the outro after his fall there.
        var drop = Bar + RiserTicks;
        var phase2 = drop + (MusicPieces.BossR43.Section(BossSections.Drop).Bars * Bar);
        var late = BossPiece(0);
        late.Steps(0, Bar - V - 1, Boss);
        late.Step(Bar - V, Boss, new BossTensionReached(1));
        Assert.Equal(BossSections.Phase2, late.Steps(Bar - V + 1, phase2 + 5, Boss).Section);
        Assert.Null(late.Conductor.Rise(phase2 + 5));
        Assert.Empty(late.Conductor.Plan);

        late.Step(phase2 + 6, Boss, new GormDied(1));
        var end = Assert.Single(late.Conductor.Plan).Tick;
        Assert.Equal(BossSections.Outro, late.Steps(phase2 + 7, end, Boss).Section);
        Assert.Null(late.Conductor.Rise(end));
        Assert.Empty(late.Conductor.Plan);
        Assert.Null(late.Conductor.PlannedAt(BossSections.Riser));
    }

    // ---- Gorm falls before the drop ------------------------------------------------------------------------------

    [Fact]
    public void Gorm_falling_at_least_V_before_the_riser_strikes_riser_and_drop_and_the_outro_takes_the_bar()
    {
        var rule = BossPiece(0);
        rule.Steps(0, Bar - V, Boss);
        rule.Step(Bar - V + 1, Boss, new BossTensionReached(1));
        rule.Steps(Bar - V + 2, (2 * Bar) - V - 1, Boss);

        rule.Step((2 * Bar) - V, Boss, new GormDied(1));

        Assert.Equal([new MusicEntry(2 * Bar, MusicChangeKind.Section, Boss, BossSections.Outro)], rule.Conductor.Plan);
        Assert.Equal(2, rule.Struck);
        Assert.Equal(BossSections.Phase1, rule.Steps((2 * Bar) - V + 1, (2 * Bar) - 1, Boss).Section);
        Assert.Equal(BossSections.Outro, rule.Step(2 * Bar, Boss).Section);
    }

    [Fact]
    public void Gorm_falling_closer_than_V_before_the_riser_keeps_it_one_bar_and_the_outro_follows()
    {
        // The riser is in the mixer's buffer already; its drop is still 16 s ahead and goes.
        var rule = BossPiece(0);
        rule.Steps(0, Bar - V, Boss);
        rule.Step(Bar - V + 1, Boss, new BossTensionReached(1));
        rule.Steps(Bar - V + 2, (2 * Bar) - V, Boss);

        rule.Step((2 * Bar) - V + 1, Boss, new GormDied(1));

        Assert.Equal(
            [
                new MusicEntry(2 * Bar, MusicChangeKind.Section, Boss, BossSections.Riser),
                new MusicEntry(3 * Bar, MusicChangeKind.Section, Boss, BossSections.Outro),
            ],
            rule.Conductor.Plan);
        Assert.Equal(BossSections.Riser, rule.Steps((2 * Bar) - V + 2, (3 * Bar) - 1, Boss).Section);
        Assert.Equal(BossSections.Outro, rule.Step(3 * Bar, Boss).Section);
    }

    [Fact]
    public void Gorm_falling_in_the_riser_strikes_the_drop_and_the_outro_follows_V_after_his_fall()
    {
        // Riser from 120, drop planned for 1080; he falls at 420: the outro on the first bar from 434 - 480.
        var rule = BossPiece(0);
        rule.Steps(0, Bar - V - 1, Boss);
        rule.Step(Bar - V, Boss, new BossTensionReached(1));
        rule.Steps(Bar - V + 1, 419, Boss);

        rule.Step(420, Boss, new GormDied(1));

        Assert.Equal([new MusicEntry(4 * Bar, MusicChangeKind.Section, Boss, BossSections.Outro)], rule.Conductor.Plan);
        Assert.Equal(1, rule.Struck);
        Assert.Equal(BossSections.Riser, rule.Steps(421, (4 * Bar) - 1, Boss).Section);
        Assert.Equal(BossSections.Outro, rule.Step(4 * Bar, Boss).Section);
    }

    [Fact]
    public void Gorm_falling_closer_than_V_before_the_drop_keeps_it_and_the_outro_follows_on_the_next_bar()
    {
        var drop = Bar + RiserTicks;
        var rule = BossPiece(0);
        rule.Steps(0, Bar - V - 1, Boss);
        rule.Step(Bar - V, Boss, new BossTensionReached(1));
        rule.Steps(Bar - V + 1, drop - V, Boss);

        rule.Step(drop - V + 1, Boss, new GormDied(1));

        Assert.Equal(
            [
                new MusicEntry(drop, MusicChangeKind.Section, Boss, BossSections.Drop),
                new MusicEntry(drop + Bar, MusicChangeKind.Section, Boss, BossSections.Outro),
            ],
            rule.Conductor.Plan);
        Assert.Equal(BossSections.Drop, rule.Steps(drop - V + 2, drop + Bar - 1, Boss).Section);
        Assert.Equal(BossSections.Outro, rule.Step(drop + Bar, Boss).Section);
    }

    [Fact]
    public void Gorm_falling_in_the_drop_brings_the_outro_V_after_his_fall()
    {
        var drop = Bar + RiserTicks;
        var rule = BossPiece(0);
        rule.Steps(0, Bar - V - 1, Boss);
        rule.Step(Bar - V, Boss, new BossTensionReached(1));
        rule.Steps(Bar - V + 1, drop + 19, Boss);

        rule.Step(drop + 20, Boss, new GormDied(1));

        Assert.Equal([new MusicEntry(drop + Bar, MusicChangeKind.Section, Boss, BossSections.Outro)], rule.Conductor.Plan);
        Assert.Equal(BossSections.Drop, rule.Steps(drop + 21, drop + Bar - 1, Boss).Section);
        Assert.Equal(BossSections.Outro, rule.Step(drop + Bar, Boss).Section);
    }

    [Fact]
    public void Gorm_falling_while_a_change_of_piece_is_planned_plans_no_outro_and_throws_nothing()
    {
        // Review of PR #1211: the level music wished at 100 begins on the bar at 120; an outro from 101 would land on
        // that very tick, in a piece without one. It is refused when planned - not thrown while the plan plays.
        var rule = BossPiece(0);
        rule.Steps(0, 99, Boss);
        rule.Step(100, MusicTrack.Catacombs);
        var change = Assert.Single(rule.Conductor.Plan);
        Assert.Equal(new MusicEntry(Bar, MusicChangeKind.Track, MusicTrack.Catacombs), change);

        rule.Step(101, MusicTrack.Catacombs, new GormDied(1));

        Assert.Equal(change, Assert.Single(rule.Conductor.Plan));
        Assert.False(rule.Conductor.TryPlanSection(BossSections.Outro, 101, out var tick));
        Assert.Equal(0, tick);
        Assert.Throws<ArgumentException>(() => rule.Conductor.PlanSection(BossSections.Outro, 101));
        Assert.Equal(MusicTrack.Catacombs, rule.Steps(102, 2 * Bar, MusicTrack.Catacombs).Track);
    }

    [Fact]
    public void The_threshold_while_a_change_of_piece_is_planned_plans_no_riser()
    {
        // The riser would begin in the level music, which has none: nothing is planned, nothing throws.
        var rule = BossPiece(0);
        rule.Steps(0, 99, Boss);
        var change = Assert.Single(rule.Step(100, MusicTrack.Catacombs).Plan);

        rule.Step(101, MusicTrack.Catacombs, new BossTensionReached(1));

        Assert.Equal(change, Assert.Single(rule.Conductor.Plan));
        Assert.Null(rule.Conductor.Rise(102));
    }

    // ---- every row of the table "Einträge streichen oder ändern" -------------------------------------------------

    [Theory]
    [InlineData("riser struck out, Gorm falls")]
    [InlineData("drop struck out, Gorm falls")]
    [InlineData("drop stays, Gorm falls")]
    [InlineData("fade-out struck out, fight anew")]
    [InlineData("fade-out stays, fight anew")]
    [InlineData("fade-in struck out, fight over")]
    [InlineData("fade-in stays, fight over")]
    [InlineData("change struck out, player turns back")]
    [InlineData("change stays, player turns back")]
    [InlineData("change to the boss struck out, player leaves")]
    [InlineData("change to the boss stays, player leaves")]
    [InlineData("free cross-fade: death, title, loading")]
    [InlineData("room change out of a piece without grid")]
    [InlineData("pause")]
    public void Every_row_of_the_table_keeps_the_lead_rule(string row)
    {
        // Music architecture, section 6: whatever the row, LeadRule checks after every step that nothing appeared
        // closer than V and nothing closer than V was struck out or moved; each row also checks its own outcome.
        var rule = row switch
        {
            "riser struck out, Gorm falls" => RiserStruckOut(),
            "drop struck out, Gorm falls" => GormFalls(Bar + RiserTicks - V, dropStays: false),
            "drop stays, Gorm falls" => GormFalls(Bar + RiserTicks - V + 1, dropStays: true),
            "fade-out struck out, fight anew" => FightAnew(offBy: V),
            "fade-out stays, fight anew" => FightAnew(offBy: V - 1),
            "fade-in struck out, fight over" => FightOver(offBy: V),
            "fade-in stays, fight over" => FightOver(offBy: V - 1),
            "change struck out, player turns back" => TurnBack(MusicTrack.Merchant, offBy: V),
            "change stays, player turns back" => TurnBack(MusicTrack.Merchant, offBy: V - 1),
            "change to the boss struck out, player leaves" => TurnBack(Boss, offBy: V),
            "change to the boss stays, player leaves" => TurnBack(Boss, offBy: V - 1),
            "free cross-fade: death, title, loading" => FreeCrossFade(),
            "room change out of a piece without grid" => OutOfTheMerchant(),
            "pause" => Pause(),
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "No such row."),
        };

        Assert.True(rule.Added > 0, $"{row}: nothing was planned - the row proved nothing.");
    }

    private static LeadRule RiserStruckOut()
    {
        var rule = BossPiece(0);
        rule.Steps(0, Bar - V, Boss);
        rule.Step(Bar - V + 1, Boss, new BossTensionReached(1));
        rule.Steps(Bar - V + 2, (2 * Bar) - V - 1, Boss);
        rule.Step((2 * Bar) - V, Boss, new GormDied(1));
        Assert.Null(rule.Conductor.PlannedAt(BossSections.Riser));
        Assert.Null(rule.Conductor.PlannedAt(BossSections.Drop));
        Assert.Equal(2, rule.Struck);
        return rule;
    }

    private static LeadRule GormFalls(long death, bool dropStays)
    {
        var rule = BossPiece(0);
        rule.Steps(0, Bar - V - 1, Boss);
        rule.Step(Bar - V, Boss, new BossTensionReached(1));
        rule.Steps(Bar - V + 1, death - 1, Boss);
        rule.Step(death, Boss, new GormDied(1));
        Assert.Equal(dropStays, rule.Conductor.PlannedAt(BossSections.Drop) is not null);
        Assert.NotNull(rule.Conductor.PlannedAt(BossSections.Outro));
        return rule;
    }

    // A fight ends at 0 (fade-out on the bar at least V ahead) and begins anew offBy ticks before that bar.
    private static LeadRule FightAnew(int offBy)
    {
        var rule = Catacombs();
        var fadeIn = rule.Step(0, MusicTrack.Catacombs, new CombatStarted()).Plan[0].Tick;
        rule.Steps(1, fadeIn, MusicTrack.Catacombs);
        var fadeOut = rule.Step(fadeIn + 1, MusicTrack.Catacombs, new CombatEnded()).Plan[0].Tick;
        rule.Steps(fadeIn + 2, fadeOut - offBy - 1, MusicTrack.Catacombs);
        rule.Step(fadeOut - offBy, MusicTrack.Catacombs, new CombatStarted());
        var struck = offBy >= V;
        Assert.Equal(struck ? 0 : 2, rule.Conductor.Plan.Count);
        Assert.Equal(1f, rule.Steps(fadeOut - offBy + 1, fadeOut + (2 * CatacombsBar), MusicTrack.Catacombs).CombatLayer);
        return rule;
    }

    // A fight begins at 0 (fade-in on the bar at least V ahead) and is over offBy ticks before that bar.
    private static LeadRule FightOver(int offBy)
    {
        var rule = Catacombs();
        var fadeIn = rule.Step(0, MusicTrack.Catacombs, new CombatStarted()).Plan[0].Tick;
        rule.Steps(1, fadeIn - offBy - 1, MusicTrack.Catacombs);
        rule.Step(fadeIn - offBy, MusicTrack.Catacombs, new CombatEnded());
        var struck = offBy >= V;
        Assert.Equal(struck ? 0 : 2, rule.Conductor.Plan.Count);
        Assert.Equal(0f, rule.Steps(fadeIn - offBy + 1, fadeIn + (2 * CatacombsBar), MusicTrack.Catacombs).CombatLayer);
        return rule;
    }

    // The level music changes to another piece; the player turns back offBy ticks before the change.
    private static LeadRule TurnBack(MusicTrack to, int offBy)
    {
        var rule = Catacombs();
        var change = rule.Step(0, to).Plan[0].Tick;
        rule.Steps(1, change - offBy - 1, to);
        rule.Step(change - offBy, MusicTrack.Catacombs);
        var struck = offBy >= V;
        Assert.Equal(struck ? 0 : 2, rule.Conductor.Plan.Count);
        Assert.Equal(MusicTrack.Catacombs, rule.Steps(change - offBy + 1, change + (3 * CatacombsBar), MusicTrack.Catacombs).Track);
        return rule;
    }

    // Death, the title, loading: the wish goes to the title or to no music; a free cross-fade that Game plays out.
    private static LeadRule FreeCrossFade()
    {
        var rule = BossPiece(0);
        rule.Steps(0, 49, Boss);
        rule.Step(50, Boss, new BossTensionReached(1));
        rule.Step(51, MusicTrack.None);
        Assert.Equal(MusicTrack.None, rule.Steps(52, 2 * Bar, MusicTrack.None).Track);
        return rule;
    }

    // From the merchant (no grid) back to the catacombs: V after the room change, on no grid.
    private static LeadRule OutOfTheMerchant()
    {
        var rule = new LeadRule(new MusicConductor(Music, MusicTrack.Merchant, 0, MusicPieces.InRun));
        rule.Steps(0, 99, MusicTrack.Merchant);
        rule.Step(100, MusicTrack.Catacombs);
        Assert.Equal(new MusicEntry(100 + V, MusicChangeKind.Track, MusicTrack.Catacombs), Assert.Single(rule.Conductor.Plan));
        return rule;
    }

    // The pause: the world's ticks stand still, so a step at the same tick again plans nothing.
    private static LeadRule Pause()
    {
        var rule = Catacombs();
        rule.Step(0, MusicTrack.Catacombs, new CombatStarted());
        var plan = rule.Conductor.Plan.ToList();
        Assert.Equal(plan, rule.Step(0, MusicTrack.Merchant, new CombatEnded()).Plan);
        return rule;
    }

    // ---- the combat layer across two pieces that both have one -------------------------------------------------

    [Fact]
    public void A_fight_that_runs_on_into_a_second_piece_with_a_layer_fades_it_in_as_that_piece_begins()
    {
        // Review of PR #1211: with both pieces layered, the new piece still begins without its layer.
        var rule = TwoLayeredPieces();
        var fadeIn = rule.Step(0, MusicTrack.Catacombs, new CombatStarted()).Plan[0].Tick;
        rule.Steps(1, fadeIn, MusicTrack.Catacombs);

        var change = rule.Step(fadeIn + 1, MusicTrack.Title).Plan[0];
        Assert.Equal(
            [change, new MusicEntry(change.Tick, MusicChangeKind.CombatLayerIn)],
            rule.Conductor.Plan);
        Assert.Equal(1f, rule.Steps(fadeIn + 2, change.Tick, MusicTrack.Title).CombatLayer);
    }

    [Fact]
    public void A_fight_anew_after_a_planned_fade_out_and_a_change_of_piece_fades_the_new_piece_in()
    {
        // The fade-out of the old piece lies before the change; the new fight belongs to the new piece. The fade-out
        // is not the counter-move to strike - the new piece gets its own fade-in when it begins.
        var rule = TwoLayeredPieces();
        var fadeIn = rule.Step(0, MusicTrack.Catacombs, new CombatStarted()).Plan[0].Tick;
        rule.Steps(1, fadeIn, MusicTrack.Catacombs);
        var fadeOut = rule.Step(fadeIn + 1, MusicTrack.Catacombs, new CombatEnded()).Plan[0];
        // The change is wished once the fade-out is closer than V: it lies on the bar after it, and the fade-out stays.
        var wish = fadeOut.Tick - V + 1;
        rule.Steps(fadeIn + 2, wish - 1, MusicTrack.Catacombs);
        var change = rule.Step(wish, MusicTrack.Title).Plan[^1];
        Assert.True(change.Tick > fadeOut.Tick, "The change must lie after the fade-out to prove anything.");

        rule.Step(wish + 1, MusicTrack.Title, new CombatStarted());

        Assert.Equal([fadeOut, change, new MusicEntry(change.Tick, MusicChangeKind.CombatLayerIn)], rule.Conductor.Plan);
        Assert.Equal(1f, rule.Steps(wish + 2, change.Tick, MusicTrack.Title).CombatLayer);
    }

    [Fact]
    public void A_fight_anew_with_the_fade_out_and_the_change_of_piece_on_one_bar_fades_the_new_piece_in()
    {
        // The change is wished onto the bar of the planned fade-out and replaces what lies there (an entry on the tick
        // of a change would never sound). The fight begins anew V before that bar: the new piece still gets its fade-in
        // on that very bar, not one bar later.
        var rule = TwoLayeredPieces();
        var fadeIn = rule.Step(0, MusicTrack.Catacombs, new CombatStarted()).Plan[0].Tick;
        rule.Steps(1, fadeIn, MusicTrack.Catacombs);
        var fadeOut = rule.Step(fadeIn + 1, MusicTrack.Catacombs, new CombatEnded()).Plan[0];
        var change = rule.Step(fadeIn + 2, MusicTrack.Title).Plan.Single(entry => entry.Kind == MusicChangeKind.Track);
        Assert.Equal(fadeOut.Tick, change.Tick);

        // The fight begins anew exactly V before the bar: the last tick the fade-in can still take that bar.
        var anew = change.Tick - V;
        rule.Steps(fadeIn + 3, anew - 1, MusicTrack.Title);
        rule.Step(anew, MusicTrack.Title, new CombatStarted());

        Assert.Contains(new MusicEntry(change.Tick, MusicChangeKind.CombatLayerIn), rule.Conductor.Plan);
        var begun = rule.Steps(anew + 1, change.Tick, MusicTrack.Title);
        Assert.Equal((MusicTrack.Title, 1f), (begun.Track, begun.CombatLayer));
    }

    [Fact]
    public void A_player_who_turns_back_within_the_lead_during_a_fight_keeps_the_layer_in_both_pieces()
    {
        // Review of PR #1211: the change stays (closer than V), the way back is a new change - and the fight runs on
        // through both, so each piece fades its layer in as it begins.
        var rule = TwoLayeredPieces();
        var fadeIn = rule.Step(0, MusicTrack.Catacombs, new CombatStarted()).Plan[0].Tick;
        rule.Steps(1, fadeIn, MusicTrack.Catacombs);
        var change = rule.Step(fadeIn + 1, MusicTrack.Title).Plan[0];
        rule.Steps(fadeIn + 2, change.Tick - V, MusicTrack.Title);

        rule.Step(change.Tick - V + 1, MusicTrack.Catacombs);

        var back = rule.Conductor.Plan[2];
        Assert.Equal(
            [
                change, new MusicEntry(change.Tick, MusicChangeKind.CombatLayerIn),
                new MusicEntry(back.Tick, MusicChangeKind.Track, MusicTrack.Catacombs), new MusicEntry(back.Tick, MusicChangeKind.CombatLayerIn),
            ],
            rule.Conductor.Plan);
        var away = rule.Steps(change.Tick - V + 2, change.Tick, MusicTrack.Catacombs);
        Assert.Equal((MusicTrack.Title, 1f), (away.Track, away.CombatLayer));
        var home = rule.Steps(change.Tick + 1, back.Tick, MusicTrack.Catacombs);
        Assert.Equal((MusicTrack.Catacombs, 1f), (home.Track, home.CombatLayer));
    }

    // ---- the world: the game waits for the music -----------------------------------------------------------------

    [Fact]
    public void In_the_world_Gorm_changes_phase_on_the_drop_16_seconds_after_the_riser_whatever_his_health()
    {
        var (world, gorm) = BossPieceIsPlaying();
        var hit = new List<GameEvent>();
        gorm.TakeDamage(gorm.Health - Threshold(gorm, Tough), hit);
        Assert.DoesNotContain(hit, e => e is GormRoared);

        // T is the next tick: the riser on the first bar of the boss piece at least V ahead, P right after it.
        world.Tick(PlayerInput.None);
        var t = world.Ticks;
        var clock = world.Music.Score.Clock;
        Assert.Contains(world.Events, e => e is BossTensionReached);
        var riser = world.Music.Score.Plan.Single(entry => entry.Section == BossSections.Riser).Tick;
        Assert.InRange(riser - t, V, V + Bar - 1);
        Assert.Equal(0, (riser - clock.Start) % Bar);
        Assert.Equal(riser + RiserTicks, world.Music.PhaseChangeTick);

        // Until P he fights in phase 1 and still takes damage - down to his last point of health, no phase 2.
        gorm.TakeDamage(gorm.Health - 1, []);
        Assert.Equal(1, gorm.Health);
        while (!gorm.IsInPhase2 && world.Ticks < t + (20 * Second))
        {
            Assert.NotEqual(GormState.Roaring, gorm.State);
            Assert.Equal(world.Ticks >= riser ? BossSections.Riser : BossSections.Phase1, world.Music.Score.Section);
            world.Tick(PlayerInput.None);
            Assert.Equal(gorm.IsInPhase2, world.Events.Any(e => e is GormRoared));
        }

        var p = world.Ticks;
        Assert.True(gorm.IsInPhase2);
        Assert.Equal(riser + RiserTicks, p);
        Assert.Equal(p, world.Music.PhaseChangeTick);
        Assert.Equal(BossSections.Drop, world.Music.Score.Section);
        Assert.Equal(GormState.Roaring, gorm.State);
        Assert.Null(gorm.Attack);
    }

    [Fact]
    public void In_the_world_the_tension_threshold_comes_from_the_balance_and_is_reported_once()
    {
        foreach (var share in new[] { Tough.Music.TensionHealth, 0.9f })
        {
            var balance = Tough with { Music = Tough.Music with { TensionHealth = share } };
            var (world, gorm) = BossPieceIsPlaying(balance);
            var threshold = (int)MathF.Floor(gorm.MaxHealth * share);

            gorm.TakeDamage(gorm.Health - threshold - 1, []);
            world.Tick(PlayerInput.None);
            Assert.DoesNotContain(world.Events, e => e is BossTensionReached);

            gorm.TakeDamage(1, []);
            world.Tick(PlayerInput.None);
            Assert.Contains(world.Events, e => e is BossTensionReached);
            var riser = world.Music.Score.Plan.Single(entry => entry.Section == BossSections.Riser).Tick;
            Assert.InRange(riser - world.Ticks, V, V + Bar - 1);
            Assert.Equal(0, (riser - world.Music.Score.Clock.Start) % Bar);

            Assert.False(RunUntil(world, PlayerInput.None, Second, w => w.Events.Any(e => e is BossTensionReached)), "Reported twice.");
            Assert.False(gorm.IsInPhase2);
        }
    }

    [Fact]
    public void In_the_world_the_standard_threshold_begins_the_riser_at_that_share_of_Gorms_health()
    {
        // The verdicts of the human (issues #1229 and #1251) move the threshold; the rule that the riser begins when Gorm
        // is down to the share from the balance does not. The number comes from Balance.Default, never a fixed one.
        var (world, gorm) = BossPieceIsPlaying(Tough);
        var threshold = (int)MathF.Floor(gorm.MaxHealth * Balance.Default.Music.TensionHealth);

        gorm.TakeDamage(gorm.Health - threshold - 1, []);
        world.Tick(PlayerInput.None);
        Assert.DoesNotContain(world.Events, e => e is BossTensionReached);
        Assert.DoesNotContain(world.Music.Score.Plan, entry => entry.Section == BossSections.Riser);

        gorm.TakeDamage(1, []);
        world.Tick(PlayerInput.None);
        Assert.Contains(world.Events, e => e is BossTensionReached);
        var riser = world.Music.Score.Plan.Single(entry => entry.Section == BossSections.Riser).Tick;
        Assert.Equal(riser + RiserTicks, world.Music.PhaseChangeTick);
        Assert.False(gorm.IsInPhase2);
    }

    [Fact]
    public void In_the_world_the_threshold_before_the_boss_piece_begins_waits_for_it_and_the_riser_takes_its_second_bar()
    {
        // The boss piece still waits for a bar of the level music: the riser waits too, so it never falls on the tick
        // the piece begins (the cross-fade would swallow it). The tick after the piece began reports the threshold.
        var world = GormHallWorld(balance: Tough);
        EnterGormHall(world);
        var gorm = world.Gorm!;
        Assert.Equal(Boss, Assert.Single(world.Music.Score.Plan, entry => entry.Kind == MusicChangeKind.Track).Track);

        gorm.TakeDamage(gorm.Health - Threshold(gorm, Tough), []);
        world.Tick(PlayerInput.None);
        Assert.DoesNotContain(world.Events, e => e is BossTensionReached);
        Assert.Null(world.Music.PhaseChangeTick);

        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, w => w.Events.Any(e => e is BossTensionReached)), "Never reported.");
        var begun = world.Music.Score.Clock.Start;
        Assert.Equal(Boss, world.Music.Score.Track);
        Assert.Equal(begun + 1, world.Ticks);
        Assert.Equal(begun + Bar, world.Music.Score.Plan.Single(entry => entry.Section == BossSections.Riser).Tick);
        Assert.Equal(begun + Bar + RiserTicks, world.Music.PhaseChangeTick);
    }

    [Fact]
    public void In_the_world_the_threshold_held_before_the_boss_piece_begins_is_reported_the_tick_after_it_began_whatever_the_tick_of_the_blow()
    {
        // Review of PR #1227: Gorm stays under the threshold for every tick the boss piece still waits; whichever tick the
        // blow fell on, the threshold is reported on the first tick the piece plays, never a tick later.
        foreach (var wait in new[] { 0, 1, 2, 3 })
        {
            var world = GormHallWorld(balance: Tough);
            EnterGormHall(world);
            var gorm = world.Gorm!;
            for (var tick = 0; tick < wait; tick++)
            {
                world.Tick(PlayerInput.None);
            }

            Assert.Equal(MusicTrack.Catacombs, world.Music.Score.Track);
            gorm.TakeDamage(gorm.Health - Threshold(gorm, Tough), []);

            Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, w => w.Events.Any(e => e is BossTensionReached)), "Never reported.");
            var begun = world.Music.Score.Clock.Start;
            Assert.Equal(begun + 1, world.Ticks);
            Assert.Equal(begun + Bar + RiserTicks, world.Music.PhaseChangeTick);
        }
    }

    [Fact]
    public void In_the_world_the_threshold_with_no_boss_piece_coming_changes_his_phase_after_a_riser_s_length_without_music()
    {
        // Provisional (issue #1226): Gorm hurt while his room is not sealed - no boss piece plays or comes, so there is
        // no riser to wait for; his phase 2 comes V ticks and the riser's length later all the same.
        var world = GormHallWorld(balance: Tough);
        var gorm = world.Gorm!;
        Assert.Empty(world.Music.Score.Plan);

        gorm.TakeDamage(gorm.Health - Threshold(gorm, Tough), []);
        world.Tick(PlayerInput.None);
        var t = world.Ticks;
        Assert.Equal(t + V + RiserTicks, world.Music.PhaseChangeTick);
        Assert.DoesNotContain(world.Music.Score.Plan, entry => entry.Kind == MusicChangeKind.Section);
        Assert.False(gorm.IsInPhase2);

        Assert.True(RunUntil(world, PlayerInput.None, 20 * Second, _ => gorm.IsInPhase2), "He never roared.");
        Assert.Equal(t + V + RiserTicks, world.Ticks);
        Assert.Single(world.Events.OfType<GormRoared>());
        Assert.Equal(MusicTrack.Catacombs, world.Music.Score.Track);
    }

    [Fact]
    public void In_the_world_Gorm_falling_before_the_boss_piece_begins_takes_the_music_back_without_a_throw()
    {
        // The boss piece waits for a bar of the level music; Gorm falls in that time. No outro to play: the level
        // music is wanted again, and nothing throws while the plan plays out.
        var world = GormHallWorld(balance: Tough);
        EnterGormHall(world);
        Assert.Equal(Boss, Assert.Single(world.Music.Score.Plan, entry => entry.Kind == MusicChangeKind.Track).Track);
        Assert.Equal(MusicTrack.Catacombs, world.Music.Score.Track);
        var gorm = world.Gorm!;

        gorm.TakeDamage(gorm.Health, []);
        Assert.True(RunUntil(world, PlayerInput.None, Second, w => w.Events.Any(e => e is BossFightEnded)), "The fight never ended.");
        for (var tick = 0; tick < 3 * MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        // The player stands in the hall: the music of the rooms there is the older boss piece (issue #1254), not the level's.
        Assert.Equal(MusicTrack.Antechamber, world.Music.Score.Track);
        Assert.Empty(world.Music.Score.Plan);
        Assert.Null(world.Music.PhaseChangeTick);
    }

    [Fact]
    public void In_the_world_Gorm_falling_after_the_fight_plays_the_outro_as_the_last_section()
    {
        // The outro has no next section (BossR43): the score stays in it and plans nothing more; the silence after
        // it is the end of its file, which Game plays out (music architecture, section 5).
        var (world, gorm) = BossPieceIsPlaying();
        gorm.TakeDamage(gorm.Health, []);
        world.Tick(PlayerInput.None);
        var outro = world.Music.Score.Plan.Single(entry => entry.Section == BossSections.Outro).Tick;
        Assert.InRange(outro - world.Ticks, V, V + Bar);

        Assert.True(RunUntil(world, PlayerInput.None, 2 * Bar, w => w.Music.Score.Section == BossSections.Outro));
        Assert.Equal(outro, world.Ticks);
        // The rule in the text of issue #1207 (section "Klarstellung der Leitung (2026-12-16): Stand nach dem Ausklang"):
        // the outro is not followed by a section of its piece and does not loop, the section never becomes null while
        // it plays. Since issue #1254 the older boss piece takes over on the tick the outro ends (the player is in the room).
        var outroTicks = MusicPieces.BossR43.Section(BossSections.Outro).Bars * Bar;
        Assert.False(RunUntil(world, PlayerInput.None, outroTicks - 1, w => w.Music.Score.Section != BossSections.Outro), "The outro gave way before its end.");
        Assert.True(RunUntil(world, PlayerInput.None, 1, w => w.Music.Score.Track == MusicTrack.Antechamber), "The older boss piece did not follow the outro.");
        Assert.Equal(outro + outroTicks, world.Ticks);
        Assert.Empty(world.Music.Score.Plan);
    }

    [Fact]
    public void In_the_world_one_blow_from_above_the_threshold_to_his_death_brings_no_riser_only_the_outro()
    {
        var (world, gorm) = BossPieceIsPlaying();
        Assert.True(gorm.Health > Threshold(gorm, Tough));

        gorm.TakeDamage(gorm.Health, []);
        world.Tick(PlayerInput.None);

        var outro = Assert.Single(world.Music.Score.Plan);
        Assert.Equal(BossSections.Outro, outro.Section);
        Assert.DoesNotContain(world.Events, e => e is BossTensionReached);
        Assert.False(RunUntil(world, PlayerInput.None, 20 * Second, w =>
            w.Music.Score.Section is BossSections.Riser or BossSections.Drop || w.Music.PhaseChangeTick is not null));
        Assert.False(gorm.IsInPhase2);
    }

    [Fact]
    public void A_world_that_stands_in_the_pause_holds_the_music_and_the_wait()
    {
        var (world, gorm) = BossPieceIsPlaying();
        gorm.TakeDamage(gorm.Health - Threshold(gorm, Tough), []);
        world.Tick(PlayerInput.None);
        var p = world.Music.PhaseChangeTick!.Value;
        for (var tick = 0; tick < 5 * Second; tick++)
        {
            world.Tick(PlayerInput.None with { Paused = true });
        }

        Assert.False(gorm.IsInPhase2);
        Assert.True(RunUntil(world, PlayerInput.None, 20 * Second, _ => gorm.IsInPhase2));
        Assert.Equal(p, world.Ticks);
    }

    [Fact]
    public void In_the_world_Gorm_roars_where_he_stands()
    {
        var (world, gorm) = BossPieceIsPlaying();
        gorm.TakeDamage(gorm.Health - Threshold(gorm, Tough), []);
        Assert.True(RunUntil(world, PlayerInput.None, 20 * Second, _ => gorm.IsInPhase2), "He never roared.");

        var roar = Assert.Single(world.Events.OfType<GormRoared>());
        Assert.NotEqual(Vector3.Zero, gorm.Position);
        Assert.Equal((Vector3?)gorm.Position, roar.Place);
    }

    [Fact]
    public void In_the_world_Gorm_hit_on_in_phase_2_never_roars_again()
    {
        var (world, gorm) = BossPieceIsPlaying();
        gorm.TakeDamage(gorm.Health - Threshold(gorm, Tough), []);
        Assert.True(RunUntil(world, PlayerInput.None, 20 * Second, _ => gorm.IsInPhase2), "He never roared.");
        Assert.Single(world.Events.OfType<GormRoared>());

        // A blow every tick for four seconds, each one through the world's own step. None gets through while he still
        // roars (issue #1584); every one after it does.
        for (var tick = 0; tick < 4 * Second; tick++)
        {
            var health = gorm.Health;
            var hit = new List<GameEvent>();
            var roaring = gorm.State == GormState.Roaring;
            gorm.TakeDamage(1, hit);
            Assert.Equal(roaring ? health : health - 1, gorm.Health);
            Assert.DoesNotContain(hit, e => e is GormRoared);

            world.Tick(PlayerInput.None);
            Assert.DoesNotContain(world.Events, e => e is GormRoared or BossTensionReached);
            Assert.True(gorm.IsInPhase2);
        }

        Assert.NotEqual(GormState.Roaring, gorm.State);
    }

    [Fact]
    public void A_section_planned_on_the_tick_of_a_layer_fade_keeps_the_fade()
    {
        // Only another section on its tick is replaced; a fade of the combat layer there stays and sounds.
        var layered = new LeadRule(new MusicConductor(Music, Boss, 0,
            MusicPieces.Build(MusicPieces.BossR43 with { HasCombatLayer = true })));
        var score = layered.Step(1, Boss, new CombatStarted(), new BossTensionReached(0));

        var fadeIn = Assert.Single(score.Plan, entry => entry.Kind == MusicChangeKind.CombatLayerIn).Tick;
        Assert.Equal(fadeIn, Assert.Single(score.Plan, entry => entry.Section == BossSections.Riser).Tick);
        var begun = layered.Steps(2, fadeIn, Boss);
        Assert.Equal((BossSections.Riser, 1f), (begun.Section, begun.CombatLayer));
    }

    // ---- Gorm alone --------------------------------------------------------------------------------------------

    [Fact]
    public void A_gorm_roars_only_when_told_and_never_when_dead()
    {
        var waiting = new Gorm(9, Vector3.Zero, new Random(9));
        var events = new List<GameEvent>();
        waiting.TakeDamage(waiting.MaxHealth - 1, events);
        Assert.Empty(events.OfType<GormRoared>());
        Assert.False(waiting.IsInPhase2);

        waiting.BeginPhase2(events);
        Assert.True(waiting.IsInPhase2);
        Assert.Equal(GormState.Roaring, waiting.State);
        Assert.Single(events.OfType<GormRoared>());

        waiting.BeginPhase2(events);
        Assert.Single(events.OfType<GormRoared>());
        Assert.Throws<ArgumentNullException>(() => waiting.BeginPhase2(null!));

        var falling = new Gorm(9, Vector3.Zero, new Random(9));
        falling.TakeDamage(falling.Health, events);
        falling.BeginPhase2(events);
        Assert.False(falling.IsInPhase2);
        Assert.Single(events.OfType<GormRoared>());
    }

    // ---- helpers -------------------------------------------------------------------------------------------------

    private static readonly int CatacombsBar = MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar;

    private static LeadRule BossPiece(long start) => new(new MusicConductor(Music, Boss, start, MusicPieces.InRun));

    private static LeadRule Catacombs() => new(new MusicConductor(Music, MusicTrack.Catacombs, 0, MusicPieces.InRun));

    // Its own table: the level music and a second piece on another grid, both with a combat layer.
    private static LeadRule TwoLayeredPieces() => new(new MusicConductor(Music, MusicTrack.Catacombs, 0, MusicPieces.Build(
        MusicPieces.For(MusicTrack.Catacombs)!,
        new MusicPiece { Track = MusicTrack.Title, File = "layered.ogg", Bpm = 120, Bars = 8, HasCombatLayer = true })));

    /// <summary>The health at which <paramref name="gorm"/> reaches the tension threshold of <paramref name="balance"/>.</summary>
    private static int Threshold(Gorm gorm, Balance balance) => (int)MathF.Floor(gorm.MaxHealth * balance.Music.TensionHealth);

    /// <summary>A Gorm hall with the player inside and the boss piece begun (it waits for a bar of the level music).</summary>
    private static (GameWorld World, Gorm Gorm) BossPieceIsPlaying(Balance? balance = null)
    {
        var world = GormHallWorld(balance: balance ?? Tough);
        EnterGormHall(world);
        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, w => w.Music.Score.Track == Boss), "The boss piece never began.");
        return (world, world.Gorm!);
    }
}
