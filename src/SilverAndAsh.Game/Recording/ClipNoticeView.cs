using Raylib_cs;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Rendering;

namespace SilverAndAsh.Game.Recording;

/// <summary>
/// What became of the recording after F9, at the top of the screen under the boss frame of the HUD, fading out, with the
/// path of the GIF (issue #1039). Drawn after the recording took its picture, so the notice is not in the GIF.
/// </summary>
internal static class ClipNoticeView
{
    private const int HeadlineSize = 22;
    private const int DetailSize = 20;
    private const int LineGap = 6;
    private const float FadeOutSeconds = 0.5f;
    private static readonly Color Text = new(214, 204, 180, 255);
    private static readonly Color Shadow = new(0, 0, 0, 200);

    /// <param name="top">The line of the window it starts on (<see cref="ClipNoticeLayout.Top"/>).</param>
    public static void Draw(ClipSaving saving, int top)
    {
        if (saving.NoticeSecondsLeft <= 0f)
        {
            return;
        }

        var alpha = MathF.Min(1f, saving.NoticeSecondsLeft / FadeOutSeconds);
        Line(saving.Headline, top, HeadlineSize, alpha);
        Line(saving.Detail, top + HeadlineSize + LineGap, DetailSize, alpha);
    }

    private static void Line(string text, int y, int fontSize, float alpha)
    {
        var x = (Raylib.GetScreenWidth() - PixelText.Measure(text, fontSize)) / 2;
        PixelText.Draw(text, x + 2, y + 2, fontSize, Raylib.Fade(Shadow, alpha));
        PixelText.Draw(text, x, y, fontSize, Raylib.Fade(Text, alpha));
    }
}
