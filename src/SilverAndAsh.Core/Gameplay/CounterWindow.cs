namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The moment in which an enemy can be countered (issue #1087): the last <see cref="Ticks"/> ticks before the attack it
/// announces (<see cref="CounterBalance.Window"/>; the whole warning if that is shorter). The blow that is to counter
/// asks it, and so does the star that flashes in its eyes (<see cref="Presentation.CounterStar"/>) - one answer for both,
/// so the picture never promises what the rule does not keep. The default is a closed window: an enemy that announces
/// nothing, or that is never countered (Gorm).
/// <para>
/// A player's blow lands before the enemies act in the same tick. So the window that is open after tick T counts for the
/// blow of tick T + 1, and the last blow that counts is the one in the very tick in which the attack would have come.
/// </para>
/// </summary>
/// <param name="TicksLeft">So many ticks the window still stands open, this one included; 0 when it is closed.</param>
/// <param name="Ticks">How long it stands open in all; 0 when it is closed.</param>
public readonly record struct CounterWindow(int TicksLeft, int Ticks)
{
    /// <summary>True while a charged blow counters.</summary>
    public bool IsOpen => TicksLeft > 0;

    /// <summary>How far it has run: 0 in the tick it opens, towards 1 at the attack.</summary>
    public float Progress => IsOpen ? 1f - ((float)TicksLeft / Ticks) : 0f;

    /// <summary>
    /// The window of an attack that comes in <paramref name="attackIn"/> ticks (0: none is announced) after a warning of
    /// <paramref name="warningTicks"/>, if it opens <paramref name="windowTicks"/> before the attack.
    /// </summary>
    internal static CounterWindow Of(int attackIn, int warningTicks, int windowTicks)
    {
        var ticks = Math.Min(warningTicks, windowTicks);
        return attackIn > 0 && attackIn <= ticks ? new CounterWindow(attackIn, ticks) : default;
    }
}
