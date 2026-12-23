using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How a dying ghoul is moved as a whole while it falls (probe of issue #1264), worked out once at death: it glides out if it was
/// faster than the fall begins (it is at full speed at once, but its crawl takes some ticks to start and to stop), and it is kept
/// out of the walls (<see cref="GhoulDeathRoom"/>). Only for the picture: the ghoul's own place does not change.
/// </summary>
public sealed class GhoulDeathWay
{
    // Over so many ticks it glides out.
    private const float GlideTicks = 9f;

    // So much of a jump in speed (metres per tick) stays: hands and feet that carry would slide for it.
    private const float Unseen = 0.015f;

    private readonly Vector3 _missing;
    private readonly Vector3 _out;

    /// <param name="level">The level as it is at death (closed doors are walls).</param>
    /// <param name="fall">The fall that will be played.</param>
    /// <param name="place">Size, facing and place the ghoul is drawn with.</param>
    /// <param name="step">How far it went in its last tick alive, in the world.</param>
    public GhoulDeathWay(Level level, GhoulDeathPlay fall, Matrix4x4 place, Vector3 step)
    {
        ArgumentNullException.ThrowIfNull(fall);
        var (now, next) = (new Matrix4x4[GhoulPose.Parts.Count], new Matrix4x4[GhoulPose.Parts.Count]);
        fall.FramesAt(0, now);
        fall.FramesAt(1, next);
        var missing = (step - Vector3.TransformNormal(next[0].Translation - now[0].Translation, place)) with { Y = 0f };
        _missing = missing * MathF.Max(0f, 1f - (Unseen / MathF.Max(missing.Length(), Unseen)));
        _out = GhoulDeathRoom.WayOut(level, fall, tick => place * Matrix4x4.CreateTranslation(_missing * Glide(tick)));
    }

    /// <summary>How far it is moved <paramref name="ticks"/> ticks after death, in the world.</summary>
    public Vector3 At(float ticks) => (_missing * Glide(ticks)) + (_out * GhoulDeathRoom.Share(ticks));

    // Ticks at full speed the gliding is worth so far: begins with one per tick and runs out softly.
    private static float Glide(float ticks) => GlideTicks / 3f * (1f - MathF.Pow(1f - Math.Clamp(ticks / GlideTicks, 0f, 1f), 3f));
}
