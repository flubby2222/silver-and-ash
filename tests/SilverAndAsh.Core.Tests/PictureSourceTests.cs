using System.Text.RegularExpressions;

namespace SilverAndAsh.Core.Tests;

/// <summary>
/// Issue #231, what a photo shows and where it goes. A window cannot be opened in a test, so this reads the sources of the
/// game, as <see cref="InputScriptSourceTests"/> does. That a scene gives the same picture alone and within
/// <c>--photo all</c> is compared by hash in the pull request.
/// </summary>
public class PictureSourceTests
{
    // The loop, the sound, timing for the log and the run log: none of them decides how a photo or a clip looks.
    private static readonly string[] MayReadAClock =
        ["FrameInput.cs", "GameLoop.cs", "RunTicks.cs", "PhotoRunner.cs", "RunSession.cs", "ClipRecording.cs", "MusicStream.cs", "TexturedModel.cs"];

    private static readonly Regex Clock = new(
        @"Raylib\.(GetTime|GetFrameTime)\(|DateTime(Offset)?\.(Now|UtcNow|Today)|Stopwatch|Environment\.TickCount|TimeProvider\.",
        RegexOptions.CultureInvariant);

    private static string Read(string relative) => File.ReadAllText(RepositoryFiles.Find(relative));

    [Fact]
    public void Every_scene_starts_at_the_same_picture_time()
    {
        var runner = Read("src/SilverAndAsh.Game/PhotoRunner.cs");

        // One way into a scene, for photos, clips, the bench and the smoke test - and it sets the time back first.
        Assert.Single(Regex.Matches(runner, @"session\.StartScene\("));
        var start = runner.IndexOf("private void StartScene(PhotoSetup setup)", StringComparison.Ordinal);
        var build = runner.IndexOf("session.StartScene(setup);", StringComparison.Ordinal);
        Assert.True(start > 0 && build > start, "PhotoRunner.StartScene must start the scene of the session.");
        Assert.Contains("session.Seconds = 0f;", runner[start..build], StringComparison.Ordinal);
    }

    [Fact]
    public void No_drawing_code_reads_a_clock()
    {
        var folder = RepositoryFiles.Find("src/SilverAndAsh.Game");
        var offenders = Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !MayReadAClock.Contains(Path.GetFileName(file), StringComparer.Ordinal))
            .Where(file => Clock.IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(folder, file))
            .ToList();

        Assert.Empty(offenders);
    }

    [Theory]
    [InlineData("PhotoFolder.EnsureWritable(folder);", 2)]
    [InlineData("PhotoFolder.EnsureWritable(Path.Combine(folder, scene.Name));", 1)]
    [InlineData("PhotoFolder.EnsureWritable(drive.Folder);", 1)]
    public void The_folders_are_tried_before_the_window_opens(string call, int times)
    {
        var program = Read("src/SilverAndAsh.Game/Program.cs");
        var run = program.IndexOf("RunGame(", StringComparison.Ordinal);

        Assert.True(run > 0, "Program.cs: RunGame opens the window.");
        Assert.Equal(times, Regex.Matches(program[..run], Regex.Escape(call)).Count);
    }
}
