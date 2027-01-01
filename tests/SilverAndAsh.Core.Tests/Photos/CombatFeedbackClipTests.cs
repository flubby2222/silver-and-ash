using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Photos;

/// <summary>Issues #1015 and #1017: the clips of the feedback without sound show what they claim.</summary>
public class CombatFeedbackClipTests
{
    [Fact]
    public void The_kill_clip_shows_two_three_and_five_and_the_level_up_with_the_five()
    {
        var events = Film("feedback-kills");

        var multi = events.Where(step => step.Event is MultiKill).ToList();
        Assert.Equal(new[] { 2, 3, 5 }, multi.Select(step => ((MultiKill)step.Event).Kills));
        var levelUp = Assert.Single(events, step => step.Event is LevelUp);
        Assert.Equal(multi[^1].Tick, levelUp.Tick);
        Assert.DoesNotContain(events, step => step.Event is PlayerHit);
    }

    // Issue #1797: as shipped the combo gives damage (its clips: the next test); this one switches it to experience.
    [Theory]
    [InlineData("feedback-combo-bright")]
    [InlineData("feedback-combo-dark")]
    public void The_combo_clips_show_every_tier_a_charge_a_multi_kill_a_break_and_the_end(string name)
    {
        var values = Balance.Default.Combo with { BonusIsDamage = false };
        var events = Film(name, Balance.Default with { Combo = values });

        // One kill on every tier, then the group with one charged blow: both bonuses are the same, the multi-kill is named.
        var kills = events.Where(step => step.Event is ComboKill or MultiKill).ToList();
        Assert.Equal(
            new GameEvent[]
            {
                new ComboKill(0, 1, values.FirstTierBonus),
                new ComboKill(0, 1, values.SecondTierBonus),
                new ComboKill(0, 1, values.ThirdTierBonus),
                new MultiKill(0, 5, Balance.Default.Experience.MultiKillBonus),
            },
            kills.Select(step => step.Event));
        Assert.Equal([1, 2, 3], events.Select(step => step.Event).OfType<ComboTierReached>().Select(reached => reached.Tier));

        // The combo of 15 breaks at the same hand, the new one runs out.
        var ends = events.Where(step => step.Event is ComboEnded).ToList();
        Assert.Equal([ComboEnd.SameHand, ComboEnd.TimeUp], ends.Select(step => ((ComboEnded)step.Event).Reason));
        Assert.Equal(CombatFeedbackScenes.ComboLastShots.Breaks, ends[0].Tick, 2.0);
        Assert.DoesNotContain(events, step => step.Event is PlayerHit or LevelUp);

        // No hit on a bystander: 12 on the lone ghouls, one shot and five blows on the group, two shots on the last one.
        Assert.Equal(20, events.Count(step => step.Event is GhoulHit));
    }

    [Theory]
    [InlineData("feedback-combo-bright")]
    [InlineData("feedback-combo-dark")]
    public void As_shipped_the_combo_clips_show_the_damage_of_every_tier_a_multi_kill_a_break_and_the_end(string name)
    {
        var events = Film(name, Balance.Default);
        var values = Balance.Default.Combo;

        Assert.Equal(
            new GameEvent[] { new MultiKill(0, 5, Balance.Default.Experience.MultiKillBonus) },
            events.Where(step => step.Event is ComboKill or MultiKill).Select(step => step.Event));
        Assert.Equal(
            [(1, values.FirstTierDamage), (2, values.SecondTierDamage), (3, values.ThirdTierDamage)],
            events.Select(step => step.Event).OfType<ComboTierReached>().Select(reached => (reached.Tier, reached.Damage)));

        var ends = events.Where(step => step.Event is ComboEnded).ToList();
        Assert.Equal([ComboEnd.SameHand, ComboEnd.TimeUp], ends.Select(step => ((ComboEnded)step.Event).Reason));
        Assert.Equal(CombatFeedbackScenes.ComboLastShots.Breaks, ends[0].Tick, 2.0);
        Assert.DoesNotContain(events, step => step.Event is PlayerHit or LevelUp);

        // The weapons of the clip do 10: the twelve hits on the lone ghouls do what their place in the combo gives.
        var lone = events.Select(step => step.Event).OfType<GhoulHit>().Take(12).Select(hit => hit.Damage);
        Assert.Equal([10, 10, 11, 11, 11, 12, 12, 12, 12, 13, 13, 13], lone);
    }

    // Issue #1830: the same hits twice. With the Red Thread the same hand twice drops the combo from the second tier to the
    // first and the second is reached again; without it the combo ends there and starts over with that hit.
    [Theory]
    [InlineData("feedback-combo-red-thread", true)]
    [InlineData("feedback-combo-no-thread", false)]
    public void The_Red_Thread_clips_differ_only_in_what_the_same_hand_twice_does(string name, bool thread)
    {
        var events = Film(name);
        var same = CombatFeedbackScenes.ThreadHits[6].Tick;
        int[] tiers = thread ? [1, 2, 2] : [1, 2, 1];
        ComboEnd[] reasons = thread ? [ComboEnd.TimeUp] : [ComboEnd.SameHand, ComboEnd.TimeUp];

        Assert.Equal(CombatFeedbackScenes.ThreadHits.Length, events.Count(step => step.Event is ComboCounted));
        Assert.Equal(tiers, events.Select(step => step.Event).OfType<ComboTierReached>().Select(reached => reached.Tier));

        var ends = events.Where(step => step.Event is ComboEnded).ToList();
        Assert.Equal(reasons, ends.Select(step => ((ComboEnded)step.Event).Reason));
        var lost = events.Where(step => step.Event is ComboTierLost).ToList();
        Assert.Equal(thread ? 1 : 0, lost.Count);
        Assert.Equal(same, thread ? lost[0].Tick : ends[0].Tick, 2.0);
        Assert.DoesNotContain(events, step => step.Event is PlayerHit or LevelUp);
    }

    // Every event of the clip with the tick it happened in.
    private static List<(int Tick, GameEvent Event)> Film(string name, Balance? balance = null)
    {
        var templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));
        var scene = MotionScenes.Find(name)!;
        var setup = scene.Build(new PhotoStudio(templates, balance ?? Balance.Default));
        var events = new List<(int, GameEvent)>();
        var tick = 0;

        setup.Film(scene.FrameEvery, _ => { }, afterTick: () =>
        {
            tick++;
            events.AddRange(setup.World.Events.Select(gameEvent => (tick, gameEvent)));
        });
        return events;
    }
}
