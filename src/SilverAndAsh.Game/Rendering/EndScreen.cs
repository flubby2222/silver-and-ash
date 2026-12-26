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

    private static EndScreenPlacement Place(RunSummary summary) =>
        EndScreenLayout.For(Raylib.GetScreenWidth(), Raylib.GetScreenHeight(), EndScreenRows.For(summary).Count);

    /// <summary>The chosen button this frame (<see cref="NewRun"/>, <see cref="Title"/>) or -1.</summary>
    public static int Update(MenuView menu, RunSummary summary) => menu.Update(Place(summary).Buttons, out _);

    public static void Draw(MenuView menu, RunSummary summary)
    {
        Raylib.DrawRectangle(0, 0, Raylib.GetScreenWidth(), Raylib.GetScreenHeight(), Shade);
        var won = summary.Outcome == RunOutcome.Won;
        var place = Place(summary);
        MenuView.DrawTitle(won ? "VICTORY" : "YOU DIED", place.Heading, EndScreenLayout.TitleSize, won ? Victory : Died);

        var centre = Raylib.GetScreenWidth() / 2;
        var y = place.StatsTop;
        foreach (var row in EndScreenRows.For(summary))
        {
            foreach (var cell in row)
            {
                PixelText.Draw(cell.Label, centre + cell.Left, y, EndScreenLayout.FontSize, Label);
                var right = centre + cell.Right;
                PixelText.Draw(cell.Value, right - PixelText.Measure(cell.Value, EndScreenLayout.FontSize), y, EndScreenLayout.FontSize, Value);
            }

            y += place.LineHeight;
        }

        menu.Draw(Items, place.Buttons);
    }
}
