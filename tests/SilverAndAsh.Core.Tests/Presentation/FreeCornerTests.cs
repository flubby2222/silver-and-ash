using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The corner the HUD leaves free for a camera (issue #1278): for every corner and arrangement no display lies in it and
/// no two displays lie on each other.
/// </summary>
public class FreeCornerTests
{
    private static readonly PixelFont Font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly HudParts Parts = HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json")));

    private static readonly HudLayout Hud = new(Parts, Font);

    // 854 in every 16:9 window; 640 is 4:3, 600 is 5:4, 1120 is 21:9, 1706 is 32:9.
    private static readonly int[] PictureWidths = [600, 640, 768, 854, 1120, 1706];

    public static TheoryData<HudCorner, bool> Arrangements => new()
    {
        { HudCorner.TopLeft, false },
        { HudCorner.TopLeft, true },
        { HudCorner.TopRight, false },
        { HudCorner.BottomLeft, false },
        { HudCorner.BottomLeft, true },
        { HudCorner.BottomRight, false },
        { HudCorner.BottomRight, true },
    };

    // Every display at once and as wide as it gets: the longest life bar, large numbers, notes beside the life bar, Gorm,
    // consecrated rounds, three weapons.
    private static HudReadout Full(bool isMenuPageOpen) => new(
        IsDead: false,
        Life: 1f,
        Stamina: 1f,
        Level: 99,
        Experience: 0.5f,
        PendingBoons: 9,
        Silver: 99999,
        Keys: 99,
        Weapons:
        [
            new HudWeapon(WeaponKind.Club, null, false, false),
            new HudWeapon(WeaponKind.Rifle, 99, true, true, 0.5f, 99),
            new HudWeapon(WeaponKind.Blunderbuss, 99, false, false, 0f, 99),
        ],
        Items: Enum.GetValues<ItemKind>(),
        Boss: new HudBoss(Gorm.Name, 0.75f),
        ConsecratedSecondsLeft: 99f,
        MaxLife: 235,
        SkillPoints: 99,
        IsMenuPageOpen: isMenuPageOpen);

    private static string LongestToast() => PickupToast.AllTexts().MaxBy(text => Font.Width(text))!;

    [Theory]
    [MemberData(nameof(Arrangements))]
    public void The_free_area_stays_free(HudCorner corner, bool second)
    {
        var free = new FreeCorner(corner, second);
        foreach (var width in PictureWidths)
        {
            var canvas = HudCanvas.For(width);
            var area = free.Area(canvas)!.Value;
            foreach (var menuPage in new[] { false, true })
            {
                var picture = Hud.Arrange(Full(menuPage), LongestToast(), canvas, free: free);

                Assert.All(picture.Parts, part => Assert.False(Hud.Bounds(part).Overlaps(area), $"{width}, menu {menuPage}: {part}"));
                Assert.All(picture.Texts, text => Assert.False(Hud.Bounds(text).Overlaps(area), $"{width}, menu {menuPage}: {text}"));
                Assert.False(MinimapLayout.Bounds(canvas, free).Overlaps(area), $"{width}: minimap");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Arrangements))]
    public void No_two_displays_lie_on_each_other_and_all_stay_on_the_picture(HudCorner corner, bool second)
    {
        var free = new FreeCorner(corner, second);
        foreach (var width in PictureWidths)
        {
            var canvas = HudCanvas.For(width);
            foreach (var menuPage in new[] { false, true })
            {
                var picture = Hud.Arrange(Full(menuPage), LongestToast(), canvas, free: free);
                var displays = picture.Areas.Select(area => (Name: area.Key.ToString(), Bounds: area.Value))
                    .Append((Name: "Minimap", Bounds: MinimapLayout.Bounds(canvas, free)))
                    .ToList();

                // Every display is there, or the comparison below would say little.
                Assert.Equal(Enum.GetValues<HudGroup>().Length + 1, displays.Count);
                for (var i = 0; i < displays.Count; i++)
                {
                    var (name, bounds) = displays[i];
                    Assert.True(
                        bounds.X >= 0 && bounds.Y >= 0 && bounds.Right <= canvas.Width && bounds.Bottom <= canvas.Height,
                        $"{width}, menu {menuPage}: {name} {bounds} leaves the picture");
                    foreach (var (other, place) in displays.Skip(i + 1))
                    {
                        Assert.False(bounds.Overlaps(place), $"{width}, menu {menuPage}: {name} {bounds} on {other} {place}");
                    }
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Arrangements))]
    public void The_card_and_the_panel_go_around_the_free_area_and_the_displays(HudCorner corner, bool second)
    {
        var free = new FreeCorner(corner, second);
        var world = new GameWorld(LevelParser.Parse("P"), 1);
        var player = world.Player;
        var top = GearLayout.Top(Hud);
        var readout = HudReadout.Of(world, player) with { ConsecratedSecondsLeft = 60f, Silver = 85, Keys = 1 };
        foreach (var width in PictureWidths.Where(width => width >= 640))
        {
            var canvas = HudCanvas.For(width);
            var picture = Hud.Arrange(readout, LongestToast(), canvas, free: free);
            var taken = free.Taken(picture, canvas).Append(MinimapLayout.Bounds(canvas, free)).ToList();
            var crosshair = new HudRect((canvas.Width / 2) - 7, (canvas.Height / 2) - 7, 14, 14);
            foreach (var piece in Equipment.All)
            {
                var focus = new GearFocus(
                    GearCards.Of(world, player, piece, new InteractionOffer("Take", true, piece.Tier)),
                    CharacterSheet.Stats(world, player), CharacterSheet.Boons(player, world.Balance.Boons));
                var card = FreeCorner.PlaceCard(focus.Card, Font, canvas, top, taken).Bounds;
                var panel = FreeCorner.PlacePanel(focus, Font, canvas, top, taken).Bounds;

                foreach (var (name, box) in new[] { ("card", card), ("panel", panel) })
                {
                    Assert.All(taken, other => Assert.False(box.Overlaps(other), $"{width} {piece.Name}: {name} {box} on {other}"));
                    Assert.False(box.Overlaps(crosshair), $"{width} {piece.Name}: {name} {box} on the crosshair");
                    Assert.True(
                        box.X >= 0 && box.Right <= canvas.Width && box.Bottom <= canvas.Height,
                        $"{width} {piece.Name}: {name} {box} leaves the picture");
                }

                Assert.False(card.Overlaps(panel), $"{width} {piece.Name}: card and panel");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Arrangements))]
    public void The_messages_over_the_crosshair_stay_out_of_the_free_area(HudCorner corner, bool second)
    {
        var free = new FreeCorner(corner, second);
        foreach (var (windowWidth, windowHeight) in new[] { (640, 480), (1024, 768), (1280, 720), (1920, 1080), (2560, 1080) })
        {
            var pictureWidth = (int)MathF.Round(480f * windowWidth / windowHeight);
            var canvas = HudCanvas.For(pictureWidth);
            var screen = Letterbox.Fit(pictureWidth, 480, windowWidth, windowHeight);
            var scale = screen.Width / canvas.Width;
            var area = free.Area(canvas)!.Value;
            var window = new HudRect(
                (int)(screen.X + (area.X * scale)), (int)(screen.Y + (area.Y * scale)),
                (int)MathF.Ceiling(area.Width * scale), (int)MathF.Ceiling(area.Height * scale));

            // The longest messages, each as large as it ever gets.
            foreach (var (text, line) in new[]
            {
                (EventNotices.TextFor(3, 1f), HudTextLines.KillNoticeAt(HudTextLines.KillPopSteps, windowHeight)),
                (EventNotices.LevelUpText, HudTextLines.Of(HudText.LevelUpNotice, windowHeight)),
            })
            {
                var width = Font.Width(text, line.FontSize / 10);
                var box = new HudRect((windowWidth - width) / 2, line.Top, width, line.FontSize);

                Assert.False(box.Overlaps(window), $"{windowWidth}x{windowHeight}: {text} {box} in {window}");
            }

            // The combo's damage stands to the right of the crosshair instead (issue #1797).
            var combo = EventNotices.ComboDamageTextFor(1f);
            var comboLine = HudTextLines.Of(HudText.ComboNotice, windowHeight);
            var beside = new HudRect(
                HudTextLines.ComboNoticeLeft(windowWidth, windowHeight), comboLine.Top,
                Font.Width(combo, comboLine.FontSize / 10), comboLine.FontSize);
            Assert.False(beside.Overlaps(window), $"{windowWidth}x{windowHeight}: {combo} {beside} in {window}");
        }
    }

    [Fact]
    public void Without_a_free_corner_nothing_moves()
    {
        var canvas = HudCanvas.For(854);
        var free = default(FreeCorner);
        var picture = Hud.Arrange(Full(false), LongestToast(), canvas, free: free);

        Assert.Null(free.Area(canvas));
        Assert.Empty(free.Taken(picture, canvas));
        Assert.Equal(new HudRect(6, 350, 124, 124), MinimapLayout.Bounds(canvas, free));
        Assert.Equal(300, free.ClearOfFreeArea(300, canvas, new ScreenRect(0, 0, 854, 480)));
    }

    [Fact]
    public void The_free_area_is_a_quarter_of_a_16_to_9_picture_in_its_corner()
    {
        Assert.Equal(new HudRect(641, 360, 213, 120), new FreeCorner(HudCorner.BottomRight).Area(HudCanvas.For(854)));

        // A 4:3 picture: a quarter of its own width. A wider one keeps the size of 16:9.
        Assert.Equal(new HudRect(0, 0, 192, 108), new FreeCorner(HudCorner.TopLeft).Area(HudCanvas.For(640)));
        Assert.Equal(new HudRect(907, 0, 213, 120), new FreeCorner(HudCorner.TopRight).Area(HudCanvas.For(1120)));
    }

    [Fact]
    public void The_number_of_a_heal_stands_beside_a_free_area_bottom_left()
    {
        var canvas = HudCanvas.For(854);
        var screen = new ScreenRect(0, 0, 1708, 960);

        Assert.Equal((213 + HudLayout.Spacing) * 2, new FreeCorner(HudCorner.BottomLeft).ClearOfFreeArea(250, canvas, screen));
        Assert.Equal(250, new FreeCorner(HudCorner.BottomRight).ClearOfFreeArea(250, canvas, screen));
    }
}
