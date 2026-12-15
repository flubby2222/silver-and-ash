using System.Text.RegularExpressions;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #611: a restart (or reloaded values, or a photo scene) builds every view of the world anew, so no broken
/// column, flash, corpse or impact mark of the old run is left over. The views live in the game's
/// <c>RunSession</c> (issue #1160, step 2: they used to be locals of <c>Program.RunGame</c>), which no test can start
/// without a window, so this reads its source: every view made for the first world in its constructor is made again
/// in <c>StartFresh</c> the same way, and no other place swaps the world - not <c>Program.cs</c> either.
/// </summary>
public partial class RestartViewsTests
{
    private static readonly string Source = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/RunSession.cs"));
    // Program.cs and the parts that took work out of it (issue #1160, steps 3 to 9): no swap of the world in any of them.
    // Each file is read apart and counted on its own, never joined into one text.
    private static readonly string[] Program = new[]
    {
        "Program.cs", "GameStart.cs", "GameLoop.cs", "RunAssets.cs", "WorldPainter.cs", "ScreenPainter.cs", "PhotoRunner.cs",
        "MenuController.cs", "FrameInput.cs", "RunEvents.cs", "RunTicks.cs",
    }
    .Select(file => File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/" + file)))
    .ToArray();

    [Fact]
    public void StartFresh_makes_every_view_of_the_world_anew_as_the_first_world_got_it()
    {
        var views = ViewsOfTheFirstWorld();
        var startFresh = StartFreshBody();

        // The block is found and holds the views of issue #601 and its neighbours - else the test proves nothing.
        Assert.Contains("ColumnLooks", views.Keys);
        Assert.Contains("WallBreakView", views.Keys);
        Assert.Contains("GhoulView", views.Keys);

        var missing = views
            .Where(view => !startFresh.Contains($"{view.Key} = {view.Value};", StringComparison.Ordinal))
            .Select(view => $"{view.Key} = {view.Value};")
            .ToList();
        Assert.True(missing.Count == 0, $"StartFresh does not make anew: {string.Join(" ", missing)}");
    }

    [Fact]
    public void Only_StartFresh_swaps_the_world_so_every_new_world_gets_fresh_views()
    {
        var swaps = WorldSwap().Matches(Source).Count + Program.Sum(part => WorldSwap().Matches(part).Count);
        var inStartFresh = WorldSwap().Matches(StartFreshBody()).Count;

        Assert.Equal(1, inStartFresh);
        Assert.Equal(inStartFresh, swaps);

        // A second session would swap the world past StartFresh, the factories hanging on the old one: Program.cs makes
        // exactly one ("var session = new RunSession(...)") and assigns no other.
        Assert.Equal(1, Program.Sum(part => Regex.Matches(part, @"new RunSession\(").Count));
        Assert.All(Program, part => Assert.Empty(SessionSwap().Matches(part)));
    }

    // The views made for the first world: every local between the player and the input whose value is a new object or
    // comes from a factory (newGhoulView()), as name -> what it is made of. using-declarations (window resources that
    // last the whole game) and the factories themselves are not views of one world.
    private static Dictionary<string, string> ViewsOfTheFirstWorld()
    {
        var start = Source.IndexOf("Player = firstWorld.Player;", StringComparison.Ordinal);
        var end = Source.IndexOf("public GameWorld GameWorld {", StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, "RunSession.cs no longer makes the views between the player and the properties.");
        return ViewDeclaration().Matches(Source[start..end]).ToDictionary(match => match.Groups["name"].Value, match => match.Groups["made"].Value);
    }

    private static string StartFreshBody()
    {
        var start = Source.IndexOf("void StartFresh(GameWorld world)", StringComparison.Ordinal);
        Assert.True(start >= 0, "Program.cs has no StartFresh any more.");

        // From its opening brace to the brace that closes it.
        var open = Source.IndexOf('{', start);
        var depth = 0;
        for (var i = open; i < Source.Length; i++)
        {
            depth += Source[i] switch { '{' => 1, '}' => -1, _ => 0 };
            if (depth == 0)
            {
                return Source[open..(i + 1)];
            }
        }

        throw new InvalidOperationException("StartFresh is not closed.");
    }

    [GeneratedRegex(@"^[ \t]*(?<name>[A-Z_]\w*)[ \t]*=[ \t]*(?<made>new \w+\([^;]*\)|\w+\(\));", RegexOptions.Multiline)]
    private static partial Regex ViewDeclaration();

    // An assignment to the world, from anywhere ("session.GameWorld = ..." as well) - except the constructor's one line that
    // takes the first world ("GameWorld = firstWorld;"), which is the world the views are made for, not a swap.
    [GeneratedRegex(@"^[ \t]*(?:\w+\.)?GameWorld[ \t]*=(?!=)(?![ \t]*firstWorld;)", RegexOptions.Multiline)]
    private static partial Regex WorldSwap();

    // A new assignment to the session variable or to GameStart's Session property (not the declaration "var session = ..."
    // and not the one Load makes with "new RunSession(", which the test above counts).
    [GeneratedRegex(@"^[ \t]*[Ss]ession[ \t]*=(?!=)(?![ \t]*new RunSession\()", RegexOptions.Multiline)]
    private static partial Regex SessionSwap();
}
