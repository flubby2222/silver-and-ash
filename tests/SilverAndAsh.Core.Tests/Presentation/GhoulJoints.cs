using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The angles of the joints of a ghoul as an anatomist would read them off its bones (issue #1480), worked out from the frames alone:
/// elbow and knee bend one way only, shoulder, hip and neck stay within what a human body can do.
/// </summary>
internal static class GhoulJoints
{
    /// <summary>Calls <paramref name="check"/> for every joint with whether it is fine and what is wrong otherwise.</summary>
    public static void Check(DyingGhoul body, Matrix4x4[] frames, Action<bool, string> check)
    {
        // The trunk's own directions: down to the feet, and to the belly.
        var down = Vector3.Normalize((body.Pivots[0] - body.Pivots[1]) with { X = 0f });
        var belly = Vector3.Normalize(Vector3.Cross(Vector3.UnitX, down));
        belly = belly.Y > 0f ? -belly : belly;
        var toTrunk = Inverse(frames[0]);
        for (var limb = 0; limb < 4; limb++)
        {
            var (upper, lower, side, arm) = (3 + (2 * limb), 4 + (2 * limb), limb % 2 == 0 ? -1f : 1f, limb < 2);
            var name = GhoulPose.Parts[upper].Name;
            var bone = body.Pivots[lower] - body.Pivots[upper];
            var end = arm ? new Vector3(0.05f * -side, -0.37f, 0.33f) : new Vector3(0f, 0f, -0.38f);

            var hinge = frames[lower] * Inverse(frames[upper]);
            var across = Degrees(MathF.Acos(Math.Clamp(Vector3.TransformNormal(Vector3.UnitX, hinge).X, -1f, 1f)));
            var to = Vector3.TransformNormal(end, hinge);
            var bend = Round((arm ? 1f : -1f) * Degrees(MathF.Atan2(to.Z, -to.Y) - MathF.Atan2(bone.Z, -bone.Y)));
            Within(bend, -3f, 150f, arm ? "elbow" : "knee");
            Within(across, 0f, 12f, "hinge across");

            var ball = frames[upper] * toTrunk;
            var axis = Vector3.Normalize(bone);
            var points = Vector3.TransformNormal(axis, ball);
            var behind = Degrees(MathF.Asin(Math.Clamp(-Vector3.Dot(points, belly), -1f, 1f)));
            var forward = behind > 5f ? -behind : Degrees(MathF.Acos(Math.Clamp(Vector3.Dot(points, down), -1f, 1f)));
            Within(forward, arm ? -60f : -30f, arm ? 180f : 130f, "forward");
            Within(Degrees(MathF.Asin(Math.Clamp(points.X * side, -1f, 1f))), arm ? -50f : -35f, arm ? 91f : 75f, "sideways");
            var turn = Quaternion.CreateFromRotationMatrix(ball);
            var twist = Round(Degrees(2f * MathF.Atan2(Vector3.Dot(new(turn.X, turn.Y, turn.Z), axis), turn.W))) * side;
            Within(twist, arm ? -95f : -85f, arm ? 95f : 85f, "twist");

            void Within(float angle, float min, float max, string what) => check(angle >= min && angle <= max, $"{name} {what} {angle:0} degrees");
        }

        var neck = frames[1] * toTrunk;
        var most = new[] { MathF.Atan2(neck.M32, neck.M33), MathF.Asin(Math.Clamp(neck.M31, -1f, 1f)), MathF.Atan2(-neck.M21, neck.M11) }
            .Max(angle => MathF.Abs(Degrees(angle)));
        check(most <= 60f, $"neck {most:0} degrees");
    }

    private static Matrix4x4 Inverse(Matrix4x4 matrix) =>
        Matrix4x4.Invert(matrix, out var inverse) ? inverse : throw new InvalidOperationException("A frame without an inverse.");

    private static float Degrees(float radians) => radians * 180f / MathF.PI;

    private static float Round(float degrees) => degrees < -180f ? degrees + 360f : degrees > 180f ? degrees - 360f : degrees;
}
