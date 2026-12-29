using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Where a part of a figure is: a corner of the part (relative to its pivot, as in the file) is stretched by
/// <paramref name="Stretch"/>, turned by <paramref name="Turn"/> and then stands at <paramref name="Place"/> plus itself.
/// </summary>
public readonly record struct BonePlacement(Quaternion Turn, Vector3 Place, Vector3 Stretch)
{
    public BonePlacement(Quaternion turn, Vector3 place)
        : this(turn, place, Vector3.One)
    {
    }

    /// <summary>A part that is not there (the bolt while none is on the crossbow).</summary>
    public static BonePlacement Absent { get; } = new(Quaternion.Identity, Vector3.Zero, Vector3.Zero);

    /// <summary>False for <see cref="Absent"/>: nothing to draw.</summary>
    public bool IsThere => Stretch != Vector3.Zero;

    /// <summary>The matrix for drawing the part.</summary>
    public Matrix4x4 Frame =>
        Matrix4x4.CreateScale(Stretch) * Matrix4x4.CreateFromQuaternion(Turn) * Matrix4x4.CreateTranslation(Place);

    /// <summary>Where <paramref name="corner"/> of the part is.</summary>
    public Vector3 Of(Vector3 corner) => Vector3.Transform(corner * Stretch, Turn) + Place;

    /// <summary>The same placement in the space that <paramref name="turn"/> and <paramref name="move"/> lead to (figure -> world).</summary>
    public BonePlacement In(Quaternion turn, Vector3 move) => new(turn * Turn, Vector3.Transform(Place, turn) + move, Stretch);

    /// <summary>From <paramref name="a"/> (0) to <paramref name="b"/> (1). Where one of them is absent there is no way between them: <paramref name="b"/>.</summary>
    public static BonePlacement Mix(BonePlacement a, BonePlacement b, float share) => !a.IsThere || !b.IsThere
        ? b
        : new(Quaternion.Slerp(a.Turn, b.Turn, share), Vector3.Lerp(a.Place, b.Place, share), Vector3.Lerp(a.Stretch, b.Stretch, share));
}
