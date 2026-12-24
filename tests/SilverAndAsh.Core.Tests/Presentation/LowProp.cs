using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// A box that stands on the floor, lower than a ghoul: what a prop is to a dying ghoul (issue #1501). As a prop does (issue
/// #1007), it leaves its lower face out: a point on the floor is not inside. It counts how often it is asked whether a point
/// lies in it.
/// </summary>
internal sealed class LowProp(float x, float z, float half, float height, float? halfZ = null) : ILevelSolid
{
    private readonly float _halfZ = halfZ ?? half;

    public int Asked { get; private set; }

    public GroundCircle? WayRound => null;

    public bool StopsAtEveryHeight => false;

    public bool Contains(Vector3 point)
    {
        Asked++;
        return MathF.Abs(point.X - x) < half && MathF.Abs(point.Z - z) < _halfZ && point.Y > 0f && point.Y < height;
    }

    /// <summary>How deep <paramref name="point"/> lies in it, in millimetres; 0 outside. For the test's own looking: not counted.</summary>
    public float Depth(Vector3 point) => point.Y <= 0f
        ? 0f
        : 1000f * MathF.Max(0f, MathF.Min(half - MathF.Abs(point.X - x), MathF.Min(_halfZ - MathF.Abs(point.Z - z), height - point.Y)));

    public bool Covers(Vector2 point, float halfWidth, float gap) =>
        MathF.Abs(point.X - x) < half + halfWidth + gap && MathF.Abs(point.Y - z) < _halfZ + halfWidth + gap;

    public Vector3? SideNormal(Vector3 free, Vector3 blocked) => null;

    public bool Overlaps(Vector3 position, float radius, float bodyHeight, float stepHeight) => false;

    public bool BlocksStraightWay(Vector2 point) => false;

    public bool PushOut(ref Vector3 position, ref Vector3 velocity, float radius, float bodyHeight, float stepHeight) => false;
}
