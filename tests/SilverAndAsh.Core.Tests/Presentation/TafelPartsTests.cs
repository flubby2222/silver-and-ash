using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The arched panel every window is built from (issue #1631): the parts of <c>assets/menu/menu_tafel.json</c> and where
/// the windows put them. The frame is composed from the real picture, so a text on the metal or outside the panel is
/// found in its pixels.
/// </summary>
public class TafelPartsTests
{
    private const byte Fill = 204; // the dark ground of a panel: 80 % opaque

    private static readonly TafelParts Tafel = Read("menu_tafel");
    private static readonly TafelParts Fine = Read("menu_tafel_x2");
    private static readonly (int Width, int Height, byte[] Rgba) Picture =
        TestPng.Read(RepositoryFiles.Find("assets/menu/" + Fine.Image));
    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));
    private static readonly MenuLayout Layout = new(Font.Width, Font.CapHeight, MenuLayout.SheetMargin);
    private static readonly TravelLayout Travel = new(Font.Width, Font.CapHeight);
    private static readonly IReadOnlyList<Teleporter> Teleporters = new GameWorld(
        LevelParser.Parse("#####\n#.P.#\n#...#\n#...#\n#...#\n#...#\n#####"),
        1,
        Balance.Default,
        teleporters: [new(2, 1, 0, TeleporterSite.Start), new(2, 4, 0, TeleporterSite.BossGate)]).Teleporters;

    private static readonly string[] Screens = ["title", "pause", "quit", "settings", "settings-full", "travel"];

    public static TheoryData<string, int, int> ScreensAndWindows
    {
        get
        {
            var data = new TheoryData<string, int, int>();
            foreach (var screen in Screens)
            {
                foreach (var (width, height) in new[] { (854, 480), (1920, 1080), (1280, 800), (1280, 1024), (2240, 960), (600, 900) })
                {
                    data.Add(screen, width, height);
                }
            }

            return data;
        }
    }

    [Theory]
    [InlineData("menu_tafel", 1)]
    [InlineData("menu_tafel_x2", 2)]
    public void Every_part_lies_in_its_picture(string name, int scale)
    {
        var tafel = Read(name);
        var (width, height, _) = TestPng.Read(RepositoryFiles.Find("assets/menu/" + tafel.Image));
        var atlas = new MenuRect(0, 0, width, height);
        var sources = new[] { 240, 454, 654 }
            .SelectMany(w => tafel.Panel(new MenuRect(10, 200, w, 400)).Select(piece => piece.Source))
            .Concat(tafel.Rule(new MenuRect(0, 0, 180, 3)).Select(piece => piece.Source))
            .Concat(tafel.Life(new MenuRect(10, 200, 240, 300), 1f).Select(piece => piece.Source))
            .ToList();

        Assert.Equal(scale, tafel.Scale);
        Assert.Equal(4, tafel.Windows);
        Assert.All(sources, source => Assert.True(atlas.Encloses(source), $"{source} lies outside {atlas}"));
    }

    [Theory]
    [MemberData(nameof(ScreensAndWindows))]
    public void Every_window_but_the_inventory_has_the_arched_panel_and_it_lies_on_the_canvas(string screen, int windowWidth, int windowHeight)
    {
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var panel = Assert.Single(Screen(screen, canvas).Panels);

        Assert.True(panel.Arched, $"{screen} still has the old frame");
        Assert.False(panel.Gable);
        foreach (var piece in Fine.Panel(panel.Rect))
        {
            Assert.True(canvas.Bounds.Encloses(piece.Target), $"{piece.Target} leaves the canvas");
        }
    }

    [Fact]
    public void The_inventory_and_the_map_keep_their_panel()
    {
        var canvas = MenuCanvas.For(854, 480);

        Assert.All(Layout.Equipment(canvas).Frame.Panels, panel => Assert.False(panel.Arched));
        Assert.All(Layout.Map(canvas).Frame.Panels, panel => Assert.False(panel.Arched));
    }

    [Theory]
    [MemberData(nameof(ScreensAndWindows))]
    public void No_text_and_no_row_touches_the_frame_or_leaves_it(string screen, int windowWidth, int windowHeight)
    {
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var picture = Screen(screen, canvas);
        var alpha = Compose(Fine.Panel(picture.Panels.Single().Rect), canvas);

        foreach (var text in picture.Texts.Where(text => !text.Text.StartsWith('v')))
        {
            AssertOnTheGround(alpha, canvas, Layout.Bounds(text), $"'{text.Text}'");
        }

        // The rows of a menu are what the mouse hits and where the selection is drawn.
        foreach (var row in picture.Rows)
        {
            AssertOnTheGround(alpha, canvas, row, $"row {row}");
        }

        foreach (var rule in picture.Rules)
        {
            Assert.All(picture.Texts, text => Assert.False(rule.Overlaps(Layout.Bounds(text)), $"the rule crosses '{text.Text}'"));
            Assert.All(picture.Rows, row => Assert.False(rule.Overlaps(row), $"the rule crosses the row {row}"));
        }
    }

    [Theory]
    [InlineData(292, 1)] // the Esc menu
    [InlineData(196, 1)] // the title
    [InlineData(176, 0)] // the question before quitting
    [InlineData(456, 3)] // the settings
    [InlineData(388, 2)] // the travel window
    public void The_straight_sides_have_a_rivet_about_every_130_units(int height, int pairs)
    {
        var body = new MenuRect(100, 200, 240, height);
        var pieces = Tafel.Panel(body);

        Assert.Equal(3 + (2 * pairs), pieces.Count);
        for (var i = 0; i < pairs; i++)
        {
            var left = pieces[3 + (2 * i)].Target;
            var right = pieces[4 + (2 * i)].Target;
            Assert.Equal(left.CentreY, right.CentreY);
            Assert.Equal(body.Y + (height * (i + 1) / (float)(pairs + 1)), left.CentreY, 0.5f);
            Assert.True(left.Contains(new(body.X + 2, left.CentreY)) && right.Contains(new(body.Right - 2, right.CentreY)));
        }
    }

    [Theory]
    [InlineData(240, 176)]
    [InlineData(454, 456)]
    [InlineData(654, 388)]
    public void Head_line_and_foot_join_without_a_gap(int width, int height)
    {
        var body = new MenuRect(100, 200, width, height);
        var pieces = Fine.Panel(body);
        var (head, waist, foot) = (pieces[0].Target, pieces[1].Target, pieces[2].Target);

        Assert.Equal(head.Bottom, waist.Y);
        Assert.Equal(waist.Bottom, foot.Y);
        Assert.Equal(head.Width, waist.Width);
        Assert.Equal(foot.Width, waist.Width);
        Assert.Equal(body.CentreX, head.CentreX);
        Assert.InRange(foot.Bottom - body.Bottom, 0f, 2f);
    }

    [Fact]
    public void A_width_without_a_head_and_a_body_too_low_are_refused()
    {
        Assert.Throws<KeyNotFoundException>(() => Tafel.Panel(new MenuRect(0, 0, 300, 200)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Tafel.Panel(new MenuRect(0, 0, 240, 20)));
    }

    // The wide board of the equipment page (issue #1768): the canvases of the windows above.
    public static TheoryData<int, int> Windows
    {
        get
        {
            var data = new TheoryData<int, int>();
            foreach (var (width, height) in new[] { (854, 480), (1920, 1080), (1280, 800), (1280, 1024), (2240, 960), (600, 900) })
            {
                data.Add(width, height);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_board_of_the_equipment_page_is_closed_under_every_pixel_and_lies_on_the_canvas(int windowWidth, int windowHeight)
    {
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var body = EquipmentBoard(canvas);
        var pieces = Fine.Board(body);
        var alpha = Compose(pieces, canvas);

        Assert.All(pieces, piece => Assert.True(canvas.Bounds.Encloses(piece.Target), $"{piece.Target} leaves the canvas"));
        // The outermost unit is the picture's clear margin and the corners are cut; everywhere else there is metal or ground.
        const float Cut = 17f;
        for (var y = (int)((body.Y + 1) * 2); y < (int)((body.Bottom - 1) * 2); y++)
        {
            var besideCorner = y < (body.Y + Cut) * 2 || y >= (body.Bottom - Cut) * 2;
            var (from, to) = besideCorner ? (body.X + Cut, body.Right - Cut) : (body.X + 1, body.Right - 1);
            for (var x = (int)(from * 2); x < (int)(to * 2); x++)
            {
                Assert.True(alpha[y, x] >= Fill - 2, $"A hole in the board at {x / 2f}, {y / 2f} (alpha {alpha[y, x]})");
            }
        }

        // Inside the frame it is the dark ground, nothing else.
        AssertOnTheGround(alpha, canvas, new MenuRect(body.X + 8, body.Y + Cut, body.Width - 16, body.Height - (2 * Cut)), "the board");
        AssertOnTheGround(alpha, canvas, new MenuRect(body.X + Cut, body.Y + 8, body.Width - (2 * Cut), body.Height - 16), "the board");
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_edges_of_the_board_run_from_corner_to_corner(int windowWidth, int windowHeight)
    {
        var body = EquipmentBoard(MenuCanvas.For(windowWidth, windowHeight));
        var targets = Fine.Board(body).Take(9).Select(piece => piece.Target).ToList();
        var (centre, top, bottom, left, right) = (targets[0], targets[1], targets[2], targets[3], targets[4]);
        var (topLeft, topRight, bottomLeft, bottomRight) = (targets[5], targets[6], targets[7], targets[8]);

        Assert.Equal((topLeft.Right, topRight.X), (top.X, top.Right));
        Assert.Equal((bottomLeft.Right, bottomRight.X), (bottom.X, bottom.Right));
        Assert.Equal((topLeft.Bottom, bottomLeft.Y), (left.Y, left.Bottom));
        Assert.Equal((topRight.Bottom, bottomRight.Y), (right.Y, right.Bottom));
        Assert.Equal((left.Right, right.X, top.Bottom, bottom.Y), (centre.X, centre.Right, centre.Y, centre.Bottom));
        // The corners are drawn 1:1.
        Assert.All(new[] { topLeft, topRight, bottomLeft, bottomRight }, corner => Assert.Equal((18f, 18f), (corner.Width, corner.Height)));
    }

    [Theory]
    [InlineData(854, 480, 5)]
    [InlineData(600, 900, 4)]
    [InlineData(2240, 960, 7)]
    public void The_board_has_a_rivet_about_every_130_units_on_all_four_sides(int windowWidth, int windowHeight, int along)
    {
        const int Down = 2; // the board is always 380 units high: three stretches
        var body = EquipmentBoard(MenuCanvas.For(windowWidth, windowHeight));
        var rivets = Tafel.Board(body).Skip(9).Select(piece => piece.Target).ToList();

        Assert.Equal(2 * (along + Down), rivets.Count);
        for (var i = 0; i < along; i++)
        {
            var (top, bottom) = (rivets[2 * i], rivets[(2 * i) + 1]);
            var x = body.X + (body.Width * (i + 1) / (along + 1));
            Assert.Equal(x, top.CentreX, 0.5f);
            Assert.Equal(top.CentreX, bottom.CentreX);
            Assert.True(top.Contains(new(top.CentreX, body.Y + 2)) && bottom.Contains(new(bottom.CentreX, body.Bottom - 2)));
        }

        for (var i = 0; i < Down; i++)
        {
            var (left, right) = (rivets[(2 * along) + (2 * i)], rivets[(2 * along) + (2 * i) + 1]);
            Assert.Equal(body.Y + (body.Height * (i + 1) / (Down + 1)), left.CentreY, 0.5f);
            Assert.Equal(left.CentreY, right.CentreY);
            Assert.True(left.Contains(new(body.X + 2, left.CentreY)) && right.Contains(new(body.Right - 2, right.CentreY)));
        }
    }

    [Theory]
    [InlineData("menu_tafel")]
    [InlineData("menu_tafel_x2")]
    public void A_board_takes_its_corners_and_no_less(string name)
    {
        var tafel = Read(name);
        var (width, height, _) = TestPng.Read(RepositoryFiles.Find("assets/menu/" + tafel.Image));
        var atlas = new MenuRect(0, 0, width, height);

        Assert.All(tafel.Board(new MenuRect(10, 10, 400, 380)), piece => Assert.True(atlas.Encloses(piece.Source), $"{piece.Source} lies outside {atlas}"));
        Assert.Equal(9, tafel.Board(new MenuRect(10, 10, 32, 32)).Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => tafel.Board(new MenuRect(10, 10, 31, 380)));
        Assert.Throws<ArgumentOutOfRangeException>(() => tafel.Board(new MenuRect(10, 10, 400, 31)));
    }

    [Theory]
    [InlineData(1f, new[] { 1f, 1f, 1f, 1f })]
    [InlineData(0.75f, new[] { 1f, 1f, 1f, 0f })]
    [InlineData(0.6f, new[] { 1f, 1f, 0.4f, 0f })]
    [InlineData(0.2f, new[] { 0.8f, 0f, 0f, 0f })]
    [InlineData(0f, new[] { 0f, 0f, 0f, 0f })]
    public void Each_window_stands_for_a_quarter_of_the_life_and_fills_from_below(float share, float[] fills)
    {
        var body = new MenuRect(100, 200, 240, 292);
        var pieces = Fine.Life(body, share);
        var full = Fine.Life(body, 1f);

        Assert.Equal(1 + fills.Count(fill => fill > 0f), pieces.Count);
        for (var i = 0; i < fills.Length; i++)
        {
            Assert.Equal(fills[i], Fine.Fill(share, i), 0.001f);
        }

        var drawn = 1;
        for (var i = 0; i < fills.Length; i++)
        {
            if (fills[i] <= 0f)
            {
                continue;
            }

            var piece = pieces[drawn++];
            var whole = full[i + 1];
            Assert.Equal(whole.Target.Bottom, piece.Target.Bottom, 0.01f);
            // The glass is cut, not the frame below it: the cut lies the missing part of the glass lower (rim 2.6).
            Assert.Equal((whole.Target.Height - (2 * 2.6f)) * (1f - fills[i]), piece.Target.Y - whole.Target.Y, 3f);
        }
    }

    [Fact]
    public void The_Esc_menu_shows_the_life_it_is_given_in_the_arch_over_its_heading()
    {
        var canvas = MenuCanvas.For(854, 480);
        var picture = Layout.Pause(canvas, 0, 0.3f);
        var body = picture.Panels.Single().Rect;
        var alpha = Compose(Fine.Panel(body), canvas);
        var windows = Fine.Life(body, 1f)[0].Target;
        var heading = picture.Texts.Single(text => text.Text == "Paused");

        Assert.Equal(0.3f, picture.Life);
        Assert.Null(Layout.Title(canvas, 0, "1.0").Life);
        Assert.Null(Layout.Quit(canvas, 0).Life);
        Assert.True(windows.Bottom <= heading.Top, $"the windows {windows} reach into the heading");
        AssertOnTheGround(alpha, canvas, windows, "the life windows");
        Assert.True(body.Right < canvas.Width / 2f, "the panel leaves the middle of the picture to the game");
    }

    [Fact]
    public void A_row_too_low_for_the_large_selection_takes_the_small_one()
    {
        var parts = MenuParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/menu/menu_parts.json")));

        Assert.Equal(parts["cursor"].Y, parts.Cursor(new MenuRect(0, 0, 208, 36))[0].Source.Y);
        Assert.Equal(parts["cursor_small"].Y, parts.Cursor(new MenuRect(0, 0, 426, 28))[0].Source.Y);
        Assert.Equal(parts["cursor_small"].Height, parts.Cursor(new MenuRect(0, 0, 426, 28))[0].Target.Height);
        // Both lie on one line of the picture: only the column tells them apart.
        Assert.Equal(parts["cursor"].X, parts.Cursor(new MenuRect(0, 0, 208, 36))[0].Source.X);
        Assert.Equal(parts["cursor_small"].X, parts.Cursor(new MenuRect(0, 0, 426, 28))[0].Source.X);
    }

    // The rectangle the game hands to Board: the one panel of the equipment page that asks for it.
    private static MenuRect EquipmentBoard(MenuCanvas canvas) =>
        Layout.Equipment(canvas).Frame.Panels.Single(panel => panel.Board).Rect;

    private static TafelParts Read(string name) =>
        TafelParts.Parse(File.ReadAllText(RepositoryFiles.Find($"assets/menu/{name}.json")));

    private static MenuPicture Screen(string name, MenuCanvas canvas) => name switch
    {
        "title" => Layout.Title(canvas, 0, "0.9.0-dev+4f2a1c3"),
        "pause" => Layout.Pause(canvas, 0),
        "quit" => Layout.Quit(canvas, 0),
        "settings" => Layout.Settings(canvas, 0, new GameSettings()),
        // Turned to its end, so that the display - the last setting - is among what is checked (issue #1030).
        "settings-full" => Layout.Settings(canvas, MenuLayout.SettingsLabels.ToList().IndexOf("Display"),
            new GameSettings { FullScreen = true, MouseSensitivity = GameSettings.MaxMouseSensitivity, MasterVolume = 1f }),
        _ => Travel.Page(canvas,
            [new TravelChoice(Teleporters[0], TravelState.Here), new TravelChoice(Teleporters[1], TravelState.Ready)],
            Teleporters[1].Id, [(1, 1), (2, 2), (3, 5)]).Frame,
    };

    // The alpha of a panel drawn at double size, piece over piece as the window draws them.
    private static byte[,] Compose(IReadOnlyList<MenuPiece> pieces, MenuCanvas canvas)
    {
        var alpha = new byte[canvas.Height * 2, canvas.Width * 2];
        foreach (var (source, target) in pieces.Select(piece => (piece.Source, piece.Target)))
        {
            for (var y = (int)(target.Y * 2); y < (int)(target.Bottom * 2); y++)
            {
                for (var x = (int)(target.X * 2); x < (int)(target.Right * 2); x++)
                {
                    var sx = (int)(source.X + ((x + 0.5f - (target.X * 2)) * source.Width / (target.Width * 2)));
                    var sy = (int)(source.Y + ((y + 0.5f - (target.Y * 2)) * source.Height / (target.Height * 2)));
                    var over = Picture.Rgba[(((sy * Picture.Width) + sx) * 4) + 3];
                    alpha[y, x] = (byte)(over + (alpha[y, x] * (255 - over) / 255));
                }
            }
        }

        return alpha;
    }

    // Every pixel under rect is the dark ground of the panel: not the metal, not the shadow lines, not outside.
    private static void AssertOnTheGround(byte[,] alpha, MenuCanvas canvas, MenuRect rect, string what)
    {
        Assert.True(canvas.Bounds.Encloses(rect), $"{what} leaves the canvas");
        for (var y = (int)(rect.Y * 2); y < (int)(rect.Bottom * 2); y++)
        {
            for (var x = (int)(rect.X * 2); x < (int)(rect.Right * 2); x++)
            {
                if (Math.Abs(alpha[y, x] - Fill) > 2)
                {
                    Assert.Fail($"{what} is not on the ground of the panel at {x / 2f}, {y / 2f} (alpha {alpha[y, x]})");
                }
            }
        }
    }
}
