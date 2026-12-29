using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The arms and legs of the ghoul solved for the place a claw or toe is to be at: shared by its hit reaction
/// (<see cref="GhoulRecoilPose"/>) and its stagger (<see cref="GhoulStaggerPose"/>).
/// </summary>
internal static class GhoulLimbs
{
    // Upper part, lower part, hangs on the torso.
    internal static IReadOnlyList<(int Upper, int Lower, bool Arm)> All { get; } =
    [
        (GhoulBody.UpperArmLeft, GhoulBody.ForearmLeft, true),
        (GhoulBody.UpperArmRight, GhoulBody.ForearmRight, true),
        (7, 8, false),
        (9, 10, false),
    ];

    internal static Vector3 Contact(int limb) => limb < 2 ? GhoulCrawlTable.HandContact[limb] : GhoulCrawlTable.ToeContact[limb - 2];

    internal static Matrix4x4 TorsoFrame(ReadOnlySpan<Matrix4x4> turns, Matrix4x4 figure, IReadOnlyList<Vector3> pivots) =>
        turns[GhoulBody.Torso] * Matrix4x4.CreateTranslation(pivots[GhoulBody.Torso]) * figure;

    internal static Matrix4x4 LowerFrame(
        Matrix4x4 upperTurn, Matrix4x4 lowerTurn, int upper, int lower, Matrix4x4 parent, bool arm, IReadOnlyList<Vector3> pivots)
    {
        var offset = arm ? pivots[upper] - pivots[GhoulBody.Torso] : pivots[upper];
        var upperFrame = upperTurn * Matrix4x4.CreateTranslation(offset) * parent;
        return lowerTurn * Matrix4x4.CreateTranslation(pivots[lower] - pivots[upper]) * upperFrame;
    }

    // Two bones, solved in closed form so that nothing can flip from one tick to the next: first the elbow or knee bends
    // until the contact is as far from the shoulder or hip as the target, then the whole limb swings there the short way
    // (keeping the twist of the pose), and only an elbow or knee that would dip towards the floor is swivelled up.
    internal static void Reach(
        Span<Matrix4x4> turns, (int Upper, int Lower, bool Arm) limb, Vector3 contact, Vector3 target, float bend, Matrix4x4 parent,
        float clear, IReadOnlyList<Vector3> pivots)
    {
        var (upper, lower, arm) = limb;
        if (!Matrix4x4.Invert(parent, out var back))
        {
            return;
        }

        var offset = arm ? pivots[upper] - pivots[GhoulBody.Torso] : pivots[upper];
        var bone = pivots[lower] - pivots[upper];
        var to = Vector3.Transform(target, back) - offset;
        Vector3 Chain(float lift) => bone + Vector3.Transform(contact, Rig.Lift(lift));

        // From the bend of the pose towards the length that is needed, no further than the limb is straight or folded.
        var want = to.Length();
        var z = bend;
        var length = Chain(z).Length();
        var step = Chain(z + 0.5f).Length() - length > 0f == want > length ? 0.5f : -0.5f;
        for (var i = 0; i < 140 && MathF.Abs(want - length) > 1e-5f; i++)
        {
            var next = Chain(z + step).Length();
            if ((want - next) * (want - length) < 0f)
            {
                z += step * (want - length) / (next - length);
                break;
            }

            if (MathF.Abs(want - next) >= MathF.Abs(want - length))
            {
                break;
            }

            z += step;
            length = next;
        }

        var aim = Vector3.Normalize(Vector3.Transform(Chain(z), turns[upper]));
        var goal = Vector3.Normalize(to);
        var axis = Vector3.Cross(aim, goal);
        var swing = axis.LengthSquared() < 1e-10f
            ? Matrix4x4.Identity
            : Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Atan2(axis.Length(), Vector3.Dot(aim, goal)));
        var turned = turns[upper] * swing;

        // The elbow or knee turns about the line from shoulder to contact: its height is middle + size * cos(angle - best).
        float Height(float angle) =>
            Vector3.Transform(Vector3.Transform(bone, turned * Matrix4x4.CreateFromAxisAngle(goal, angle)) + offset, parent).Y;
        var now = Height(0f);
        if (now < clear - 1e-4f)
        {
            var opposite = Height(MathF.PI);
            var middle = (now + opposite) / 2f;
            var cosine = (now - opposite) / 2f;
            var sine = (Height(MathF.PI / 2f) - Height(-MathF.PI / 2f)) / 2f;
            var size = MathF.Sqrt((cosine * cosine) + (sine * sine));
            var best = MathF.Atan2(sine, cosine);
            var short_ = MathF.Acos(Math.Clamp((clear - middle) / MathF.Max(size, 1e-5f), -1f, 1f));
            turned *= Matrix4x4.CreateFromAxisAngle(goal, best - (MathF.Sign(best) * short_));
        }

        turns[upper] = turned;
        turns[lower] = Rig.Lift(z);
    }
}
