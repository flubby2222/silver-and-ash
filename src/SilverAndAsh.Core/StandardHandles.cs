namespace SilverAndAsh.Core;

/// <summary>
/// Issue #886: which standard streams of the game process lead nowhere. The game is a window application without a console
/// of its own; before it writes a line into the terminal that started it, it has to know which of its two output streams
/// have no target yet - one that is redirected (a pipe, a file) keeps its target. The numbers are the ones of the Windows
/// call <c>GetStdHandle</c>; the Windows part itself is <c>ParentConsole</c> in SilverAndAsh.Game.
/// </summary>
public static class StandardHandles
{
    /// <summary><c>STD_OUTPUT_HANDLE</c>: the number that asks Windows for the standard output.</summary>
    public const int Output = -11;

    /// <summary><c>STD_ERROR_HANDLE</c>: the number that asks Windows for the standard error output.</summary>
    public const int Error = -12;

    /// <summary><c>ATTACH_PARENT_PROCESS</c>: join the console of the program that started this one.</summary>
    public const int ParentProcess = -1;

    /// <summary>Whether a handle leads somewhere: 0 (none) and -1 (invalid) do not.</summary>
    public static bool HasTarget(long handle) => handle != 0 && handle != -1;

    /// <summary>The streams (<see cref="Output"/>, <see cref="Error"/>) whose handle, as <paramref name="handleOf"/> reports it, leads nowhere.</summary>
    public static IReadOnlyList<int> Missing(Func<int, long> handleOf)
    {
        ArgumentNullException.ThrowIfNull(handleOf);
        return [.. new[] { Output, Error }.Where(which => !HasTarget(handleOf(which)))];
    }
}
