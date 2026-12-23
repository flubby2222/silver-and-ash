using Raylib_cs;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The name of the sound pack for a moment after K switched it (issue #290): small, at the top of the screen, fading out.
/// In the run it starts under the boss frame of the HUD (<see cref="ClipNoticeLayout.SoundPackTop"/>, issue #1425), over
/// the Esc menu and the end screen in the top left corner (issue #1428).
/// </summary>
internal static class SoundPackNotice
{
    /// <summary>The line of the window it starts on where there is no HUD: the title screen.</summary>
    public const int TitleTop = 16;

    private const int FontSize = ClipNoticeLayout.HeadlineSize;
    private const float FadeOutSeconds = 0.5f;
    private static readonly Color Text = new(214, 204, 180, 255);
    private static readonly Color Shadow = new(0, 0, 0, 200);

    /// <param name="top">The line of the window it starts on.</param>
    /// <param name="overMenu">Whether it goes to the corner (<see cref="ClipNoticeLayout.SoundPackLeft"/>).</param>
    public static void Draw(SoundPackSwitch packs, int top, bool overMenu = false)
    {
        if (packs.NoticeSecondsLeft <= 0f)
        {
            return;
        }

        var alpha = MathF.Min(1f, packs.NoticeSecondsLeft / FadeOutSeconds);
        var width = PixelText.Measure(packs.Notice, FontSize);
        var x = ClipNoticeLayout.SoundPackLeft(Raylib.GetScreenWidth(), width, overMenu);
        PixelText.Draw(packs.Notice, x + 2, top + 2, FontSize, Raylib.Fade(Shadow, alpha));
        PixelText.Draw(packs.Notice, x, top, FontSize, Raylib.Fade(Text, alpha));
    }
}
