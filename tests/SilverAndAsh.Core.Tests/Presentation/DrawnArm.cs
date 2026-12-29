using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The arm of a weapon as it stands in the picture (issue #1661), in camera space (x right, y up, z forward).
/// </summary>
/// <param name="Along">The way along the forearm, elbow to hand.</param>
/// <param name="Side">Where the file's x points: how the sleeve is turned about that way.</param>
/// <param name="Cuff">The triangles of the cuff (with the hand, where the file has one), three corners each.</param>
/// <param name="Forearm">The triangles of the forearm.</param>
internal sealed record DrawnArm(Vector3 Along, Vector3 Side, IReadOnlyList<Vector3> Cuff, IReadOnlyList<Vector3> Forearm)
{
    private static readonly float Width = CameraFrame.PhotoPictureWidth;
    private const float Height = CameraFrame.PictureHeight;

    /// <summary>How far the forearm points to the right of straight ahead (degrees).</summary>
    public float Yaw => Degrees(MathF.Atan2(Along.X, Along.Z));

    /// <summary>How far it points up (degrees).</summary>
    public float Pitch => Degrees(MathF.Asin(Math.Clamp(Along.Y, -1f, 1f)));

    /// <summary>How far the sleeve is turned about the forearm, from up to the right (degrees).</summary>
    public float Roll
    {
        get
        {
            var up = Vector3.Normalize(Vector3.UnitY - (Along.Y * Along));
            return Degrees(MathF.Atan2(Vector3.Dot(Side, Vector3.Cross(up, Along)), Vector3.Dot(Side, up)));
        }
    }

    /// <summary>The cuff in the picture: left, top, right, bottom (pixels of the photo).</summary>
    public float[] CuffBox()
    {
        var points = InPicture(Cuff).ToList();
        return [points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y)];
    }

    /// <summary>Where the sleeve leaves the picture on the left (or right) edge: from and to, in pixels from the top; null if it does not.</summary>
    public float[]? SideExit(bool left) =>
        Span(InPicture(Cuff.Concat(Forearm)).Where(p => MathF.Abs(p.X - (left ? 0f : Width)) < 0.05f).Select(p => p.Y));

    /// <summary>Where it leaves the picture at the bottom: from and to, in pixels from the left; null if it does not.</summary>
    public float[]? BottomExit() =>
        Span(InPicture(Cuff.Concat(Forearm)).Where(p => MathF.Abs(p.Y - Height) < 0.05f).Select(p => p.X));

    private static float[]? Span(IEnumerable<float> values)
    {
        var all = values.ToList();
        return all.Count == 0 ? null : [all.Min(), all.Max()];
    }

    // The corners of what is left of the triangles within the picture, in pixels.
    private static IEnumerable<Vector2> InPicture(IEnumerable<Vector3> triangles)
    {
        foreach (var corners in triangles.Chunk(3))
        {
            var left = WeaponPoseTests.Clip(corners, point => point.Z - WeaponPose.NearPlane);
            left = WeaponPoseTests.Clip(left, point => (point.Z * WeaponPoseTests.HalfHeight) - point.Y);
            left = WeaponPoseTests.Clip(left, point => (point.Z * WeaponPoseTests.HalfHeight) + point.Y);
            left = WeaponPoseTests.Clip(left, point => (point.Z * WeaponPoseTests.HalfWidth) - point.X);
            left = WeaponPoseTests.Clip(left, point => (point.Z * WeaponPoseTests.HalfWidth) + point.X);
            foreach (var point in left)
            {
                yield return new(
                    (Width / 2f) + (point.X / point.Z * (Width / 2f) / WeaponPoseTests.HalfWidth),
                    (Height / 2f) - (point.Y / point.Z * (Height / 2f) / WeaponPoseTests.HalfHeight));
            }
        }
    }

    internal static float Degrees(float radians) => radians * 180f / MathF.PI;
}
