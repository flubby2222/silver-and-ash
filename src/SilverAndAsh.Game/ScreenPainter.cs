using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Recording;
using SilverAndAsh.Game.Rendering;
using static SilverAndAsh.Game.HostSupport;

namespace SilverAndAsh.Game;

/// <summary>
/// What the screen needs to know from the game loop to draw the menus and windows: the loop keeps these in its own
/// variables and hands them over at every call (issue #1160, step 3).
/// </summary>
internal readonly record struct ScreenState(bool MenuOpen, bool BoonOpen, MenuPage MenuPage, GameSettings Settings, float ReloadedNoticeSeconds, int? BoonPointed = null, int InventoryScroll = 0, InventoryClick? InventoryPointed = null, int? InventoryItemPointed = null, EffectMarkStyle MarkStyle = EffectMarkStyle.Stripe);

/// <summary>
/// Draws the small picture scaled up onto the screen with the HUD, the windows and the menus on top (issue #1160, step 3).
/// Between Raylib.BeginDrawing and EndDrawing. Presentation only, no game rules.
/// </summary>
internal sealed class ScreenPainter
{
    private readonly RunSession session;
    private readonly LowResolutionTarget picture;
    private readonly HudView? hud;
    private readonly TravelWindow travelWindow;
    private readonly MenuView endMenu;
    private readonly MenuView titleMenu;
    private readonly MenuView escMenu;
    private readonly MenuView quitMenu;
    private readonly MenuView settingsMenu;
    private readonly string displayVersion;

    public ScreenPainter(
        RunSession session,
        LowResolutionTarget picture,
        HudView? hud,
        TravelWindow travelWindow,
        MenuView endMenu,
        MenuView titleMenu,
        MenuView escMenu,
        MenuView quitMenu,
        MenuView settingsMenu,
        string displayVersion)
    {
        this.session = session;
        this.picture = picture;
        this.hud = hud;
        this.travelWindow = travelWindow;
        this.endMenu = endMenu;
        this.titleMenu = titleMenu;
        this.escMenu = escMenu;
        this.quitMenu = quitMenu;
        this.settingsMenu = settingsMenu;
        this.displayVersion = displayVersion;
    }

    // 3b. The small picture scaled up onto the screen, the HUD on top at full resolution (sharp). Between
    // Raylib.BeginDrawing and EndDrawing.
    // The open page of the title screen or the Esc menu: its buttons, the settings or the question before quitting.
    public void DrawMenuPage(ScreenState state, bool onTitle)
    {
        switch (state.MenuPage)
        {
            case MenuPage.Settings:
                SettingsMenu.Draw(settingsMenu, state.Settings);
                break;
            case MenuPage.ConfirmQuit:
                QuitPrompt.Draw(quitMenu);
                break;
            default:
                if (onTitle)
                {
                    TitleScreen.Draw(titleMenu, displayVersion);
                }
                else
                {
                    EscMenu.Draw(escMenu);
                }

                break;
        }
    }

    // Apart from DrawScreen: after the recording took its picture, so the notice is not in the GIF (issue #1039).
    // The notices at the top make room for the headings of the Esc menu and the end screen (#1428); ClipNoticeLayout says
    // which one moves on which of them.
    public void DrawClipNotice(ScreenState state, ClipSaving saving)
    {
        if (saving.NoticeSecondsLeft > 0f)
        {
            ClipNoticeView.Draw(saving, ClipNoticeTop(state));
        }
    }

    // The same notice with the lines given, for a photo (issue #1436).
    public void DrawClipNotice(ScreenState state, string headline, string detail) =>
        ClipNoticeView.Draw(headline, detail, alpha: 1f, ClipNoticeTop(state));

    private int ClipNoticeTop(ScreenState state)
    {
        var width = Raylib.GetScreenWidth();
        var height = Raylib.GetScreenHeight();
        var canvas = MenuCanvas.For(width, height);
        return ClipNoticeLayout.ClipNoticeTop(
            hud?.Layout, picture.Width, picture.Height, width, height,
            state.MenuOpen, state.MenuPage == MenuPage.Settings, runOver: session.EndSummary is not null,
            MenuArt.Layout.SettingsHeading(canvas), MenuArt.Layout.SettingsFirstRow(canvas));
    }

    // The name of the sound pack in the run, under the boss frame and out of the way of the notice after F9 (issue #1425).
    public void DrawSoundPackNotice(ScreenState state, SoundPackSwitch packs, ClipSaving saving)
    {
        var overMenu = ClipNoticeLayout.SoundPackOverMenu(state.MenuOpen, runOver: session.EndSummary is not null);
        SoundPackNotice.Draw(
            packs,
            ClipNoticeLayout.SoundPackTop(
                hud?.Layout, picture.Width, picture.Height, Raylib.GetScreenWidth(), Raylib.GetScreenHeight(),
                clipNoticeShown: saving.NoticeSecondsLeft > 0f, overMenu),
            overMenu);
    }

    // The whole screen at once, for the photos; the game draws the two parts itself, with the recording between them or
    // after them (ClipFrameOrder, issue #1040).
    public void DrawScreen(ScreenState state, float frameSeconds, bool frozen, bool debugInfo)
    {
        DrawPicture();
        DrawHud(state, frameSeconds, frozen, debugInfo);
    }

    // What a recording without the HUD keeps: the 3D picture with the weapon in the hand, and the red of dying over it.
    public void DrawPicture()
    {
        Raylib.ClearBackground(LookSettings.BarColor);
        picture.DrawToScreen();
        if (session.EndSummary is null)
        {
            session.DamageFeedback.DrawDeathFade();
        }
    }

    // Everything that lies on the picture: HUD, windows, messages and menus.
    // debugInfo: the frame rate and the test display, both only in the debug version (issue #340) - not in photos.
    public void DrawHud(ScreenState state, float frameSeconds, bool frozen, bool debugInfo)
    {
        if (session.EndSummary is null)
        {
            session.DamageFeedback.DrawHealNumber();
        }

        if (session.ShowroomLabelsShown && session.EndSummary is null && !frozen && session.LabelsOf(session.GameWorld) is { } labels)
        {
            ShowroomLabelView.Draw(labels, session.GameWorld.Level, session.LastCamera, picture.Width, picture.Height);
        }

        if (hud is not null)
        {
            hud.MarkStyle = state.MarkStyle;
        }

        hud?.Draw(session.GameWorld, session.Player, picture.Width, picture.Height);
        if (hud is not null && session.ComboCrosshair.Mark(session.GameWorld) is { } mark)
        {
            // Beside the crosshair, which only the HUD draws.
            ComboCrosshairView.Draw(mark, picture.Width, picture.Height);
        }

        DrawFrameRate(debugInfo);
        // The card and the key hint only where no window lies over the picture (issue #1311); the flash of a Vampiric
        // find is drawn anyway.
        var hintsShown = WorldHintRules.MayShow(frozen, state.BoonOpen, session.Player.Menu.IsOpen, travelWindow.IsOpen);
        if (!frozen)
        {
            session.EquipmentCard.Draw(hud, session.GameWorld, session.Player, picture.Width, picture.Height, hintsShown);
        }

        if (hintsShown)
        {
            HudView.DrawNotices(session.Notices);

            // The travel hint only where F offers nothing, so the two never share the line.
            var target = session.GameWorld.InteractionTarget(session.Player);
            InteractionPrompt.Draw(session.GameWorld, session.Player, target, hud?.MarkStyle ?? EffectMarkStyle.Stripe);
            if (target is null && session.GameWorld.TeleporterUnder(session.Player) is not null)
            {
                TravelWindow.DrawHint();
            }
        }

        session.LevelNameSeconds = LevelNameBanner.After(session.LevelNameSeconds, frameSeconds);
        if (LevelNameBanner.MayShow(frozen, state.BoonOpen, session.Player.Menu.IsOpen, travelWindow.IsOpen))
        {
            LevelBanner.Draw(session.GameWorld.LevelName, session.LevelNameSeconds);
        }

        if (!frozen && !state.BoonOpen && session.Player.Menu.Page == PlayerMenuPage.Map)
        {
            MapView.Draw(session.GameWorld, session.Player, session.Seconds);
        }

        if (session.Player.IsInventoryOpen && !frozen)
        {
            InventoryWindow.Draw(session.GameWorld, session.Player, session.Seconds, state.InventoryScroll, state.InventoryPointed, state.InventoryItemPointed);
        }
        else if (state.BoonOpen && !frozen)
        {
            BoonWindow.Draw(session.GameWorld, session.Player, state.BoonPointed);
        }
        else if (travelWindow.IsOpen && !frozen)
        {
            travelWindow.Draw(session.GameWorld, session.GameWorld.TravelChoices(session.Player));
        }

        if (state.MenuOpen)
        {
            DrawMenuPage(state, onTitle: false);
        }

        if (session.EndSummary is not null)
        {
            EndScreen.Draw(endMenu, session.EndSummary);
        }
#if DEBUG
        if (debugInfo)
        {
            DrawDebugInfo(session.Player);
            if (state.ReloadedNoticeSeconds > 0f)
            {
                PixelText.Draw("Balancing reloaded", 20, 160, 20, new Color(230, 190, 90, 255));
            }
        }
#endif
    }
}
