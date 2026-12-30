using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #1803: what "fight" measures of the fight against Gorm. Real hall, real world, tick by tick; the player is made
// sturdy, so the fight runs to Gorm's fall.
public class BossWatchTests
{
    private static readonly string Rooms = RepositoryFiles.Find("assets/rooms");

    private static readonly Balance Sturdy = Balance.Default with { Player = Balance.Default.Player with { MaxHealth = 1_000_000 } };

    private static RoomResult Fight(string room, Balance balance)
    {
        var rooms = new RoomFights { Choice = room };
        Assert.Null(rooms.Load(Rooms));
        var report = new Report();
        var result = rooms.Fight(rooms.Templates.Single(), FightWay.Melee, 0f, 1, balance, report);
        Assert.Equal(0, report.Findings);
        return result;
    }

    [Fact]
    public void TheFightAgainstGorm_IsMeasuredToHisFall()
    {
        var result = Fight("boss/great-hall", Sturdy);
        var boss = result.Boss!;

        Assert.True(boss.Killed);
        Assert.InRange(boss.Ticks, result.Ticks - 2, result.Ticks + 2);
        Assert.InRange(boss.Phase2At!.Value, 1, boss.Ticks);
        Assert.True(boss.Phase1Sections >= 1);

        // Phase 2 loops its 16 s until he falls.
        var piece = MusicPieces.InRun[MusicTrack.BossFight];
        var pass = piece.Section(BossSections.Phase2).Bars * piece.TicksPerBar;
        var drop = piece.Section(BossSections.Drop).Bars * piece.TicksPerBar;
        Assert.Equal((int)Math.Ceiling((boss.Ticks - boss.Phase2At.Value - drop) / (double)pass), boss.Phase2Passes);

        // Riser and drop at the least, each on a bar.
        Assert.True(boss.Changes >= 3, $"{boss.Changes} changes");
        Assert.Equal(0, boss.OffBar);
        Assert.Equal(Sturdy.Columns.BossRoomPerSide * Sturdy.Columns.BossRoomRows, boss.Columns);
        Assert.InRange(boss.ColumnsBroken, 0, boss.Columns);
        Assert.Equal(boss, Fight("boss/great-hall", Sturdy).Boss);
    }

    // The same fight driven here, so the events of every tick can be counted beside the watch.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheColumnsItCounts_AreTheOnesTheWorldReportsBroken(bool ranged)
    {
        var rooms = new RoomFights { Choice = "boss/great-hall" };
        Assert.Null(rooms.Load(Rooms));
        var world = new RoomPreview(rooms.Templates.Single()).NewWorld(1, Sturdy);
        var weapon = ranged ? rooms.Ranged : rooms.Melee;
        FightMode.GiveStartWeapon(world, weapon);
        var play = new Play(world, new Report(), "columns");
        var bot = new FightBot(play, weapon, Sturdy, false, 0f, rooms.Ranged);
        var watch = new BossWatch();
        var broke = 0;
        while (world.Gorm is not { IsDead: true } && world.Ticks < 20 * 60 * SimulationClock.TicksPerSecond)
        {
            play.Tick(bot.Next());
            watch.Add(world);
            broke += world.Events.OfType<ColumnBroke>().Count();
        }

        var boss = watch.Result(world.Ticks)!;
        Assert.True(boss.Killed);
        Assert.True(broke > 0, "No column broke - the test would prove nothing.");
        Assert.Equal(broke, boss.ColumnsBroken);
    }

    // The music of the game keeps to its grid, so a change off the bar is handed to the watch by hand.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void AChangeOfSectionOffTheBar_IsCounted(int ticksLate, int offBar)
    {
        var piece = MusicPieces.InRun[MusicTrack.BossFight];
        var watch = new BossWatch();
        MusicScore Score(string section) =>
            new(MusicTrack.BossFight, false, MusicClock.Of(piece, 100), section, 0f, null, []);

        watch.Listen(Score(BossSections.Riser), 100);
        watch.Listen(Score(BossSections.Drop), 100 + (2 * piece.TicksPerBar) + ticksLate);

        Assert.Equal(offBar, watch.OffBar);
    }

    [Fact]
    public void InAHallWithoutColumns_TheLastOneIsGoneFromTheStart()
    {
        var bare = Sturdy with { Columns = Sturdy.Columns with { BossRoomRows = 0 } };

        var boss = Fight("boss/great-hall", bare).Boss!;

        Assert.Equal(0, boss.ColumnsGoneAt);
        Assert.Equal(0, boss.Columns);
    }

    [Fact]
    public void ARoomWithoutGorm_HasNothingOfHim() => Assert.Null(Fight("combat/pillars", Sturdy).Boss);

    [Fact]
    public void TheTable_SaysWhatWasLeftOfTheFightAfterTheLastColumn()
    {
        var whole = SimulationClock.TicksPerSecond;
        BossFightTimes[] fights =
        [
            new(true, 100 * whole, 40 * whole, 6, 6, 75 * whole, 3, 4, 6, 0),
            new(true, 60 * whole, 20 * whole, 6, 3, null, 1, 2, 4, 1),
            new(false, 30 * whole, null, 6, 1, null, 1, 0, 0, 0),
        ];

        Assert.Equal("| 2/3 | 80.0 | 30.0 | 4.5/6 | 1/3 | 75.0 | 25.0 (25%) | 2.0 | 3.0 | 1/10 |", BossFightTimes.Cells(fights));
    }
}
