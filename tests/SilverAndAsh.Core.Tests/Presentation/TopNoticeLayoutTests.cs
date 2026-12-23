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

    // Over these the notices move to the upper edge: the Esc menu and the end screen.
    private static readonly string[] OverMenuScreens = ["pause", "quit", "settings", "end"];

    // Accepted overlaps, "screen:line": the windows a player opens in the run, and the title of the settings page.
    private const string Sheets = "inventory:gif inventory:name inventory:path map:gif map:name map:path";

    private const string Travels = "travel:gif travel:name travel:path";

    private readonly TemporaryDirectory folder = new();

    private readonly record struct Notices(string? Headline, string? Detail, string? Name);

    public static TheoryData<int, int> Windows => new()
    {
        { 640, 360 }, { 854, 480 }, { 1280, 720 }, { 1920, 1080 }, { 2560, 1440 }, { 3440, 1440 },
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
                foreach (var (name, rect) in Placed(notices, width, height, overMenu: true))
                {
                    foreach (var (what, under) in screens[screen])
                    {
                        Assert.False(rect.Overlaps(under), $"{name} {rect} lies on '{what}' of the screen '{screen}' {under}");
                    }
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_two_notices_never_cover_each_other(int width, int height)
    {
        foreach (var overMenu in new[] { false, true })
        {
            foreach (var notices in Play())
            {
                var placed = Placed(notices, width, height, overMenu);
                foreach (var (name, rect) in placed.Where(line => line.Name == "name"))
                {
                    foreach (var (other, under) in placed.Where(line => line.Name != "name"))
                    {
                        Assert.False(rect.Overlaps(under), $"{name} {rect} lies on {other} {under}, over a menu: {overMenu}");
                    }
                }
            }
        }
    }

    // Everything else that a notice covers, written down: what the window sizes leave no room for. A notice that moves, or a
    // layout that grows into one, changes these lists. "path" is the second line of the notice after F9; "hud" and "end"
    // never appear.
    [Theory]
    [InlineData(640, 360, "boons:name boons:path " + Sheets + " settings:gif settings:path " + Travels)]
    [InlineData(854, 480, "boons:name " + Sheets + " settings:gif settings:path " + Travels)]
    [InlineData(1280, 720, Sheets + " settings:gif settings:path " + Travels)]
    [InlineData(1920, 1080, Sheets + " settings:gif settings:path " + Travels)]
    [InlineData(2560, 1440, Sheets + " settings:path " + Travels)]
    [InlineData(3440, 1440, Sheets + " settings:path " + Travels)]
    public void What_the_notices_still_cover_is_written_down(int width, int height, string covered)
    {
        var screens = Screens(width, height);
        var found = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var notices in Play())
        {
            foreach (var (screen, things) in screens)
            {
                foreach (var (name, rect) in Placed(notices, width, height, OverMenuScreens.Contains(screen)))
                {
                    if (things.Any(thing => rect.Overlaps(thing.Rect)))
                    {
                        found.Add($"{screen}:{name}");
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
    private static List<(string Name, MenuRect Rect)> Placed(Notices notices, int width, int height, bool overMenu)
    {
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
            var top = ClipNoticeLayout.Top(Hud, pictureWidth, CameraFrame.PictureHeight, width, height, overMenu);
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
                Hud, pictureWidth, CameraFrame.PictureHeight, width, height, clip, overMenu);
            var nameWidth = Font.Width(name, PixelFont.ScaleFor(ClipNoticeLayout.HeadlineSize));
            var left = ClipNoticeLayout.SoundPackLeft(width, nameWidth, overMenu);
            placed.Add(("name", Line(name, ClipNoticeLayout.HeadlineSize, left, top)));
        }

        return placed;
    }

    // What can lie under a notice, per screen, in window pixels.
    private static SortedDictionary<string, List<(string What, MenuRect Rect)>> Screens(int width, int height)
    {
        var canvas = MenuCanvas.For(width, height);
        var world = new GameWorld(LevelParser.Parse("P"), balance: Balance.Default);
        var sheet = Menu.Sheet(CharacterSheet.Stats(world, world.Player), CharacterSheet.Boons(world.Player, world.Balance.Boons));
        var map = Menu.Map(canvas);

        MenuRect InWindow(MenuRect rect) => new(
            canvas.Screen.X + (rect.X * canvas.Scale), canvas.ToWindowY(rect.Y), rect.Width * canvas.Scale, rect.Height * canvas.Scale);

        List<(string, MenuRect)> Page(MenuPicture picture, params (string What, MenuRect Rect)[] more)
        {
            var things = new List<(string, MenuRect)>();
            foreach (var panel in picture.Panels)
            {
                things.Add(("panel", InWindow(panel.Rect)));
                if (panel.Gable)
                {
                    things.Add(("gable", InWindow(Parts.Gable(panel.Rect).Target)));
                }
            }

            things.AddRange(picture.Tabs.Select(tab => ("tab", InWindow(Parts.Tab(tab.Index, tab.Open, tab.Left, tab.Top).Target))));
            things.AddRange(picture.Texts.Select(text => (text.Text, InWindow(Menu.Bounds(text)))));
            things.AddRange(more.Select(thing => (thing.What, InWindow(thing.Rect))));
            return things;
        }

        return new SortedDictionary<string, List<(string, MenuRect)>>(StringComparer.Ordinal)
        {
            ["boons"] = Boons(InWindow, canvas),
            ["end"] = EndScreen(width, height),
            ["hud"] = BossFight(width, height),
            ["inventory"] = Page(Menu.Equipment(canvas, Player.InventorySlotCount).Frame, ("sheet", sheet.Frame)),
            ["map"] = Page(map.Frame, ("sheet", sheet.Frame), ("map", map.MapArea)),
            ["pause"] = Page(Menu.Pause(canvas, 0)),
            ["quit"] = Page(Menu.Quit(canvas, 0)),
            ["settings"] = Page(Menu.Settings(canvas, 0, new GameSettings())),
            ["travel"] = Page(Travel(canvas).Frame),
        };
    }

    // The HUD in the fight against the boss, with a message about a pickup.
    private static List<(string, MenuRect)> BossFight(int width, int height)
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

        MenuRect InWindow(string what, HudRect rect) =>
            new(screen.X + (rect.X * zoom), screen.Y + (rect.Y * zoom), rect.Width * zoom, rect.Height * zoom);

        return
        [
            .. picture.Parts.Select(part => (part.Name, InWindow(part.Name, Hud.Bounds(part)))),
            .. picture.Texts.Select(text => (text.Text, InWindow(text.Text, Hud.Bounds(text)))),
        ];
    }

    private static List<(string, MenuRect)> Boons(Func<MenuRect, MenuRect> inWindow, MenuCanvas canvas)
    {
        var world = new GameWorld(LevelParser.Parse("P"), balance: Balance.Default);
        world.Player.AddExperience(world.Player.ExperienceToNextLevel, []);
        var page = new LevelUpLayout(Font.Width, Font.CapHeight).Build(canvas, LevelUpContent.Of(world, world.Player), null);
        return
        [
            ("header", inWindow(page.Header)),
            ("panel", inWindow(page.Panel)),
            .. page.Cards.Select(card => ("card", inWindow(card.Rect))),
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

    // Both headings and the numbers of the run; the buttons stand under the numbers.
    private static List<(string, MenuRect)> EndScreen(int width, int height)
    {
        var scale = PixelFont.ScaleFor(EndScreenLayout.TitleSize);
        var things = new[] { "YOU DIED", "VICTORY" }
            .Select(title => (title, new MenuRect(
                (width - Font.Width(title, scale)) / 2,
                EndScreenLayout.Heading(height) + Font.TopOffset(EndScreenLayout.TitleSize),
                Font.Width(title, scale),
                Font.CapHeight * scale)))
            .ToList();
        const int mostLines = 11;
        things.Add(("numbers", new MenuRect(
            (width / 2) - EndScreenLayout.HalfColumns,
            EndScreenLayout.StatsTop(height),
            2 * EndScreenLayout.HalfColumns,
            mostLines * EndScreenLayout.LineHeight)));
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
