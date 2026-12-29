using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Photos;

/// <summary>Issue #1089: the clips of the stagger show what their descriptions promise, by the rules of the game.</summary>
public class StaggerSceneTests
{
    private static PhotoSetup Build(string name) =>
        MotionScenes.Find(name)!.Build(new PhotoStudio(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Balance.Default));

    // Runs the clip as the game films it and calls watch after every tick.
    private static PhotoSetup Run(string name, Action<int, GameWorld> watch)
    {
        var setup = Build(name);
        for (var tick = 0; tick < setup.Ticks; tick++)
        {
            setup.World.Tick(setup.Input?.Invoke(tick) ?? PlayerInput.None);
            watch(tick, setup.World);
        }

        return setup;
    }

    [Theory]
    [InlineData("stagger-ghoul")]
    [InlineData("stagger-strong-ghoul")]
    [InlineData("stagger-ghoul-axe")]
    [InlineData("stagger-ghoul-club")]
    [InlineData("stagger-ghoul-whip")]
    [InlineData("stagger-bat")]
    [InlineData("stagger-warden")]
    [InlineData("stagger-crossbow-skeleton")]
    public void One_charged_blow_staggers_the_enemy_once_and_the_clip_shows_all_of_it(string name)
    {
        var (blows, began, last, was) = (0, -1, -1, false);
        var setup = Run(name, (tick, world) =>
        {
            blows += world.Events.OfType<TargetHitBy>().Count(blow => blow.Charge >= 1f);
            var staggers = world.Enemies.Single().Stagger.IsActive;
            began = staggers && !was ? tick : began;
            last = staggers ? tick : last;
            was = staggers;
        });

        Assert.Equal(1, blows);
        Assert.True(began > 10, "It staggers from the start.");
        Assert.InRange(last, began + 10, setup.Ticks - 20);
        Assert.False(setup.World.Enemies.Single().IsDead);
    }

    [Fact]
    public void The_same_ghoul_is_stunned_in_the_place_where_it_is_struck()
    {
        var (struck, stunned) = (Vector3.Zero, Vector3.Zero);
        Run("stagger-ghoul", (_, world) => struck = struck == Vector3.Zero && world.Ghouls[0].Stagger.IsActive ? world.Ghouls[0].Position : struck);
        Run("stagger-ghoul-stunned", (_, world) =>
        {
            stunned = stunned == Vector3.Zero && world.Ghouls[0].Status.Has(StatusKind.Stun) ? world.Ghouls[0].Position : stunned;
            Assert.False(world.Ghouls[0].Stagger.IsActive);
        });

        Assert.NotEqual(Vector3.Zero, stunned);
        Assert.InRange(Vector3.Distance(struck, stunned), 0f, 0.2f);
    }

    [Fact]
    public void Left_alone_the_ghoul_strikes()
    {
        var strikes = 0;
        Run("stagger-ghoul-strikes", (_, world) =>
        {
            strikes += world.Events.OfType<GhoulStruck>().Count();
            Assert.False(world.Ghouls[0].Stagger.IsActive || world.Ghouls[0].Status.Has(StatusKind.Stun));
        });

        Assert.Equal(1, strikes);
    }

    [Fact]
    public void Gorm_walks_on_in_the_stun_only_slower()
    {
        var (free, stunned) = (new List<float>(), new List<float>());
        Run("stun-gorm-walks", (_, world) =>
        {
            var speed = (world.Gorm!.Velocity with { Y = 0f }).Length();
            (world.Gorm.Status.Has(StatusKind.Stun) ? stunned : free).Add(speed);
        });

        Assert.InRange(stunned.Count, 60, 120);
        Assert.InRange(stunned.Skip(1).Min(), 0.1f, 10f);
        Assert.InRange(stunned.Average() / free.Max(), 1f - Balance.Default.StatusEffects.Stun.GormSlow - 0.05f, 1f - Balance.Default.StatusEffects.Stun.GormSlow + 0.05f);
    }
}
