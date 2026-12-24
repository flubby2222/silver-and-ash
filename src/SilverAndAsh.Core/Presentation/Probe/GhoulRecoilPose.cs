using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// PROBE (issue #1022, not for main): the hit reaction of the ghoul as turns of its parts. The trunk, head and jaw are
/// pushed away from the pose it has anyway (crawl or rest); the arms and legs are solved so that claws and toes stay
/// where they are without the hit (art bible rule 35) - the crawl goes on underneath and nothing slides.
/// </summary>
public static class GhoulRecoilPose
{
    // Indices into the values of GhoulPosture.
    private const int Torso = 0;
    private const int Head = 1;
    private const int Jaw = 2;
    private const int RootLift = 13;
    private const int TorsoYaw = 15;
    private const int TorsoRoll = 16;
    private const int HeadYaw = 17;
    private const int HeadRoll = 18;

    // Upper part, lower part, hangs on the torso.
    private static readonly (int Upper, int Lower, bool Arm)[] Limbs = [(3, 4, true), (5, 6, true), (7, 8, false), (9, 10, false)];

    private static Vector3 Contact(int limb) => limb < 2 ? GhoulCrawlTable.HandContact[limb] : GhoulCrawlTable.ToeContact[limb - 2];

    /// <summary>
    /// Writes <paramref name="turns"/> and returns the figure in its own space. <paramref name="push"/> is how far the
    /// figure is carried away (own space, before size), <paramref name="hop"/> lifts claws and body while it wheels round.
    /// Returns in <paramref name="slip"/> the worst miss of a claw or toe from where it stood (metres).
    /// </summary>
    public static Matrix4x4 Pose(
        GhoulPosture posture, HitRecoil recoil, RecoilVariant variant, Vector3 push, float hop, Span<Matrix4x4> turns, out float slip)
    {
        ArgumentNullException.ThrowIfNull(posture);
        ArgumentNullException.ThrowIfNull(recoil);
        var pivots = GhoulBody.RestPivots;

        // Where the claws and toes are without the hit.
        Span<Vector3> stand = stackalloc Vector3[4];
        posture.Turns(turns);
        var before = posture.Figure(0f, 0f);
        var baseTorso = TorsoFrame(turns, before, pivots);
        for (var i = 0; i < 4; i++)
        {
            var (upper, lower, arm) = Limbs[i];
            stand[i] = Vector3.Transform(Contact(i), LowerFrame(turns[upper], turns[lower], upper, lower, arm ? baseTorso : before, arm, pivots));
        }

        var e = recoil.Body(variant);
        var h = recoil.Head(variant);
        var k = recoil.Kick;
        var side = recoil.Side;
        var values = posture.CopyValues();
        // The push direction in the figure's own space decides how the parts are thrown: +x side, +z towards the front.
        var p = push.LengthSquared() > 1e-8f ? Vector3.Normalize(push) : new Vector3(0f, 0f, -1f);
        float distance;
        if (variant == RecoilVariant.A)
        {
            values[Torso] += e * (-13f - (7f * MathF.Max(0f, p.Z)));
            values[TorsoRoll] += e * (-12f * p.X);
            values[TorsoYaw] += e * (5f * p.X);
            values[RootLift] += e * -0.05f * (1f - (0.5f * MathF.Abs(p.X)));
            values[Head] += (h * -20f) + (k * -14f);
            values[HeadYaw] += (h * 16f * p.X) + (k * 14f * side);
            values[HeadRoll] += (h * -18f * p.X) + (k * 8f * side);
            values[Jaw] += h * 12f;
            distance = 0.09f - (0.03f * MathF.Abs(p.X));
        }
        else
        {
            values[Torso] += e * (p.Z < 0f ? -9f * p.Z : -11f * p.Z);
            values[TorsoRoll] += e * (-10f * p.X);
            values[TorsoYaw] += e * (6f * p.X);
            values[RootLift] += e * 0.005f;
            values[Head] += (h * 32f) + (k * 16f);
            values[HeadYaw] += (h * 22f * p.X) + (k * 16f * side);
            values[HeadRoll] += (h * -10f * p.X) + (k * 10f * side);
            values[Jaw] += (h * -28f) + (k * -14f);
            distance = 0.06f;
        }

        values[RootLift] += hop * 0.10f;
        var moved = GhoulPosture.FromValues(values);
        moved.Turns(turns);
        var figure = moved.Figure(0f, 0f) * Matrix4x4.CreateTranslation(p * (distance * e));

        var torso = TorsoFrame(turns, figure, pivots);
        slip = 0f;
        for (var i = 0; i < 4; i++)
        {
            var (upper, lower, arm) = Limbs[i];
            var target = stand[i] + new Vector3(0f, hop * 0.08f, 0f);
            var parent = arm ? torso : figure;
            Reach(turns, upper, lower, Contact(i), target, moved.Lift(lower), parent, arm, pivots);
            var reached = Vector3.Transform(Contact(i), LowerFrame(turns[upper], turns[lower], upper, lower, parent, arm, pivots));
            slip = MathF.Max(slip, Vector3.Distance(reached, target));
        }

        return figure;
    }

    private static Matrix4x4 TorsoFrame(ReadOnlySpan<Matrix4x4> turns, Matrix4x4 figure, IReadOnlyList<Vector3> pivots) =>
        turns[Torso] * Matrix4x4.CreateTranslation(pivots[Torso]) * figure;

    private static Matrix4x4 LowerFrame(Matrix4x4 upperTurn, Matrix4x4 lowerTurn, int upper, int lower, Matrix4x4 parent, bool arm, IReadOnlyList<Vector3> pivots)
    {
        var offset = arm ? pivots[upper] - pivots[Torso] : pivots[upper];
        var upperFrame = upperTurn * Matrix4x4.CreateTranslation(offset) * parent;
        return lowerTurn * Matrix4x4.CreateTranslation(pivots[lower] - pivots[upper]) * upperFrame;
    }

    // Two bones, solved in closed form so that nothing can flip from one tick to the next: first the elbow or knee bends
    // until the contact is as far from the shoulder or hip as the target, then the whole limb swings there the short way
    // (keeping the twist of the pose), and only an elbow that would dip into the floor is swivelled up.
    private static void Reach(
        Span<Matrix4x4> turns, int upper, int lower, Vector3 contact, Vector3 target, float bend, Matrix4x4 parent, bool arm,
        IReadOnlyList<Vector3> pivots)
    {
        if (!Matrix4x4.Invert(parent, out var back))
        {
            return;
        }

        var offset = arm ? pivots[upper] - pivots[Torso] : pivots[upper];
        var bone = pivots[lower] - pivots[upper];
        var to = Vector3.Transform(target, back) - offset;
        Vector3 Chain(float z) => bone + Vector3.Transform(contact, Rig.Lift(z));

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

        // The elbow or knee turns about the line from shoulder to contact: its height is y0 + size * cos(angle - best).
        float Height(float angle) =>
            Vector3.Transform(Vector3.Transform(bone, turned * Matrix4x4.CreateFromAxisAngle(goal, angle)) + offset, parent).Y;
        const float clear = 0.085f;
        var now = Height(0f);
        if (now < clear)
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
