using System.Reflection;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using Xunit;
using BotDoorSlam = SilverAndAsh.BotRun.DoorSlam;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #747 (from the review of PR #738): mode "slam" checks that its "still carried" test turns false again once the
// club's knock is over (CarriedOnlyWhileLaunched). It can only do so while the knock ends before the boss door has shut.
// A longer knock would leave that check out without a word, so this turns red instead.
public class BossPortalKnockTests
{
    [Fact]
    public void The_knock_is_over_before_the_boss_door_shuts_so_the_bot_can_check_its_end()
    {
        var balance = Balance.Default;
        // The bot's own numbers (private in the mode): how long it holds a body before letting go, and how long it takes
        // a charged knock to last.
        const BindingFlags OwnMembers = BindingFlags.NonPublic | BindingFlags.Static;
        var probeHold = (int)typeof(BotDoorSlam).GetField("ProbeHold", OwnMembers)!.GetRawConstantValue()!;
        var knockTicks = (int)typeof(BotDoorSlam).GetMethod("KnockTicks", OwnMembers)!.Invoke(null, [balance])!;

        // The player walks into the boss room as in the bot's run (PortalSite), then the ticks until the door blocks are
        // counted as there: the door shuts in the tick "shut", the body was let go in the tick "probeHold".
        var zero = new LevelZero(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));
        var report = new Report();
        var play = new Play(zero.NewRun(1, balance), report, "knock");
        var site = PortalSite.Find(play.World, report, "knock")!;
        Play.KillEnemies(play.World, null, play.World.Gorm);
        Assert.True(site.Open(play, report) && site.WalkIn(play, report), "The bot did not get into the boss room.");
        play.PlaceAt(site.At(0f, 4f));

        var shut = 0;
        while (!site.Door.Blocks && shut <= Play.BossDoorShutTicks(play.World))
        {
            play.Tick(PlayerInput.None);
            shut += site.Door.Blocks ? 0 : 1;
        }

        Assert.True(site.Door.Blocks, "The boss door never shut - the test would prove nothing.");
        var seen = shut - probeHold;
        Assert.True(
            knockTicks < seen,
            $"The club's knock lasts {knockTicks} ticks, the bot sees only {seen} ticks after letting go: its check that the knock ends is left out.");
    }
}
