using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Photos;

/// <summary>Issue #1015: the clip of the feedback without sound shows what it claims.</summary>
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

    // Every event of the clip with the tick it happened in.
    private static List<(int Tick, GameEvent Event)> Film(string name)
    {
        var templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));
        var scene = MotionScenes.Find(name)!;
        var setup = scene.Build(new PhotoStudio(templates, Balance.Default));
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
