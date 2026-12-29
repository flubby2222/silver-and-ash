using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Photos;

// The photos of the silver blade (issue #1583): its hits show when the point arrives, not in the tick of the swing.
public class BladePhotoTests
{
    [Fact]
    public void The_photo_of_the_critical_hit_stops_in_the_tick_the_picture_shows_it()
    {
        var setup = Built("crypt-warden-enemy-hit-critical");
        var world = setup.World;
        var blows = new HeldBlows(world.Player.Id);
        var struck = 0;

        // Every tick is read as the game does it (RunEvents).
        setup.Run(() =>
        {
            blows.Read(world, SecondsToImpact(world.Player));
            struck += world.Events.OfType<CryptWardenHit>().Count();
        });

        Assert.Equal(1, struck);
        Assert.True(Assert.Single(blows.Shown.OfType<CryptWardenHit>()).Critical);
        Assert.False(world.CryptWardens[0].IsDead);
    }

    [Fact]
    public void The_photo_of_the_full_swing_stops_in_the_tick_a_hit_would_show()
    {
        var setup = Built("blade-swing-full");
        var world = setup.World;
        var swungAt = -1L;

        setup.Run(() => swungAt = world.Events.OfType<MeleeSwung>().Any() ? world.Ticks : swungAt);

        Assert.True(swungAt >= 0, "The scene must swing the blade.");
        Assert.Equal(HeldBlows.TicksToImpact(SecondsToImpact(world.Player)), world.Ticks - swungAt);
    }

    private static float SecondsToImpact(Player player) =>
        HitStop.SecondsToImpact(player.Melee, player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick);

    private static PhotoSetup Built(string name) =>
        PhotoScenes.All.Single(scene => scene.Name == name)
            .Build(new PhotoStudio(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Balance.Default));
}
