using System.Text.RegularExpressions;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Logging;

namespace SilverAndAsh.Core.Tests;

/// <summary>
/// Issue #1866: <c>--input-script</c> with <c>--hidden</c> plays a drive in a window that is never shown. The start options,
/// the folder, the end and the log lines are tested directly. Window, sound and loop live in the game project, which no test
/// can start, so those are read from the source, as <see cref="HiddenOptionTests"/> does; the drive itself is in the issue.
/// </summary>
public class HiddenDriveTests
{
    private static readonly string Base = Path.Combine(Path.GetTempPath(), "hidden-drive-tests");

    private static string[] Drive(string folder) => ["--input-script", "a.txt", "--hidden", "--out", folder];

    private static string MessageOf(params string[] args) => Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(args)).Message;

    private static string Read(string path) => File.ReadAllText(RepositoryFiles.Find(path));

    [Theory]
    [InlineData("--hidden", "--input-script", "a.txt", "--out", "x")]
    [InlineData("--out", "x", "--input-script", "a.txt", "--hidden", "--seed", "7", "--window", "854x480")]
    public void Hidden_goes_with_an_input_script_and_a_folder(params string[] args)
    {
        var options = LaunchOptions.Parse(args);

        Assert.True(options.Hidden);
        Assert.Equal("a.txt", options.InputScriptPath);
        Assert.Equal("x", options.PhotoFolder);
    }

    [Fact]
    public void A_hidden_drive_needs_a_folder_and_a_visible_one_takes_none()
    {
        Assert.Equal(
            "'--hidden' with '--input-script' needs '--out <folder>' - the drive keeps its settings, logs and progress there.",
            MessageOf("--input-script", "a.txt", "--hidden"));
        Assert.Equal("'--out' only goes with '--photo', '--clip' or '--hidden --input-script'.", MessageOf("--input-script", "a.txt", "--out", "x"));
        Assert.Equal(
            "'--input-script' plays keys and mouse in the running game; '--photo', '--bench' and '--clip' take none.",
            MessageOf("--input-script", "a.txt", "--hidden", "--out", "x", "--bench", "room-combat"));
    }

    [Fact]
    public void The_release_version_refuses_a_hidden_drive()
    {
        var options = LaunchOptions.Parse(Drive("x"));

        var error = Assert.Throws<ArgumentException>(() => DebugOnlyOptions.RejectAll(options, smoke: false));

        Assert.Equal("'--hidden' works only in the debug version (dotnet run).", error.Message);
    }

    [Fact]
    public void Only_hidden_together_with_a_script_makes_a_hidden_drive()
    {
        Assert.Null(HiddenDrive.For(LaunchOptions.Parse([]), Base));
        Assert.Null(HiddenDrive.For(LaunchOptions.Parse(["--input-script", "a.txt"]), Base));
        Assert.Null(HiddenDrive.For(LaunchOptions.Parse(["--photo", "all", "--hidden", "--out", "x"]), Base));
        Assert.Equal(Path.GetFullPath("x"), HiddenDrive.For(LaunchOptions.Parse(Drive("x")), Base)!.Folder);
    }

    [Theory]
    [InlineData("SilverAndAsh")]
    [InlineData("SilverAndAsh/")]
    [InlineData("SilverAndAsh/drive")]
    [InlineData("silverandash/drive")]
    [InlineData("other/../SilverAndAsh")]
    public void The_players_data_folder_is_no_folder_for_a_drive(string inside)
    {
        var folder = Path.Combine(Base, inside);

        var error = Assert.Throws<ArgumentException>(() => HiddenDrive.For(LaunchOptions.Parse(Drive(folder)), Base));

        Assert.Equal($"'--out {folder}' lies in the player's data folder; a hidden drive needs a folder of its own.", error.Message);
        Assert.Equal(LogFolder.ToolFolder("temp"), LogFolder.For(Drive(folder), Base, "temp"));
    }

    [Theory]
    [InlineData("SilverAndAsh-drive")]
    [InlineData("other")]
    [InlineData("")]
    public void A_folder_next_to_or_above_the_players_is_a_folder_of_its_own(string beside)
    {
        var folder = Path.Combine(Base, beside);

        Assert.NotNull(HiddenDrive.For(LaunchOptions.Parse(Drive(folder)), Base));
        Assert.Equal(Path.Combine(Path.GetFullPath(folder), "logs"), LogFolder.For(Drive(folder), Base, "temp"));
    }

    [Fact]
    public void Without_a_folder_of_a_drive_the_log_goes_where_it_went_before()
    {
        Assert.Equal(LogFolder.ToolFolder("temp"), LogFolder.For(["--input-script", "a.txt", "--hidden"], Base, "temp"));
        Assert.Equal(LogFolder.ToolFolder("temp"), LogFolder.For(["--input-script", "a.txt", "--hidden", "--out"], Base, "temp"));
        Assert.Equal(LogFolder.ToolFolder("temp"), LogFolder.For(Drive(" "), Base, "temp"));
        Assert.Equal(LogFolder.ToolFolder("temp"), LogFolder.For(["--photo", "all", "--hidden", "--out", "x"], Base, "temp"));
        Assert.Equal(LogFolder.RoundFolder(Base), LogFolder.For(["--input-script", "a.txt", "--out", "x"], Base, "temp"));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("5 close", 6)]
    [InlineData("10 key W hold=60\n20 key Escape", 70)]
    [InlineData("7 click left 1 2 hold=4", 11)]
    public void A_script_is_over_when_every_step_is_played_and_let_go(string text, int end) =>
        Assert.Equal(end, InputScript.Parse(text, "a.txt").EndFrame);

    [Fact]
    public void The_player_is_over_in_the_frame_the_last_key_is_let_go()
    {
        var player = new InputScriptPlayer(InputScript.Parse("2 key W hold=3", "a.txt"));
        Assert.False(player.Over);

        for (var frame = 0; frame < 5; frame++)
        {
            player.BeginFrame();
            Assert.False(player.Over);
        }

        Assert.True(player.IsKeyDown("W"));
        player.BeginFrame();
        Assert.True(player.Over);
        Assert.False(player.IsKeyDown("W"));
    }

    [Fact]
    public void A_drive_ends_with_its_script_or_at_the_time_limit()
    {
        var limit = TimeSpan.FromMinutes(10);

        Assert.Null(HiddenDrive.End(scriptOver: false, TimeSpan.Zero));
        Assert.Null(HiddenDrive.End(scriptOver: false, limit - TimeSpan.FromTicks(1)));
        Assert.Equal(DriveEnd.TimeUp, HiddenDrive.End(scriptOver: false, limit));
        Assert.Equal(DriveEnd.ScriptOver, HiddenDrive.End(scriptOver: true, TimeSpan.Zero));
        Assert.Equal(DriveEnd.ScriptOver, HiddenDrive.End(scriptOver: true, limit));
    }

    [Fact]
    public void The_watchdog_calls_the_end_by_itself()
    {
        using var called = new ManualResetEventSlim();

        using var watchdog = HiddenDrive.Watchdog(called.Set, TimeSpan.FromMilliseconds(10));

        Assert.True(called.Wait(TimeSpan.FromSeconds(30)), "The watchdog did not call.");
    }

    [Theory]
    [InlineData(true, false, false, "Main", "title screen")]
    [InlineData(true, false, false, "Settings", "title screen, page Settings")]
    [InlineData(false, false, false, "Main", "run")]
    [InlineData(false, false, false, "Settings", "run")]
    [InlineData(false, true, false, "Main", "pause menu")]
    [InlineData(false, true, false, "ConfirmQuit", "pause menu, page ConfirmQuit")]
    [InlineData(false, false, true, "Main", "end screen")]
    [InlineData(true, false, true, "Main", "title screen")]
    public void The_stand_names_the_screen_and_its_page(bool onTitle, bool menuOpen, bool runOver, string page, string stand) =>
        Assert.Equal(stand, HiddenDrive.Stand(onTitle, menuOpen, runOver, page));

    [Fact]
    public void The_log_gets_a_line_when_the_game_stands_somewhere_else()
    {
        var drive = HiddenDrive.For(LaunchOptions.Parse(Drive("x")), Base)!;

        Assert.Equal("Drive: frame 0, tick 0: title screen.", drive.Note(0, 0, "title screen"));
        Assert.Null(drive.Note(1, 0, "title screen"));
        Assert.Equal("Drive: frame 120, tick 0: run.", drive.Note(120, 0, "run"));
    }

    // The example of the documentation, as a tester copies it.
    [Fact]
    public void The_pause_example_of_the_documentation_is_a_hidden_drive_that_opens_and_closes_the_pause()
    {
        var doc = Read("docs/eingabe-skript.md");
        var example = doc[doc.IndexOf("### Beispiel: Pause", StringComparison.Ordinal)..];
        var script = InputScript.Parse(Regex.Match(example, @"```text\r?\n([\s\S]*?)```").Groups[1].Value, "pause.txt");
        var command = Regex.Match(example, @"dotnet run --project src/SilverAndAsh\.Game -- (.+)").Groups[1].Value.Trim().Split(' ');

        Assert.Equal([120, 360, 480, 660, 720, 840], script.Steps.Select(step => step.Frame));
        Assert.Equal(["Enter", "W", "Escape", "Escape", "W"], script.Steps.Select(step => step.Action).OfType<KeyAction>().Select(key => key.Key));
        Assert.IsType<CloseAction>(script.Steps[^1].Action);
        Assert.NotNull(HiddenDrive.For(LaunchOptions.Parse(command), Base));
    }

    [Fact]
    public void The_window_of_a_drive_is_hidden_before_it_opens_and_keeps_its_own_pace()
    {
        var start = Read("src/SilverAndAsh.Game/GameStart.cs");
        var arm = Regex.Match(start, @"_ when drive is not null => ConfigFlags\.HiddenWindow \| ConfigFlags\.UnfocusedWindow \| ConfigFlags\.ResizableWindow,");
        var open = start.IndexOf("Raylib.InitWindow(", StringComparison.Ordinal);
        var load = start.IndexOf("start.Load(", StringComparison.Ordinal);
        var pace = start.IndexOf("Raylib.SetTargetFPS(HiddenDrive.FramesPerSecond);", StringComparison.Ordinal);
        var leave = start.IndexOf("FullScreenToggle.LeaveWindowAlone();", StringComparison.Ordinal);

        Assert.True(arm.Success && arm.Index < open, "A hidden drive must set ConfigFlags.HiddenWindow before the window opens.");
        Assert.True(arm.Index < start.IndexOf("_ => ConfigFlags.VSyncHint", StringComparison.Ordinal), "The arm of the drive must come before the visible one.");
        Assert.True(pace > open && pace < load, "The frame limit belongs after InitWindow and before loading.");
        Assert.True(leave > open && leave < load, "The settings are applied while loading: the window must be left alone before.");
    }

    [Fact]
    public void A_drive_opens_no_sound_device_and_a_switch_to_full_screen_leaves_its_window_alone()
    {
        var start = Read("src/SilverAndAsh.Game/GameStart.cs");
        Assert.Matches(@"sounds = Drive is null \? SoundPlayer\.Open\(.*\) : SoundPlayer\.Silent\(log\);", start);

        var sound = Read("src/SilverAndAsh.Game/Audio/SoundPlayer.cs");
        Assert.Single(Regex.Matches(sound, @"Raylib\.InitAudioDevice\(\)"));
        Assert.Matches(@"public static SoundPlayer Silent\(FileLog\? log\)\s*\{[^}]*return new SoundPlayer\(false, \[\], \[\], null, log\);\s*\}", sound);

        var toggle = Read("src/SilverAndAsh.Game/Input/FullScreenToggle.cs");
        var body = toggle[toggle.IndexOf("private static void Toggle()", StringComparison.Ordinal)..];
        var remembered = Regex.Match(body, @"if \(_remembered is \{ \} fullScreen\)\s*\{\s*_remembered = !fullScreen;\s*return;\s*\}");
        Assert.True(remembered.Success && remembered.Index < body.IndexOf("Raylib.", StringComparison.Ordinal),
            "Toggle must return for a window left alone before it touches the window.");
    }

    // Without this a drive would change the player's settings, runs.log and discoveries - and nobody would see it.
    [Fact]
    public void A_drive_keeps_its_data_in_its_own_folder_and_never_in_the_players()
    {
        var drive = HiddenDrive.For(LaunchOptions.Parse(Drive("x")), Base);

        Assert.Equal(Path.GetFullPath("x"), DataFolder.For(hidden: false, Base, "temp", drive));
        Assert.Equal(Path.GetFullPath("x"), DataFolder.For(hidden: true, Base, "temp", drive));
        Assert.Equal(Path.Combine(Base, "SilverAndAsh"), DataFolder.For(hidden: false, Base, "temp", drive: null));
        Assert.Equal(DataFolder.For(hidden: true, Base, "temp"), DataFolder.For(hidden: true, Base, "temp", drive: null));
    }

    [Fact]
    public void The_start_takes_its_data_folder_from_the_drive()
    {
        var start = Read("src/SilverAndAsh.Game/GameStart.cs");

        Assert.Matches(@"new GameStart \{[^}]*Drive = drive \}", start);
        Assert.Matches(@"var dataFolder = DataFolder\.For\([^;]*Path\.GetTempPath\(\), Drive\);", start);
    }

    [Fact]
    public void A_repeated_out_puts_log_and_data_into_the_same_folder()
    {
        string[] args = ["--input-script", "a.txt", "--hidden", "--out", "first", "--out", "last"];
        var drive = HiddenDrive.For(LaunchOptions.Parse(args), Base)!;

        Assert.Equal(Path.GetFullPath("last"), drive.Folder);
        Assert.Equal(Path.Combine(drive.Folder, "logs"), LogFolder.For(args, Base, "temp"));
    }

    [Fact]
    public void The_watchdog_counts_anew_when_the_loading_is_over()
    {
        using var called = new ManualResetEventSlim();
        using var watchdog = HiddenDrive.Watchdog(called.Set, TimeSpan.FromHours(1));

        HiddenDrive.CountAnew(watchdog, TimeSpan.FromMilliseconds(10));

        Assert.True(called.Wait(TimeSpan.FromSeconds(30)), "The watchdog did not take its new time.");

        var program = Read("src/SilverAndAsh.Game/Program.cs");
        Assert.Matches(@"RunGame\(newWorld[^;]*drive, watchdog\);", program);
        var loaded = program.IndexOf("start.OpenSound();", StringComparison.Ordinal);
        var anew = program.IndexOf("HiddenDrive.CountAnew(watchdog);", StringComparison.Ordinal);
        var loop = program.IndexOf("new GameLoop(", StringComparison.Ordinal);
        Assert.True(loaded > 0 && anew > loaded && loop > anew, "The count starts anew when loading is over, before the loop.");
    }

    [Fact]
    public void Only_the_debug_build_makes_a_drive_and_the_loop_ends_it_by_itself()
    {
        var program = Read("src/SilverAndAsh.Game/Program.cs");
        var make = program.IndexOf("drive = HiddenDrive.For(", StringComparison.Ordinal);
        var debug = program.LastIndexOf("#if DEBUG", make, StringComparison.Ordinal);
        Assert.True(make > 0 && debug >= 0 && program.IndexOf("#endif", debug, StringComparison.Ordinal) > make, "The drive belongs inside '#if DEBUG'.");
        Assert.Contains("HiddenDrive.Watchdog(", program, StringComparison.Ordinal);

        var loop = Read("src/SilverAndAsh.Game/GameLoop.cs");
        Assert.Contains("!menus.Quit && !DriveEnds(playing.Elapsed)", loop, StringComparison.Ordinal);
        Assert.Contains("HiddenDrive.End(Controls.ScriptOver, played)", loop, StringComparison.Ordinal);
        Assert.Contains("Environment.ExitCode = HiddenDrive.TimeUpExitCode;", loop, StringComparison.Ordinal);
    }
}
