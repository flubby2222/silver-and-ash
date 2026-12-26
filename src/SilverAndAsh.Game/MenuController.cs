using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Audio;
using SilverAndAsh.Game.Input;
using SilverAndAsh.Game.Rendering;
using static SilverAndAsh.Game.HostSupport;

namespace SilverAndAsh.Game;

/// <summary>
/// The menus of the game loop and the player's settings (issue #1160, step 5): the title screen, the Esc menu, the
/// settings page, the question before quitting and the end screen - which of them is open, what a click in them does, and
/// when a changed setting is applied and written to the file. The loop keeps the rest (bonus window, travel window, ticks)
/// and asks this class where the menus stand. Presentation only, no game rules.
/// </summary>
internal sealed class MenuController
{
    private readonly RunSession session;
    private readonly RaylibInput input;
    private readonly string settingsPath;
    private readonly FileLog? log;
    private readonly SettingsSliderDrag settingsDrag = new();
    private readonly VolumeLog volumeLog;

    // Set by UseSound once the sound device is open (after photo and bench mode, which never open one).
    private SoundPlayer? sounds;
    private SoundCues? menuCues;
    private bool settingsUnsaved;

    public MenuController(RunSession session, RaylibInput input, GameSettings settings, string settingsPath, FileLog? log, bool startOnTitle)
    {
        this.session = session;
        this.input = input;
        this.settingsPath = settingsPath;
        this.log = log;
        volumeLog = new VolumeLog(log);
        Settings = settings;

        // Title screen first (unless the start skips it); during a run Esc opens the menu (the world stands still - alone).
        OnTitle = startOnTitle;
        TitleMenu.Open();
    }

    /// <summary>The title screen is up: no world runs, the mouse is free.</summary>
    public bool OnTitle { get; private set; }

    /// <summary>The Esc menu is open: the world stands still.</summary>
    public bool MenuOpen { get; set; }

    /// <summary>"Quit" was chosen: the loop ends.</summary>
    public bool Quit { get; private set; }

    /// <summary>
    /// The settings and the question before quitting open from the title screen and from the Esc menu (issue #349); this
    /// says which page of the open menu is shown.
    /// </summary>
    public MenuPage Page { get; set; } = MenuPage.Main;

    /// <summary>The player's own settings (sensitivity, volumes, full screen; issue #349).</summary>
    public GameSettings Settings { get; private set; }

    public MenuView TitleMenu { get; } = new();

    public MenuView EscMenuView { get; } = new();

    public MenuView SettingsMenuView { get; } = SettingsMenu.NewMenu();

    public MenuView QuitMenu { get; } = new();

    public MenuView EndMenu { get; } = new();

    /// <summary>
    /// The sound device is open: the menu clicks sound, and the volumes of the settings count from now on. The menu click
    /// (issue #291) has its own choice of variants, so the run's sounds do not depend on the menus.
    /// </summary>
    public void UseSound(SoundPlayer player)
    {
        sounds = player;
        menuCues = new SoundCues(0);
        sounds.SetVolumes(Settings.MasterVolume, Settings.EffectsVolume, Settings.AmbienceVolume);
        volumeLog.Write(Settings);
    }

    /// <summary>Alt + Enter: window or borderless full screen (issue #350). The settings follow, so the menu shows it and the next start opens the same way (issue #349).</summary>
    public void UpdateFullScreen()
    {
        if (FullScreenToggle.Update())
        {
            AfterDisplaySwitch();
            ChangeSettings(Settings with { FullScreen = FullScreenToggle.IsFullScreen });
        }
    }

    /// <summary>A drag on a slider ends when the settings are not on screen - once per frame.</summary>
    public void EndSettingsDragOffPage()
    {
        // A drag on a slider ends when the settings are not on screen (left with Esc, Back, the window losing focus...)
        // - also with the button still down, so it never carries over into the next visit (issue #426).
        if (Page == MenuPage.Settings && (OnTitle || MenuOpen))
        {
            return;
        }

        settingsDrag.End();
        SaveSettingsWhenDue();
    }

    /// <summary>Closed in the middle of a drag: the dragged value is still written.</summary>
    public void SaveOnExit()
    {
        settingsDrag.End();
        SaveSettingsWhenDue();
    }

    /// <summary>
    /// The title screen's frame: free mouse, Esc back from a page, the buttons. <paramref name="startRun"/> begins a run
    /// when "Start" is chosen.
    /// </summary>
    public void UpdateTitle(Action startRun)
    {
        if (input.IsMouseCaptured)
        {
            input.ReleaseMouse();
        }

        // Esc leaves the settings or the question before quitting; on the title itself it does nothing.
        if (Controls.IsKeyPressed(KeyboardKey.Escape))
        {
            Page = MenuPage.Main;
        }
        else if (!UpdateMenuPage())
        {
            switch (TitleScreen.Update(TitleMenu))
            {
                case TitleScreen.Start:
                    startRun();
                    OnTitle = false;
                    MenuOpen = false;
                    break;
                case TitleScreen.Settings:
                    OpenMenuPage(MenuPage.Settings);
                    break;
                case TitleScreen.Quit:
                    OpenMenuPage(MenuPage.ConfirmQuit);
                    break;
            }

            PlayMenuClick(TitleMenu);
        }
    }

    /// <summary>The Esc menu of a frame: opens fresh when it just opened, then its page or its buttons.</summary>
    public void UpdateEscMenu(bool wasMenuOpen)
    {
        if (MenuOpen && !wasMenuOpen)
        {
            EscMenuView.Open();
            Page = MenuPage.Main;
        }

        if (MenuOpen && !UpdateMenuPage())
        {
            switch (EscMenu.Update(EscMenuView))
            {
                case EscMenu.Resume:
                    MenuOpen = false;
                    break;
                case EscMenu.Settings:
                    OpenMenuPage(MenuPage.Settings);
                    break;
                case EscMenu.Title:
                    session.LeaveRun();
                    OnTitle = true;
                    MenuOpen = false;
                    TitleMenu.Open();
                    break;
                case EscMenu.Quit:
                    OpenMenuPage(MenuPage.ConfirmQuit);
                    break;
            }

            PlayMenuClick(EscMenuView);
        }
    }

    /// <summary>The end screen of a frame, if the run is over: a new run or back to the title.</summary>
    public void UpdateEndScreen(Func<GameWorld, GameWorld> nextWorld)
    {
        if (session.EndSummary is { } summary)
        {
            switch (EndScreen.Update(EndMenu, summary))
            {
                case EndScreen.NewRun:
                    session.StartFresh(nextWorld(session.GameWorld));
                    break;
                case EndScreen.Title:
                    OnTitle = true;
                    session.EndSummary = null;
                    TitleMenu.Open();
                    break;
            }

            PlayMenuClick(EndMenu);
        }
    }

    private void PlayMenuClick(MenuView menu)
    {
        if (menu.Clicked)
        {
            sounds!.Play(menuCues!.For(SoundKind.MenuClick, SoundPack.Default));
        }
    }

    // A changed setting counts at once (issue #349) and is written to the file, so it also counts after a restart -
    // during a drag on a slider only once, when the drag ends (issue #426).
    private void ChangeSettings(GameSettings changed)
    {
        if (changed != Settings)
        {
            Settings = changed;
            settingsUnsaved = true;
            sounds!.SetVolumes(Settings.MasterVolume, Settings.EffectsVolume, Settings.AmbienceVolume);
            if (FullScreenToggle.Set(Settings.FullScreen))
            {
                AfterDisplaySwitch();
            }
        }

        SaveSettingsWhenDue();
    }

    private void SaveSettingsWhenDue()
    {
        if (!settingsDrag.WriteNow(settingsUnsaved))
        {
            return;
        }

        settingsUnsaved = false;
        volumeLog.Write(Settings);
        if (!SettingsFile.Save(Settings, settingsPath))
        {
            log?.Warning($"Could not save the settings to '{settingsPath}'.");
        }
    }

    // A captured mouse is captured again in the new window, so the view does not jump.
    private void AfterDisplaySwitch()
    {
        if (input.IsMouseCaptured)
        {
            input.CaptureMouse();
        }

        LogDisplay(log);
    }

    // The settings or the question before quitting, if one of them is open - the same on the title screen and in
    // the Esc menu. True while one is open: the buttons below it read no input then. Esc going back is the caller's.
    private bool UpdateMenuPage()
    {
        switch (Page)
        {
            case MenuPage.Settings:
                var back = SettingsMenu.Update(SettingsMenuView, settingsDrag, Settings, out var changed) == SettingsMenu.Back;
                PlayMenuClick(SettingsMenuView);
                ChangeSettings(changed);
                Page = back ? MenuPage.Main : Page;
                return true;
            case MenuPage.ConfirmQuit:
                var answer = QuitPrompt.Update(QuitMenu);
                PlayMenuClick(QuitMenu);
                Quit = answer == QuitPrompt.Quit;
                Page = answer == QuitPrompt.Cancel ? MenuPage.Main : Page;
                return true;
            default:
                return false;
        }
    }

    private void OpenMenuPage(MenuPage page)
    {
        settingsDrag.End();
        SaveSettingsWhenDue();
        Page = page;
        (page == MenuPage.Settings ? SettingsMenuView : QuitMenu).Open();
    }
}
