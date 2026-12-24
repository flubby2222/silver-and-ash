using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The hunter's axe as WeaponView draws it (issue #1541): in the fist (<see cref="FistGrip"/>), posed by the real hands or by
/// <see cref="AxeStrike"/>, on the checked-in models - and what it covers in the picture.
/// </summary>
internal static class DrawnAxe
{
    /// <summary>The pivot of the long part of the fist's sleeve, from its file.</summary>
    public static Vector3 ForearmPivot { get; } = WeaponPoseTests.Triangles(FistGrip.SleeveFile).Single(part => part.Name == WeaponPose.Forearm).Pivot;

    private static readonly float TurnInFist = WeaponPose.MeleeModel(WeaponKind.HuntersAxe)!.FistTurnDegrees!.Value;

    /// <summary>The arm in <paramref name="pose"/>.</summary>
    public static FistArm Arm(FistPose pose) => FistGrip.Hold(pose, AxeStrike.Rest, 0f, ForearmPivot);

    /// <summary>A swing let go after the axe was drawn back by <paramref name="windUp"/>.</summary>
    public static AxeStrike Begun(float windUp, bool lands)
    {
        var strike = new AxeStrike();
        strike.Step(1f, windUp);
        strike.Begin(windUp);
        if (lands)
        {
            strike.Land();
        }

        return strike;
    }

    /// <summary>The axe's file into camera space, before the soft movements and the shrinking towards the eye.</summary>
    public static Matrix4x4 Axe(FistPose pose) => FistGrip.WeaponInFist(TurnInFist) * Arm(pose).Unit;

    /// <summary>
    /// How near the crosshair (the line of sight, the middle of the picture) the drawn axe comes, in the tangent plane at
    /// z = 1 (0 when it covers it): each triangle clipped by the near plane, shrunk towards the eye, projected.
    /// </summary>
    public static float NearestToCrosshair(Matrix4x4 pose)
    {
        var best = float.MaxValue;
        var shrink = Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye);
        foreach (var (_, pivot, corners, triangles) in WeaponPoseTests.Triangles("hunters_axe.glb"))
        {
            var frame = Matrix4x4.CreateTranslation(pivot) * pose * shrink;
            var placed = corners.Select(corner => Vector3.Transform(corner, frame)).ToArray();
            for (var first = 0; first < triangles.Length; first += 3)
            {
                var drawn = WeaponPoseTests.Clip([placed[triangles[first]], placed[triangles[first + 1]], placed[triangles[first + 2]]], point => point.Z - WeaponPose.NearPlane);
                if (drawn.Length < 3)
                {
                    continue;
                }

                var flat = drawn.Select(point => new Vector2(point.X / point.Z, point.Y / point.Z)).ToArray();
                best = MathF.Min(best, DistanceToPolygon(flat));
            }
        }

        return best;
    }

    /// <summary>
    /// How many pixels of the 480-line picture the drawn axe reaches over the top edge (0 when none does): the highest
    /// projected point of the triangles clipped by the near plane.
    /// </summary>
    public static float OverTheTopEdge(Matrix4x4 pose)
    {
        var top = float.MinValue;
        var shrink = Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye);
        foreach (var (_, pivot, corners, triangles) in WeaponPoseTests.Triangles("hunters_axe.glb"))
        {
            var frame = Matrix4x4.CreateTranslation(pivot) * pose * shrink;
            var placed = corners.Select(corner => Vector3.Transform(corner, frame)).ToArray();
            for (var first = 0; first < triangles.Length; first += 3)
            {
                var drawn = WeaponPoseTests.Clip([placed[triangles[first]], placed[triangles[first + 1]], placed[triangles[first + 2]]], point => point.Z - WeaponPose.NearPlane);
                foreach (var point in drawn)
                {
                    top = MathF.Max(top, point.Y / point.Z);
                }
            }
        }

        return MathF.Max(0f, (top / WeaponPoseTests.HalfHeight - 1f) * 240f);
    }

    /// <summary>
    /// The smallest horizontal distance in pixels of the 480-line picture between the middle line and any drawn triangle of
    /// the axe (0 when one crosses it), triangles that lie wholly below the picture left out.
    /// </summary>
    public static float NearestToMiddleColumn(Matrix4x4 pose)
    {
        var best = float.MaxValue;
        var shrink = Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye);
        foreach (var (_, pivot, corners, triangles) in WeaponPoseTests.Triangles("hunters_axe.glb"))
        {
            var frame = Matrix4x4.CreateTranslation(pivot) * pose * shrink;
            var placed = corners.Select(corner => Vector3.Transform(corner, frame)).ToArray();
            for (var first = 0; first < triangles.Length; first += 3)
            {
                var drawn = WeaponPoseTests.Clip([placed[triangles[first]], placed[triangles[first + 1]], placed[triangles[first + 2]]], point => point.Z - WeaponPose.NearPlane);
                if (drawn.Length < 3 || drawn.Max(point => point.Y / point.Z) < -WeaponPoseTests.HalfHeight)
                {
                    continue;
                }

                var left = drawn.Min(point => point.X / point.Z);
                var right = drawn.Max(point => point.X / point.Z);
                best = MathF.Min(best, left <= 0f && right >= 0f ? 0f : MathF.Min(MathF.Abs(left), MathF.Abs(right)));
            }
        }

        return best / WeaponPoseTests.HalfHeight * 240f;
    }

    // Distance from the origin to a convex polygon (fan of triangles); 0 inside.
    private static float DistanceToPolygon(Vector2[] polygon)
    {
        var inside = false;
        for (var i = 1; i + 1 < polygon.Length; i++)
        {
            inside |= InTriangle(polygon[0], polygon[i], polygon[i + 1]);
        }

        if (inside)
        {
            return 0f;
        }

        var best = float.MaxValue;
        for (var i = 0; i < polygon.Length; i++)
        {
            best = MathF.Min(best, DistanceToSegment(polygon[i], polygon[(i + 1) % polygon.Length]));
        }

        return best;
    }

    private static bool InTriangle(Vector2 a, Vector2 b, Vector2 c)
    {
        var d1 = Cross(a, b);
        var d2 = Cross(b, c);
        var d3 = Cross(c, a);
        return !((d1 < 0f || d2 < 0f || d3 < 0f) && (d1 > 0f || d2 > 0f || d3 > 0f));
    }

    // z of (to - from) x (origin - from)
    private static float Cross(Vector2 from, Vector2 to) => ((to.X - from.X) * -from.Y) - ((to.Y - from.Y) * -from.X);

    private static float DistanceToSegment(Vector2 from, Vector2 to)
    {
        var edge = to - from;
        var t = edge.LengthSquared() < 1e-12f ? 0f : Math.Clamp(Vector2.Dot(-from, edge) / edge.LengthSquared(), 0f, 1f);
        return (from + (edge * t)).Length();
    }
}
