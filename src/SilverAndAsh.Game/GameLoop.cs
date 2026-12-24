using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Audio;
using SilverAndAsh.Game.Audio.Mixer;
using SilverAndAsh.Game.Input;
using SilverAndAsh.Game.Recording;
using SilverAndAsh.Game.Rendering;

namespace SilverAndAsh.Game;

/// <summary>
/// The game loop (issue #1160, step 9): once per drawn frame it reads the input, steps the ticks, reads the events, draws the
/// picture and handles the menus, until the window is closed (X button) or "Quit" is chosen. It only drives the parts that
/// <see cref="GameStart"/> built - in the order the loop always had; the rules stay in Core, the drawing in the painters.
/// </summary>
internal sealed class GameLoop
{
    private readonly GameStart start;
    private readonly Func<GameWorld, GameWorld> nextWorld;
    private readonly FileLog? log;
    private readonly string displayVersion;
    private readonly LookVariant look;
    private readonly float speed;
    private readonly RunSession session;
    private readonly MenuController menus;
    private readonly FrameInput frame;
    private readonly TickAccumulator accumulator;
    private readonly WorldPainter worldPainter;
    private readonly ScreenPainter screenPainter;
    private readonly RunEvents events;
    private readonly SoundPlayer sounds;
    private readonly SoundPackSwitch soundPacks;
    private readonly RunTicks ticks;
    private readonly ClipRecording clips;
    private bool scriptEndLogged;
#if DEBUG
    private float reloadedNoticeSeconds;
#endif

    /// <summary>Takes the parts of <paramref name="start"/>; the sound must be open already (<see cref="GameStart.OpenSound"/>).</summary>
    public GameLoop(
        GameStart start, Func<GameWorld, GameWorld> nextWorld, FileLog? log, string displayVersion, LookVariant look, float speed)
    {
        this.start = start;
        this.nextWorld = nextWorld;
        this.log = log;
        this.displayVersion = displayVersion;
        this.look = look;
        this.speed = speed;
        this.session = start.Session;
        this.menus = start.Menus;
        this.frame = start.Frame;
        this.accumulator = start.Accumulator;
        this.worldPainter = start.WorldPainter;
        this.screenPainter = start.ScreenPainter;
        this.events = start.Events;
        this.sounds = start.Sounds;
        this.soundPacks = start.SoundPacks;
        this.ticks = start.Ticks;
        this.clips = start.Clips;
    }

    /// <summary>
    /// Core's clock for the music mixer (issue #1205): the world's tick and the part of the next one that has passed -
    /// none on the title screen, on the end screen and with --speed, where nothing promises the music its pace.
    /// </summary>
    private CoreReading? MusicClockReading() =>
        menus.OnTitle || session.EndSummary is not null || speed != 1f
            ? null
            : new CoreReading(session.GameWorld.Ticks, accumulator.Alpha, session.GameWorld);

    /// <summary>Runs until the window is closed or "Quit" is chosen, then leaves the run and saves the settings.</summary>
    public void Run()
    {
        // Without the title screen (--room) the world built above is the run: it starts as "Start" would start it.
        if (!menus.OnTitle)
        {
            session.StartFresh(session.GameWorld);
        }

        // Game loop: runs once per drawn frame until the window is closed (X button) or "Quit" is chosen.
        while (!Controls.WindowShouldClose() && !menus.Quit)
        {
            Frame();
        }

        // Closed in the middle of a run (window or "Quit").
        session.LeaveRun();

        // Closed in the middle of a drag: the dragged value is still written.
        menus.SaveOnExit();
    }

    // What the screen painter needs from the loop's own menu variables, as they are at this moment.
    private ScreenState Screen()
    {
#if DEBUG
        return new ScreenState(menus.MenuOpen, frame.BoonOpen, menus.Page, menus.Settings, reloadedNoticeSeconds, InventoryScroll: frame.InventoryScroll);
#else
        return new ScreenState(menus.MenuOpen, frame.BoonOpen, menus.Page, menus.Settings, 0f, InventoryScroll: frame.InventoryScroll);
#endif
    }

    // One drawn frame: the time and the sound, then the title screen or the run.
    private void Frame()
    {
        // The input script (--input-script, issue #1194) moves on to this frame before anything reads the input.
        Controls.BeginFrame();
        if (!scriptEndLogged && Controls.ScriptFinished)
        {
            scriptEndLogged = true;
            log?.Info($"Input script finished in frame {Controls.ScriptFrame}.");
        }
        // Time of the pictures moves with the game speed (--speed); sound and menus keep real time.
        var gameFrameSeconds = Raylib.GetFrameTime() * speed;
        session.Seconds += gameFrameSeconds;
        menus.EndSettingsDragOffPage();

        // Alt + Enter: window or borderless full screen (issue #350); the settings follow.
        menus.UpdateFullScreen();

        UpdateSound();

        // Title screen: no world runs, the mouse is free.
        if (menus.OnTitle)
        {
            TitleFrame();
            return;
        }

        RunFrame(gameFrameSeconds);
    }

    // Keys of the sound and the label view, the music and the loops of the world.
    private void UpdateSound()
    {
        // N mutes the game and turns it on again - anywhere, also on the title screen. Pure presentation, not tick input.
        if (Controls.IsKeyPressed(KeyboardKey.N))
        {
            sounds.ToggleMute();
        }

        // K switches the sound pack (issue #290), so the human can compare old and new in the game.
        if (Controls.IsKeyPressed(KeyboardKey.K))
        {
            soundPacks.Toggle();
            log?.Info($"Sound pack: {soundPacks.Current.Name}.");
        }

        soundPacks.Update(Raylib.GetFrameTime());

        // L hides and shows the labels of the showroom (issue #283) and the signs of the test course (issue #718).
        // Presentation only, never part of the world.
        if (session.LabelsOf(session.GameWorld) is not null && Controls.IsKeyPressed(KeyboardKey.L))
        {
            session.ShowroomLabelsShown = !session.ShowroomLabelsShown;
        }

        // The music (issue #271): the title theme on the title screen, the catacomb music in a run (held in the Esc
        // menu), none on the end screen - as it stood after the latest frame.
        sounds.MuffleMusic(MusicMuffle.Applies(frame.BoonOpen, menus.OnTitle, runOver: session.EndSummary is not null));
        sounds.Update(SoundBoard.MusicFor(new MusicSituation(menus.OnTitle, menus.MenuOpen, RunOver: session.EndSummary is not null, Part: events.Music.PartIn(session.GameWorld))), Raylib.GetFrameTime(), MusicClockReading(), session.GameWorld.Music);

        // The loops of things in the world (issue #815: the water of the well), heard from where the player stands;
        // none without a world to listen to, held while the Esc menu is open. Core says which, how loud and from where.
        sounds.Loops(
            menus.OnTitle || session.EndSummary is not null ? SoundLoops.Silent : SoundLoops.For(session.GameWorld, SoundListener.Of(session.Player)),
            held: menus.MenuOpen,
            Raylib.GetFrameTime());
    }

    private void TitleFrame()
    {
        menus.UpdateTitle(start.StartRun);

        Raylib.BeginDrawing();
        TitleScreen.Draw(menus.TitleMenu, displayVersion, buttons: menus.Page == MenuPage.Main);
        if (menus.Page != MenuPage.Main)
        {
            screenPainter.DrawMenuPage(Screen(), onTitle: true);
        }

        SoundPackNotice.Draw(soundPacks, SoundPackNotice.TitleTop);
        Raylib.EndDrawing();
    }

    // A frame of the run: the menus and the input, the ticks, the events and the drawing.
    private void RunFrame(float gameFrameSeconds)
    {
        var wasMenuOpen = menus.MenuOpen;
        var escClosedOverlay = frame.HandleEscape();

        menus.UpdateEscMenu(wasMenuOpen);

        menus.UpdateEndScreen(nextWorld);

        frame.Collect(escClosedOverlay);

        ticks.Step();

        // F9: the last seconds are handed over (issue #1038).
        clips.HandOverWhenAsked();

#if DEBUG
        // Test key: F5 reads the balancing file again and starts the level with its values.
        if (Controls.IsKeyPressed(KeyboardKey.F5))
        {
            start.ReloadBalance();
            reloadedNoticeSeconds = 2f;
        }

        reloadedNoticeSeconds = MathF.Max(0f, reloadedNoticeSeconds - Raylib.GetFrameTime());
#endif

        session.CameraShakeStrength = menus.Settings.CameraShake;   // the setting of the player (issue #1021)
        session.HitStopStrength = menus.Settings.HitStop;   // the setting of the player (issue #1030)
        session.EnemyHealthBars = menus.Settings.EnemyHealthBars;   // the setting of the player (issues #1279, #1315)
        events.UpdateViews(gameFrameSeconds);

        // 3. Rendering: draw the current state, blended between the last two ticks (no stutter
        //    on monitors faster than 60 Hz). No game rules in here.
        worldPainter.Draw(accumulator.Alpha, gameFrameSeconds, look);

        // 3b. ... which is scaled up onto the screen, the HUD on top.
        Raylib.BeginDrawing();

        // The picture goes into the recording (issue #1038) as long as the world moves: with everything on it, or before the
        // HUD if the settings say so (issue #1040).
        ClipFrameOrder.Draw(
            menus.Settings.ClipWithoutHud,
            screenPainter.DrawPicture,
            drawHud: () =>
            {
                screenPainter.DrawHud(Screen(), gameFrameSeconds, frame.Frozen, debugInfo: true);
                screenPainter.DrawSoundPackNotice(Screen(), soundPacks, clips.Saving);
            },
            takePicture: () => clips.Record(menus.Settings, session.GameWorld, playing: !frame.Frozen, Raylib.GetFrameTime()));
        screenPainter.DrawClipNotice(Screen(), clips.Saving);
        Raylib.EndDrawing();
    }
}
