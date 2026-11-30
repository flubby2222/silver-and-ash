using System.Runtime.InteropServices;

namespace SilverAndAsh.Game;

/// <summary>
/// Issue #886: the game is a window application (WinExe), so Windows gives it no console: a failed start
/// (<see cref="SilverAndAsh.Core.StartFailure"/>) printed its line into the void, and the terminal showed only the prompt
/// again. This attaches the process to the console of the program that started it (PowerShell, cmd) - without opening a new
/// window - and points standard output and error there, but only where the caller has not redirected them (a pipe or a
/// file keeps working as before). Started by double click there is no parent console, and nothing changes.
/// </summary>
internal static class ParentConsole
{
    // The console's output buffer; spelled out because the font check reads every string literal and has no dollar sign.
    private static readonly string ConsoleOutput = "CONOUT" + (char)36;

    private const int AttachParentProcess = -1;
    private const int StdOutput = -11;
    private const int StdError = -12;
    private const uint GenericReadWrite = 0xC0000000;
    private const uint FileShareReadWrite = 3;
    private const uint OpenExisting = 3;

    public static void Attach()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            var missing = new[] { StdOutput, StdError }.Where(which => !HasTarget(GetStdHandle(which))).ToArray();
            if (missing.Length == 0 || !AttachConsole(AttachParentProcess))
            {
                return;
            }

            // Both streams share one handle of the console's output buffer.
            var console = CreateFile(ConsoleOutput, GenericReadWrite, FileShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
            if (!HasTarget(console))
            {
                return;
            }

            foreach (var which in missing)
            {
                SetStdHandle(which, console);
            }
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            // No kernel32 to ask: the game plays on without a console, as before.
        }
    }

    // A handle of 0 (none) or -1 (invalid) leads nowhere.
    private static bool HasTarget(IntPtr handle) => handle != IntPtr.Zero && handle != new IntPtr(-1);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int processId);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetStdHandle(int which);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetStdHandle(int which, IntPtr handle);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateFile(
        string fileName, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
}
