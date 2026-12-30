using SilverAndAsh.BotRun;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #1815: with the props in groups the fight bot got cornered in a nook with an empty pistol. It found no way back
// and stood there without ever reloading, so the run ended as stuck.
public class FightBotCorneredTests
{
    private static readonly Balance Sturdy = Tough with { Ghoul = Tough.Ghoul with { MaxHealth = 100_000 } };

    [Fact]
    public void ACorneredBotWithAnEmptyPistol_Reloads()
    {
        // A dead end of one cell: walls on three sides, the ghoul in the only way out.
        var level = LevelParser.Parse("###\n#.#\n#P#\n###").WithEnemies([(1, 1)], []);
        PlacedRoom[] rooms = [new(0, RoomKind.Start, "nook", 1, 1, 1, 2, 0, [(1, 1), (1, 2)], [], [])];
        var world = new GameWorld(level, 0, Sturdy, [], rooms);
        var play = new Play(world, new Report(), "test");
        FightMode.GiveStartWeapon(world, WeaponKind.Pistol);
        var magazine = world.Player.Ranged.Magazine;
        for (var tick = 0; tick < 1200 && magazine.Rounds > 0; tick++)
        {
            play.Tick(PlayerInput.None with { Shoot = tick % 2 == 0 });
        }

        Assert.Equal(0, magazine.Rounds); // the premise: nothing left to shoot
        // While the ghoul draws back, the bot gets out of its way. Between the blows it has no step back and stands: no
        // such tick may pass with nothing loaded and no reload ordered.
        var bot = new FightBot(play, WeaponKind.Pistol, Sturdy);
        for (var tick = 0; tick < 600 && magazine.Rounds == 0; tick++)
        {
            var input = bot.Next();
            if (input.Move == default && !magazine.IsReloading)
            {
                Assert.True(input.Reload, $"tick {tick}: the cornered bot stands with an empty pistol and does not reload");
            }

            play.Tick(input);
        }

        Assert.True(magazine.Rounds > 0, "the cornered bot never reloaded");
    }
}
