using SilverAndAsh.BotRun;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #1567: the rooms of the crypt warden are part of a fight's result, and results are compared as a whole.
public class WardenRoomsTests
{
    // A warden in a sealed hall that calls after a second, over so many ticks.
    private static WardenRooms After(int ticks)
    {
        var level = LevelParser.Parse("....P....\n" + string.Join('\n', Enumerable.Repeat(".........", 9))).WithEnemies([], [], null, [(4, 4)]);
        var floor = (from x in Enumerable.Range(0, level.Width) from z in Enumerable.Range(0, level.Depth) select (x, z)).ToList();
        PlacedRoom[] rooms = [new(0, RoomKind.Combat, "test", 0, 0, level.Width, level.Depth, 0, floor, [], [])];
        var balance = Tough with { CryptWarden = Tough.CryptWarden with { SummonInterval = 1f } };
        var world = new GameWorld(level, 1, balance, rooms: rooms);
        var counted = new WardenRooms();
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Tick(PlayerInput.None);
            counted.Add(world);
        }

        return counted;
    }

    [Fact]
    public void TheSameFight_CountsTheSame_AndALongerOneDoesNot()
    {
        const int ticks = 600;
        var first = After(ticks);
        var second = After(ticks);

        Assert.Contains("1 done with 3 ghouls", first.Text());
        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, After(ticks + 1));
        Assert.NotEqual(first, new WardenRooms());
    }
}
