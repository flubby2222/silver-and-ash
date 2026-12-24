using System.Globalization;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Diagnostics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Recording;
using SilverAndAsh.Game.Rendering;

namespace SilverAndAsh.Game;

/// <summary>
/// The modes that take pictures instead of playing (issue #1160, step 4): photo mode (--photo, issue #224), clip mode
/// (--clip, issue #286), bench (--bench, issue #233) and the smoke test (--smoke, issue #329). Every scene is built in
/// Core, ticked like the game ticks, drawn with the same painters as the game and saved - or, in the smoke test and the
/// bench, only judged or timed. Presentation only, no game rules.
/// </summary>
internal sealed class PhotoRunner
{
    private readonly PhotoRequest photos;
    private readonly Balance balance;
    private readonly FileLog? log;
    private readonly RunSession session;
    private readonly WorldPainter worldPainter;
    private readonly ScreenPainter screenPainter;
    private readonly LowResolutionTarget picture;
    private readonly LevelShader levelShader;
    private readonly MenuView titleMenu;
    private readonly MenuView escMenu;
    private readonly MenuView settingsMenu;
    private readonly MenuView quitMenu;
    private readonly TravelWindow travelWindow;
    private readonly string displayVersion;
    private readonly GameSettings settings;
    private readonly Action readEvents;
    private readonly Action<float> updateViews;
    private readonly ClipRecording clips;
    private LookVariant look;

    public PhotoRunner(
        PhotoRequest photos,
        Balance balance,
        FileLog? log,
        LookVariant look,
        RunSession session,
        WorldPainter worldPainter,
        ScreenPainter screenPainter,
        LowResolutionTarget picture,
        LevelShader levelShader,
        MenuView titleMenu,
        MenuView escMenu,
        MenuView settingsMenu,
        MenuView quitMenu,
        TravelWindow travelWindow,
        string displayVersion,
        GameSettings settings,
        Action readEvents,
        Action<float> updateViews,
        ClipRecording clips)
    {
        this.photos = photos;
        this.balance = balance;
        this.log = log;
        this.look = look;
        this.session = session;
        this.worldPainter = worldPainter;
        this.screenPainter = screenPainter;
        this.picture = picture;
        this.levelShader = levelShader;
        this.titleMenu = titleMenu;
        this.escMenu = escMenu;
        this.settingsMenu = settingsMenu;
        this.quitMenu = quitMenu;
        this.travelWindow = travelWindow;
        this.displayVersion = displayVersion;
        this.settings = settings;
        session.EnemyHealthBars = settings.EnemyHealthBars;   // a photo shows the bars as the player's settings say (issue #1315)
        this.readEvents = readEvents;
        this.updateViews = updateViews;
        this.clips = clips;
    }

    // Photo mode (--photo, issue #224): every scene is built in Core, ticked like the game ticks, drawn with the
    // same code as the game and saved twice - the small picture and the whole window with HUD. Then the game ends.
    // With --photo compare every scene is taken in every picture variant, then put together 2 x 2 (issue #234).
    public void Run()
    {
        var studio = new PhotoStudio(photos.Templates, balance);
        if (!photos.Bench && !photos.Smoke)
        {
            Directory.CreateDirectory(photos.Folder);
        }

        // Smoke test (--smoke, issue #329): every scene once, as a photo would take it, but only judged, not saved.
        if (photos.Smoke)
        {
            RunSmoke(studio);
            return;
        }

        TakePhotos(studio);
        FilmClips(studio);
        SaveComparisons();
    }

    private void RunSmoke(PhotoStudio studio)
    {
        var summary = SmokeCheck.Summarise([.. photos.Scenes.Select(scene => SmokeScene(studio, scene))]);
        foreach (var line in summary.Lines)
        {
            Console.WriteLine(line);
            log?.Info($"Smoke test: {line}");
        }

        Environment.ExitCode = summary.ExitCode;
    }

    private void TakePhotos(PhotoStudio studio)
    {
        IReadOnlyList<LookVariant> looks = photos.Compare ? LookVariants.All : [look];
        foreach (var (variant, scene) in looks.SelectMany(variant => photos.Scenes.Select(scene => (variant, scene))))
        {
            if (variant != look)
            {
                look = variant;
                levelShader.Apply(look);
                picture.FitToWindow(look.RenderHeight);
            }

            var suffix = photos.Compare ? $"-look{look.Number}" : string.Empty;
            var (setup, ticks) = PlayScene(studio, scene);
            if (photos.Bench)
            {
                MeasureFrames(scene, ticks);
                continue;
            }

            // PROBE #1528: many cameras and layer strengths from one scene.
            Probe.LayerProbe.Describe(session.GameWorld, session.Player.InterpolatedEyePosition(1f));
            var shots = Probe.LayerProbe.Shots();
            session.EnemyHealthBars = shots.Count == 0 && session.EnemyHealthBars;
            foreach (var shot in shots)
            {
                Probe.LayerProbe.Layer = (shot.Moss, shot.Style, shot.Earth);
                Probe.LayerProbe.Camera = shot.Eye is { } from && shot.Target is { } to ? (from, to) : null;
                worldPainter.Draw(alpha: 1f, SimulationClock.SecondsPerTick, look);
                Raylib.BeginDrawing();
                Raylib.EndDrawing();
                picture.SaveAs(Path.Combine(photos.Folder, $"{shot.Name}.png"));
                Console.WriteLine($"shot {shot.Name}");
            }

            if (shots.Count > 0)
            {
                continue;
            }

            worldPainter.Draw(alpha: 1f, SimulationClock.SecondsPerTick, look);
            Raylib.BeginDrawing();
            DrawPhotoScreen(setup);
            Rlgl.DrawRenderBatchActive();
            var screenPath = Path.Combine(photos.Folder, $"{scene.Name}{suffix}-screen.png");
            var screen = Raylib.LoadImageFromScreen();
            Raylib.ExportImage(screen, screenPath);
            Raylib.UnloadImage(screen);
            Raylib.EndDrawing();

            var picturePath = Path.Combine(photos.Folder, $"{scene.Name}{suffix}.png");
            picture.SaveAs(picturePath);
            log?.Info($"Photo '{scene.Name}' after {ticks} ticks: {picturePath}, {screenPath}");
            Console.WriteLine($"{scene.Name}: {picturePath} ({ticks} ticks)");
        }
    }

    // The simulation stands still; every frame is drawn in full, as in the game: world, then screen. Measured three times:
    // without and with the clip recorder (issue #1038), which takes its pictures as in a game at 60 frames per second, and
    // while its recording is written as a GIF (issue #1039).
    private void MeasureFrames(PhotoScene scene, int ticks)
    {
        var size = $"{Raylib.GetScreenWidth()} x {Raylib.GetScreenHeight()}";
        Report($"{scene.Name}", $"after {ticks} ticks, {size}: {TimeFrames(recording: null)}");

        using var process = System.Diagnostics.Process.GetCurrentProcess();
        var before = process.PrivateMemorySize64;
        var statistics = TimeFrames(recording: settings with { RecordClips = true });
        process.Refresh();
        Report($"{scene.Name}, recording", string.Create(CultureInfo.InvariantCulture,
            $"{statistics}; pictures {clips.MemoryBytes / 1e6:0.0} MB, process +{(process.PrivateMemorySize64 - before) / 1e6:0.0} MB"));
        TimeWriting(scene);

        // Let the recording go, so the next scene starts as this one did.
        clips.Record(settings with { RecordClips = false }, session.GameWorld, playing: false, 0f);
        GC.Collect();
    }

    private void Report(string name, string text)
    {
        log?.Info($"Bench '{name}' {text}");
        Console.WriteLine($"{name}: {text}");
    }

    private string TimeFrames(GameSettings? recording)
    {
        var times = new List<double>(PhotoRequest.MeasuredFrames);
        for (var frame = 0; frame < PhotoRequest.WarmUpFrames + PhotoRequest.MeasuredFrames; frame++)
        {
            var time = TimeFrame(recording);
            if (frame >= PhotoRequest.WarmUpFrames)
            {
                times.Add(time);
            }
        }

        return Summary(times);
    }

    // F9 on the full ring, into a folder below the temporary one - never beside the player's recordings. Frames are timed
    // as long as the GIF is being written; the pictures go on being taken, as in the game.
    private void TimeWriting(PhotoScene scene)
    {
        var folder = Path.Combine(Path.GetTempPath(), "SilverAndAsh-tools", "bench-recordings");
        var saving = new ClipSaving(clips.Recorder, folder, localAppData: string.Empty, log);
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        saving.Update(asked: true, 0f);
        var handOver = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;

        var times = new List<double>();
        while (saving.Writing)
        {
            times.Add(TimeFrame(settings with { RecordClips = true }));
        }

        var seconds = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalSeconds;
        saving.Finish();
        var frames = times.Count > 0 ? Summary(times) : "no frame drawn";
        Report($"{scene.Name}, writing the GIF", string.Create(CultureInfo.InvariantCulture,
            $"hand-over {handOver:0.000} ms, written after {seconds:0.00} s; {times.Count} frames meanwhile: {frames}; {saving.Target}"));
    }

    private double TimeFrame(GameSettings? recording)
    {
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        worldPainter.Draw(alpha: 1f, SimulationClock.SecondsPerTick, look);
        Raylib.BeginDrawing();
        ClipFrameOrder.Draw(
            recording?.ClipWithoutHud == true,
            screenPainter.DrawPicture,
            drawHud: () => screenPainter.DrawHud(Screen(menuOpen: false, MenuPage.Main), SimulationClock.SecondsPerTick, frozen: false, debugInfo: false),
            takePicture: () =>
            {
                if (recording is not null)
                {
                    clips.Record(recording, session.GameWorld, playing: true, SimulationClock.SecondsPerTick);
                }
            });
        Raylib.EndDrawing();
        return System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private static string Summary(List<double> times) =>
        string.Create(CultureInfo.InvariantCulture, $"{FrameTimeStatistics.From(times)}, slowest {times.Max():0.000} ms");

    // What the screen painter needs from the menu variables of the game loop: in photo mode the menus are closed, and a
    // photo of a menu sets the open page for one picture only.
    private ScreenState Screen(bool menuOpen, MenuPage menuPage, bool boonOpen = false, int? boonPointed = null, int inventoryScroll = 0) =>
        new(menuOpen, boonOpen, menuPage, settings, 0f, boonPointed, inventoryScroll);

    // Builds a photo scene and ticks it to its moment, one frame per tick: views and banners age exactly as in a
    // game running at 60 frames per second. Then the cursor goes into the corner, so no box of the inventory is
    // drawn as "under the mouse".
    private (PhotoSetup Setup, int Ticks) PlayScene(PhotoStudio studio, PhotoScene scene)
    {
        var setup = scene.Build(studio);
        session.EndSummary = null;   // the end screen of the scene before (issue #1436)
        session.StartScene(setup);

        // The scene "gorm-phase2" builds the roar by hand and so loses its event (issue #1240): start the effect from the state.
        session.StartRoarFromState();
        if (setup.IsModelProbe)
        {
            // The single target of the model probe: the loaded model, as in the game.
            session.GhoulView = session.NewGhoulView();
        }

        var ticks = setup.Run(afterTick: AfterTick);
        session.EndSummary = setup.EndSummary;   // as in the game: the run is over once its last tick has run (issue #1436)
        Raylib.SetMousePosition(0, 0);
        return (setup, ticks);
    }

    // What the game does after every tick of a scene: read the events, age the views, count the seconds.
    private void AfterTick()
    {
        readEvents();
        updateViews(SimulationClock.SecondsPerTick);
        session.Seconds += SimulationClock.SecondsPerTick;
        session.LevelNameSeconds = LevelNameBanner.After(session.LevelNameSeconds, SimulationClock.SecondsPerTick);
    }

    // One scene of the smoke test: drawn like a photo, then both pictures judged (SmokeCheck). An exception of the
    // scene is its failure; the run goes on with the next scene.
    private SmokeOutcome SmokeScene(PhotoStudio studio, PhotoScene scene)
    {
        try
        {
            var (setup, _) = PlayScene(studio, scene);
            worldPainter.Draw(alpha: 1f, SimulationClock.SecondsPerTick, look);
            Raylib.BeginDrawing();
            DrawPhotoScreen(setup);
            Rlgl.DrawRenderBatchActive();
            var screen = Raylib.LoadImageFromScreen();
            var screenPixels = ImagePixels.Rgba(screen);
            Raylib.UnloadImage(screen);
            Raylib.EndDrawing();
            return new SmokeOutcome(scene.Name, SmokeCheck.JudgeScene(scene.Name, picture.Pixels(), screenPixels));
        }
        catch (Exception exception)
        {
            log?.Error($"Smoke test: scene '{scene.Name}' threw.", exception);
            return new SmokeOutcome(scene.Name, SmokeCheck.Crashed(exception));
        }
    }

    // A photo's screen: the game's, or a menu over it (issue #349) - drawn by the same code as in the game.
    private void DrawPhotoScreen(PhotoSetup setup)
    {
        titleMenu.Open();
        escMenu.Open();
        settingsMenu.Open();
        quitMenu.Open();
        var menuPage = setup.Menu switch
        {
            PhotoMenu.Settings => MenuPage.Settings,
            PhotoMenu.Quit => MenuPage.ConfirmQuit,
            _ => MenuPage.Main,
        };
        if (setup.Menu == PhotoMenu.Title)
        {
            TitleScreen.Draw(titleMenu, displayVersion);
        }
        else
        {
            // The destination choice is a window over the game, not a menu (issue #480).
            if (setup.Menu == PhotoMenu.Travel)
            {
                travelWindow.Open(session.GameWorld.TravelChoices(session.GameWorld.Player));
            }

            var menuOpen = setup.Menu is not (PhotoMenu.None or PhotoMenu.Travel or PhotoMenu.LevelUp or PhotoMenu.End);
            var boonOpen = setup.Menu == PhotoMenu.LevelUp;
            var frozen = menuOpen || setup.EndSummary is not null;
            screenPainter.DrawScreen(Screen(menuOpen, menuPage, boonOpen, setup.BoonPointed, setup.InventoryScroll), SimulationClock.SecondsPerTick, frozen, debugInfo: false);
            if (setup.ClipNotice is var (headline, detail))
            {
                screenPainter.DrawClipNotice(Screen(menuOpen, menuPage), headline, detail);
            }
        }

        travelWindow.Close();
    }

    // Clip mode (--clip, issue #286): the same as a photo, but a picture of the whole window before the first
    // tick and after every n-th one, into <folder>/<scene>/frame-0000.png and on.
    private void FilmClips(PhotoStudio studio)
    {
        foreach (var clip in photos.Clips)
        {
            var setup = clip.Build(studio);
            session.StartScene(setup);
            session.StartRoarFromState();
            var clipFolder = Path.Combine(photos.Folder, clip.Name);
            Directory.CreateDirectory(clipFolder);
            foreach (var old in Directory.EnumerateFiles(clipFolder, "frame-*.png"))
            {
                // Pictures of an earlier, longer take would end up in the clip.
                File.Delete(old);
            }

            // The views take the world as it is, without time passing: the first picture comes before any tick, and
            // fresh views would still show the boxes instead of the weapons in hand.
            updateViews(0f);
            Raylib.SetMousePosition(0, 0);
            var frames = 0;
            var taken = setup.Film(
                clip.FrameEvery,
                frame: _ =>
                {
                    worldPainter.Draw(alpha: 1f, SimulationClock.SecondsPerTick, look);
                    Raylib.BeginDrawing();
                    screenPainter.DrawScreen(Screen(menuOpen: false, MenuPage.Main), SimulationClock.SecondsPerTick, frozen: false, debugInfo: false);
                    Rlgl.DrawRenderBatchActive();
                    var screen = Raylib.LoadImageFromScreen();
                    Raylib.ExportImage(screen, Path.Combine(clipFolder, $"frame-{frames++:0000}.png"));
                    Raylib.UnloadImage(screen);
                    Raylib.EndDrawing();
                },
                afterTick: AfterTick);
            var fps = clip.FramesPerSecond.ToString("0", CultureInfo.InvariantCulture);
            log?.Info($"Clip '{clip.Name}': {taken.Count} pictures over {taken[^1]} ticks, {fps} per second: {clipFolder}");
            Console.WriteLine($"{clip.Name}: {clipFolder} ({taken.Count} pictures, {fps} fps)");
        }
    }

    // The 2 x 2 sheets of --photo compare, put together from the window pictures of the four variants.
    private void SaveComparisons()
    {
        if (!photos.Compare)
        {
            return;
        }

        foreach (var scene in photos.Scenes)
        {
            var comparePath = Path.Combine(photos.Folder, $"{scene.Name}-compare.png");
            ComparisonSheet.Save(
                [.. LookVariants.All.Select(variant =>
                    (Path.Combine(photos.Folder, $"{scene.Name}-look{variant.Number}-screen.png"), variant.Label))],
                comparePath);
            log?.Info($"Comparison '{scene.Name}': {comparePath}");
            Console.WriteLine($"{scene.Name}: {comparePath}");
        }
    }
}
