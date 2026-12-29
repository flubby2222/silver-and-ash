using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Where the eyes of an enemy sit, for the flash that announces a counter (<see cref="CounterStar"/>, issue #1087). A new
/// enemy gets an entry here and hands its eyes, turned with its head, to the view.
/// </summary>
/// <param name="Points">Every eye that flashes, in metres - in the space the entry names.</param>
/// <param name="Scale">How big the face is against that of a ghoul: the flash grows and shrinks with it.</param>
public sealed record EnemyEyes(IReadOnlyList<Vector3> Points, float Scale)
{
    private static readonly Vector3 GhoulHead = new(0f, 0.81f, 0.34f);

    // The head of the stronger ghoul (tools/models/ghul_bau.py, issue #851) sits on the raised shoulders and is 0.92 times
    // the size: its centre is the ordinary head centre moved by the same rule (neck point (0, 0.687, 0.24), offset times 0.92).
    private const float StrongHeadScale = 0.92f;
    private static readonly Vector3 StrongGhoulHead = new Vector3(0f, 0.687f, 0.24f) + ((GhoulHead - new Vector3(0f, 0.68f, 0.24f)) * StrongHeadScale);

    /// <summary>The ghoul, in the figure's own space (origin between the feet).</summary>
    public static EnemyEyes Ghoul { get; } = OfGhoul(GhoulHead, 1f);

    /// <summary>The stronger ghoul, in the figure's own space.</summary>
    public static EnemyEyes StrongGhoul { get; } = OfGhoul(StrongGhoulHead, StrongHeadScale);

    /// <summary>The bat, from the pivot of its head (the pale dots tools/models/bat.py paints).</summary>
    public static EnemyEyes Bat { get; } = new([new(-0.03f, 0.019f, 0.115f), new(0.03f, 0.019f, 0.115f)], 0.9f);

    /// <summary>The crypt warden has one eye: the middle of the part "eyes", from its pivot (tools/models/warden_r6.py).</summary>
    public static EnemyEyes CryptWarden { get; } = new([new(-0.049f, 0.127f, 0.15f)], 1.5f);

    /// <summary>
    /// The crossbow skeleton, from the pivot of its skull: the dead points tools/models/crossbow_skeleton.py paints into the
    /// two eye sockets, on the mesh of the model.
    /// </summary>
    public static EnemyEyes CrossbowSkeleton { get; } = new([new(-0.0263f, 0.034f, 0.0793f), new(0.0263f, 0.034f, 0.0793f)], 0.9f);

    // The dull eyes as tools/models/ghul_bau.py paints them: 0.0315 to each side of the middle of the head, 0.004 below
    // it, on the skin 0.043 before it; the head is tilted up 14 degrees and rolled 10 degrees to the side.
    private static EnemyEyes OfGhoul(Vector3 head, float scale)
    {
        const float Tilt = 14f * MathF.PI / 180f;
        const float Roll = 10f * MathF.PI / 180f;
        var up = Vector3.Normalize(new Vector3(MathF.Sin(Roll), MathF.Cos(Roll) * MathF.Cos(Tilt), -MathF.Sin(Tilt) * MathF.Cos(Roll)));
        var forward = new Vector3(0f, MathF.Sin(Tilt), MathF.Cos(Tilt));
        forward = Vector3.Normalize(forward - (up * Vector3.Dot(forward, up)));
        var side = Vector3.Cross(up, forward);
        var middle = head + (((up * -0.004f) + (forward * 0.043f)) * scale);
        return new([middle - (side * (0.0315f * scale)), middle + (side * (0.0315f * scale))], scale);
    }
}
