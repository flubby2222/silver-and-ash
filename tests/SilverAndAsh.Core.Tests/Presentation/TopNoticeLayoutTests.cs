using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Logging;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The two notices at the top of the window - the GIF after F9 and the name of the sound pack after K - against everything
/// that can lie under them, computed with the real layouts of Core for the common window sizes (issue #1428). The notices
/// come from the real switches, frame by frame; only their centring and the shadow are written down here as the Game
/// project draws them.
/// </summary>
public sealed class TopNoticeLayoutTests : IDisposable
{
    private const float At60 = 1f / 60f;

    // The shadow of the two notices, down and right.
    private const int Shadow = 2;

    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly HudLayout Hud = new(
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), Font);

    private static readonly MenuParts Parts =
        MenuParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/menu/menu_parts.json")));

    private static readonly MenuLayout Menu = MenuLayout.For(Font, Hud);

    // The arch over a window's panel (issue #1631): it can lie under a notice like the panel itself.
    private static readonly TafelParts Tafel =
        TafelParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/menu/menu_tafel.json")));

    private readonly TemporaryDirectory folder = new();

    private readonly record struct Notices(string? Headline, string? Detail, string? Name);

    // What can lie under a notice: a writing, or a box, button or picture without one in this rectangle.
    private readonly record struct Under(string What, bool IsText, MenuRect Rect);

    // What the game knows about a screen, which decides where the notices go (ClipNoticeLayout).
    private readonly record struct Situation(bool MenuOpen, bool SettingsPage, bool RunOver);

    private static Situation SituationOf(string screen) => screen switch
    {
        "pause" or "quit" => new Situation(MenuOpen: true, SettingsPage: false, RunOver: false),
        "settings" => new Situation(MenuOpen: true, SettingsPage: true, RunOver: false),
        "end" => new Situation(MenuOpen: false, SettingsPage: false, RunOver: true),
        _ => new Situation(MenuOpen: false, SettingsPage: false, RunOver: false),
    };

    public static TheoryData<int, int> Windows => new()
    {
        { 640, 360 }, { 854, 480 }, { 1280, 720 }, { 1920, 1080 }, { 2560, 1440 }, { 3440, 1440 },
        // 4:3, where the notice after F9 lay on "Settings" (issue #1436).
        { 640, 480 }, { 800, 600 }, { 1024, 768 },
        // 3:2 and 16:10, between 4:3 and 16:9 (review of #1437).
        { 704, 480 }, { 900, 600 }, { 960, 640 }, { 1024, 680 }, { 1080, 720 }, { 1440, 960 }, { 1280, 800 },
    };

    public void Dispose() => folder.Dispose();

    [Theory]
    [MemberData(nameof(Windows))]
    public void No_notice_covers_Paused_Quit_or_the_end_screen(int width, int height)
    {
        var screens = Screens(width, height);

        foreach (var notices in Play())
        {
            foreach (var screen in new[] { "pause", "quit", "end" })
            {
                foreach (var (name, rect) in Placed(notices, width, height, SituationOf(screen)))
                {
                    foreach (var thing in screens[screen])
                    {
                        Assert.False(rect.Overlaps(thing.Rect), $"{name} {rect} lies on '{thing.What}' of the screen '{screen}' {thing.Rect}");
                    }
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void No_notice_covers_the_heading_of_the_settings_page(int width, int height)
    {
        var heading = Assert.Single(Screens(width, height)["settings"], thing => thing is { What: "Settings", IsText: true });

        foreach (var notices in Play())
        {
            foreach (var (name, rect) in Placed(notices, width, height, SituationOf("settings")))
            {
                // Issue #1631: at 704x480 the short notice after F9 has room neither over nor under the lower heading.
                var allowed = width == 704 && height == 480 && name == "gif";

                Assert.False(!allowed && rect.Overlaps(heading.Rect), $"{name} {rect} lies on the heading 'Settings' {heading.Rect}");
            }
        }
    }

    // Issue #1461: the low wide windows in which the end screen closes up, its heading higher than before.
    [Theory]
    [InlineData(813, 457)]
    [InlineData(960, 540)]
    [InlineData(1280, 600)]
    [InlineData(1147, 645)]
    public void No_notice_covers_the_closed_up_end_screen_of_a_low_wide_window(int width, int height)
    {
        var end = Screens(width, height)["end"];

        foreach (var notices in Play())
        {
            foreach (var (name, rect) in Placed(notices, width, height, SituationOf("end")))
            {
                foreach (var thing in end)
                {
                    Assert.False(rect.Overlaps(thing.Rect), $"{name} {rect} lies on '{thing.What}' {thing.Rect}");
                }
            }
        }
    }

    // Issue #1436: in the wide windows, and in a 5:4 one with the heading low enough, the notice keeps the line it had.
    [Theory]
    [MemberData(nameof(WindowsWithRoomOverTheSettings))]
    public void On_the_settings_page_the_notice_after_F9_keeps_its_line_where_it_misses_the_heading(int width, int height)
    {
        var pictureWidth = PictureWidth.For(width, height, CameraFrame.PictureHeight);

        Assert.Equal(
            ClipNoticeLayout.Top(Hud, pictureWidth, CameraFrame.PictureHeight, width, height),
            SettingsNoticeTop(width, height));
    }

    [Theory]
    [InlineData(640, 480, 2)]
    [InlineData(800, 600, 2)]
    [InlineData(1024, 768, 2)]
    public void On_the_settings_page_of_a_4_to_3_window_the_notice_after_F9_stands_above_the_heading(
        int width, int height, int top) =>
        Assert.Equal(top, SettingsNoticeTop(width, height));

    // Issue #1631: with the heading lower there is room over it in these 3:2 windows too.
    [Theory]
    [InlineData(1080, 720, 2)]
    [InlineData(1200, 800, 2)]
    public void On_the_settings_page_of_a_3_to_2_window_the_notice_after_F9_stands_above_the_heading(
        int width, int height, int top) =>
        Assert.Equal(top, SettingsNoticeTop(width, height));

    public static TheoryData<int, int> WindowsWithRoomOverTheSettings => new()
    {
        { 640, 360 }, { 854, 480 }, { 1280, 720 }, { 1920, 1080 }, { 2560, 1440 }, { 3440, 1440 }, { 1280, 1024 },
    };

    private static int SettingsNoticeTop(
        int width, int height, bool menuOpen = true, bool settingsPage = true, bool runOver = false)
    {
        var canvas = MenuCanvas.For(width, height);
        return ClipNoticeLayout.ClipNoticeTop(
            Hud, PictureWidth.For(width, height, CameraFrame.PictureHeight), CameraFrame.PictureHeight, width, height,
            menuOpen, settingsPage, runOver, Menu.SettingsHeading(canvas), Menu.SettingsFirstRow(canvas));
    }

    // Where there is no room over the heading, the notice moves right under it and ends over "Mouse sensitivity". Since the
    // heading stands lower (issue #1631) that is so in windows of about 3:2 with less room over it than 1080x720 has.
    [Theory]
    [InlineData(916, 604, 66)]
    [InlineData(1200, 760, 72)]
    public void On_the_settings_page_of_a_3_to_2_window_without_room_above_the_notice_stands_under_the_heading(
        int width, int height, int top) =>
        Assert.Equal(top, SettingsNoticeTop(width, height));

    // Only the open settings page of a running game moves the notice: a closed menu left on that page keeps the line under
    // the boss frame, and the end screen keeps the upper edge (review of #1437).
    [Theory]
    [InlineData(800, 600, false, false, 48)]
    [InlineData(640, 480, true, true, 2)]
    [InlineData(1280, 800, true, true, 2)]
    public void Without_an_open_menu_or_after_the_run_the_heading_moves_nothing(
        int width, int height, bool menuOpen, bool runOver, int top) =>
        Assert.Equal(top, SettingsNoticeTop(width, height, menuOpen, settingsPage: true, runOver));

    // Every window narrower than 16:9 in steps of 4 pixels. The heading is free - except in a small window with room
    // neither over nor under it, where the notice keeps the line it had. Such a window is narrower than 964 and lower than
    // 666 pixels. A notice that moved under the heading ends over the first row.
    [Fact]
    public void In_every_narrower_window_the_notice_misses_the_heading_where_there_is_room_for_it()
    {
        var narrower =
            from width in Enumerable.Range(0, 561).Select(step => 320 + (step * 4))
            from height in Enumerable.Range(0, 301).Select(step => 240 + (step * 4))
            where height * 16 > width * 9
            select (width, height);
        var windows = 0;
        var withoutRoom = 0;
        foreach (var (width, height) in narrower)
        {
            windows++;
            var canvas = MenuCanvas.For(width, height);
            var heading = Menu.SettingsHeading(canvas);
            var row = Menu.SettingsFirstRow(canvas);
            var under = ClipNoticeLayout.Top(
                Hud, PictureWidth.For(width, height, CameraFrame.PictureHeight), CameraFrame.PictureHeight, width, height);
            var top = SettingsNoticeTop(width, height);
            var size = $"{width}x{height}";
            var onHeading = top + ClipNoticeLayout.LettersTop < heading.Bottom
                && top + ClipNoticeLayout.LettersBottom > heading.Y;

            Assert.True(top + ClipNoticeLayout.LettersTop >= 0, $"{size}: the letters leave the window");
            if (onHeading)
            {
                withoutRoom++;
                Assert.True(top == under, $"{size}: the notice moved onto the heading");
                Assert.True(width < 964 && height < 666, $"{size}: the notice covers the heading");
            }
            else if (top > under)
            {
                Assert.True(top + ClipNoticeLayout.LettersBottom <= row.Y, $"{size}: the notice lies on the first row");
            }
        }

        Assert.Equal(88427, windows);
        Assert.True(withoutRoom > 0, "no window without room: the exception above can go");
    }

    // The two constants of the layout are those of the font.
    [Fact]
    public void The_letters_of_the_notice_after_F9_lie_where_the_font_puts_them()
    {
        var detail = ClipNoticeLayout.HeadlineSize + ClipNoticeLayout.LineGap + Font.TopOffset(ClipNoticeLayout.DetailSize);
        var cap = Font.CapHeight * PixelFont.ScaleFor(ClipNoticeLayout.DetailSize);

        Assert.Equal(ClipNoticeLayout.LettersTop, Font.TopOffset(ClipNoticeLayout.HeadlineSize));
        Assert.Equal(ClipNoticeLayout.LettersBottom, detail + cap + Shadow);
    }

    [Theory]
    [InlineData(false, false, false, false, false)]
    [InlineData(true, false, false, true, true)] // Paused, Quit?
    [InlineData(true, true, false, false, true)] // Settings: the notice after F9 keeps its line under the heading.
    [InlineData(false, false, true, true, true)] // The end screen.
    [InlineData(false, true, false, false, false)] // A closed menu that was left on its settings page.
    public void The_screen_decides_which_notice_goes_to_the_upper_edge(
        bool menuOpen, bool settingsPage, bool runOver, bool clipNotice, bool soundPack)
    {
        Assert.Equal(clipNotice, ClipNoticeLayout.ClipNoticeOverMenu(menuOpen, settingsPage, runOver));
        Assert.Equal(soundPack, ClipNoticeLayout.SoundPackOverMenu(menuOpen, runOver));
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_two_notices_never_cover_each_other(int width, int height)
    {
        foreach (var screen in new[] { "hud", "pause", "settings", "end" })
        {
            foreach (var notices in Play())
            {
                var placed = Placed(notices, width, height, SituationOf(screen));
                foreach (var (name, rect) in placed.Where(line => line.Name == "name"))
                {
                    foreach (var (other, under) in placed.Where(line => line.Name != "name"))
                    {
                        Assert.False(rect.Overlaps(under), $"{name} {rect} lies on {other} {under} on the screen '{screen}'");
                    }
                }
            }
        }
    }

    // Everything else that a notice covers, written down as "screen:line/kind": what the window sizes leave no room for. A
    // notice that moves, or a layout that grows into one, changes these lists. "path" is the second line of the notice after
    // F9, "text" a writing and "area" a box, button or picture; "hud", "quit" and "end" never appear. "pause" appears only
    // for the tip of the Esc menu's arch, which reaches the upper edge (design "Pause B", issue #1631).
    [Theory]
    [InlineData(640, 360,
        "boons:gif/area boons:gif/text boons:name/area boons:name/text boons:path/area "   // gif: the values panel is a row taller (#1551, #1595)
        + "inventory:gif/area inventory:name/area inventory:path/area inventory:path/text "
        + "map:gif/text map:name/area map:name/text map:path/area map:path/text "
        + "pause:gif/area pause:name/area pause:path/area "
        + "settings:gif/area settings:name/area settings:path/area settings:path/text "   // gif: no text of a tab under it (#1805)
        + "travel:gif/area travel:gif/text travel:name/area travel:name/text travel:path/area travel:path/text")]
    [InlineData(854, 480,
        "boons:name/area boons:path/area boons:path/text "   // path: the values panel is a row taller (#1551, #1595)
        + "inventory:gif/area inventory:name/area inventory:path/area inventory:path/text "
        + "map:gif/area map:gif/text map:name/area map:name/text map:path/area map:path/text "
        + "pause:name/area pause:path/area "
        + "settings:gif/area settings:path/area "   // path: no text of a tab under it (#1805)
        + "travel:gif/area travel:name/area travel:name/text travel:path/area travel:path/text")]
    [InlineData(1280, 720,
        "boons:name/area "   // the values panel is a row taller (#1551)
        + "inventory:gif/area inventory:gif/text inventory:name/area inventory:name/text inventory:path/area "
        + "map:gif/area map:gif/text map:name/area map:path/text "
        + "pause:name/area pause:path/area "
        + "settings:gif/area settings:path/area "
        + "travel:gif/area travel:name/area travel:path/area travel:path/text")]
    [InlineData(1920, 1080,
        "inventory:gif/area inventory:gif/text inventory:name/area inventory:name/text inventory:path/area "
        + "map:gif/area map:name/area map:name/text map:path/area "
        + "pause:path/area "
        + "settings:gif/area settings:path/area "
        + "travel:gif/area travel:name/area travel:path/area travel:path/text")]
    [InlineData(2560, 1440,
        "inventory:gif/area inventory:gif/text inventory:name/area inventory:name/text inventory:path/area "
        + "map:gif/area map:gif/text map:name/area map:name/text map:path/area "
        + "settings:gif/area settings:path/area "
        + "travel:gif/area travel:name/area travel:path/area")]
    [InlineData(3440, 1440,
        "inventory:gif/area inventory:gif/text inventory:name/area inventory:path/area "
        + "map:gif/area map:gif/text map:name/area map:name/text map:path/area "
        + "settings:gif/area settings:path/area "
        + "travel:gif/area travel:name/area travel:path/area")]
    [InlineData(640, 480,
        "boons:name/area "
        + "inventory:gif/area inventory:gif/text inventory:name/area inventory:name/text inventory:path/area inventory:path/text "
        + "map:gif/area map:gif/text map:name/area map:name/text map:path/area map:path/text "
        + "settings:path/area "
        + "travel:gif/area travel:name/area travel:path/area travel:path/text")]
    [InlineData(800, 600,
        "inventory:gif/area inventory:name/area inventory:path/area inventory:path/text "
        + "map:gif/area map:name/area map:name/text map:path/area map:path/text "
        + "travel:name/area travel:path/area")]
    [InlineData(1024, 768,
        "inventory:gif/area inventory:name/area inventory:name/text inventory:path/area inventory:path/text "
        + "map:gif/area map:name/area map:name/text map:path/area map:path/text "
        + "travel:name/area")]
    public void What_the_notices_still_cover_is_written_down(int width, int height, string covered)
    {
        var screens = Screens(width, height, arches: true);
        var found = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var notices in Play())
        {
            foreach (var (screen, things) in screens)
            {
                foreach (var (name, rect) in Placed(notices, width, height, SituationOf(screen)))
                {
                    foreach (var thing in things.Where(thing => rect.Overlaps(thing.Rect)))
                    {
                        found.Add($"{screen}:{name}/{(thing.IsText ? "text" : "area")}");
                    }
                }
            }
        }

        var actual = string.Join(' ', found);
        Assert.True(covered == actual, $"Covered at {width}x{height}: {actual}");
    }

    // K and F9 as a player presses them, a few frames apart and in both orders, with a GIF really saved: every different
    // picture of the two notices, in the order of the loop (K and its timer first, then F9).
    private HashSet<Notices> Play()
    {
        var seen = new HashSet<Notices>();
        PlayKeys(seen, soundAt: [0], clipAt: [5, 10]);
        PlayKeys(seen, soundAt: [5, 200], clipAt: [0]);

        // Every case is among them: each notice alone, both together, and the second F9 while the first GIF is written.
        Assert.Contains(seen, notices => notices is { Name: not null, Headline: null });
        Assert.Contains(seen, notices => notices is { Name: null, Headline: "GIF saved", Detail: { } path }
            && path.StartsWith("%LOCALAPPDATA%", StringComparison.Ordinal));
        Assert.Contains(seen, notices => notices is { Name: not null, Headline: "Saving GIF..." });
        Assert.Contains(seen, notices => notices is { Name: not null, Headline: "Still saving the last GIF" });
        return seen;
    }

    private void PlayKeys(HashSet<Notices> seen, int[] soundAt, int[] clipAt)
    {
        using var gate = new ManualResetEventSlim();
        var recorder = new ClipRecorder(new Camera());
        var run = new object();
        for (var frame = 0; frame < 20; frame++)
        {
            recorder.Frame(run, new ClipFormat(4, 2, 15), At60);
        }

        var localAppData = folder.Path;
        var saving = new ClipSaving(
            recorder, Path.Combine(localAppData, "SilverAndAsh", "recordings"), localAppData, log: null,
            write: (_, _) => gate.Wait(TimeSpan.FromSeconds(30)));
        var packs = new SoundPackSwitch();
        for (var frame = 0; frame < 420; frame++)
        {
            if (soundAt.Contains(frame))
            {
                packs.Toggle();
            }

            packs.Update(At60);
            saving.Update(asked: clipAt.Contains(frame), At60);

            // The writing ends a little after the last F9; the next frame says where the GIF went.
            if (frame == clipAt[^1] + 5)
            {
                gate.Set();
                saving.Finish();
            }

            var clip = saving.NoticeSecondsLeft > 0f;
            seen.Add(new Notices(
                clip ? saving.Headline : null,
                clip ? saving.Detail : null,
                packs.NoticeSecondsLeft > 0f ? packs.Notice : null));
        }
    }

    // The lines of the notices in the window, as ClipNoticeView and SoundPackNotice draw them.
    private static List<(string Name, MenuRect Rect)> Placed(Notices notices, int width, int height, Situation screen)
    {
        var packOverMenu = ClipNoticeLayout.SoundPackOverMenu(screen.MenuOpen, screen.RunOver);
        var pictureWidth = PictureWidth.For(width, height, CameraFrame.PictureHeight);
        var placed = new List<(string, MenuRect)>();

        MenuRect Line(string text, int size, int x, int y)
        {
            var scale = PixelFont.ScaleFor(size);
            return new MenuRect(
                x, y + Font.TopOffset(size), Font.Width(text, scale) + Shadow, (Font.CapHeight * scale) + Shadow);
        }

        int Centred(string text, int size) => (width - Font.Width(text, PixelFont.ScaleFor(size))) / 2;

        var clip = notices.Headline is not null;
        if (clip)
        {
            var canvas = MenuCanvas.For(width, height);
            var top = ClipNoticeLayout.ClipNoticeTop(
                Hud, pictureWidth, CameraFrame.PictureHeight, width, height, screen.MenuOpen, screen.SettingsPage,
                screen.RunOver, Menu.SettingsHeading(canvas), Menu.SettingsFirstRow(canvas));
            var headline = notices.Headline!;
            placed.Add(("gif", Line(headline, ClipNoticeLayout.HeadlineSize, Centred(headline, ClipNoticeLayout.HeadlineSize), top)));
            if (notices.Detail is { Length: > 0 } detail)
            {
                var second = top + ClipNoticeLayout.HeadlineSize + ClipNoticeLayout.LineGap;
                placed.Add(("path", Line(detail, ClipNoticeLayout.DetailSize, Centred(detail, ClipNoticeLayout.DetailSize), second)));
            }
        }

        if (notices.Name is { } name)
        {
            var top = ClipNoticeLayout.SoundPackTop(
                Hud, pictureWidth, CameraFrame.PictureHeight, width, height, clip, packOverMenu);
            var nameWidth = Font.Width(name, PixelFont.ScaleFor(ClipNoticeLayout.HeadlineSize));
            var left = ClipNoticeLayout.SoundPackLeft(width, nameWidth, packOverMenu);
            placed.Add(("name", Line(name, ClipNoticeLayout.HeadlineSize, left, top)));
        }

        return placed;
    }

    // What can lie under a notice, per screen, in window pixels. With arches also the arch over a window's panel: it is
    // written down with what the notices still cover, since the tip of the Esc menu's arch reaches the upper edge
    // (design "Pause B", issue #1631).
    private static SortedDictionary<string, List<Under>> Screens(int width, int height, bool arches = false)
    {
        var canvas = MenuCanvas.For(width, height);
        var world = new GameWorld(LevelParser.Parse("P"), balance: Balance.Default);
        var sheet = Menu.Sheet(canvas, CharacterSheet.Stats(world, world.Player), CharacterSheet.Boons(world.Player, world.Balance.Boons));
        var map = Menu.Map(canvas);

        MenuRect InWindow(MenuRect rect) => new(
            canvas.Screen.X + (rect.X * canvas.Scale), canvas.ToWindowY(rect.Y), rect.Width * canvas.Scale, rect.Height * canvas.Scale);

        Under Writing(MenuText text) => new(text.Text, true, InWindow(Menu.Bounds(text)));

        Under Box(string what, MenuRect rect) => new(what, false, InWindow(rect));

        List<Under> Page(MenuPicture picture, params Under[] more)
        {
            var things = new List<Under>();
            foreach (var panel in picture.Panels)
            {
                things.Add(Box("panel", panel.Rect));
                if (arches && panel.Arched)
                {
                    things.Add(Box("arch", Tafel.Panel(panel.Rect)[0].Target));
                }

                if (panel.Gable)
                {
                    things.Add(Box("gable", Parts.Gable(panel.Rect).Target));
                }
            }

            things.AddRange(picture.Tabs.Select(tab => Box("tab", Parts.Tab(tab.Index, tab.Open, tab.Left, tab.Top).Target)));
            things.AddRange(picture.Rows.Select(row => Box("row", row)));
            things.AddRange(picture.Texts.Select(Writing));
            things.AddRange(more);
            return things;
        }

        Under[] Values(params Under[] more) => [Box("sheet", sheet.Frame), .. sheet.Texts.Select(Writing), .. more];

        return new SortedDictionary<string, List<Under>>(StringComparer.Ordinal)
        {
            ["boons"] = Boons(InWindow, canvas),
            ["end"] = EndScreen(width, height),
            ["hud"] = BossFight(width, height),
            ["inventory"] = Page(Menu.Equipment(canvas).Frame, Values()),
            ["map"] = Page(map.Frame, Values(Box("map", map.MapArea))),
            ["pause"] = Page(Menu.Pause(canvas, 0)),
            ["quit"] = Page(Menu.Quit(canvas, 0)),
            ["settings"] = Page(Menu.Settings(canvas, 0, new GameSettings())),
            ["travel"] = Page(Travel(canvas).Frame),
        };
    }

    // The HUD in the fight against the boss, with a message about a pickup.
    private static List<Under> BossFight(int width, int height)
    {
        var pictureWidth = PictureWidth.For(width, height, CameraFrame.PictureHeight);
        var design = HudCanvas.For(pictureWidth);
        var screen = Letterbox.Fit(pictureWidth, CameraFrame.PictureHeight, width, height);
        var zoom = screen.Width / design.Width;
        var readout = new HudReadout(
            IsDead: false,
            Life: 1f,
            Stamina: 1f,
            Level: 99,
            Experience: 0.5f,
            PendingBoons: 2,
            Silver: 99999,
            Keys: 99,
            Weapons:
            [
                new(WeaponKind.SilverBlade, null, false, false),
                new(WeaponKind.Pistol, 6, false, true, 0f, 7),
                new(null, null, false, false),
                new(null, null, false, false),
            ],
            Items: [ItemKind.IronFlask],
            Boss: new HudBoss("Gorm", 0.5f),
            ConsecratedSecondsLeft: 0f);
        var picture = Hud.Arrange(readout, "Picked up Hunter's Eye", design);

        MenuRect InWindow(HudRect rect) =>
            new(screen.X + (rect.X * zoom), screen.Y + (rect.Y * zoom), rect.Width * zoom, rect.Height * zoom);

        return
        [
            .. picture.Parts.Select(part => new Under(part.Name, false, InWindow(Hud.Bounds(part)))),
            .. picture.Texts.Select(text => new Under(text.Text, true, InWindow(Hud.Bounds(text)))),
        ];
    }

    private static List<Under> Boons(Func<MenuRect, MenuRect> inWindow, MenuCanvas canvas)
    {
        var world = new GameWorld(LevelParser.Parse("P"), balance: Balance.Default);
        world.Player.AddExperience(world.Player.ExperienceToNextLevel, []);
        var page = new LevelUpLayout(Font.Width, Font.CapHeight).Build(canvas, LevelUpContent.Of(world, world.Player), null);

        Under Writing(LevelUpText text) => new(text.Text, true, inWindow(new MenuRect(
            text.X, text.Top, Font.Width(text.Text, text.Scale) + 1, (Font.CapHeight * text.Scale) + 1)));

        LevelUpText[] writings =
        [
            page.Title, page.FromLevel, page.ToLevel, page.PanelTitle, page.Footer, page.Hint,
            .. page.Cards.SelectMany(card => new[] { card.Key, card.Name, card.Effect, card.Count }),
            .. page.Rows.SelectMany(row => new[] { row.Label, row.Before }),
            .. page.Rows.Where(row => row.After is not null).Select(row => row.After!.Value),
        ];

        return
        [
            new("header", false, inWindow(page.Header)),
            new("panel", false, inWindow(page.Panel)),
            .. page.Cards.Select(card => new Under("card", false, inWindow(card.Rect))),
            .. writings.Select(Writing),
        ];
    }

    private static TravelPage Travel(MenuCanvas canvas)
    {
        var teleporters = new GameWorld(
            LevelParser.Parse("#####\n#.P.#\n#...#\n#...#\n#####"), 1, Balance.Default,
            teleporters: [new(2, 1, 0, TeleporterSite.Start)]).Teleporters;
        return new TravelLayout(Font.Width, Font.CapHeight).Page(
            canvas, [new TravelChoice(teleporters[0], TravelState.Here)], null, []);
    }

    // Both headings, the numbers of the run and the two buttons under them.
    private static List<Under> EndScreen(int width, int height)
    {
        const int mostLines = 11;
        var place = EndScreenLayout.For(width, height, mostLines);
        var scale = PixelFont.ScaleFor(EndScreenLayout.TitleSize);
        var things = new[] { "YOU DIED", "VICTORY" }
            .Select(title => new Under(title, true, new MenuRect(
                (width - Font.Width(title, scale)) / 2,
                place.Heading + Font.TopOffset(EndScreenLayout.TitleSize),
                Font.Width(title, scale),
                Font.CapHeight * scale)))
            .ToList();
        things.Add(new Under("numbers", true, new MenuRect(
            (width / 2) - EndScreenLayout.HalfColumns,
            place.StatsTop,
            2 * EndScreenLayout.HalfColumns,
            mostLines * place.LineHeight)));
        things.AddRange(place.Buttons.Select(button => new Under("button", false, button)));
        return things;
    }

    private sealed class Camera : IClipCamera
    {
        public void Shoot(int width, int height)
        {
        }

        public void Fetch(Span<byte> target) => target.Fill(40);
    }
}
