using System.Diagnostics;
using System.Text;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #1803 (review of PR 1838): tools/fight-table.py reads the lines of the fight bot. The lines here come from the
// code of the bot itself, so a change of their form cannot pass the script by unnoticed.
public class FightTableScriptTests
{
    private static readonly BossFightTimes Fought = new(true, 6000, 2400, 6, 3, null, 2, 2, 4, 0);

    [Fact]
    public void WholeRuns_WithTheLinesAboutGorm_GiveTheTableOfTheRuns()
    {
        var run = new FightResult(1, WeaponKind.SilverBlade, FightEnd.Won, 6000, 4, 6, 12, "Gorm", "ghoul", 40, 900);

        var table = Read(
        [
            run.Line(),
            $"seed 1 {WeaponKind.SilverBlade}: {Fought.Text()}",
            .. FightMode.BossLines(WeaponKind.SilverBlade, [Fought]),
        ]);

        // The table of the runs comes first, unchanged; the one about Gorm follows it (issue #708).
        Assert.Equal("| SilverBlade | 1/1 | 100 | 40 | - |", table[3]);
        Assert.Equal(7, table.Length);
    }

    [Fact]
    public void RoomFights_WithTheTableAboutGorm_GiveTheTableOfTheRooms()
    {
        var kills = new KillLog(Balance.Default).Result;
        RoomResult[] results =
        [
            new("combat/pillars", FightWay.Melee, 0f, 1, FightEnd.Won, 600, 7, 0, kills, new AttackTally()),
            new("boss/great-hall", FightWay.Melee, 0f, 1, FightEnd.Won, 6000, 5, 0, kills, new AttackTally()) { Boss = Fought },
        ];

        var table = Read([.. RoomFights.Table(results), .. RoomFights.AttackTable(results), .. RoomFights.BossTable(results)]);

        Assert.Equal(
            ["| Gorm | melee | 0.00 | 1 | 1 | 0 | 100.0 | 5 |", "| combat | melee | 0.00 | 1 | 1 | 0 | 10.0 | 7 |"],
            table[^2..]);
        Assert.Equal(5, table.Length);
    }

    // Issue #708: a run that hangs or runs out of ticks counts, and is not "lost to" the last damage it took.
    [Fact]
    public void RunsThatHangOrRunOutOfTicks_CountAsRuns()
    {
        var lost = new FightResult(1, WeaponKind.Pistol, FightEnd.Died, 6000, 4, 2, 12, "room 3 (Combat)", "bat", 100, 300);
        FightResult[] runs =
        [
            lost,
            lost with { Seed = 2, End = FightEnd.Stuck, Ticks = 12000, DamageTaken = 40 },
            lost with { Seed = 3, End = FightEnd.TickLimit, Ticks = 18000, DamageTaken = 10 },
        ];

        var table = Read([.. runs.Select(run => run.Line())]);

        Assert.Equal("| Pistol | 0/3 | 200 | 50 | bat, stuck, tick limit |", table[^1]);
    }

    [Fact]
    public void TheLinesAboutGorm_GiveATableOfTheirOwn()
    {
        var run = new FightResult(1, WeaponKind.SilverBlade, FightEnd.Won, 6000, 4, 6, 12, "Gorm", "ghoul", 40, 900);
        var lines = FightMode.BossLines(WeaponKind.SilverBlade, [Fought]).ToList();

        var table = Read([run.Line(), .. lines]);

        var header = lines[0]["GORM SilverBlade ".Length..];
        var values = lines[1]["GORM SilverBlade ".Length..];
        Assert.Equal($"| weapon {header}", table[^3]);
        Assert.Equal($"| SilverBlade {values}", table[^1]);
    }

    [Fact]
    public void TheLineAboutTheWardensRooms_GivesATableOfItsOwn()
    {
        var run = new FightResult(1, WeaponKind.SilverBlade, FightEnd.Won, 6000, 4, 6, 12, "Gorm", "ghoul", 40, 900);

        var table = Read([run.Line(), FightMode.WardenLine(WeaponKind.SilverBlade, new WardenRooms())]);

        Assert.Equal("| SilverBlade | 0 | 0 | 0 | 0.0 | 0.0 | 0/0/0 | 0 | 0 | 0/0 | - |", table[^1]);
    }

    private static string[] Read(string[] lines)
    {
        var folder = Directory.CreateTempSubdirectory("silverash-fight-table-").FullName;
        try
        {
            var input = Path.Combine(folder, "bot.txt");
            File.WriteAllLines(input, lines, new UTF8Encoding(false));

            var start = new ProcessStartInfo(OperatingSystem.IsWindows() ? "python" : "python3")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            start.ArgumentList.Add(RepositoryFiles.Find("tools/fight-table.py"));
            start.ArgumentList.Add(input);

            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            Assert.True(process.WaitForExit(TimeSpan.FromMinutes(1)), "fight-table.py did not finish within a minute.");
            Assert.True(process.ExitCode == 0, $"fight-table.py failed ({process.ExitCode}):\n{error.Result}");
            return output.Result.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
