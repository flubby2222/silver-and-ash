using System.Text.RegularExpressions;

namespace SilverAndAsh.Core.Tests;

/// <summary>
/// Issue #1194: the input script only works if every read of keyboard, mouse and window focus in the game goes through
/// <c>Controls</c> (SilverAndAsh.Game). A window cannot be opened in a test, so this reads the sources, as
/// <see cref="StartConsoleSourceTests"/> does: one direct <c>Raylib.IsKeyDown</c> somewhere is a place the script cannot reach.
/// The real effect (a drive in a window that has no focus) is in the pull request.
/// </summary>
public class InputScriptSourceTests
{
    private static readonly Regex DirectRead = new(
        @"Raylib\.(IsKeyPressed|IsKeyDown|IsKeyReleased|IsMouseButtonPressed|IsMouseButtonDown|GetMousePosition|GetMouseDelta|GetMouseWheelMove|IsWindowFocused|WindowShouldClose)\(",
        RegexOptions.CultureInvariant);

    private static string Read(string relative) => File.ReadAllText(RepositoryFiles.Find(relative));

    [Fact]
    public void No_file_of_the_game_reads_keys_mouse_or_focus_around_Controls()
    {
        var folder = RepositoryFiles.Find("src/SilverAndAsh.Game");
        var offenders = Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && Path.GetFileName(file) != "Controls.cs")
            .Where(file => DirectRead.IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(folder, file))
            .ToList();

        Assert.Empty(offenders);
    }

    [Fact]
    public void Controls_itself_still_reads_the_real_devices()
    {
        var controls = Read("src/SilverAndAsh.Game/Input/Controls.cs");

        foreach (var call in new[] { "IsKeyPressed", "IsKeyDown", "IsMouseButtonPressed", "IsMouseButtonDown", "GetMousePosition", "GetMouseDelta", "GetMouseWheelMove", "IsWindowFocused", "WindowShouldClose" })
        {
            Assert.Contains($"Raylib.{call}(", controls, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_script_is_loaded_before_the_window_opens_and_only_in_the_debug_build()
    {
        var program = Read("src/SilverAndAsh.Game/Program.cs");
        var load = program.IndexOf("InputScript.Load(", StringComparison.Ordinal);
        var run = program.IndexOf("RunGame(", StringComparison.Ordinal);
        var debug = program.LastIndexOf("#if DEBUG", load, StringComparison.Ordinal);
        var end = program.IndexOf("#endif", debug, StringComparison.Ordinal);

        Assert.True(load > 0 && run > load, "Program.cs: the script must be read (and a broken one stop the start) before RunGame.");
        Assert.True(debug >= 0 && end > load, "Program.cs: reading the script belongs inside '#if DEBUG'.");
    }

    [Fact]
    public void Every_frame_begins_with_the_script_and_a_scripted_run_neither_hides_the_mouse_nor_takes_the_front()
    {
        var loop = Read("src/SilverAndAsh.Game/GameLoop.cs");
        var frame = loop.IndexOf("void Frame()", StringComparison.Ordinal);
        var begin = loop.IndexOf("Controls.BeginFrame();", StringComparison.Ordinal);
        var firstInput = loop.IndexOf("Controls.", frame + 1, StringComparison.Ordinal);

        Assert.True(frame > 0 && begin > frame, "GameLoop: Frame() must call Controls.BeginFrame().");
        Assert.Equal(begin, firstInput);

        var capture = Read("src/SilverAndAsh.Game/Input/RaylibInput.cs");
        Assert.Matches(@"Controls\.Scripted[\s\S]{0,200}Raylib\.DisableCursor", capture);
        Assert.Contains("Controls.Scripted ? ConfigFlags.UnfocusedWindow", Read("src/SilverAndAsh.Game/GameStart.cs"), StringComparison.Ordinal);
    }
}
