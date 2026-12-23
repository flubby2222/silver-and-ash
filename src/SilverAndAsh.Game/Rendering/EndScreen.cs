using System.Globalization;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// "YOU DIED" or "VICTORY" with the numbers of the run, and the choice: a new run or back to the title.
/// The world behind it stands still.
/// </summary>
internal static class EndScreen
{
    public const int NewRun = 0;
    public const int Title = 1;

    private static readonly string[] Items = ["New run", "Title"];
    private static readonly Color Shade = new(0, 0, 0, 190);
    private static readonly Color Died = new(190, 36, 44, 255);
    private static readonly Color Victory = new(230, 190, 90, 255);
    private static readonly Color Label = new(160, 156, 166, 255);
    private static readonly Color Value = new(225, 222, 230, 255);

    private static int Heading => EndScreenLayout.Heading(Raylib.GetScreenHeight());

    private static int StatsTop => EndScreenLayout.StatsTop(Raylib.GetScreenHeight());

    private static int MenuTop(RunSummary summary) => EndScreenLayout.MenuTop(Raylib.GetScreenHeight(), Lines(summary).Count);

    /// <summary>The chosen button this frame (<see cref="NewRun"/>, <see cref="Title"/>) or -1.</summary>
    public static int Update(MenuView menu, RunSummary summary) => menu.Update(Items, MenuTop(summary), out _);

    public static void Draw(MenuView menu, RunSummary summary)
    {
        Raylib.DrawRectangle(0, 0, Raylib.GetScreenWidth(), Raylib.GetScreenHeight(), Shade);
        var won = summary.Outcome == RunOutcome.Won;
        MenuView.DrawTitle(won ? "VICTORY" : "YOU DIED", Heading, EndScreenLayout.TitleSize, won ? Victory : Died);

        var centre = Raylib.GetScreenWidth() / 2;
        var y = StatsTop;
        foreach (var (label, value) in Lines(summary))
        {
            PixelText.Draw(label, centre - EndScreenLayout.HalfColumns, y, EndScreenLayout.FontSize, Label);
            var right = centre + EndScreenLayout.HalfColumns;
            PixelText.Draw(value, right - PixelText.Measure(value, EndScreenLayout.FontSize), y, EndScreenLayout.FontSize, Value);
            y += EndScreenLayout.LineHeight;
        }

        menu.Draw(Items, MenuTop(summary));
    }

    private static List<(string Label, string Value)> Lines(RunSummary summary)
    {
        static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        var lines = new List<(string, string)>
        {
            ("Time", summary.Time),
            ("Ghouls slain", Number(summary.GhoulsKilled)),
            ("Bats slain", Number(summary.BatsKilled)),
            ("Damage dealt", Number(summary.DamageDealt)),
            ("Damage taken", Number(summary.DamageTaken)),
            ("Level reached", Number(summary.Level)),
            ("Silver collected", Number(summary.Silver)),
        };
        if (summary.ArenaRooms > 0)
        {
            lines.Add(("Rooms cleared", $"{Number(summary.RoomsCleared)}/{Number(summary.ArenaRooms)}"));
            lines.Add(("Gorm slain", summary.GormSlain ? "yes" : "no"));
            lines.Add(("Fight against Gorm", summary.GormFightTime));
        }

        lines.Add(("Seed", Number(summary.Seed)));
        return lines;
    }
}
