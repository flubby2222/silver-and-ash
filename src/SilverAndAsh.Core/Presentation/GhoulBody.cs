using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The ghoul's body as the picture poses it, for what sits on it in the world (the rods of Grave Chill, the flames of Cleansing
/// Flame): every part carries a point of the figure's own space with it, from the same <see cref="GhoulPosture"/> the drawing uses
/// (<see cref="GhoulPosture.Turns"/> and <see cref="GhoulPosture.Figure"/> through <see cref="Rig.Pose"/>) - there is no second calculation.
/// The pivots are those of <c>ghoul.glb</c> (a test compares them with the file; the stronger ghoul's differ by under 6 cm).
/// </summary>
internal sealed class GhoulBody
{
    /// <summary>No part: the point stays where the figure is (it only rises and turns with the hips).</summary>
    internal const int NoPart = -1;

    // The indices of the parts in GhoulPose.Parts (a test checks them against the names).
    internal const int Torso = 0;
    internal const int Head = 1;
    internal const int UpperArmLeft = 3;
    internal const int ForearmLeft = 4;
    internal const int UpperArmRight = 5;
    internal const int ForearmRight = 6;

    // Pivots in the figure's own space (x side, y up, z forward, metres), in the order of GhoulPose.Parts.
    private static readonly Vector3[] Pivots =
    [
        new(0f, 0.46f, -0.23f),
        new(0f, 0.68f, 0.24f),
        new(0f, 0.76f, 0.33f),
        new(-0.19f, 0.67f, 0.16f),
        new(-0.31f, 0.38f, 0.22f),
        new(0.19f, 0.67f, 0.16f),
        new(0.31f, 0.38f, 0.22f),
        new(-0.10f, 0.44f, -0.22f),
        new(-0.22f, 0.07f, -0.04f),
        new(0.10f, 0.44f, -0.22f),
        new(0.22f, 0.07f, -0.04f),
    ];

    private static readonly Rig Model = new(GhoulPose.Parts, Pivots);

    private readonly Matrix4x4 _figure;
    private readonly Matrix4x4[] _frames = new Matrix4x4[GhoulPose.Parts.Count];

    private GhoulBody(GhoulPosture posture)
    {
        Span<Matrix4x4> turns = stackalloc Matrix4x4[GhoulPose.Parts.Count];
        posture.Turns(turns);
        _figure = posture.Figure(0f, 0f);
        Model.Pose(turns, _figure, _frames);
    }

    /// <summary>The pivots, in the order of <see cref="GhoulPose.Parts"/>.</summary>
    internal static IReadOnlyList<Vector3> RestPivots => Pivots;

    /// <summary>The body as the picture poses it in <paramref name="posture"/>.</summary>
    internal static GhoulBody Of(GhoulPosture posture) => new(posture);

    /// <summary>The body of <paramref name="ghoul"/> with the pose of the drawing (<paramref name="gait"/>), or the one of its state when it was not drawn.</summary>
    internal static GhoulBody Of(Ghoul ghoul, GhoulMotion? gait) =>
        Of(gait?.Shown ?? GhoulStrike.Posture(ghoul, new GhoulMotion(0f, 0f, gait?.CrawlPhase ?? 0f, gait?.Crawl ?? 0f)));

    /// <summary>Where a point of the figure's own space at rest is now, carried by <paramref name="part"/> (<see cref="NoPart"/>: only by the figure).</summary>
    internal Vector3 Carry(Vector3 own, int part) =>
        part < 0 ? Vector3.Transform(own, _figure) : Vector3.Transform(own - Pivots[part], _frames[part]);
}
