using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace SilverAndAsh.Core.Tests;

/// <summary>
/// tools/models/achsen.py (issue #841) as a check that runs with the tests: grip and blade of every weapon without a
/// hand lie on one axis. Once on the game's own models, once on a copy in which the blade of blade_whole.glb is turned
/// against its grip - that one has to fail, and because of the angle, not because a part was not found.
/// </summary>
public class AchsenScriptTests
{
    // Clearly above the script's tolerance of 2 degrees; small enough that the script still finds the blade near its point.
    private const float KinkDegrees = 8f;

    [Fact]
    public void Every_weapon_without_a_hand_is_straight_in_the_games_models()
    {
        var result = Run([]);

        Assert.True(result.ExitCode == 0, $"achsen.py failed ({result.ExitCode}):\n{result.Output}\n{result.Error}");
        Assert.Contains(result.Lines, line => line.StartsWith("OK", StringComparison.Ordinal) && line.Contains("blade_whole.glb") && line.Contains("erwartet  0.0"));
        Assert.DoesNotContain(result.Lines, line => line.StartsWith("FEHLER", StringComparison.Ordinal));
    }

    [Fact]
    public void A_blade_turned_against_its_grip_fails_because_of_the_angle()
    {
        using var folder = new TempFolder();
        var models = Path.GetDirectoryName(RepositoryFiles.Find("assets/models/blade_whole.glb"))!;
        foreach (var file in Directory.EnumerateFiles(models, "*.glb"))
        {
            File.Copy(file, Path.Combine(folder.Path, Path.GetFileName(file)));
        }

        var bent = Path.Combine(folder.Path, "blade_whole.glb");
        File.WriteAllBytes(bent, TurnPart(File.ReadAllBytes(bent), "sword", KinkDegrees));

        var result = Run(["--models", folder.Path]);

        Assert.True(result.ExitCode == 1, $"achsen.py should fail with 1, got {result.ExitCode}:\n{result.Output}\n{result.Error}");
        var failed = Assert.Single(result.Lines, line => line.StartsWith("FEHLER", StringComparison.Ordinal));
        Assert.Contains("blade_whole.glb", failed);
        Assert.DoesNotContain("nicht gefunden", failed);

        // "... Klinge zu Griff:   8.0 Grad, erwartet  0.0": the measured angle is the kink that was built in.
        var measured = failed[(failed.IndexOf(':') + 1)..failed.IndexOf("Grad", StringComparison.Ordinal)];
        Assert.Equal(KinkDegrees, float.Parse(measured, CultureInfo.InvariantCulture), 0.2f);
    }

    // The same .glb with the part's node turned round x by the given angle: only the JSON chunk changes.
    private static byte[] TurnPart(byte[] glb, string part, float degrees)
    {
        var jsonLength = (int)BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(12));
        var json = JsonNode.Parse(glb.AsSpan(20, jsonLength))!;
        var node = json["nodes"]!.AsArray().Single(candidate => (string?)candidate!["name"] == part)!;
        var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 360f);
        node["rotation"] = new JsonArray(sin, 0f, 0f, cos);

        var text = Encoding.UTF8.GetBytes(json.ToJsonString());
        var padded = new byte[(text.Length + 3) / 4 * 4];
        Array.Fill(padded, (byte)' ');
        text.CopyTo(padded, 0);

        var rest = glb.AsSpan(20 + jsonLength);
        var result = new byte[20 + padded.Length + rest.Length];
        glb.AsSpan(0, 20).CopyTo(result);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(8), (uint)result.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(12), (uint)padded.Length);
        padded.CopyTo(result, 20);
        rest.CopyTo(result.AsSpan(20 + padded.Length));
        return result;
    }

    private static ScriptResult Run(string[] arguments)
    {
        var script = RepositoryFiles.Find("tools/models/achsen.py");
        var start = new ProcessStartInfo(OperatingSystem.IsWindows() ? "python" : "python3")
        {
            WorkingDirectory = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(script)))!,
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
        Assert.True(process.WaitForExit(TimeSpan.FromMinutes(1)), "achsen.py did not finish within a minute.");
        return new ScriptResult(process.ExitCode, output.Result, error.Result);
    }

    private sealed record ScriptResult(int ExitCode, string Output, string Error)
    {
        public string[] Lines => Output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    }

    private sealed class TempFolder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("silverash-achsen-test-").FullName;

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
