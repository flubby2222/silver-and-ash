using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Game;

/// <summary>What the photo mode (--photo) is to take: these scenes, saved into this folder, built from these room templates.</summary>
/// <remarks>Compare: take every scene in every picture variant and put them together 2 x 2 (--photo compare, issue #234).</remarks>
/// <remarks>Bench: take no picture but draw the scene again and again and print the frame times (--bench, issue #233).</remarks>
internal sealed record PhotoRequest(
    IReadOnlyList<PhotoScene> Scenes, string Folder, IReadOnlyList<RoomTemplate> Templates, bool Compare, bool Bench = false)
{
    /// <summary>The motion scenes to film (--clip, issue #286), after the photo scenes; usually there are only these.</summary>
    public IReadOnlyList<MotionScene> Clips { get; init; } = [];

    /// <summary><c>--clip-times</c> (issue #1860): also write down how long every picture of a clip took.</summary>
    public bool ClipTimes { get; init; }

    /// <summary>
    /// Smoke test (--smoke, issue #329): draw every scene once in a hidden window, save nothing, and end with an exit code
    /// that says whether a scene threw or a picture was a single colour (see <see cref="SmokeCheck"/>).
    /// </summary>
    public bool Smoke { get; init; }

    /// <summary>
    /// <c>--hidden</c> (issue #1434): the window is never shown, and the run keeps out of the player's data folder
    /// (see <see cref="SilverAndAsh.Core.DataFolder"/>).
    /// </summary>
    public bool Hidden { get; init; }

    /// <summary>Frames drawn before measuring (shaders, textures and caches settle).</summary>
    public const int WarmUpFrames = 100;

    /// <summary>Frames measured by --bench.</summary>
    public const int MeasuredFrames = 1000;
}
