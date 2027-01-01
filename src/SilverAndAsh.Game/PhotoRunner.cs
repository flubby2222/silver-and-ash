using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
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
    private ScreenState Screen(bool menuOpen, MenuPage menuPage, bool boonOpen = false, PhotoSetup? setup = null) =>
        new(menuOpen, boonOpen, menuPage, settings, 0f, setup?.BoonPointed, setup?.InventoryPointed, setup?.InventoryItemPointed,
            setup?.InventoryItemRow ?? 0, setup?.InventoryItemsShown ?? 0, setup?.FreeCorner ?? default);

    // Builds a photo scene and ticks it to its moment, one frame per tick: views and banners age exactly as in a
    // game running at 60 frames per second. Then the cursor goes into the corner, so no box of the inventory is
    // drawn as "under the mouse".
    private (PhotoSetup Setup, int Ticks) PlayScene(PhotoStudio studio, PhotoScene scene)
    {
        var setup = scene.Build(studio);
        session.EndSummary = null;   // the end screen of the scene before (issue #1436)
        StartScene(setup);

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

    // A scene shows the bars over the enemies as the player's settings say (issue #1315), unless it is a picture of the
    // bars themselves (issue #1578).
    private void StartScene(PhotoSetup setup)
    {
        session.EnemyHealthBars = settings.EnemyHealthBars || setup.ShowsEnemyBars;
        session.ShowDamageNumbers = settings.DamageNumbers || setup.ShowsDamageNumbers;
        session.StartScene(setup);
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
        var settingsPage = SettingsRows.PageOf(setup.SettingsSelected);
        settingsMenu.ShowTab(settingsPage);
        settingsMenu.Selected = SettingsRows.PlaceOnPage(settingsPage, setup.SettingsSelected);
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

            var sample = setup.Menu == PhotoMenu.Sample;
            var menuOpen = setup.Menu is not (PhotoMenu.None or PhotoMenu.Travel or PhotoMenu.LevelUp or PhotoMenu.End
                or PhotoMenu.Sample);
            var boonOpen = setup.Menu == PhotoMenu.LevelUp;
            var frozen = menuOpen || sample || setup.EndSummary is not null;
            screenPainter.DrawScreen(Screen(menuOpen, menuPage, boonOpen, setup), SimulationClock.SecondsPerTick, frozen, debugInfo: false);
            if (sample)
            {
                // The sample page of the menu Bausteine (issue #1669): no window of the game, so only a photo draws it.
                SampleWindow.Draw(session.GameWorld, session.Seconds);
            }

            if (setup.ClipNotice is var (headline, detail))
            {
                screenPainter.DrawClipNotice(Screen(menuOpen, menuPage), headline, detail);
            }
        }

        travelWindow.Close();
        if (setup.MarksFreeCorner)
        {
            FreeCornerMark.Draw(setup.FreeCorner, picture.Width, picture.Height);
        }
    }

    // Clip mode (--clip, issue #286): the same as a photo, but a picture of the whole window before the first
    // tick and after every n-th one, into <folder>/<scene>/frame-0000.png and on.
    private void FilmClips(PhotoStudio studio)
    {
        foreach (var clip in photos.Clips)
        {
            var setup = clip.Build(studio);
            StartScene(setup);
            session.StartRoarFromState();
            var clipFolder = Path.Combine(photos.Folder, clip.Name);
            Directory.CreateDirectory(clipFolder);
            foreach (var old in Directory.EnumerateFiles(clipFolder, "frame-*.png"))
            {
                // Pictures of an earlier, longer take would end up in the clip.
                File.Delete(old);
            }

            // Times of an earlier take do not belong to these pictures either.
            File.Delete(Path.Combine(clipFolder, ClipFrameTimes.FileName));
            var times = photos.ClipTimes ? new ClipFrameTimes() : null;

            // The views take the world as it is, without time passing: the first picture comes before any tick, and
            // fresh views would still show the boxes instead of the weapons in hand.
            updateViews(0f);
            Raylib.SetMousePosition(0, 0);
            var frames = 0;
            var pictureEnd = 0L;
            var taken = setup.Film(
                clip.FrameEvery,
                frame: tick =>
                {
                    // Between two pictures run the ticks, their events and the views.
                    var update = frames == 0 ? 0 : Stopwatch.GetElapsedTime(pictureEnd).TotalMilliseconds;
                    var draw = FilmPicture(Path.Combine(clipFolder, $"frame-{frames++:0000}.png"), timed: times is not null);
                    times?.Add(tick, draw, update);
                    pictureEnd = Stopwatch.GetTimestamp();
                },
                afterTick: AfterTick);
            var fps = clip.FramesPerSecond.ToString("0", CultureInfo.InvariantCulture);
            log?.Info($"Clip '{clip.Name}': {taken.Count} pictures over {taken[^1]} ticks, {fps} per second: {clipFolder}");
            Console.WriteLine($"{clip.Name}: {clipFolder} ({taken.Count} pictures, {fps} fps)");
            if (times is not null)
            {
                SaveTimes(clip, clipFolder, times);
            }
        }
    }

    // One picture of a clip: the whole window drawn, saved and shown. Returns the milliseconds the drawing took; reading
    // the picture back and saving it are not counted. Timed, it waits for the graphics card first, so that the work of this
    // picture is counted here and not hidden in the reading back.
    private double FilmPicture(string path, bool timed)
    {
        var start = Stopwatch.GetTimestamp();
        worldPainter.Draw(alpha: 1f, SimulationClock.SecondsPerTick, look);
        Raylib.BeginDrawing();
        screenPainter.DrawScreen(Screen(menuOpen: false, MenuPage.Main), SimulationClock.SecondsPerTick, frozen: false, debugInfo: false);
        Rlgl.DrawRenderBatchActive();
        if (timed)
        {
            WaitForGraphicsCard();
        }

        var drawn = Stopwatch.GetElapsedTime(start);
        var screen = Raylib.LoadImageFromScreen();
        Raylib.ExportImage(screen, path);
        Raylib.UnloadImage(screen);
        start = Stopwatch.GetTimestamp();
        Raylib.EndDrawing();
        return (drawn + Stopwatch.GetElapsedTime(start)).TotalMilliseconds;
    }

    // OpenGL 1.1, exported by opengl32.dll itself: returns once everything drawn so far is done. Raylib has no call for it.
    [DllImport("opengl32.dll", EntryPoint = "glFinish")]
    private static extern void WaitForGraphicsCard();

    private void SaveTimes(MotionScene clip, string clipFolder, ClipFrameTimes times)
    {
        var path = Path.Combine(clipFolder, ClipFrameTimes.FileName);
        File.WriteAllText(path, times.Csv());
        foreach (var line in times.Summary().Append($"times: {path}").Concat(ClipFrameTimes.Notes))
        {
            log?.Info($"Clip '{clip.Name}' {line}");
            Console.WriteLine($"{clip.Name}: {line}");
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
