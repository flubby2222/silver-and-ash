using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Photos;

// The films of the crypt warden's death (issue #1546): each one shows the death it is named after, from the shot until he is gone.
public class CryptWardenDeathSceneTests
{
    [Theory]
    [InlineData("crypt-warden-death", CryptWardenState.WindingUp, false)]
    [InlineData("crypt-warden-death-side", CryptWardenState.WindingUp, false)]
    [InlineData("crypt-warden-death-far", CryptWardenState.WindingUp, false)]
    [InlineData("crypt-warden-death-wall", CryptWardenState.WindingUp, false)]
    [InlineData("crypt-warden-death-column", CryptWardenState.WindingUp, false)]
    [InlineData("crypt-warden-death-blow", CryptWardenState.WindingUp, true)]
    [InlineData("crypt-warden-death-ring", CryptWardenState.WindingUpRing, true)]
    public void The_clip_shows_his_death_from_the_shot_until_he_is_gone(string name, CryptWardenState state, bool inIt)
    {
        var scene = MotionScenes.All.Single(scene => scene.Name == name);
        var setup = scene.Build(new PhotoStudio(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Balance.Default));
        var warden = setup.World.CryptWardens[0];
        var before = warden.State;
        long died = -1;
        var diedIn = before;
        var lootAt = -1L;

        setup.Film(scene.FrameEvery, _ => { }, () =>
        {
            if (died < 0 && warden.IsDead)
            {
                (died, diedIn) = (setup.World.Ticks, before);
            }

            before = warden.State;
            if (lootAt < 0 && setup.World.Loot.Count + setup.World.Pickups.Count > 0)
            {
                lootAt = setup.World.Ticks;
            }
        });

        Assert.True(died > 0, "He does not die.");
        Assert.Equal(inIt, diedIn == state);
        Assert.Equal(died + GameWorld.WardenLootDelayTicks, lootAt);
        Assert.InRange(setup.Ticks - died, warden.CorpseTicks, warden.CorpseTicks + 60);
    }
}
