using System.Globalization;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1662: the level number stands in the middle of the golden diamond. Measured on pixels, not on text widths:
/// the set pixels of the digits in the font picture against the dark ground inside the diamond in the double atlas the
/// game draws, on the canvas and on the pixels of the window.
/// </summary>
public class LevelNumberCentreTests
{
    private static readonly HudParts Parts =
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json")));

    private static readonly HudParts DoubleParts =
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts_x2.json")));

    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly (int Width, int Height, byte[] Rgba) FontPicture =
        TestPng.Read(RepositoryFiles.Find("assets/fonts/kapitell.png"));

    private static readonly (int Width, int Height, byte[] Rgba) Atlas =
        TestPng.Read(RepositoryFiles.Find("assets/hud/hud_parts_x2.png"));

    private static readonly HudLayout Layout = new(Parts, Font);

    /// <summary>Level (one, two and three digits), width of the 3D picture, width and height of the window.</summary>
    public static TheoryData<int, int, int, int> Cases
    {
        get
        {
            var cases = new TheoryData<int, int, int, int>();
            (int Picture, int Width, int Height)[] windows =
            [
                (854, 854, 480), (854, 1280, 720), (854, 1600, 900), (854, 1920, 1080), (854, 2560, 1440),
                (768, 1280, 800), (640, 1024, 768), (1120, 2240, 960), (1706, 3840, 1080),
            ];
            foreach (var level in new[] { 0, 1, 7, 10, 11, 23, 99, 100 })
            {
                foreach (var (picture, width, height) in windows)
                {
                    cases.Add(level, picture, width, height);
                }
            }

            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_pixels_of_the_level_number_stand_in_the_middle_of_the_diamond(
        int level, int pictureWidth, int windowWidth, int windowHeight)
    {
        var canvas = HudCanvas.For(pictureWidth);
        var picture = Layout.Arrange(Readout(level), null, canvas);
        var badge = Assert.Single(picture.Parts, part => part.Name == "frame_badge");
        var number = Assert.Single(picture.Texts, text => text.Color == HudTextColor.Level);
        Assert.Equal(level.ToString(CultureInfo.InvariantCulture), number.Text);
        var ground = GroundOfTheDiamond(badge);
        var ink = InkOf(number.Text);

        // On the canvas, as the layout places the number: exactly in the middle.
        var canvasX = number.X + number.ShiftX + ((ink.Min(p => p.X) + ink.Max(p => p.X) + 1) / 2f);
        var canvasY = number.Top + number.ShiftY + ((ink.Min(p => p.Y) + ink.Max(p => p.Y) + 1) / 2f);
        Assert.Equal(ground.X, canvasX, 3);
        Assert.Equal(ground.Y, canvasY, 3);

        // In the window, as the game draws it: the pixels whose middle falls on a set texel of a digit.
        var screen = Letterbox.Fit(pictureWidth, HudCanvas.DesignHeight, windowWidth, windowHeight);
        var zoom = screen.Width / canvas.Width;
        var (x, top) = number.DrawnAt(screen.X, screen.Y, zoom);
        var columns = new List<int>();
        var rows = new List<int>();
        foreach (var (column, row) in ink)
        {
            columns.AddRange(Pixels(screen.X + ((x + column) * zoom), zoom));
            rows.AddRange(Pixels(screen.Y + ((top + row) * zoom), zoom));
        }

        var offX = ((columns.Min() + columns.Max() + 1) / 2f) - (screen.X + (ground.X * zoom));
        var offY = ((rows.Min() + rows.Max() + 1) / 2f) - (screen.Y + (ground.Y * zoom));

        // Half a canvas pixel where the window is as large as the canvas (no whole pixel stands nearer), else one window pixel.
        var most = MathF.Max(0.5f * zoom, 1f) + 0.01f;
        Assert.True(MathF.Abs(offX) <= most && MathF.Abs(offY) <= most,
            $"level {level} at {windowWidth} x {windowHeight}: {offX} right and {offY} below the middle");
    }

    private static HudReadout Readout(int level) => new(
        IsDead: false,
        Life: 1f,
        Stamina: 1f,
        Level: level,
        Experience: 0.4f,
        PendingBoons: 0,
        Silver: 0,
        Keys: 0,
        Weapons: [],
        Items: [],
        Boss: null,
        ConsecratedSecondsLeft: 0f);

    // The first pixel whose middle lies in [start, start + length) and the last one.
    private static int[] Pixels(float start, float length) =>
        [(int)MathF.Ceiling(start - 0.5f), (int)MathF.Ceiling(start + length - 0.5f) - 1];

    // The set pixels of a text as the font picture has them, from the text's top left corner.
    private static List<(int X, int Y)> InkOf(string text)
    {
        var ink = new List<(int X, int Y)>();
        foreach (var glyph in Font.Layout(text))
        {
            for (var row = 0; row < Font.LineHeight; row++)
            {
                for (var column = 0; column < glyph.Cell.Width; column++)
                {
                    var at = (((glyph.Cell.Y + row) * FontPicture.Width) + glyph.Cell.X + column) * 4;
                    if (FontPicture.Rgba[at + 3] > 127)
                    {
                        ink.Add((glyph.X + column, row));
                    }
                }
            }
        }

        return ink;
    }

    // The middle of the dark ground inside the gold of the diamond, in canvas pixels: the run of ground texels through
    // the middle of the double atlas's part, along its row and its column. (The outline would not do: the rivet at the
    // left point reaches one texel further than the one at the right.)
    private static (float X, float Y) GroundOfTheDiamond(HudPlacedPart badge)
    {
        var part = DoubleParts["frame_badge"];
        var (midX, midY) = (part.Width / 2, part.Height / 2);
        var ground = Texel(midX, midY);

        bool IsGround(int x, int y) => Texel(x, y) == ground;

        (byte, byte, byte, byte) Texel(int x, int y)
        {
            var at = (((part.Y + y) * Atlas.Width) + part.X + x) * 4;
            return (Atlas.Rgba[at], Atlas.Rgba[at + 1], Atlas.Rgba[at + 2], Atlas.Rgba[at + 3]);
        }

        var (left, right, above, below) = (midX, midX, midY, midY);
        while (IsGround(left - 1, midY))
        {
            left--;
        }

        while (IsGround(right + 1, midY))
        {
            right++;
        }

        while (IsGround(midX, above - 1))
        {
            above--;
        }

        while (IsGround(midX, below + 1))
        {
            below++;
        }

        // Two texels of the double atlas are one canvas pixel.
        Assert.True(right - left >= 16 && below - above >= 16, "no ground found inside the diamond");
        return (badge.X + ((left + right + 1) / 4f), badge.Y + ((above + below + 1) / 4f));
    }
}
