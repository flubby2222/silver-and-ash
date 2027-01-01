using System.Globalization;
using System.Text;

namespace SilverAndAsh.Core.Diagnostics;

/// <summary>
/// How long every picture of a clip took (<c>--clip-times</c>, issue #1860): a stutter when an effect appears for the first
/// time cannot be seen in the film. One of these per clip; it collects the times and turns them into the file beside the
/// pictures and the lines at the end.
/// </summary>
public sealed class ClipFrameTimes
{
    /// <summary>Name of the file in the folder of the scene, beside the pictures.</summary>
    public const string FileName = "frame-times.csv";

    private readonly List<(int Tick, double Draw, double Update)> pictures = [];

    /// <summary>What the times hold and what they do not; written at the head of the file and on the console.</summary>
    public static IReadOnlyList<string> Notes { get; } =
    [
        "Debug build, hidden window, no VSync: the times compare only with other runs on the same computer, not with the release version.",
        "draw_ms: drawing the world and the screen with HUD until the graphics card has finished, and ending the frame. "
            + "Reading the picture back and saving it as PNG is not counted.",
        "update_ms: the ticks, their events and the views since the picture before (0 for the first). Sound is not opened, "
            + "and the clip recorder of the game does not run.",
        "Pictures are only drawn every few ticks: what the game would draw in between is not drawn and not measured.",
    ];

    /// <summary>The next picture: the ticks run so far and its two times in milliseconds.</summary>
    /// <exception cref="ArgumentException">If a time is negative, NaN or infinite.</exception>
    public void Add(int tick, double drawMilliseconds, double updateMilliseconds)
    {
        if (!IsTime(drawMilliseconds) || !IsTime(updateMilliseconds))
        {
            throw new ArgumentException("Frame times must be finite and not negative.");
        }

        pictures.Add((tick, drawMilliseconds, updateMilliseconds));
    }

    /// <summary>The file beside the pictures: the notes as lines that start with "#", then one line per picture.</summary>
    public string Csv()
    {
        var text = new StringBuilder();
        foreach (var note in Notes)
        {
            text.Append("# ").AppendLine(note);
        }

        text.AppendLine("picture,tick,draw_ms,update_ms");
        for (var picture = 0; picture < pictures.Count; picture++)
        {
            var (tick, draw, update) = pictures[picture];
            text.AppendLine(CultureInfo.InvariantCulture, $"{picture},{tick},{draw:0.000},{update:0.000}");
        }

        return text.ToString();
    }

    /// <summary>
    /// The lines at the end of a clip: the statistics of <c>--bench</c> over the drawing, the longest picture and the longest
    /// update between two pictures, each with its number. If the longest is the first one, the longest after it follows:
    /// the first picture also loads what the scene needs, and the first update runs code for the first time, so either
    /// would hide a later stutter.
    /// </summary>
    /// <exception cref="InvalidOperationException">If there is no picture.</exception>
    public IReadOnlyList<string> Summary()
    {
        if (pictures.Count == 0)
        {
            throw new InvalidOperationException("No picture was measured.");
        }

        var drawing = $"drawing: {FrameTimeStatistics.From(pictures.Select(picture => picture.Draw).ToList())}";
        return
        [
            drawing,
            .. LongestLines("picture", string.Empty, first: 0, picture => picture.Draw),
            .. LongestLines("update", "before ", first: 1, picture => picture.Update),
        ];
    }

    private static bool IsTime(double milliseconds) => double.IsFinite(milliseconds) && milliseconds >= 0;

    // The longest from picture "first" on - and, if that is "first" itself, the longest after it.
    private IEnumerable<string> LongestLines(string what, string before, int first, Func<(int Tick, double Draw, double Update), double> time)
    {
        if (first >= pictures.Count)
        {
            yield break;
        }

        var longest = Longest(first, time);
        yield return $"longest {what}: {before}{Describe(longest, time)}";
        if (longest == first && first + 1 < pictures.Count)
        {
            yield return $"longest {what} after the first: {before}{Describe(Longest(first + 1, time), time)}";
        }
    }

    // The first of the longest, so the number is the same for the same times.
    private int Longest(int from, Func<(int Tick, double Draw, double Update), double> time)
    {
        var longest = from;
        for (var picture = from + 1; picture < pictures.Count; picture++)
        {
            if (time(pictures[picture]) > time(pictures[longest]))
            {
                longest = picture;
            }
        }

        return longest;
    }

    private string Describe(int picture, Func<(int Tick, double Draw, double Update), double> time) => string.Create(
        CultureInfo.InvariantCulture, $"frame-{picture:0000} (tick {pictures[picture].Tick}) with {time(pictures[picture]):0.000} ms");
}
