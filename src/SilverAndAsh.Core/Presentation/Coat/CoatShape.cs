using System.Numerics;

namespace SilverAndAsh.Core.Presentation.Coat;

/// <summary>
/// What the swing of the hunter's coat needs from the model (issue #1135): the corners and triangles of both coat halves
/// (left first), the legs it must stay clear of, and the hand and belt that hold it. All in model coordinates (glb = game
/// axes, front +z); the hunter's parts have no pivot of their own.
/// </summary>
public sealed class CoatShape
{
    /// <summary>The left coat half in the model.</summary>
    public const string LeftHalf = "coat_l";

    /// <summary>The right coat half in the model.</summary>
    public const string RightHalf = "coat_r";

    private static readonly string[] HoldingParts = ["arm_l", "hand_l", "cuff_-1", "ruffle_-1_0", "ruffle_-1_1", "belt", "buckle"];

    // The parts the model's coat may already pass through at rest: the left arm with hand, cuff and ruffles, and the body.
    private static readonly string[] HandZoneParts =
    [
        "arm_l", "hand_l", "cuff_-1", "ruffle_-1_0", "ruffle_-1_1", "body", "belt", "buckle", "sheath", "sheath_fittings", "dagger_straps",
    ];

    private CoatShape(Vector3[] corners, int[] triangles, int leftCount, Vector3[] leftLeg, Vector3[] rightLeg, Vector3[] holding)
    {
        Corners = corners;
        Triangles = triangles;
        LeftCount = leftCount;
        LeftLeg = leftLeg;
        RightLeg = rightLeg;
        Holding = holding;
    }

    /// <summary>The corners of <see cref="LeftHalf"/>, then those of <see cref="RightHalf"/>, in the order of the file.</summary>
    public IReadOnlyList<Vector3> Corners { get; }

    /// <summary>Three corner numbers (into <see cref="Corners"/>) per triangle, both halves.</summary>
    public IReadOnlyList<int> Triangles { get; }

    /// <summary>How many of <see cref="Corners"/> belong to the left half.</summary>
    public int LeftCount { get; }

    /// <summary>The trousers left of the middle and the left boot.</summary>
    public IReadOnlyList<Vector3> LeftLeg { get; }

    /// <summary>The trousers right of the middle and the right boot.</summary>
    public IReadOnlyList<Vector3> RightLeg { get; }

    /// <summary>
    /// The left arm with hand, cuff and ruffles, the belt and its buckle, and the coat's own corners where the model already
    /// passes through hand or body at rest (with two rings of neighbours): the coat lies still where they hold it.
    /// </summary>
    public IReadOnlyList<Vector3> Holding { get; }

    /// <summary>The shape in the hunter's model file.</summary>
    /// <exception cref="InvalidDataException">Not a model the game understands, or a part of the coat, legs or hand missing.</exception>
    public static CoatShape Read(ReadOnlySpan<byte> file) => From(GlbMeshes.Read(file));

    /// <summary>The shape from the parts of a model.</summary>
    /// <exception cref="InvalidDataException">A part of the coat, legs or hand missing.</exception>
    public static CoatShape From(IReadOnlyDictionary<string, GlbMesh> parts)
    {
        var left = Part(parts, LeftHalf);
        var right = Part(parts, RightHalf);
        var corners = left.Corners.Concat(right.Corners).ToArray();
        var triangles = left.Triangles.Concat(right.Triangles.Select(i => i + left.Corners.Count)).ToArray();
        var trousers = Part(parts, "leg_hose").Corners;
        var leftLeg = trousers.Where(c => c.X < 0f).Concat(Part(parts, "boot_l").Corners).ToArray();
        var rightLeg = trousers.Where(c => c.X >= 0f).Concat(Part(parts, "boot_r").Corners).ToArray();
        var zone = HandZone.Corners(corners, triangles, HandZoneParts.Select(name => Part(parts, name)));
        var holding = HoldingParts.SelectMany(name => Part(parts, name).Corners).Concat(zone.Select(c => corners[c])).ToArray();
        return new CoatShape(corners, triangles, left.Corners.Count, leftLeg, rightLeg, holding);
    }

    private static GlbMesh Part(IReadOnlyDictionary<string, GlbMesh> parts, string name) =>
        parts.TryGetValue(name, out var part) ? part : throw new InvalidDataException($"The model has no part {name}.");
}
