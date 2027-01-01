using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Discovery;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Audio;
using SilverAndAsh.Game.Input;
using SilverAndAsh.Game.Recording;
using SilverAndAsh.Game.Rendering;
using static SilverAndAsh.Game.HostSupport;

namespace SilverAndAsh.Game;

/// <summary>
/// Everything the game builds before its loop (issue #1160, step 8): the window, the font and the HUD, the balancing and the
/// player's settings, the <see cref="RunSession"/>, the menus, the input, the picture, the shader, the models and the painters
/// - in the order the game always did - and, after the photo modes, the sound and the ticks. It owns the window resources:
/// <see cref="Dispose"/> closes them in the reverse order, the window last. Presentation only; the rules stay in Core.
/// </summary>
internal sealed class GameStart : IDisposable
{
    private Func<int, Balance, GameWorld> newWorld = null!;
    private int? seed;
    private FileLog? log;
    private string balancePath = string.Empty;
    private HudView? hud;
    private ScreenEffectsView? screenEffectsView;
    private LevelShader? levelShader;
    private RunAssets? assets;
    private SoundPlayer? sounds;

    /// <summary>The hidden drive this start plays (issue #1866); null for every other start.</summary>
    public HiddenDrive? Drive { get; private init; }

    private GameStart()
    {
    }

    public RunSession Session { get; private set; } = null!;

    public Balance Balance { get; private set; } = null!;

    public MenuController Menus { get; private set; } = null!;

    public FrameInput Frame { get; private set; } = null!;

    public TickAccumulator Accumulator { get; private set; } = null!;

    public LowResolutionTarget Picture { get; private set; } = null!;

    public LevelShader LevelShader => levelShader!;

    public WorldPainter WorldPainter { get; private set; } = null!;

    public ScreenPainter ScreenPainter { get; private set; } = null!;

    public RunEvents Events { get; private set; } = null!;

    /// <summary>The sound player; there is none before <see cref="OpenSound"/> (photo modes never open a sound device).</summary>
    public SoundPlayer Sounds => sounds!;

    /// <summary>The recording of the last seconds (issue #1038), F9.</summary>
    public ClipRecording Clips { get; private set; } = null!;

    public RunTicks Ticks { get; private set; } = null!;

    /// <summary>
    /// Opens the window and builds what the loop and the photo modes need. Null if the hidden window of the smoke test could
    /// not be opened (the exit code is set); then nothing is left to close. If building throws, what is built is closed again.
    /// </summary>
    public static GameStart? Open(
        Func<int, Balance, GameWorld> newWorld, int? seed, string displayVersion, FileLog? log,
        PhotoRequest? photos, LookVariant look, WindowSize? window, bool startOnTitle, float speed, HiddenDrive? drive)
    {
        // No MSAA (edge smoothing): the hard pixel edges of the low resolution are wanted. The bench (--bench) draws as
        // fast as it can: no VSync, and no frame rate limit is set anywhere.
        // The smoke test (--smoke, issue #329) draws into a hidden window, also without VSync: nobody watches it. Raylib's own
        // lines only from warnings on, so its result stays readable.
        if (photos is { Smoke: true })
        {
            Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
        }

        // --hidden (issue #1434): the flag is set before InitWindow, so the window is not on screen for a single moment.
        Raylib.SetConfigFlags(photos switch
        {
            { Smoke: true } => ConfigFlags.HiddenWindow,
            { Hidden: true } => ConfigFlags.HiddenWindow | ConfigFlags.ResizableWindow,
            { Bench: true } => ConfigFlags.ResizableWindow,
            // A hidden drive (issue #1866): never shown, and without VSync - it sets its own pace below.
            _ when drive is not null => ConfigFlags.HiddenWindow | ConfigFlags.UnfocusedWindow | ConfigFlags.ResizableWindow,
            // A window for an input script (issue #1194) opens without asking for the focus where the system lets it.
            _ => ConfigFlags.VSyncHint | ConfigFlags.ResizableWindow | (Controls.Scripted ? ConfigFlags.UnfocusedWindow : 0),
        });
        Raylib.InitWindow(window?.Width ?? CameraFrame.StartWindowWidth, window?.Height ?? CameraFrame.StartWindowHeight, "Silver & Ash");
        if (photos is { Smoke: true } && !Raylib.IsWindowReady())
        {
            // E.g. a machine without a graphics card: Windows' own OpenGL stops at 1.1, Raylib needs 3.3.
            Console.Error.WriteLine("SMOKE could not open the hidden window (OpenGL 3.3 needed) - no scene was drawn.");
            log?.Error("Smoke test: the hidden window could not be opened.");
            Environment.ExitCode = SmokeCheck.NoWindowExitCode;
            return null;
        }

        if (drive is not null)
        {
            Raylib.SetTargetFPS(HiddenDrive.FramesPerSecond);
            FullScreenToggle.LeaveWindowAlone();
        }

        BringWindowOnScreen(log);
        WeaponDepthPass.SetWorldClipPlanes();

        // Esc must not close the game - it opens the Esc menu.
        Raylib.SetExitKey(KeyboardKey.Null);

        var start = new GameStart { newWorld = newWorld, seed = seed, log = log, Drive = drive };
        try
        {
            start.Load(displayVersion, photos, look, window, startOnTitle, speed);
            return start;
        }
        catch
        {
            try
            {
                start.Dispose();
            }
            catch (Exception closing)
            {
                // The first failure is the one to report; a failure while closing must not hide it.
                log?.Error("Closing after a failed start threw as well.", closing);
            }

            throw;
        }
    }

    private void Load(string displayVersion, PhotoRequest? photos, LookVariant look, WindowSize? window, bool startOnTitle, float speed)
    {
        // The game's own pixel font for all texts (issue #367).
        var fontsDirectory = Path.Combine(AppContext.BaseDirectory, "assets", "fonts");
        PixelText.Load(fontsDirectory, log);
        MenuArt.Load(Path.Combine(AppContext.BaseDirectory, "assets", "menu"), log);

        // The HUD from its parts picture (issue #369).
        hud = HudView.Load(Path.Combine(AppContext.BaseDirectory, "assets", "hud"), fontsDirectory, log);
        MenuArt.PlaceUnder(hud);

        // Balancing values from assets/balance.json - a broken file only costs warnings in the log, never the game.
        balancePath = Path.Combine(AppContext.BaseDirectory, "assets", "balance.json");
        Balance = LoadBalance(balancePath, log);

        // The player's own settings (sensitivity, volumes, full screen; issue #349), kept locally:
        // %LOCALAPPDATA%\SilverAndAsh\settings.json. Photos, the bench and --window keep the window as it is.
        // A hidden run (--hidden, issue #1434) keeps its files elsewhere: the settings, runs.log and recordings below.
        // A hidden drive (issue #1866) writes settings and progress, into the folder --out names.
        var dataFolder = Drive?.Folder ?? DataFolder.For(
            photos?.Hidden == true, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Path.GetTempPath());
        var settingsPath = Path.Combine(dataFolder, "settings.json");
        var settings = SettingsFile.Load(settingsPath);
        if (photos is null && window is null && FullScreenToggle.Set(settings.FullScreen))
        {
            LogDisplay(log);
        }

        settings = settings with { FullScreen = FullScreenToggle.IsFullScreen };

        // Recordings (issue #1038) stay on this machine, next to the photos: %LOCALAPPDATA%\SilverAndAsh\recordings.
        Clips = new ClipRecording(Path.Combine(dataFolder, "recordings"), log);

        // One line per finished run, also local: %LOCALAPPDATA%\SilverAndAsh\runs.log.
        var runLogPath = Path.Combine(dataFolder, "runs.log");

        // The whole simulation (level, player, enemies) and its views live in the RunSession. "Start" on the title screen
        // begins a run with a new seed (unless --seed is given), so every run looks different; it goes into the log, so a
        // strange run can be repeated. Until then this world only stands in.
        // The pieces this machine has found (issue #1312) sit next to settings.json. Photos, clips and bots never touch the file.
        var discovery = photos is null
            ? PieceDiscovery.FromFile(Path.Combine(dataFolder, "discovered.json"))
            : PieceDiscovery.AllFound();
        Session = new RunSession(newWorld(seed ?? Random.Shared.Next(), Balance), log, hud, runLogPath, discovery);
        screenEffectsView = new ScreenEffectsView();
        var input = new RaylibInput();

        // The menus and the settings (issue #1160, step 5): the title screen, the Esc menu, the settings page, the question
        // before quitting and the end screen live in the MenuController; the loop asks it where they stand.
        Menus = new MenuController(Session, input, settings, settingsPath, log, startOnTitle);

        // The input of the loop (issue #1160, step 6): Esc, the bonus window, the travel window, the menu keys and what waits
        // for the next tick.
        Frame = new FrameInput(Session, input, Menus);

        Accumulator = new TickAccumulator(speed);
        Picture = new LowResolutionTarget(look.RenderHeight);

        // Lantern light and fog: a small program for the graphics card (assets/shaders/), for everything in the 3D world.
        levelShader = new LevelShader(Path.Combine(AppContext.BaseDirectory, "assets", "shaders"));
        levelShader.Apply(look);

        // The models, textures and views from assets/ (issue #1160, step 5); they also reach the session's views and the HUD.
        assets = new RunAssets(Session, hud, levelShader, log);
        // Drawing the world and the screen: the painters hold what they need (issue #1160, step 3); the game loop keeps the
        // menu variables and hands them over with Screen().
        WorldPainter = new WorldPainter(
            Session, Picture, levelShader, screenEffectsView, assets);

        ScreenPainter = new ScreenPainter(
            Session, Picture, hud, Frame.TravelWindow, Menus.EndMenu, Menus.TitleMenu, Menus.EscMenuView, Menus.QuitMenu, Menus.SettingsMenuView, displayVersion);

        // What the views take from the world (issue #1160, step 7): the events after every tick, the views per frame.
        Events = new RunEvents(Session, hud, assets);
    }

    /// <summary>
    /// Sound (issue #267) - only after photo and bench mode: those never open a sound device. No device, a missing or broken
    /// file: a warning in the log, the game runs silent or without that sound. Then the menus' sound and the ticks of the loop.
    /// </summary>
    public void OpenSound()
    {
        // A hidden drive (issue #1866) is not to be heard: no device at all.
        sounds = Drive is null ? SoundPlayer.Open(Path.Combine(AppContext.BaseDirectory, "assets", "audio"), log) : SoundPlayer.Silent(log);
        sounds.UseBalance(Balance.Music);

        // The menus click and take the volumes of the settings from now on (issue #291, issue #349).
        Menus.UseSound(sounds);

        // The ticks of each frame, with their events and sounds, and the end screen of a run (issue #1160, step 7).
        Ticks = new RunTicks(Session, Frame, Menus, Events, Accumulator, sounds);
    }

    /// <summary>
    /// "Start" on the title screen begins a run with a new seed (unless --seed is given), so every run looks different. It
    /// goes into the log, so a strange run can be repeated.
    /// </summary>
    public void StartRun() => Session.StartFresh(newWorld(seed ?? Random.Shared.Next(), Balance));

#if DEBUG
    /// <summary>Test key F5: reads the balancing file again and starts the level with its values (the seed stays).</summary>
    public void ReloadBalance()
    {
        // The same seed: the same layout again (unless the layout values changed), now with the new values.
        Session.LeaveRun();
        var balance = LoadBalance(balancePath, log);
        sounds?.UseBalance(balance.Music);
        Session.StartFresh(newWorld(Session.GameWorld.Seed, balance));
        log?.Info("Balancing reloaded.");
    }
#endif

    /// <summary>
    /// Closes the window resources in the reverse order of building, the window last. Each step runs even if an earlier one
    /// throws (as the old <c>using</c> lines and <c>finally</c> did); the first failure is thrown at the end.
    /// </summary>
    public void Dispose()
    {
        Exception? first = null;
        foreach (var step in (Action[])[
            () => Clips?.Dispose(),
            () => sounds?.Dispose(),
            () => WorldPainter?.Dispose(),
            () => assets?.Dispose(),
            () => levelShader?.Dispose(),
            () => Picture?.Dispose(),
            () => screenEffectsView?.Dispose(),
            () => hud?.Dispose(),
            PixelText.Unload,
            MenuArt.Unload,
            Raylib.CloseWindow,

            // Last, with the window gone: a GIF that is still being written is finished (issue #1039).
            () => Clips?.FinishWriting()])
        {
            try
            {
                step();
            }
            catch (Exception exception)
            {
                first ??= exception;
            }
        }

        if (first is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(first).Throw();
        }
    }
}
