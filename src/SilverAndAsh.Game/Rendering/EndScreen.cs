using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Input;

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

    /// <summary>
    /// The chosen button this frame (<see cref="NewRun"/>, <see cref="Title"/>) or -1. Where the numbers do not all fit,
    /// the wheel over them and Up/Down turn the list, and Left/Right move between the buttons (issue #1690).
    /// </summary>
    public static int Update(MenuView menu, RunSummary summary)
    {
        var place = Place(summary);
        var lines = EndScreenRows.For(summary).Count;
        var keys = EndScreenKeys.For(
            place.RowsShown < lines, Controls.IsKeyPressed(KeyboardKey.Up), Controls.IsKeyPressed(KeyboardKey.Down),
            Controls.IsKeyPressed(KeyboardKey.Left), Controls.IsKeyPressed(KeyboardKey.Right));
        menu.Move = keys.Move;
        menu.Turn(
            EndScreenLayout.Turn(place, Raylib.GetScreenWidth(), lines, menu.FirstRow, Controls.GetMousePosition(),
                Controls.GetMouseWheelMove(), keys.Turn),
            menu.Selected);
        return menu.Update(place.Buttons, out _);
    }

    public static void Draw(MenuView menu, RunSummary summary)
    {
        Raylib.DrawRectangle(0, 0, Raylib.GetScreenWidth(), Raylib.GetScreenHeight(), Shade);
        var won = summary.Outcome == RunOutcome.Won;
        var place = Place(summary);
        MenuView.DrawTitle(won ? "VICTORY" : "YOU DIED", place.Heading, EndScreenLayout.TitleSize, won ? Victory : Died);

        var centre = Raylib.GetScreenWidth() / 2;
        var y = place.StatsTop;
        var rows = EndScreenRows.For(summary);
        var first = InventoryItems.First(menu.FirstRow, rows.Count, place.RowsShown);
        foreach (var row in rows.Skip(first).Take(place.RowsShown))
        {
            foreach (var cell in row)
            {
                PixelText.Draw(cell.Label, centre + cell.Left, y, EndScreenLayout.FontSize, Label);
                var right = centre + cell.Right;
                PixelText.Draw(cell.Value, right - PixelText.Measure(cell.Value, EndScreenLayout.FontSize), y, EndScreenLayout.FontSize, Value);
            }

            y += place.LineHeight;
        }

        MenuArt.DrawScrollBar(EndScreenLayout.ScrollBar(place, Raylib.GetScreenWidth(), rows.Count, first));
        menu.Draw(Items, place.Buttons);
    }
}
