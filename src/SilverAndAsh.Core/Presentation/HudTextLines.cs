namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The short texts around the crosshair that can show at the same time, each with a line of its own (issue #340): under
/// it what a player can do, over it what has just happened (issue #1017). The skill point and the consecrated time have
/// their place in the HUD frames since issue #369 (<see cref="HudLayout"/>).
/// </summary>
public enum HudText
{
    /// <summary>"Reload [R]" under the crosshair while the weapon in the hand is empty.</summary>
    ReloadHint,

    /// <summary>"[F] Open" and the like under the crosshair while a player looks at something they can use.</summary>
    InteractionPrompt,

    /// <summary>"Double kill +25% XP" (issue #1015) or "Combo XP +25%" (issue #1017) and the like over the crosshair.</summary>
    KillNotice,

    /// <summary>"Level up!" over the multi-kill's line, larger (issue #1017).</summary>
    LevelUpNotice,

    /// <summary>
    /// "Combo damage +10%" (issue #1797), smaller than the kill's message. This is its line while a level up shows: over
    /// it. Where it stands otherwise says <see cref="HudTextLines.ComboNoticeAt"/>.
    /// </summary>
    ComboNotice,
}

/// <summary>Where a HUD text goes: the top edge of its line in screen pixels and its font size (the height of the line).</summary>
public readonly record struct HudTextLine(int Top, int FontSize)
{
    /// <summary>The first pixel row below the line.</summary>
    public int Bottom => Top + FontSize;
}

/// <summary>
/// Fixed lines for the HUD texts (issue #340): every text has a line of its own, so two texts that show at the same time
/// never lie on top of each other. The lines hang off the crosshair (screen centre), so they keep
/// their order in every window size. Pure arithmetic - the Game project draws the texts there.
/// </summary>
public static class HudTextLines
{
    /// <summary>Space between two lines, so the dark outline of one text never touches the next.</summary>
    public const int Gap = 6;

    /// <summary>The first line under the crosshair starts at least this far below the screen centre (below the crosshair's arms).</summary>
    public const int BelowCrosshair = 24;

    /// <summary>
    /// From 720 rows on the first line under the crosshair hangs this share of the screen height below the centre: the arc
    /// of the combo beside the crosshair grows with the window and ends above it (issue #1017, <see cref="ComboArcShape"/>).
    /// </summary>
    public const float BelowCrosshairShare = 1f / 30f;

    /// <summary>Font size of the texts under the crosshair.</summary>
    public const int CentreFontSize = 22;

    /// <summary>
    /// The lowest line over the crosshair ends this share of the screen height above the screen centre. A share, not a
    /// number of pixels: the life bars over the enemies' heads grow with the window, and the messages stay above those of
    /// an enemy a player aims at from a few metres.
    /// </summary>
    public const float AboveCrosshairShare = 0.25f;

    /// <summary>How many steps the multi-kill's line is enlarged when it appears (<see cref="KillNoticeAt"/>).</summary>
    public const int KillPopSteps = 2;

    /// <summary>The smallest screen height the lines are laid out for: the game's picture height (ADR 0010).</summary>
    public const int SmallestScreenHeight = 480;

    /// <summary>The line of <paramref name="text"/> on a screen <paramref name="screenHeight"/> pixels high.</summary>
    public static HudTextLine Of(HudText text, int screenHeight)
    {
        var centreTop = (screenHeight / 2) + Math.Max(BelowCrosshair, (int)MathF.Round(screenHeight * BelowCrosshairShare));
        var killBottom = (screenHeight / 2) - (int)MathF.Round(screenHeight * AboveCrosshairShare);
        var killSize = NoticeScale(screenHeight) * 10;
        var killTop = killBottom - killSize;
        var levelSize = killSize + 10;
        var levelTop = killTop - Gap - levelSize;
        var comboSize = ComboSize(screenHeight);
        return text switch
        {
            HudText.ReloadHint => new HudTextLine(centreTop, CentreFontSize),
            HudText.InteractionPrompt => new HudTextLine(centreTop + CentreFontSize + Gap, CentreFontSize),
            HudText.KillNotice => new HudTextLine(killTop, killSize),
            HudText.LevelUpNotice => new HudTextLine(levelTop, levelSize),
            HudText.ComboNotice => new HudTextLine(levelTop - Gap - comboSize, comboSize),
            _ => throw new ArgumentOutOfRangeException(nameof(text), text, "Unknown HUD text."),
        };
    }

    /// <summary>
    /// How often the pixel font is enlarged for the multi-kill's line: larger than the hints, so it is noticed in a
    /// fight without any sound, and growing with the window (issue #1017).
    /// </summary>
    public static int NoticeScale(int screenHeight) =>
        Math.Max(3, (int)MathF.Round(screenHeight / 200f, MidpointRounding.AwayFromZero));

    /// <summary>
    /// The line of the combo's damage (issue #1797): right over the multi-kill's line, so the two never meet, and high
    /// enough for the life bars of the ghouls and the crypt warden a player fights a few metres away - on the multi-kill's
    /// line it would lie on the warden's bar. While a level up shows there (<paramref name="levelUp"/>), over that one.
    /// </summary>
    public static HudTextLine ComboNoticeAt(bool levelUp, int screenHeight)
    {
        if (levelUp)
        {
            return Of(HudText.ComboNotice, screenHeight);
        }

        var size = ComboSize(screenHeight);
        return new HudTextLine(Of(HudText.KillNotice, screenHeight).Top - Gap - size, size);
    }

    // One step of the pixel font smaller than the multi-kill's line at rest.
    private static int ComboSize(int screenHeight) => (NoticeScale(screenHeight) - 1) * 10;

    /// <summary>
    /// The multi-kill's line <paramref name="popStep"/> steps enlarged (0: at rest): the message appears large and settles
    /// in a few ticks. It hangs from the top of the line at rest, so it never reaches the level up over it.
    /// </summary>
    public static HudTextLine KillNoticeAt(int popStep, int screenHeight)
    {
        var rest = Of(HudText.KillNotice, screenHeight);
        return rest with { FontSize = rest.FontSize + (popStep * 10) };
    }
}
