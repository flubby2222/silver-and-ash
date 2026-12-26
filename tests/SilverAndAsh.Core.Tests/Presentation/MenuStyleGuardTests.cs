using System.Text.RegularExpressions;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Every window is built from the Bausteine of the accepted style (issue #1669, docs/design/neue-menues.md): a window
/// file of the Game project that draws a frame, a font or a colour of its own turns this red. What the older windows
/// already draw themselves is listed by file, with how often and why - a number to bring down, never up.
/// </summary>
public class MenuStyleGuardTests
{
    private const string Game = "src/SilverAndAsh.Game";

    private const string Frame = "frame";
    private const string Font = "font";
    private const string Colour = "colour";

    // A window by its name, or by drawing with the menus' Bausteine.
    private static readonly Regex WindowName = new(@"(Window|Menu|Screen|Prompt|Page|Tabs|Dialog|Panel)\.cs$");
    private static readonly Regex WindowCode = new(@"\bMenuArt\.(Draw|DrawSprite|Shade)\b|\bMenuView\b|\bMenuPicture\b");

    private static readonly (string Kind, Regex Own)[] Patterns =
    [
        (Frame, new(@"\bRaylib\.Draw(Rectangle|Triangle|Poly|Circle|Line|Ring|Ellipse)\w*\s*\(|\bRelievoFrame\.\w+\s*\(")),
        (Font, new(@"\bPixelText\.Draw\w*\s*\(|\bRaylib\.(DrawText|LoadFont)\w*\s*\(")),
        (Colour, new(@"\bnew\s+Color\s*\(|\bnew\s*\(\s*\d+\s*,\s*\d+\s*,\s*\d+\s*[,)]|\bColor\.(?!White\b|Blank\b)[A-Z]\w*")),

        // A colour made from another one: faded, or copied with a channel changed.
        (Colour, new(@"\bRaylib\.(Fade|ColorAlpha)\s*\(|\bwith\s*\{[^{}]*\b[RGBA]\s*=")),
    ];

    // The one place that does draw: the Bausteine themselves. A new Baustein is added here, not in a window.
    private const string Bausteine = "Rendering/MenuArt.cs";

    private const string OldBoons = "the level up window is still in the old design, until the boons are redone (issue #1666)";
    private const string Shrine = "not yet Bausteine: scroll bar, tier line, shade (issue #1669)";
    private const string Map = "the map itself is a drawing, not a window frame; the travel window draws it too";
    private const string OldMap = "the map page is still in the design C2";
    private const string End = "the end screen is not yet in the gothic panel";
    private const string Buttons = "the plain boxes of the end screen's buttons; the other menus use only its input";
    private const string Veils = "its own veil over the game or ground behind the title, weaker or opaque on purpose";
    private const string Words = "words over the world, no window";
    private const string Debug = "the developer notice after balance.json is reloaded";

    // What the older files draw themselves (issue #1669), as docs/design/neue-menues.md lists it.
    private static readonly (string File, string Kind, int Count, string Reason)[] Exceptions =
    [
        ("Rendering/BoonWindow.cs", Frame, 9, OldBoons),
        ("Rendering/BoonWindow.cs", Colour, 26, OldBoons),
        ("Rendering/InventoryWindow.cs", Frame, 1, Shrine),
        ("Rendering/InventoryWindow.cs", Colour, 1, Shrine),
        ("Rendering/TravelWindow.cs", Frame, 11, Map),
        ("Rendering/TravelWindow.cs", Colour, 9, Map),
        ("Rendering/MapView.cs", Frame, 23, OldMap),
        ("Rendering/MapView.cs", Font, 1, OldMap),
        ("Rendering/MapView.cs", Colour, 19, OldMap),
        ("Rendering/EndScreen.cs", Frame, 1, End),
        ("Rendering/EndScreen.cs", Font, 2, End),
        ("Rendering/EndScreen.cs", Colour, 5, End),
        ("Rendering/MenuView.cs", Frame, 2, Buttons),
        ("Rendering/MenuView.cs", Font, 2, Buttons),
        ("Rendering/MenuView.cs", Colour, 4, Buttons),
        ("Rendering/EscMenu.cs", Colour, 1, Veils),
        ("Rendering/TitleScreen.cs", Colour, 1, Veils),
        ("Rendering/InteractionPrompt.cs", Font, 1, Words),
        ("Rendering/InteractionPrompt.cs", Colour, 1, Words),
        ("ScreenPainter.cs", Font, 1, Debug),
        ("ScreenPainter.cs", Colour, 1, Debug),
    ];

    // Exactly the listed number: more is a new offence, and with fewer the exception has to come down too, so it cannot
    // be filled up again later.
    [Fact]
    public void No_window_draws_a_frame_a_font_or_a_colour_of_its_own()
    {
        var found = WindowFiles()
            .Where(window => window.File != Bausteine)
            .SelectMany(window => Own(window.Code).Select(own => (window.File, own.Kind, own.Count)))
            .ToList();
        var offences = found.Select(own => (own.File, own.Kind))
            .Union(Exceptions.Select(exception => (exception.File, exception.Kind)))
            .Select(key => Offence(
                key.File,
                key.Kind,
                found.Where(own => own.File == key.File && own.Kind == key.Kind).Sum(own => own.Count),
                Allowed(key.File, key.Kind)))
            .OfType<string>()
            .ToList();

        Assert.True(offences.Count == 0,
            "Windows are drawn with MenuArt and the Bausteine (docs/design/neue-menues.md):\n" + string.Join('\n', offences));
    }

    [Theory]
    [InlineData(3, 3, null)]
    [InlineData(0, 0, null)]
    [InlineData(4, 3, "A.cs: 4 x own colour (allowed 3)")]
    [InlineData(1, 0, "A.cs: 1 x own colour (allowed 0)")]
    [InlineData(2, 3, "A.cs: 2 x own colour, lower the exception from 3 to 2")]
    [InlineData(0, 3, "A.cs: 0 x own colour, remove the exception")]
    public void An_exception_holds_for_exactly_its_number(int found, int allowed, string? offence)
    {
        Assert.Equal(offence, Offence("A.cs", Colour, found, allowed));
    }

    [Fact]
    public void The_windows_of_the_game_are_among_those_looked_at()
    {
        var looked = WindowFiles().Select(window => window.File).ToList();

        foreach (var window in new[]
                 {
                     "Rendering/EscMenu.cs", "Rendering/QuitPrompt.cs", "Rendering/SettingsMenu.cs", "Rendering/TitleScreen.cs",
                     "Rendering/InventoryWindow.cs", "Rendering/TravelWindow.cs", "Rendering/BoonWindow.cs",
                     "Rendering/MapView.cs", "Rendering/SampleWindow.cs",
                 })
        {
            Assert.Contains(window, looked);
        }
    }

    [Fact]
    public void Every_exception_names_a_file_that_is_looked_at_and_says_why()
    {
        var looked = WindowFiles().Select(window => window.File).ToHashSet();

        Assert.All(Exceptions, exception =>
        {
            Assert.Contains(exception.File, looked);
            Assert.NotEmpty(exception.Reason);
        });
    }

    [Theory]
    [InlineData("Raylib.DrawRectangleRec(box, color);", Frame)]
    [InlineData("Raylib.DrawRectangleLinesEx(box, 2f, color);", Frame)]
    [InlineData("RelievoFrame.Draw(x, y, width, height);", Frame)]
    [InlineData("PixelText.DrawScaled(\"a\", 1, 2, 3, color);", Font)]
    [InlineData("Raylib.DrawTextEx(font, \"a\", at, 8, 0, color);", Font)]
    [InlineData("var font = Raylib.LoadFont(path);", Font)]
    [InlineData("var edge = new Color(1, 2, 3, 255);", Colour)]
    [InlineData("private static readonly Color Edge = new(1, 2, 3, 255);", Colour)]
    [InlineData("var edge = Color.Gold;", Colour)]
    [InlineData("var faint = Raylib.Fade(tier, .5f);", Colour)]
    [InlineData("var faint = Raylib.ColorAlpha(tier, .5f);", Colour)]
    [InlineData("var faint = MenuArt.Veil with { A = 80 };", Colour)]
    [InlineData("var faint = tier with\n{\n    R = 200,\n    A = 80,\n};", Colour)]
    public void A_frame_font_or_colour_of_its_own_is_found(string line, string kind)
    {
        Assert.Equal([(kind, 1)], Own(line));
    }

    [Theory]
    [InlineData("MenuArt.DrawSprite(\"window\", area, Color.White);")]
    [InlineData("MenuArt.DrawText(text, lettering);")]
    [InlineData("var tier = TierColours.Of(piece.Tier, seconds); var x = MenuArt.ColorOf(text.Color);")]
    [InlineData("MenuArt.Shade(MenuArt.Veil); // Raylib.DrawRectangle(0, 0, 1, 1, Color.Red);")]
    [InlineData("var title = \"PixelText.Draw new Color(\";")]
    [InlineData("MenuArt.DrawText(spot.Name with { Color = MenuTextColor.Selected });")]
    [InlineData("var changed = settings with { FullScreen = true };")]
    public void The_Bausteine_and_comments_are_no_offence(string line)
    {
        Assert.Empty(Own(line));
    }

    [Theory]
    [InlineData("Rendering/ForgeWindow.cs", "", true)]
    [InlineData("Rendering/ForgeMenu.cs", "", true)]
    [InlineData("Rendering/Forge.cs", "MenuArt.Draw(picture, canvas);", true)]
    [InlineData("Rendering/HudView.cs", "Raylib.DrawRectangle(0, 0, 1, 1, color);", false)]
    public void A_new_window_is_recognised_by_its_name_or_by_the_Bausteine_it_uses(string file, string code, bool window)
    {
        Assert.Equal(window, IsWindow(file, code));
    }

    private static int Allowed(string file, string kind) =>
        Exceptions.Where(exception => exception.File == file && exception.Kind == kind).Sum(exception => exception.Count);

    // What is wrong with `found` own things of a kind where `allowed` are listed, or null if it is exactly that many.
    private static string? Offence(string file, string kind, int found, int allowed)
    {
        if (found == allowed)
        {
            return null;
        }

        if (found > allowed)
        {
            return $"{file}: {found} x own {kind} (allowed {allowed})";
        }

        var todo = found == 0 ? "remove the exception" : $"lower the exception from {allowed} to {found}";
        return $"{file}: {found} x own {kind}, {todo}";
    }

    private static bool IsWindow(string file, string code) => WindowName.IsMatch(file) || WindowCode.IsMatch(code);

    private static IEnumerable<(string Kind, int Count)> Own(string source)
    {
        var code = CSharpStringLiterals.CodeOf(source);
        return Patterns
            .GroupBy(pattern => pattern.Kind)
            .Select(kind => (Kind: kind.Key, Count: kind.Sum(pattern => pattern.Own.Matches(code).Count)))
            .Where(found => found.Count > 0)
            .ToList();
    }

    private static IEnumerable<(string File, string Code)> WindowFiles()
    {
        var root = RepositoryFiles.Find(Game);
        return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Select(path => (File: Path.GetRelativePath(root, path).Replace('\\', '/'), Path: path))
            .Where(source => !source.File.StartsWith("bin/", StringComparison.Ordinal)
                && !source.File.StartsWith("obj/", StringComparison.Ordinal))
            .Select(source => (source.File, Code: System.IO.File.ReadAllText(source.Path)))
            .Where(source => IsWindow(source.File, CSharpStringLiterals.CodeOf(source.Code)))
            .ToList();
    }
}
