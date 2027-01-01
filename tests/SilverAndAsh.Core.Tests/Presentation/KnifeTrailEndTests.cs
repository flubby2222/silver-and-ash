using System.Numerics;
using System.Text.RegularExpressions;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1875: a knife about to hit somebody is drawn on a way that bends into the figure, and so its trail has to end there
/// too - also when the hit is deadly and nobody asks for the seat of the knife, and when two ticks fall into one picture.
/// Thrown in real worlds at the real models (<see cref="KnifeTrailEnds"/>).
/// </summary>
public class KnifeTrailEndTests
{
    private const int Hits = 12;
    private const float Error = 2.5f * MathF.PI / 180f;

    [Theory]
    [InlineData("ghoul", false, 1)]
    [InlineData("ghoul", false, 2)]
    [InlineData("strong-ghoul", true, 1)]
    [InlineData("bat", false, 1)]
    [InlineData("bat", true, 1)]
    [InlineData("bat", true, 2)]
    [InlineData("skeleton", true, 1)]
    public void AfterADeadlyHitTheTrailGoesStraightOnToWhereTheKnifeWasDrawnTowards(string enemy, bool awake, int ticksPerPicture)
    {
        var ends = EndsAt(enemy, awake, deadly: true, ticksPerPicture);

        // The enemies have the health of the game here: no knife is left in them.
        Assert.All(ends, end => Assert.Null(end.Seat));
        Assert.True(ends.Max(end => end.Bent) > 0.05f, $"no knife was drawn beside its line on its way into the {enemy}");
        Assert.True(ends.Max(end => end.Knee) < 0.03f, $"the trail ends {ends.Max(end => end.Knee) * 100f:0.0} cm beside the way the knife was drawn on into the {enemy}");
    }

    [Theory]
    [InlineData("ghoul", true, 1)]
    [InlineData("ghoul", true, 2)]
    [InlineData("bat", true, 1)]
    [InlineData("bat", true, 2)]
    [InlineData("skeleton", false, 1)]
    [InlineData("skeleton", false, 2)]
    [InlineData("warden", true, 2)]
    [InlineData("gorm", true, 2)]
    public void TheTrailOfAKnifeThatSticksEndsAtItsSeatAlsoWithTwoTicksInOnePicture(string enemy, bool awake, int ticksPerPicture)
    {
        var ends = EndsAt(enemy, awake, deadly: false, ticksPerPicture);

        Assert.All(ends, end => Assert.NotNull(end.Seat));
        var farthest = ends.Max(end => Vector3.Distance(end.End, end.Seat!.Value));
        Assert.True(farthest < 0.001f, $"a trail ends {farthest * 100f:0.0} cm beside the knife in the {enemy}");
    }

    // The game has no tests with a window: this holds only THAT every figure says where it is drawn. A view that forgets it
    // leaves the knives on the round body of the rules, beside the figure, and nobody would notice.
    [Fact]
    public void EveryViewOfAnEnemyShowsWhereItHasDrawnTheFigure()
    {
        var parts = Directory.EnumerateFiles(RepositoryFiles.Find("src/SilverAndAsh.Game/Rendering"), "*.cs")
            .SelectMany(file => Regex.Split(File.ReadAllText(file), @"^(?=(?:internal|public) )", RegexOptions.Multiline))
            .ToList();
        var views = parts
            .Select(part => Regex.Match(part, @"^internal sealed (?:partial )?class (Model\w+View)\(TexturedModel ").Groups[1].Value)
            .Where(name => name.Length > 0 && name != "ModelHunterView")   // no knife sticks in a player
            .Append("PlaceholderDummyView")   // the dummy has no model: its boxes are what is drawn
            .ToList();

        Assert.True(views.Count >= 6, $"found only {string.Join(", ", views)}");
        Assert.All(views, view => Assert.Contains(
            parts, part => Regex.IsMatch(part, $@"^internal sealed (?:partial )?class {view}\b") && part.Contains("shown?.Show(", StringComparison.Ordinal)));
    }

    private static List<KnifeTrailEnds.Ending> EndsAt(string enemy, bool awake, bool deadly, int ticksPerPicture)
    {
        var ends = KnifeTrailEnds.Of(
            enemy, awake, deadly, ticksPerPicture, Hits, seed: 3, Error, file => RepositoryFiles.Find($"assets/models/{file}")).ToList();
        Assert.True(ends.Count >= Hits / 2, $"only {ends.Count} hits at a {enemy}");
        return ends;
    }
}
