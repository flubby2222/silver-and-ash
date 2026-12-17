using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// The music clock, the music wish with layers and plan and the lead rule (issue #1204, music architecture, sections 1,
/// 2, 3 and 6). Every test steps the conductor tick by tick, the way the game reads it after every world tick.
/// </summary>
public class MusicPlanTests
{
    private static readonly MusicBalance Music = Balance.Default.Music;
    private static readonly int V = Music.LeadTicks;
    private static readonly int CatacombsBar = MusicPieces.For(MusicTrack.Catacombs)!.TicksPerBar;
    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };
    private static readonly PlayerInput Forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };
    private static readonly PlayerInput Pause = PlayerInput.None with { Paused = true };

    // A loop the drop can leave on any beat (issue #1207). The game's boss piece has none since issue #1226 (it waits
    // for the riser); the conductor still knows how, so the tests keep it.
    private const string Tension = "tension";

    // The boss piece as it was cut before issue #1226 - a tension loop, a drop on the beat that counts the grid anew -
    // to test the conductor's sections off the bar grid; the game's own piece is tested in BossMusicTests.
    private static readonly MusicPiece BeatBoss = MusicPieces.BossR43 with
    {
        Bars = 37,
        ReactsToBeat = true,
        Sections =
        [
            new(BossSections.Phase1, 1, 8, BossSections.Phase1),
            new(BossSections.Drop, 17, 8, BossSections.Phase2, SectionEntrance.Beat, CountsAnew: true),
            new(BossSections.Phase2, 25, 8, BossSections.Phase2),
            new(BossSections.Outro, 33, 2, null),
            new(Tension, 36, 2, Tension),
        ],
    };

    private static readonly System.Collections.Frozen.FrozenDictionary<MusicTrack, MusicPiece> WithBossR43 = MusicPieces.Build(
        MusicPieces.For(MusicTrack.Catacombs)!, MusicPieces.For(MusicTrack.Merchant)!, BeatBoss);

    // ---- the lead rule ---------------------------------------------------------------------------------------------

    [Fact]
    public void A_fight_fades_the_combat_layer_in_at_the_first_bar_boundary_at_least_V_ticks_ahead()
    {
        // Triggered exactly V before a boundary, the change lies on it; one tick later, on the next one.
        Assert.Equal(CatacombsBar, LayerInAfterFightAt(CatacombsBar - V));
        Assert.Equal(2 * CatacombsBar, LayerInAfterFightAt(CatacombsBar - V + 1));
    }

    [Fact]
    public void The_layer_is_loud_from_the_tick_of_its_entry_on_and_not_before()
    {
        var conductor = new MusicConductor(Music, MusicTrack.Catacombs, 0);
        var scores = new List<MusicScore>();
        for (var tick = 0L; tick <= 2 * CatacombsBar; tick++)
        {
            scores.Add(conductor.Step(tick, MusicTrack.Catacombs, false, tick == 100 ? [new CombatStarted()] : []));
        }

        Assert.All(scores[..CatacombsBar], score => Assert.Equal(0f, score.CombatLayer));
        Assert.All(scores[CatacombsBar..], score => Assert.Equal(1f, score.CombatLayer));
        Assert.Equal(new MusicEntry(CatacombsBar, MusicChangeKind.CombatLayerIn), scores[CatacombsBar].LayerChange);
        Assert.Empty(scores[CatacombsBar].Plan);
    }

    [Fact]
    public void A_fight_that_ends_while_its_fade_in_is_at_least_V_ahead_strikes_the_fade_in_out()
    {
        var conductor = new MusicConductor(Music, MusicTrack.Catacombs, 0);
        Steps(conductor, 0, 9, MusicTrack.Catacombs);
        conductor.Step(10, MusicTrack.Catacombs, false, [new CombatStarted()]);

        var score = conductor.Step(CatacombsBar - V, MusicTrack.Catacombs, false, [new CombatEnded()]);

        Assert.Empty(score.Plan);
        Assert.Equal(0f, Steps(conductor, CatacombsBar - V + 1, 2 * CatacombsBar, MusicTrack.Catacombs).CombatLayer);
    }

    [Fact]
    public void A_fight_that_ends_closer_than_V_to_its_fade_in_keeps_it_and_plans_the_fade_out_with_its_own_lead()
    {
        var conductor = new MusicConductor(Music, MusicTrack.Catacombs, 0);
        conductor.Step(10, MusicTrack.Catacombs, false, [new CombatStarted()]);

        var score = conductor.Step(CatacombsBar - V + 1, MusicTrack.Catacombs, false, [new CombatEnded()]);

        Assert.Equal(
            [new MusicEntry(CatacombsBar, MusicChangeKind.CombatLayerIn), new MusicEntry(2 * CatacombsBar, MusicChangeKind.CombatLayerOut)],
            score.Plan);
    }

    [Fact]
    public void A_new_fight_strikes_out_a_fade_out_at_least_V_ahead_and_the_layer_stays_loud()
    {
        var conductor = new MusicConductor(Music, MusicTrack.Catacombs, 0);
        conductor.Step(10, MusicTrack.Catacombs, false, [new CombatStarted()]);
        Steps(conductor, 11, CatacombsBar + 10, MusicTrack.Catacombs);
        conductor.Step(CatacombsBar + 11, MusicTrack.Catacombs, false, [new CombatEnded()]);

        var score = conductor.Step(2 * CatacombsBar - V, MusicTrack.Catacombs, false, [new CombatStarted()]);

        Assert.Empty(score.Plan);
        Assert.Equal(1f, Steps(conductor, 2 * CatacombsBar - V + 1, 3 * CatacombsBar, MusicTrack.Catacombs).CombatLayer);
    }

    [Fact]
    public void No_plan_entry_lies_closer_than_V_to_its_trigger_and_none_closer_than_V_is_struck_out()
    {
        // A seeded storm of fights, ends and room changes, tick by tick: every entry that appears lies at least V ahead,
        // and every entry that vanishes before its tick lay at least V ahead of the tick it vanished in.
        var random = new Random(1204);
        var conductor = new MusicConductor(Music, MusicTrack.Catacombs, 0);
        var plan = conductor.Plan.ToList();
        var wanted = MusicTrack.Catacombs;
        var (added, struck) = (0, 0);
        for (var tick = 0L; tick < 20_000; tick++)
        {
            GameEvent[] events = random.Next(40) switch
            {
                0 => [new CombatStarted()],
                1 => [new CombatEnded()],
                _ => [],
            };
            if (random.Next(300) == 0)
            {
                wanted = wanted == MusicTrack.Catacombs ? MusicTrack.Merchant : MusicTrack.Catacombs;
            }

            var after = conductor.Step(tick, wanted, false, events).Plan;

            foreach (var entry in after.Except(plan))
            {
                Assert.True(entry.Tick >= tick + V, $"{entry} planned at tick {tick}, closer than V.");
                added++;
            }

            foreach (var entry in plan.Except(after).Where(entry => entry.Tick > tick))
            {
                Assert.True(entry.Tick >= tick + V, $"{entry} struck out at tick {tick}, closer than V.");
                struck++;
            }

            plan = [.. after];
        }

        Assert.True(added > 100 && struck > 10, $"Too few changes to prove anything: {added} planned, {struck} struck out.");
    }

    // ---- pieces on and off the grid --------------------------------------------------------------------------------

    [Fact]
    public void Catacombs_to_merchant_lies_on_a_bar_boundary_of_the_catacombs()
    {
        var conductor = new MusicConductor(Music, MusicTrack.Catacombs, 0);
        Steps(conductor, 0, 99, MusicTrack.Catacombs);

        var score = conductor.Step(100, MusicTrack.Merchant, false, []);

        Assert.Equal([new MusicEntry(CatacombsBar, MusicChangeKind.Track, MusicTrack.Merchant)], score.Plan);
        Assert.Equal(MusicTrack.Catacombs, Steps(conductor, 101, CatacombsBar - 1, MusicTrack.Merchant).Track);
        Assert.Equal(MusicTrack.Merchant, conductor.Step(CatacombsBar, MusicTrack.Merchant, false, []).Track);
    }

    [Fact]
    public void A_player_who_turns_back_at_least_V_before_the_change_strikes_it_out()
    {
        var conductor = new MusicConductor(Music, MusicTrack.Catacombs, 0);
        conductor.Step(100, MusicTrack.Merchant, false, []);

        var score = conductor.Step(CatacombsBar - V, MusicTrack.Catacombs, false, []);

        Assert.Empty(score.Plan);
        Assert.Equal(MusicTrack.Catacombs, Steps(conductor, CatacombsBar - V + 1, 2 * CatacombsBar, MusicTrack.Catacombs).Track);
    }

    [Fact]
    public void A_player_who_turns_back_closer_than_V_gets_the_change_and_a_way_back_V_later_off_the_grid()
    {
        var conductor = new MusicConductor(Music, MusicTrack.Catacombs, 0);
        conductor.Step(100, MusicTrack.Merchant, false, []);

        var turn = CatacombsBar - V + 1;
        var score = conductor.Step(turn, MusicTrack.Catacombs, false, []);

        // The merchant has no grid: the way back begins V after the turn, not on a bar boundary.
        Assert.Equal(
            [new MusicEntry(CatacombsBar, MusicChangeKind.Track, MusicTrack.Merchant), new MusicEntry(turn + V, MusicChangeKind.Track, MusicTrack.Catacombs)],
            score.Plan);
        var back = Steps(conductor, turn + 1, turn + V, MusicTrack.Catacombs);
        Assert.Equal(MusicTrack.Catacombs, back.Track);
        Assert.Equal(new MusicClock(turn + V, CatacombsBar, MusicPiece.TicksPerMinute / 60), back.Clock);
    }

    [Fact]
    public void A_fight_in_a_piece_without_combat_layer_plans_nothing()
    {
        var conductor = new MusicConductor(Music, MusicTrack.Merchant, 0);

        var score = conductor.Step(5, MusicTrack.Merchant, false, [new CombatStarted()]);

        Assert.Empty(score.Plan);
    }

    [Fact]
    public void A_fight_that_begins_while_the_merchant_is_planned_gives_the_merchant_no_combat_layer()
    {
        // Review of PR #1211, case a: merchant wished at 100 (planned for 240), fight from 150 on.
        var conductor = new MusicConductor(Music, MusicTrack.Catacombs, 0);
        var scores = new List<MusicScore>();
        for (var tick = 0L; tick <= 3 * CatacombsBar; tick++)
        {
            scores.Add(conductor.Step(tick, tick >= 100 ? MusicTrack.Merchant : MusicTrack.Catacombs, false, tick == 150 ? [new CombatStarted()] : []));
        }

        Assert.All(scores[CatacombsBar..], score => Assert.Equal(MusicTrack.Merchant, score.Track));
        Assert.All(scores, score => Assert.Equal(0f, score.CombatLayer));
        Assert.Equal([new MusicEntry(CatacombsBar, MusicChangeKind.Track, MusicTrack.Merchant)], scores[150].Plan);
    }

    [Fact]
    public void A_fight_that_runs_on_from_the_merchant_into_the_catacombs_fades_the_layer_in_as_they_begin()
    {
        // Review of PR #1211, case b: the fight begins at the merchant (no layer), the player goes back at 20.
        var conductor = new MusicConductor(Music, MusicTrack.Merchant, 0);
        var scores = new List<MusicScore>();
        for (var tick = 0L; tick <= 600; tick++)
        {
            scores.Add(conductor.Step(tick, tick >= 20 ? MusicTrack.Catacombs : MusicTrack.Merchant, false, tick == 10 ? [new CombatStarted()] : []));
        }

        var back = 20 + V;
        Assert.All(scores[..(int)back], score => Assert.Equal(0f, score.CombatLayer));
        Assert.Equal(MusicTrack.Catacombs, scores[(int)back].Track);
        Assert.Equal(1f, scores[(int)back].CombatLayer);
        Assert.Equal(new MusicEntry(back, MusicChangeKind.CombatLayerIn), scores[(int)back].LayerChange);
        Assert.Equal(1f, scores[600].CombatLayer);
    }

    [Fact]
    public void A_second_change_of_piece_onto_the_same_tick_replaces_the_first()
    {
        // Review of PR #1211: merchant wished at 100 (for 240), boss fight at 110 - the merchant would never sound.
        var conductor = new MusicConductor(Music, MusicTrack.Catacombs, 0);
        Steps(conductor, 0, 109, MusicTrack.Merchant);

        var score = conductor.Step(110, MusicTrack.BossFight, false, []);

        Assert.Equal([new MusicEntry(CatacombsBar, MusicChangeKind.Track, MusicTrack.BossFight)], score.Plan);
    }

    // ---- sections (the boss piece) ---------------------------------------------------------------------------------

    [Fact]
    public void The_drop_begins_on_the_first_beat_out_of_the_phase_1_loop()
    {
        // Review of PR #1211: from phase 1 at 50 the drop lies on 90 (first beat from 64), not on the bar at 120.
        var conductor = new MusicConductor(Music, MusicTrack.BossFight, 0, WithBossR43);
        Steps(conductor, 0, 50, MusicTrack.BossFight);

        Assert.Equal(90, conductor.PlanSection(BossSections.Drop, 50));
        Assert.Equal(BossSections.Drop, Steps(conductor, 51, 90, MusicTrack.BossFight).Section);
    }

    [Fact]
    public void The_outro_out_of_the_tension_loop_begins_on_a_bar_not_on_a_beat()
    {
        // Review of PR #1211: tension from 0, outro wished at 130 - on the bar at 240, not on the beat at 150.
        var bar = MusicPieces.BossR43.TicksPerBar;
        var conductor = new MusicConductor(Music, MusicTrack.BossFight, -bar, WithBossR43);
        Assert.Equal(0, conductor.PlanSection(Tension, -bar));
        Steps(conductor, -bar, 130, MusicTrack.BossFight);

        Assert.Equal(2 * bar, conductor.PlanSection(BossSections.Outro, 130));
        Assert.Equal(Tension, Steps(conductor, 131, (2 * bar) - 1, MusicTrack.BossFight).Section);
        Assert.Equal(BossSections.Outro, conductor.Step(2 * bar, MusicTrack.BossFight, false, []).Section);
    }

    [Fact]
    public void Gorm_falling_just_before_the_drop_keeps_the_drop_and_the_outro_counts_on_its_grid()
    {
        // Music architecture, section 4: T 1000, P 1043, D 1040 - the drop stays (P < D + V), the outro lies on the first
        // bar from D + V counted from the drop: 1043 + 120 = 1163. The piece starts at 23, so 1043 is a beat of it.
        var conductor = new MusicConductor(Music, MusicTrack.BossFight, 23, WithBossR43);
        Steps(conductor, 23, 1000, MusicTrack.BossFight);
        Assert.Equal(1043, conductor.PlanSection(BossSections.Drop, 1000));
        Steps(conductor, 1001, 1040, MusicTrack.BossFight);

        Assert.False(conductor.CancelSection(BossSections.Drop, 1040));
        Assert.Equal(1163, conductor.PlanSection(BossSections.Outro, 1040));

        Assert.Equal(BossSections.Drop, Steps(conductor, 1041, 1162, MusicTrack.BossFight).Section);
        Assert.Equal(BossSections.Outro, conductor.Step(1163, MusicTrack.BossFight, false, []).Section);
    }

    [Fact]
    public void Tension_begins_on_a_bar_the_drop_on_the_first_beat_and_the_grid_counts_anew_from_the_drop()
    {
        var boss = BeatBoss;
        var bar = boss.TicksPerBar;
        var beat = boss.TicksPerBeat;
        var conductor = new MusicConductor(Music, MusicTrack.BossFight, 0, WithBossR43);
        Steps(conductor, 0, 49, MusicTrack.BossFight);

        Assert.Equal(bar, conductor.PlanSection(Tension, 50));
        Steps(conductor, 51, bar, MusicTrack.BossFight);

        var drop = conductor.PlanSection(BossSections.Drop, bar + 40);
        Assert.Equal(bar + (2 * beat), drop);    // 40 + V = 54 ticks: the first beat after is the third, at 60

        var score = Steps(conductor, bar + 41, drop, MusicTrack.BossFight);
        Assert.Equal(BossSections.Drop, score.Section);
        Assert.Equal(new MusicClock(drop, bar, beat), score.Clock);

        // Phase 2 is the next section without an entry: a change from there lies on a bar of the new grid.
        Steps(conductor, drop + 1, drop + (8 * bar) + 10, MusicTrack.BossFight);
        Assert.Equal(drop + (9 * bar), conductor.PlanSection(BossSections.Outro, drop + (8 * bar) + 10));
    }

    [Fact]
    public void A_drop_at_least_V_ahead_can_be_struck_out_a_closer_one_stays()
    {
        var conductor = new MusicConductor(Music, MusicTrack.BossFight, 0, WithBossR43);
        conductor.PlanSection(Tension, 0);
        Steps(conductor, 1, MusicPieces.BossR43.TicksPerBar, MusicTrack.BossFight);
        var drop = conductor.PlanSection(BossSections.Drop, MusicPieces.BossR43.TicksPerBar);

        Assert.False(conductor.CancelSection(BossSections.Drop, drop - V + 1));
        Assert.True(conductor.CancelSection(BossSections.Drop, drop - V));
        Assert.Empty(conductor.Plan);
        Assert.False(conductor.CancelSection(BossSections.Drop, drop - V));
    }

    [Fact]
    public void A_section_the_piece_does_not_have_is_refused()
    {
        var conductor = new MusicConductor(Music, MusicTrack.Catacombs, 0);

        Assert.Throws<ArgumentException>(() => conductor.PlanSection(BossSections.Drop, 0));
        Assert.Throws<ArgumentException>(() => new MusicConductor(Music, MusicTrack.None, 0).PlanSection(BossSections.Drop, 0));
    }

    [Fact]
    public void A_step_back_in_time_is_refused_and_one_at_the_same_tick_changes_nothing()
    {
        var conductor = new MusicConductor(Music, MusicTrack.Catacombs, 0);
        conductor.Step(10, MusicTrack.Catacombs, false, []);

        Assert.Throws<ArgumentOutOfRangeException>(() => conductor.Step(9, MusicTrack.Catacombs, false, []));
        Assert.Empty(conductor.Step(10, MusicTrack.Catacombs, false, [new CombatStarted()]).Plan);
    }

    // ---- the world, tick by tick, across a pause -------------------------------------------------------------------

    [Fact]
    public void A_world_drives_the_plan_tick_by_tick_and_the_pause_holds_it()
    {
        var world = GormHallWorld(balance: Tough);
        var parts = new RunMusic();
        var score = new RunScore();
        var start = Read(world, parts, score, paused: false);
        Assert.Equal(new MusicClock(world.Ticks, CatacombsBar, 60), start.Clock);

        PlayTick(world, parts, score, PressF);
        long sealedAt = -1;
        MusicScore planned = start;
        for (var tick = 0; tick < 600 && sealedAt < 0; tick++)
        {
            planned = PlayTick(world, parts, score, Forward);
            if (world.Rooms[1].IsSealed)
            {
                sealedAt = world.Ticks;
            }
        }

        Assert.True(sealedAt > 0, "The boss room never sealed - the test would prove nothing.");
        var change = start.Clock.NextBar(sealedAt + V);
        Assert.Contains(new MusicEntry(change, MusicChangeKind.Track, MusicTrack.BossFight), planned.Plan);
        Assert.True(change - sealedAt < V + CatacombsBar);

        // Five seconds of pause: the world's ticks stand still, so does the plan.
        for (var frame = 0; frame < 300; frame++)
        {
            world.Tick(Pause);
            parts.Read(world);
            var held = Read(world, parts, score, paused: true);
            Assert.True(held.Paused);
            Assert.Equal(planned.Plan, held.Plan);
            Assert.Equal(MusicTrack.Catacombs, held.Track);
        }

        while (world.Ticks < change - 1)
        {
            Assert.Equal(MusicTrack.Catacombs, PlayTick(world, parts, score, PlayerInput.None).Track);
        }

        var boss = PlayTick(world, parts, score, PlayerInput.None);
        Assert.Equal(change, world.Ticks);
        Assert.Equal(MusicTrack.BossFight, boss.Track);
        Assert.Equal(change, boss.Clock.Start);
    }

    [Fact]
    public void A_new_world_begins_a_new_plan()
    {
        var parts = new RunMusic();
        var score = new RunScore();
        var first = GormHallWorld();
        Read(first, parts, score, paused: false);
        score.Read(first, new MusicWish(MusicTrack.Merchant, false));
        for (var tick = 0; tick < 5; tick++)
        {
            first.Tick(PlayerInput.None);
            score.Read(first, new MusicWish(MusicTrack.Merchant, false));
        }

        var second = GormHallWorld();
        var fresh = Read(second, parts, score, paused: false);

        Assert.Equal(MusicTrack.Catacombs, fresh.Track);
        Assert.Empty(fresh.Plan);
        Assert.Throws<ArgumentNullException>(() => score.Read(null!, new MusicWish(MusicTrack.Catacombs, false)));
    }

    // ---- helpers ---------------------------------------------------------------------------------------------------

    private static long LayerInAfterFightAt(long trigger)
    {
        var conductor = new MusicConductor(Music, MusicTrack.Catacombs, 0);
        Steps(conductor, 0, trigger - 1, MusicTrack.Catacombs);
        var entry = Assert.Single(conductor.Step(trigger, MusicTrack.Catacombs, false, [new CombatStarted()]).Plan);
        Assert.Equal(MusicChangeKind.CombatLayerIn, entry.Kind);
        return entry.Tick;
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

    private static MusicScore PlayTick(GameWorld world, RunMusic parts, RunScore score, PlayerInput input)
    {
        world.Tick(input);
        parts.Read(world);
        return Read(world, parts, score, paused: false);
    }

    private static MusicScore Read(GameWorld world, RunMusic parts, RunScore score, bool paused) =>
        score.Read(world, SoundBoard.MusicFor(new MusicSituation(false, paused, false, parts.PartIn(world))));
}
