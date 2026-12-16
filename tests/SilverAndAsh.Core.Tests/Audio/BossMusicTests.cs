using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// The tension threshold and Gorm's phase change on the beat (issue #1207, music architecture, sections 4 and 6): the
/// conductor plans tension, drop and outro from the events of the fight, every step under <see cref="LeadRule"/>; the
/// world lets Gorm begin his phase 2 on the tick of the drop. All values from <see cref="Balance.Default"/>.
/// </summary>
public class BossMusicTests
{
    private static readonly MusicBalance Music = Balance.Default.Music;
    private static readonly int V = Music.LeadTicks;
    private static readonly int Bar = MusicPieces.BossR43.TicksPerBar;
    private static readonly int Beat = MusicPieces.BossR43.TicksPerBeat;
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private const MusicTrack Boss = MusicTrack.BossFight;

    /// <summary>A player Gorm cannot kill and nothing else that drops: the fight lasts as long as the test says.</summary>
    private static readonly Balance Tough = Balance.Default with
    {
        Player = Balance.Default.Player with { MaxHealth = 1_000_000 },
    };

    // ---- tension and drop, planned from the events of the fight --------------------------------------------------

    [Fact]
    public void The_tension_begins_on_the_first_bar_at_least_V_after_the_threshold()
    {
        var rule = BossPiece(0);
        rule.Steps(0, Bar - V - 1, Boss);
        rule.Step(Bar - V, Boss, new BossTensionReached(1));
        Assert.Equal(new MusicEntry(Bar, MusicChangeKind.Section, Boss, BossSections.Tension), Assert.Single(rule.Conductor.Plan));

        // One tick later the bar is closer than V: the next one.
        var later = BossPiece(0);
        later.Steps(0, Bar - V, Boss);
        later.Step(Bar - V + 1, Boss, new BossTensionReached(1));
        Assert.Equal(2 * Bar, Assert.Single(later.Conductor.Plan).Tick);
    }

    [Fact]
    public void Half_his_health_before_the_tension_begins_strikes_it_out_if_the_drop_comes_first()
    {
        // P < B: the threshold one tick too late for the first bar (B = 2 bars), half his health on the bar after it
        // (P = the first beat from Bar + V). The tension never begins; the drop comes straight out of phase 1.
        var rule = BossPiece(0);
        rule.Steps(0, Bar - V, Boss);
        rule.Step(Bar - V + 1, Boss, new BossTensionReached(1));
        rule.Steps(Bar - V + 2, Bar - 1, Boss);
        rule.Step(Bar, Boss, new BossPhaseDue(1));

        var drop = Assert.Single(rule.Conductor.Plan);
        Assert.Equal(new MusicEntry(Bar + Beat, MusicChangeKind.Section, Boss, BossSections.Drop), drop);
        Assert.Equal(1, rule.Struck);
        Assert.Equal(BossSections.Phase1, rule.Steps(Bar + 1, Bar + Beat - 1, Boss).Section);
        Assert.Equal(BossSections.Drop, rule.Steps(Bar + Beat, 2 * Bar, Boss).Section);
    }

    [Fact]
    public void Half_his_health_after_the_tension_lets_it_run_from_B_to_P()
    {
        // P >= B: tension on the first bar, half his health 10 ticks before it - the drop on the first beat after.
        var rule = BossPiece(0);
        rule.Steps(0, 49, Boss);
        rule.Step(50, Boss, new BossTensionReached(1));
        rule.Steps(51, Bar - 11, Boss);
        rule.Step(Bar - 10, Boss, new BossPhaseDue(1));

        Assert.Equal(
            [
                new MusicEntry(Bar, MusicChangeKind.Section, Boss, BossSections.Tension),
                new MusicEntry(Bar + Beat, MusicChangeKind.Section, Boss, BossSections.Drop),
            ],
            rule.Conductor.Plan);
        Assert.Equal(BossSections.Tension, rule.Steps(Bar - 9, Bar + Beat - 1, Boss).Section);
        Assert.Equal(BossSections.Drop, rule.Step(Bar + Beat, Boss).Section);
        Assert.Equal(0, rule.Struck);
    }

    [Fact]
    public void Tension_and_drop_on_one_tick_leave_only_the_drop()
    {
        // Review of PR #1211: a drop planned onto the tick of the tension replaces it - both there, one would never sound.
        var apart = BossPiece(0);
        apart.Steps(0, 49, Boss);
        apart.Step(50, Boss, new BossTensionReached(1));
        apart.Steps(51, Bar - V - 1, Boss);
        apart.Step(Bar - V, Boss, new BossPhaseDue(1));
        Assert.Equal(new MusicEntry(Bar, MusicChangeKind.Section, Boss, BossSections.Drop), Assert.Single(apart.Conductor.Plan));

        // A blow over both thresholds in one tick: the same.
        var together = BossPiece(0);
        together.Steps(0, Bar - V - 1, Boss);
        together.Step(Bar - V, Boss, new BossTensionReached(1), new BossPhaseDue(1));
        Assert.Equal(new MusicEntry(Bar, MusicChangeKind.Section, Boss, BossSections.Drop), Assert.Single(together.Conductor.Plan));
        Assert.Equal(BossSections.Drop, together.Steps(Bar - V + 1, Bar, Boss).Section);
    }

    [Fact]
    public void The_threshold_after_the_drop_is_planned_changes_nothing()
    {
        var rule = BossPiece(0);
        rule.Steps(0, 49, Boss);
        rule.Step(50, Boss, new BossPhaseDue(1));
        var plan = rule.Conductor.Plan.ToList();

        rule.Step(51, Boss, new BossTensionReached(1));
        Assert.Equal(plan, rule.Conductor.Plan);
        rule.Steps(52, 3 * Beat, Boss);
        rule.Step((3 * Beat) + 1, Boss, new BossTensionReached(1));
        Assert.Empty(rule.Conductor.Plan);
    }

    [Fact]
    public void The_phase_change_waits_at_least_V_and_at_most_a_beat_more_on_a_beat()
    {
        // Every tick of a bar as T: P is a beat of the piece, V to V + a beat - 1 later (14 to 43 ticks at 120 BPM).
        var waits = new List<long>();
        for (var t = 1; t <= Bar; t++)
        {
            var rule = BossPiece(0);
            rule.Steps(0, t - 1, Boss);
            rule.Step(t, Boss, new BossPhaseDue(1));
            var p = rule.Conductor.PlannedAt(BossSections.Drop)!.Value;
            Assert.Equal(0, p % Beat);
            waits.Add(p - t);
        }

        Assert.Equal(V, waits.Min());
        Assert.Equal(V + Beat - 1, waits.Max());
    }

    [Fact]
    public void Half_his_health_exactly_on_a_beat_waits_for_the_next_one()
    {
        // V is shorter than a beat: from a beat the first beat at least V ahead is the next one.
        var rule = BossPiece(0);
        rule.Steps(0, (2 * Beat) - 1, Boss);
        rule.Step(2 * Beat, Boss, new BossPhaseDue(1));
        Assert.Equal(3 * Beat, rule.Conductor.PlannedAt(BossSections.Drop));

        // And V before a beat it lies on that very beat.
        var close = BossPiece(0);
        close.Steps(0, (3 * Beat) - V - 1, Boss);
        close.Step((3 * Beat) - V, Boss, new BossPhaseDue(1));
        Assert.Equal(3 * Beat, close.Conductor.PlannedAt(BossSections.Drop));
    }

    // ---- Gorm falls before P -------------------------------------------------------------------------------------

    [Fact]
    public void Gorm_falling_at_least_V_before_the_drop_strikes_it_and_the_outro_follows_V_after_his_fall()
    {
        // The piece starts at 23 (bars at 23 + 120 k); T 1000, P 1043, D 1020: P >= D + V, so the drop goes and the
        // outro lies on the first bar from 1034 - 1103.
        var rule = BossPiece(23);
        rule.Steps(23, 999, Boss);
        rule.Step(1000, Boss, new BossPhaseDue(1));
        Assert.Equal(1043, rule.Conductor.PlannedAt(BossSections.Drop));
        rule.Steps(1001, 1019, Boss);

        rule.Step(1020, Boss, new GormDied(1));

        Assert.Equal(new MusicEntry(1103, MusicChangeKind.Section, Boss, BossSections.Outro), Assert.Single(rule.Conductor.Plan));
        Assert.Equal(BossSections.Phase1, rule.Steps(1021, 1102, Boss).Section);
        Assert.Equal(BossSections.Outro, rule.Step(1103, Boss).Section);
    }

    [Fact]
    public void Gorm_falling_closer_than_V_before_the_drop_keeps_it_and_the_outro_follows_on_its_grid()
    {
        // Music architecture, section 4: T 1000, P 1043, D 1040 - the drop stays, the outro on 1163.
        var rule = BossPiece(23);
        rule.Steps(23, 999, Boss);
        rule.Step(1000, Boss, new BossPhaseDue(1));
        rule.Steps(1001, 1039, Boss);

        rule.Step(1040, Boss, new GormDied(1));

        Assert.Equal(
            [
                new MusicEntry(1043, MusicChangeKind.Section, Boss, BossSections.Drop),
                new MusicEntry(1163, MusicChangeKind.Section, Boss, BossSections.Outro),
            ],
            rule.Conductor.Plan);
        Assert.Equal(BossSections.Drop, rule.Steps(1041, 1162, Boss).Section);
        Assert.Equal(BossSections.Outro, rule.Step(1163, Boss).Section);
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

    // ---- every row of the table "Einträge streichen oder ändern" -------------------------------------------------

    [Theory]
    [InlineData("tension struck out by the drop")]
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
            "tension struck out by the drop" => TensionStruckOutByTheDrop(),
            "drop struck out, Gorm falls" => GormFalls(1020, dropStays: false),
            "drop stays, Gorm falls" => GormFalls(1040, dropStays: true),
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

    private static LeadRule TensionStruckOutByTheDrop()
    {
        var rule = BossPiece(0);
        rule.Steps(0, Bar - V, Boss);
        rule.Step(Bar - V + 1, Boss, new BossTensionReached(1));
        rule.Steps(Bar - V + 2, Bar - 1, Boss);
        rule.Step(Bar, Boss, new BossPhaseDue(1));
        Assert.Null(rule.Conductor.PlannedAt(BossSections.Tension));
        Assert.Equal(1, rule.Struck);
        return rule;
    }

    private static LeadRule GormFalls(long death, bool dropStays)
    {
        var rule = BossPiece(23);
        rule.Steps(23, 999, Boss);
        rule.Step(1000, Boss, new BossPhaseDue(1));
        rule.Steps(1001, death - 1, Boss);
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
        rule.Step(50, Boss, new BossPhaseDue(1));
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

    // ---- the world: Gorm waits for the beat ----------------------------------------------------------------------

    [Fact]
    public void In_the_world_Gorm_changes_phase_on_the_drop_V_and_at_most_a_beat_after_half_his_health()
    {
        var (world, gorm) = BossPieceIsPlaying();
        var hit = new List<GameEvent>();
        gorm.TakeDamage(gorm.Health - (int)MathF.Floor(gorm.MaxHealth * Tough.Gorm.Phase2Health), hit);
        Assert.DoesNotContain(hit, e => e is GormRoared);
        Assert.False(gorm.IsInPhase2);
        Assert.True(gorm.IsPhase2Due);

        // T is the next tick; until P he stays in phase 1 and still takes damage.
        world.Tick(PlayerInput.None);
        var t = world.Ticks;
        var clock = world.Music.Score.Clock;
        Assert.Contains(world.Events, e => e is BossPhaseDue);
        var health = gorm.Health;
        gorm.TakeDamage(1, []);
        Assert.Equal(health - 1, gorm.Health);
        while (!gorm.IsInPhase2 && world.Ticks < t + Second)
        {
            Assert.NotEqual(GormState.Roaring, gorm.State);
            world.Tick(PlayerInput.None);
            Assert.Equal(gorm.IsInPhase2, world.Events.Any(e => e is GormRoared));
        }

        var p = world.Ticks;
        Assert.True(gorm.IsInPhase2);
        Assert.InRange(p - t, V, V + Beat - 1);
        Assert.Equal(0, (p - clock.Start) % Beat);
        Assert.Equal(p, world.Music.PhaseChangeTick);
        Assert.Equal(BossSections.Drop, world.Music.Score.Section);
        Assert.Equal(p, world.Music.Score.Clock.Start);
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
            var tension = world.Music.Score.Plan.Single(entry => entry.Section == BossSections.Tension).Tick;
            Assert.InRange(tension - world.Ticks, V, V + Bar - 1);
            Assert.Equal(0, (tension - world.Music.Score.Clock.Start) % Bar);

            Assert.False(RunUntil(world, PlayerInput.None, Second, w => w.Events.Any(e => e is BossTensionReached)), "Reported twice.");
            Assert.False(gorm.IsInPhase2);
        }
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

        Assert.Equal(MusicTrack.Catacombs, world.Music.Score.Track);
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
        // after the outro the section stays Outro with an empty plan, it never becomes null.
        Assert.False(RunUntil(world, PlayerInput.None, 3 * Bar, w => w.Music.Score.Section != BossSections.Outro), "The outro gave way to another section.");
        Assert.Empty(world.Music.Score.Plan);
        Assert.Equal(Boss, world.Music.Score.Track);
    }

    [Fact]
    public void A_world_that_stands_in_the_pause_holds_the_music_and_the_wait()
    {
        var (world, gorm) = BossPieceIsPlaying();
        gorm.TakeDamage(gorm.Health - (int)MathF.Floor(gorm.MaxHealth * Tough.Gorm.Phase2Health), []);
        world.Tick(PlayerInput.None);
        var p = world.Music.PhaseChangeTick!.Value;
        for (var tick = 0; tick < 5 * Second; tick++)
        {
            world.Tick(PlayerInput.None with { Paused = true });
        }

        Assert.False(gorm.IsInPhase2);
        Assert.True(RunUntil(world, PlayerInput.None, Second, _ => gorm.IsInPhase2));
        Assert.Equal(p, world.Ticks);
    }

    [Fact]
    public void In_the_world_Gorm_roars_where_he_stands()
    {
        var (world, gorm) = BossPieceIsPlaying();
        gorm.TakeDamage(gorm.Health - (int)MathF.Floor(gorm.MaxHealth * Tough.Gorm.Phase2Health), []);
        Assert.True(RunUntil(world, PlayerInput.None, Second, _ => gorm.IsInPhase2), "He never roared.");

        var roar = Assert.Single(world.Events.OfType<GormRoared>());
        Assert.NotEqual(Vector3.Zero, gorm.Position);
        Assert.Equal((Vector3?)gorm.Position, roar.Place);
    }

    [Fact]
    public void In_the_world_Gorm_hit_on_in_phase_2_never_roars_again_and_is_never_due_again()
    {
        var (world, gorm) = BossPieceIsPlaying();
        gorm.TakeDamage(gorm.Health - (int)MathF.Floor(gorm.MaxHealth * Tough.Gorm.Phase2Health), []);
        Assert.True(RunUntil(world, PlayerInput.None, Second, _ => gorm.IsInPhase2), "He never roared.");
        Assert.Single(world.Events.OfType<GormRoared>());

        // A blow every tick for two seconds, each one through the world's own step.
        for (var tick = 0; tick < 2 * Second; tick++)
        {
            var health = gorm.Health;
            var hit = new List<GameEvent>();
            gorm.TakeDamage(1, hit);
            Assert.Equal(health - 1, gorm.Health);
            Assert.DoesNotContain(hit, e => e is GormRoared);
            Assert.False(gorm.IsPhase2Due);

            world.Tick(PlayerInput.None);
            Assert.DoesNotContain(world.Events, e => e is GormRoared or BossPhaseDue);
            Assert.False(gorm.IsPhase2Due);
            Assert.True(gorm.IsInPhase2);
        }
    }

    [Fact]
    public void In_the_world_half_his_health_before_the_boss_piece_begins_changes_his_phase_V_later()
    {
        // The boss piece still waits for a bar of the level music, more than V away: no piece can take the drop then,
        // so P is simply V ticks after T.
        var world = GormHallWorld(balance: Tough);
        EnterGormHall(world);
        var gorm = world.Gorm!;
        var change = Assert.Single(world.Music.Score.Plan, entry => entry.Kind == MusicChangeKind.Track).Tick;
        Assert.True(change > world.Ticks + 1 + V, "The boss piece begins too soon for this case.");

        gorm.TakeDamage(gorm.Health - (int)MathF.Floor(gorm.MaxHealth * Tough.Gorm.Phase2Health), []);
        world.Tick(PlayerInput.None);
        var t = world.Ticks;
        Assert.Contains(world.Events, e => e is BossPhaseDue);
        Assert.Null(world.Music.Score.Plan.FirstOrDefault(entry => entry.Section == BossSections.Drop));
        Assert.Equal(t + V, world.Music.PhaseChangeTick);
        Assert.False(gorm.IsInPhase2);

        Assert.True(RunUntil(world, PlayerInput.None, Second, _ => gorm.IsInPhase2), "He never roared.");
        Assert.Equal(t + V, world.Ticks);
        Assert.Single(world.Events.OfType<GormRoared>());
    }

    [Fact]
    public void A_section_planned_on_the_tick_of_a_layer_fade_keeps_the_fade()
    {
        // Only another section on its tick is replaced; a fade of the combat layer there stays and sounds.
        var layered = new LeadRule(new MusicConductor(Music, Boss, 0,
            MusicPieces.Build(MusicPieces.BossR43 with { HasCombatLayer = true })));
        var score = layered.Step(1, Boss, new CombatStarted(), new BossTensionReached(0));

        var fadeIn = Assert.Single(score.Plan, entry => entry.Kind == MusicChangeKind.CombatLayerIn).Tick;
        Assert.Equal(fadeIn, Assert.Single(score.Plan, entry => entry.Section == BossSections.Tension).Tick);
        var begun = layered.Steps(2, fadeIn, Boss);
        Assert.Equal((BossSections.Tension, 1f), (begun.Section, begun.CombatLayer));
    }

    // ---- Gorm alone --------------------------------------------------------------------------------------------

    [Fact]
    public void A_gorm_who_waits_for_the_beat_roars_only_when_told_and_never_when_dead()
    {
        var values = Balance.Default.Gorm;
        var waiting = new Gorm(9, Vector3.Zero, new Random(9)) { WaitsForTheBeat = true };
        var events = new List<GameEvent>();
        waiting.TakeDamage(waiting.MaxHealth - (int)MathF.Floor(waiting.MaxHealth * values.Phase2Health), events);
        Assert.Empty(events.OfType<GormRoared>());
        Assert.True(waiting.IsPhase2Due);
        Assert.False(waiting.IsInPhase2);

        // Due once: more blows below half change nothing until the beat.
        waiting.TakeDamage(1, events);
        Assert.Empty(events.OfType<GormRoared>());

        waiting.BeginPhase2(events);
        Assert.True(waiting.IsInPhase2);
        Assert.False(waiting.IsPhase2Due);
        Assert.Equal(GormState.Roaring, waiting.State);
        Assert.Single(events.OfType<GormRoared>());

        waiting.BeginPhase2(events);
        Assert.Single(events.OfType<GormRoared>());
        Assert.Throws<ArgumentNullException>(() => waiting.BeginPhase2(null!));

        var falling = new Gorm(9, Vector3.Zero, new Random(9)) { WaitsForTheBeat = true };
        falling.TakeDamage(falling.MaxHealth - (int)MathF.Floor(falling.MaxHealth * values.Phase2Health), events);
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

    /// <summary>A Gorm hall with the player inside and the boss piece begun (it waits for a bar of the level music).</summary>
    private static (GameWorld World, Gorm Gorm) BossPieceIsPlaying(Balance? balance = null)
    {
        var world = GormHallWorld(balance: balance ?? Tough);
        EnterGormHall(world);
        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, w => w.Music.Score.Track == Boss), "The boss piece never began.");
        return (world, world.Gorm!);
    }
}
