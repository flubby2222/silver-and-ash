using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

namespace SilverAndAsh.Core.Tests;

/// <summary>
/// tools/hud/hud_atlas_pruefen.py (issues #402, #489) as a check that runs with the tests: every part of the HUD and menu
/// atlases has its counterpart in double resolution and comes from a script the check knows. Once on the game's own
/// atlases, then on copies of their tables that are broken on purpose.
/// </summary>
public class HudAtlasScriptTests
{
    private static readonly string[] Atlases =
        ["hud/hud_parts", "hud/hud_parts_x2", "menu/menu_parts", "menu/menu_parts_x2"];

    [Fact]
    public void The_checked_in_atlases_pass()
    {
        var result = Run([]);

        Assert.True(result.ExitCode == 0, $"hud_atlas_pruefen.py failed ({result.ExitCode}):\n{result.Output}\n{result.Error}");
        Assert.Contains(", 0 Fehler", result.Output);
    }

    [Fact]
    public void A_part_without_its_counterpart_in_double_resolution_fails()
    {
        using var folder = CopyOfTheAtlases();
        folder.Change("hud/hud_parts_x2", parts => parts.Remove(parts.Single(part => (string?)part!["name"] == "frame_life")));

        var result = Run(["--assets", folder.Path]);

        Assert.True(result.ExitCode == 1, $"hud_atlas_pruefen.py should fail with 1, got {result.ExitCode}:\n{result.Output}\n{result.Error}");
        Assert.Contains("FEHLER: hud_parts_x2: frame_life fehlt", result.Output);
        Assert.Contains(", 1 Fehler", result.Output);
    }

    [Fact]
    public void A_new_part_of_a_listed_script_needs_no_entry_anywhere()
    {
        using var folder = CopyOfTheAtlases();
        AddPart(folder, "frame_new", "tools/hud/hud_boss.py");

        var result = Run(["--assets", folder.Path]);

        Assert.True(result.ExitCode == 0, $"hud_atlas_pruefen.py failed ({result.ExitCode}):\n{result.Output}\n{result.Error}");
    }

    [Fact]
    public void A_part_of_a_script_that_is_not_listed_fails_and_says_where_to_enter_it()
    {
        using var folder = CopyOfTheAtlases();
        AddPart(folder, "frame_new", "tools/hud/hud_new.py");

        var result = Run(["--assets", folder.Path]);

        Assert.True(result.ExitCode == 1, $"hud_atlas_pruefen.py should fail with 1, got {result.ExitCode}:\n{result.Output}\n{result.Error}");
        Assert.Contains("frame_new kommt von tools/hud/hud_new.py; das Skript in KETTE", result.Output);
    }

    // The same part in the plain atlas and, doubled, in the fine one, lying on the first pixels of the picture.
    private static void AddPart(AtlasCopy folder, string name, string source)
    {
        foreach (var (atlas, factor) in new[] { ("hud/hud_parts", 1), ("hud/hud_parts_x2", 2) })
        {
            folder.Change(atlas, parts => parts.Add(new JsonObject
            {
                ["name"] = name,
                ["x"] = 0,
                ["y"] = 0,
                ["w"] = 4 * factor,
                ["h"] = 4 * factor,
                ["layoutX"] = 10 * factor,
                ["layoutY"] = 10 * factor,
                ["source"] = source,
            }));
        }
    }

    private static AtlasCopy CopyOfTheAtlases()
    {
        var copy = new AtlasCopy();
        foreach (var atlas in Atlases)
        {
            var target = System.IO.Path.Combine(copy.Path, atlas);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
            File.Copy(RepositoryFiles.Find($"assets/{atlas}.json"), target + ".json");
            File.Copy(RepositoryFiles.Find($"assets/{atlas}.png"), target + ".png");
        }

        return copy;
    }

    private static ScriptResult Run(string[] arguments)
    {
        var script = RepositoryFiles.Find("tools/hud/hud_atlas_pruefen.py");
        var start = new ProcessStartInfo(OperatingSystem.IsWindows() ? "python" : "python3")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        start.Environment["PYTHONIOENCODING"] = "utf-8";
        start.ArgumentList.Add(script);
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(TimeSpan.FromMinutes(1)), "hud_atlas_pruefen.py did not finish within a minute.");
        return new ScriptResult(process.ExitCode, output.Result, error.Result);
    }

    private sealed record ScriptResult(int ExitCode, string Output, string Error);

    private sealed class AtlasCopy : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("silverash-hud-atlas-test-").FullName;

        /// <summary>Rewrites the part list of one atlas table of the copy.</summary>
        public void Change(string atlas, Action<JsonArray> change)
        {
            var file = System.IO.Path.Combine(Path, atlas + ".json");
            var table = JsonNode.Parse(File.ReadAllText(file))!;
            change(table["parts"]!.AsArray());
            File.WriteAllText(file, table.ToJsonString());
        }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
