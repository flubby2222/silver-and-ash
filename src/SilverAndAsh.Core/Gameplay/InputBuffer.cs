namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// A button press remembered for a short window ("input buffering", issue #1024): pressed while the action is not yet
/// possible - the blade still recovering from the last swing - it is not lost but starts the action in the first tick
/// that allows it, as long as that comes within <see cref="WindowTicks"/> ticks of the press. Only one press is kept:
/// pressing again in the window starts the window anew, it never queues a second action.
/// <para>
/// Its own small class (like <see cref="Cooldown"/>): the player presses, ticks and takes it; each player has their own
/// (decision record 0003).
/// </para>
/// </summary>
public sealed class InputBuffer
{
    // "Nothing remembered": an age no window ever reaches.
    private const int Nothing = int.MaxValue;

    private int _age = Nothing;

    /// <summary>
    /// Remembers a press for <paramref name="seconds"/> (0: only in the tick of the press - no buffering). A negative
    /// or endless window is refused by <see cref="SimulationClock.SecondsToTicks"/>.
    /// </summary>
    public InputBuffer(float seconds) => WindowTicks = SimulationClock.SecondsToTicks(seconds);

    /// <summary>How many ticks after the press it still counts.</summary>
    public int WindowTicks { get; }

    /// <summary>True while a press is remembered and its window is not over.</summary>
    public bool IsPending => _age <= WindowTicks;

    /// <summary>Remembers a press made in this tick (one made before is replaced: only one action ever comes of it).</summary>
    public void Press() => _age = 0;

    /// <summary>Advances by one simulation tick: the remembered press grows older and runs out after the window.</summary>
    public void Tick()
    {
        // Once past the window it stays there: no counting on for ever.
        if (IsPending)
        {
            _age++;
        }
    }

    /// <summary>Forgets the remembered press: it was used, or it must not come any more (death, another weapon).</summary>
    public void Clear() => _age = Nothing;
}
