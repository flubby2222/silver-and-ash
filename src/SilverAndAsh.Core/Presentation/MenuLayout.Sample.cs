namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The sample page (issue #1669): the Bausteine of <see cref="Blocks"/> together on one window, to copy from. It is no
/// menu of the game - only the photo scene "menu-sample" shows it.
/// </summary>
public sealed partial class MenuLayout
{
    /// <summary>The entries of the sample page's list.</summary>
    public static readonly IReadOnlyList<string> SampleItems = ["First", "Second", "Third", "Back"];

    private const int SampleHeadingTop = 10;    // under the upper edge of the board
    private const int SampleCaptionTop = 56;
    private const int SampleContentTop = 80;

    /// <summary>
    /// The sample page: list, niches and window side by side on the board. It comes as an <see cref="EquipmentPage"/>
    /// without places of the hands, because the texts of the window (<see cref="Window"/>) and the pictures in the niches
    /// (<see cref="NichePicture"/>) still ask for one.
    /// </summary>
    public EquipmentPage Sample(MenuCanvas canvas, int selected)
    {
        var board = ShrineBoard(canvas);
        var left = board.X + ShrinePadding;
        var gridWidth = NicheGrid(0, 0)[^1].Right;
        var windowWidth = DetailWindow(0, 0).Width;
        var gap = MathF.Floor((board.Width - (2 * ShrinePadding) - ListWidth - gridWidth - windowWidth) / 2);
        var top = board.Y + SampleContentTop;
        var niches = NicheGrid(left + ListWidth + gap, top);
        var window = DetailWindow(board.Right - ShrinePadding - windowWidth, top);
        var listCentre = left + (ListWidth / 2);

        var blocks = NewWindow();
        blocks.AddBoard(board);
        blocks.List(SampleItems, listCentre, top, selected);
        blocks.Heading("Sample", board.CentreX, board.Y + SampleHeadingTop);
        blocks.Caption("LIST", (int)left, (int)board.Y + SampleCaptionTop);
        blocks.Caption("PIECES", (int)niches[0].X, (int)board.Y + SampleCaptionTop);
        blocks.Hint("Esc: back", listCentre, board);
        return new EquipmentPage(blocks.Build(), Hands: [], Bag: niches, Items: niches, window);
    }
}
