namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The Bausteine a new window is put together from in the accepted style (issue #1669, docs/design/neue-menues.md):
/// board or arched panel, heading with its silver rule, list with the lance, hint, the niches of the items and the
/// window for the chosen piece. Content and arrangement are free; the look comes from here, with the measures the
/// windows of the game already use.
/// </summary>
public sealed partial class MenuLayout
{
    /// <summary>Width of a list entry and of the lance around it.</summary>
    public const int ListWidth = ColumnCursorWidth;

    /// <summary>Distance between two list entries, as in the pause menu (the title screen uses <see cref="RowPitch"/>).</summary>
    public const int ListPitch = PauseRowPitch;

    /// <summary>How far the middle of the silver rule lies under the top of its heading.</summary>
    public const int RuleBelowHeading = 34;

    /// <summary>How far the top of a hint lies above the lower edge of its panel.</summary>
    public const int HintAboveBottom = 28;

    /// <summary>
    /// The niches in view, built like the items of the inventory: <see cref="ItemColumns"/> by
    /// <see cref="ItemRowsShown"/> from <paramref name="left"/>, <paramref name="top"/>. Which piece stands in which niche
    /// after scrolling says <see cref="ItemIn"/>.
    /// </summary>
    public static IReadOnlyList<MenuRect> NicheGrid(float left, float top) =>
        Enumerable.Range(0, ItemColumns * ItemRowsShown)
            .Select(i => new MenuRect(
                left + (i % ItemColumns * NicheStepX), top + (i / ItemColumns * NicheStepY), NicheWidth, NicheHeight))
            .ToArray();

    /// <summary>The width of the picture of an item in its niche, in pixels; four to three.</summary>
    public const int ItemPictureWidth = 52;

    /// <summary>
    /// Where the picture of an item stands in <paramref name="niche"/> of <see cref="NicheGrid"/>: in its middle, on
    /// whole pixels, as in the inventory.
    /// </summary>
    public static MenuRect ItemPicture(MenuRect niche)
    {
        const int height = ItemPictureWidth * 3 / 4;
        return new MenuRect(
            MathF.Floor(niche.CentreX) - (ItemPictureWidth / 2), MathF.Floor(niche.CentreY) - (height / 2),
            ItemPictureWidth, height);
    }

    /// <summary>The arched window for the chosen piece, as large as the inventory's (the sprite "window").</summary>
    public static MenuRect DetailWindow(float left, float top) => new(left, top, WindowWidth, WindowHeight);

    /// <summary>Starts the drawing list of a new window: each call adds to it, in drawing order.</summary>
    public Blocks NewWindow() => new(this);

    /// <summary>The Bausteine of one window; <see cref="Build"/> gives what <c>MenuArt.Draw</c> draws.</summary>
    public sealed class Blocks
    {
        private readonly MenuLayout _layout;
        private readonly Builder _picture;
        private float? _life;

        internal Blocks(MenuLayout layout)
        {
            _layout = layout;
            _picture = new Builder(layout);
        }

        /// <summary>
        /// A panel with the pointed arch; <paramref name="body"/> is its straight part. Only the widths the atlas has a
        /// head for (<c>tools/menu/menue_tafel.py</c>).
        /// </summary>
        public void AddArched(MenuRect body) => _picture.Panels.Add(Arched(body));

        /// <summary>The wide riveted board of the inventory, for more than a column.</summary>
        public void AddBoard(MenuRect body) => _picture.Panels.Add(new MenuPanel(body, Gable: false) { Board = true });

        /// <summary>The heading (3x) centred on <paramref name="centreX"/>, the silver rule under it.</summary>
        public void Heading(string text, float centreX, float top)
        {
            _picture.Centred(text, centreX, top, 3, MenuTextColor.Main);
            _picture.Rule(centreX, top + RuleBelowHeading);
        }

        /// <summary>The quiet word over a part of the window (2x), as "IN HAND" in the inventory.</summary>
        public void Caption(string text, int left, int top) => _picture.Text(text, left, top, 2, MenuTextColor.Quiet);

        /// <summary>
        /// Entries one under the other (2x), centred on <paramref name="centreX"/>, the lance around
        /// <paramref name="selected"/>; they are the rows the mouse points at.
        /// </summary>
        public void List(IReadOnlyList<string> items, float centreX, float top, int selected, int pitch = ListPitch)
        {
            ArgumentNullException.ThrowIfNull(items);
            for (var i = 0; i < items.Count; i++)
            {
                var row = new MenuRect(centreX - (ListWidth / 2), top + (i * pitch), ListWidth, CursorHeight);
                _layout.Entry(_picture, row, items[i], i == selected);
            }
        }

        /// <summary>The quiet hint (1x) over the lower edge of <paramref name="body"/>, centred on <paramref name="centreX"/>.</summary>
        public void Hint(string text, float centreX, MenuRect body) =>
            _picture.Centred(text, centreX, body.Bottom - HintAboveBottom, 1, MenuTextColor.Quiet);

        /// <summary>A player's life in the windows in the arch of the first panel.</summary>
        public void Life(float share) => _life = Math.Clamp(share, 0f, 1f);

        /// <summary>The drawing list so far.</summary>
        public MenuPicture Build() => _picture.Build() with { Life = _life };
    }
}
