using System.Runtime.InteropServices;
using SilverAndAsh.Core;

namespace SilverAndAsh.Game;

/// <summary>
/// Issue #886: the game is a window application (WinExe), so Windows gives it no console: a failed start
/// (<see cref="SilverAndAsh.Core.StartFailure"/>) printed its line into the void, and the terminal showed only the prompt
/// again. This attaches the process to the console of the program that started it (PowerShell, cmd) - without opening a new
/// window - and points standard output and error there, but only where the caller has not redirected them (a pipe or a
/// file keeps working as before). Started by double click there is no parent console, and nothing changes.
/// Call it only right before something is written (a failed start, a command line listing): a process attached to a
/// console gets its Ctrl+C and its closing, and the native Raylib log would flood the terminal. A normal start, --photo,
/// --clip and --bench never attach.
/// </summary>
internal static class ParentConsole
{
    // The console's output buffer (the font check knows this literal: PixelFontCoverageTests.NeverDrawn).
    private const string ConsoleOutput = "CONOUT$";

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
            var missing = StandardHandles.Missing(which => GetStdHandle(which).ToInt64());
            if (missing.Count == 0 || !AttachConsole(StandardHandles.ParentProcess))
            {
                return;
            }

            // Both streams share one handle of the console's output buffer.
            var console = CreateFile(ConsoleOutput, GenericReadWrite, FileShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
            if (!StandardHandles.HasTarget(console.ToInt64()))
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
