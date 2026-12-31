using System.Text.Json;
using System.Text.RegularExpressions;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1798: the flash of a counter is red all over. Every colour its view writes is a step of the ramp Blutrot of the
/// main palette, its core only a brighter red than its rim. Reads the source, because the view cannot be drawn in a test.
/// </summary>
public class CounterStarColourSourceTests
{
    private static readonly string Source = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/Rendering/CounterStarView.cs"));

    [Fact]
    public void Every_part_of_the_flash_is_blood_red_of_the_palette()
    {
        var written = Regex.Matches(Source, @"Color (\w+) = new\((\d+), (\d+), (\d+), 255\);")
            .ToDictionary(match => match.Groups[1].Value, match => Colour(match));

        Assert.Equal(["Heart", "Rim"], written.Keys.Order());
        Assert.All(written.Values, colour => Assert.Contains(colour, BloodRed()));
        Assert.True(Brightness(written["Heart"]) > Brightness(written["Rim"]), "The core is not brighter than the rim.");

        // And no other colour comes in through a second way of writing one.
        Assert.Equal(written.Count, Regex.Matches(Source, @"new(\s+Color)?\(\d+,").Count);
        Assert.DoesNotContain("Color.", Source);
    }

    private static HudColor Colour(Match match) =>
        new(byte.Parse(match.Groups[2].Value), byte.Parse(match.Groups[3].Value), byte.Parse(match.Groups[4].Value));

    private static float Brightness(HudColor colour) => (0.2126f * colour.R) + (0.7152f * colour.G) + (0.0722f * colour.B);

    private static List<HudColor> BloodRed()
    {
        using var palette = JsonDocument.Parse(File.ReadAllText(RepositoryFiles.Find("assets/palette/hauptpalette.json")));
        return palette.RootElement.GetProperty("akzent").EnumerateArray()
            .Single(ramp => ramp.GetProperty("name").GetString() == "Blutrot")
            .GetProperty("farben").EnumerateArray()
            .Select(step => new HudColor((byte)step[0].GetInt32(), (byte)step[1].GetInt32(), (byte)step[2].GetInt32()))
            .ToList();
    }
}
