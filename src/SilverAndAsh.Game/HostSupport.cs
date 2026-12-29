using System.Globalization;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Input;
using SilverAndAsh.Game.Rendering;

namespace SilverAndAsh.Game;

/// <summary>Helpers of the game's start and frame that need no state: window placement, run logging, test displays (issue #1160).</summary>
internal static class HostSupport
{
    // The window or full screen as it is now, with the monitor's size - after every switch (issues #349, #350).
    internal static void LogDisplay(FileLog? log)
    {
        var monitor = Raylib.GetCurrentMonitor();
        log?.Info(
            $"{(FullScreenToggle.IsFullScreen ? "Full screen" : "Window")}: "
            + $"{Raylib.GetScreenWidth()} x {Raylib.GetScreenHeight()}, monitor "
            + $"{Raylib.GetMonitorWidth(monitor)} x {Raylib.GetMonitorHeight(monitor)}.");
    }

    // Started on a monitor left of the main monitor, Raylib/GLFW put the window far outside every monitor
    // (found while testing v0.3.0). If that happens, move it to the middle of the main monitor.
    internal static void BringWindowOnScreen(FileLog? log)
    {
        var position = Raylib.GetWindowPosition();
        var window = new DesktopRect((int)position.X, (int)position.Y, Raylib.GetScreenWidth(), Raylib.GetScreenHeight());

        // GLFW always lists the main monitor first.
        var monitors = Enumerable.Range(0, Raylib.GetMonitorCount())
            .Select(i =>
            {
                var corner = Raylib.GetMonitorPosition(i);
                return new DesktopRect((int)corner.X, (int)corner.Y, Raylib.GetMonitorWidth(i), Raylib.GetMonitorHeight(i));
            })
            .ToList();
        if (monitors.Count == 0)
        {
            return;
        }

        if (WindowPlacement.CorrectedPosition(window, monitors, monitors[0]) is var (x, y))
        {
            log?.Warning($"Window was off-screen at {window.X}, {window.Y} - moved to {x}, {y} on the main monitor.");
            Raylib.SetWindowPosition(x, y);
        }
    }

    // The frame rate is a developer display: only in the debug build (issue #340), at the left edge above the items.
    internal static void DrawFrameRate(bool fps)
    {
        if (fps && BuildInfo.ShowsDeveloperDisplays)
        {
            Raylib.DrawFPS(20, Raylib.GetScreenHeight() / 2);
        }
    }

    // One line about a world that starts, in the technical log.
    internal static void LogRun(GameWorld world, FileLog? log) =>
        log?.Info($"New run, seed {world.Seed}: {world.Rooms.Count} rooms, {world.Doors.Count} doors, "
            + $"{world.Ghouls.Count} ghouls, {world.Bats.Count} bats, {world.CrossbowSkeletons.Count} skeletons, {world.Level.Width} x {world.Level.Depth} cells.");

    // Reads the balancing file; every problem with it goes into the log as a warning.
    internal static Balance LoadBalance(string path, FileLog? log)
    {
        var result = BalanceFile.Load(path);
        foreach (var warning in result.Warnings)
        {
            log?.Warning(warning);
        }

        log?.Info($"Balancing values loaded from '{path}' ({result.Warnings.Count} warnings).");
        return result.Balance;
    }

#if DEBUG
    // Test display, only in the debug build (dotnet run) - the released game does not show it.
    internal static void DrawDebugInfo(Player player)
    {
        var speedText = string.Create(CultureInfo.InvariantCulture, $"Speed {player.HorizontalSpeed:0.00} m/s");
        var bonusColor = new Color(230, 190, 90, 255);
        var exhaustedColor = new Color(220, 80, 80, 255);
        var color = player.HasPerfectJumpBonus ? bonusColor
            : player.IsExhausted ? exhaustedColor
            : new Color(200, 200, 210, 255);

        PixelText.Draw(speedText, 20, 60, 20, color);
        if (player.HasPerfectJumpBonus)
        {
            PixelText.Draw("PERFECT", 20, 85, 20, bonusColor);
        }
        else if (player.IsExhausted)
        {
            PixelText.Draw("EXHAUSTED", 20, 85, 20, exhaustedColor);
        }

        var chargeText = player.MeleeCharge.IsCharging
            ? string.Create(CultureInfo.InvariantCulture, $"   Charge {player.MeleeCharge.Fraction * 100f:0} %")
            : string.Empty;
        var weaponsText = $"{Weapons.Info(player.Melee).Name} {CooldownText(player.MeleeCooldown)}   {player.Ranged.Info.Name} {CooldownText(player.Ranged.Cooldown)}{chargeText}";
        PixelText.Draw(weaponsText, 20, 135, 20, new Color(200, 200, 210, 255));

        if (player.IsDashing)
        {
            PixelText.Draw("DASH", 20, 110, 20, new Color(140, 200, 230, 255));
        }
        else if (player.IsDodging)
        {
            PixelText.Draw("DODGE", 20, 110, 20, new Color(140, 230, 160, 255));
        }
    }

    // "ready" or the seconds left, e.g. "0.25 s".
    internal static string CooldownText(Cooldown cooldown) =>
        cooldown.IsReady
            ? "ready"
            : string.Create(CultureInfo.InvariantCulture, $"{cooldown.RemainingSeconds:0.00} s");
#endif
}
