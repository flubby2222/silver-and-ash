using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>Where the parts of a crypt warden are <c>ticks</c> after his death (<see cref="Presentation.CryptWardenDeathTable"/>).</summary>
public interface IWardenFall
{
    /// <summary>Writes the frames of the parts, as <see cref="CryptWardenSwing.Pose(float, IReadOnlyList{Vector3}, Span{Matrix4x4})"/> gives them.</summary>
    void Frames(float ticks, Span<Matrix4x4> frames);
}

/// <summary>
/// The crypt warden's answer to a blow (issue #1686), braced on his staff: the blow throws the trunk a little away, the
/// knees give, the weight arrives after it (he sinks as the chest comes back), the free arm and the cloth trail, the head
/// turns heavily to where it came from. The foot of the staff stays where it stands, so the lantern on top sways; his feet
/// do not move. Added on top of the frames of <see cref="CryptWardenSwing"/>, so it also works over the recovery of his
/// own blow. Its time comes from <see cref="HitRecoilProfile.Warden"/>. It lies in the rule part because the wound on his back
/// goes with it (issue #1802, <see cref="WardenWound"/>); it moves neither his body nor his steps.
/// </summary>
public static class WardenRecoilPose
{
    // The order of CryptWardenLook.Parts.
    private const int Torso = 0, Head = 1, Eyes = 2, Tabard = 3, ThighL = 4, ShinL = 5, FootL = 6, ThighR = 7, ShinR = 8, FootR = 9,
        UpperL = 10, ForeL = 11, HandL = 12, UpperR = 13, ForeR = 14, HandR = 15, Pole = 16, Lantern = 17;

    /// <summary>The foot of the staff, from the pivot of the part "pole" (metres).</summary>
    public static readonly Vector3 StaffFoot = new(0f, -1.11f, 0f);

    /// <summary>The cap of the lantern on top of the staff, from the same pivot.</summary>
    public static readonly Vector3 StaffTop = new(0f, 1.32f, 0f);

    private static readonly int[] Upper = [Torso, Head, Eyes, Tabard, UpperL, ForeL, HandL, UpperR, ForeR, HandR, Pole, Lantern];

    private static readonly (int Thigh, int Shin, int Foot)[] Legs = [(ThighL, ShinL, FootL), (ThighR, ShinR, FootR)];

    /// <summary>
    /// Lays <paramref name="recoil"/> over <paramref name="frames"/>; without a running reaction they stay as they are.
    /// </summary>
    /// <param name="recoil">From <see cref="WardenBearing.RecoilOf"/>.</param>
    /// <param name="rest">The pivots of the parts in the order of <see cref="Presentation.CryptWardenLook.Parts"/>: the lengths of the limbs.</param>
    /// <param name="frames">The frames of the pose under it (corner relative to its pivot -> figure space).</param>
    public static void Apply(in WardenRecoil recoil, IReadOnlyList<Vector3> rest, Span<Matrix4x4> frames)
    {
        ArgumentNullException.ThrowIfNull(rest);
        var r = recoil.Frame;
        if (!r.Active)
        {
            return;
        }

        Span<Matrix4x4> old = stackalloc Matrix4x4[frames.Length];
        frames.CopyTo(old);
        var stance = recoil.Stance;
        var kick = r.Kick * recoil.Strength;

        // The trunk about the hips.
        var turn = Matrix4x4.CreateRotationY(stance.Twist) * Matrix4x4.CreateRotationX(stance.Lean)
            * Matrix4x4.CreateRotationZ(stance.Roll);
        var hips = (old[ThighL].Translation + old[ThighR].Translation) / 2f;
        var body = About(hips, turn, stance.Move);

        // A leg that would be too short for the moved hip: give way in the knee instead.
        var lower = 0f;
        foreach (var (thigh, shin, foot) in Legs)
        {
            var hip = Vector3.Transform(old[thigh].Translation, body);
            var ankle = old[foot].Translation;
            var longest = (Vector3.Distance(rest[shin], rest[thigh]) + Vector3.Distance(rest[foot], rest[shin])) * 0.998f;
            var aside = new Vector2(hip.X - ankle.X, hip.Z - ankle.Z).LengthSquared();
            lower = MathF.Max(lower, hip.Y - ankle.Y - MathF.Sqrt(MathF.Max(0f, (longest * longest) - aside)));
        }

        body *= Matrix4x4.CreateTranslation(0f, -lower, 0f);
        foreach (var part in Upper)
        {
            frames[part] = old[part] * body;
        }

        foreach (var (thigh, shin, foot) in Legs)
        {
            var hip = Vector3.Transform(old[thigh].Translation, body);
            var ankle = old[foot].Translation;
            var forward = old[shin].Translation - ((old[thigh].Translation + ankle) / 2f);
            var knee = Joint(hip, ankle, Vector3.Distance(rest[shin], rest[thigh]), Vector3.Distance(rest[foot], rest[shin]), forward);
            frames[thigh] = Aim(old[thigh], old[shin].Translation - old[thigh].Translation, knee - hip, hip);
            frames[shin] = Aim(old[shin], ankle - old[shin].Translation, ankle - knee, knee);
        }

        // The kick of a further hit is its own short jolt of the head, outside the swing from pose to pose.
        var headTurn = Matrix4x4.CreateRotationZ(stance.HeadRoll + (Rad(9f * r.Side) * kick))
            * Matrix4x4.CreateRotationX(stance.HeadPitch) * Matrix4x4.CreateRotationY(stance.HeadYaw);
        Spin(frames, frames[Head].Translation, headTurn, [Head, Eyes]);

        var shoulder = frames[UpperL].Translation;
        Spin(frames, shoulder, Matrix4x4.CreateRotationX(stance.ArmPitch) * Matrix4x4.CreateRotationZ(stance.ArmSpread), [UpperL, ForeL, HandL]);
        Spin(frames, frames[ForeL].Translation, Matrix4x4.CreateRotationX(stance.Elbow), [ForeL, HandL]);
        Spin(frames, frames[Tabard].Translation, Matrix4x4.CreateRotationX(stance.Cloth), [Tabard]);

        Staff(old, frames, body, rest, stance);
    }

    /// <summary>
    /// His fall blends out of the pose he died in. Out of a reaction that way can swing an end of the staff through the
    /// floor: hand, staff and lantern are lifted by as much. Call after <see cref="Presentation.CryptWardenDeathLook.Pose"/>.
    /// </summary>
    public static void KeepStaffUp(in WardenRecoil recoil, IWardenFall fall, float ticks, Span<Matrix4x4> frames)
    {
        ArgumentNullException.ThrowIfNull(fall);
        if (!recoil.Frame.Active)
        {
            return;
        }

        Span<Matrix4x4> fallen = stackalloc Matrix4x4[frames.Length];
        fall.Frames(ticks, fallen);
        var lift = 0f;
        foreach (var end in (ReadOnlySpan<Vector3>)[StaffFoot, StaffTop])
        {
            // Where the fall itself lays the staff a little into the floor, it may.
            var floor = MathF.Min(0f, Vector3.Transform(end, fallen[Pole]).Y);
            lift = MathF.Max(lift, floor - Vector3.Transform(end, frames[Pole]).Y);
        }

        foreach (var part in (ReadOnlySpan<int>)[HandR, Pole, Lantern])
        {
            frames[part] *= Matrix4x4.CreateTranslation(0f, lift, 0f);
        }
    }

    // The right arm and the staff: the foot of the staff stays on the floor, the grip follows the body part of the way.
    private static void Staff(
        ReadOnlySpan<Matrix4x4> old, Span<Matrix4x4> frames, Matrix4x4 body, IReadOnlyList<Vector3> rest,
        in WardenStance stance)
    {
        var grip = old[HandR].Translation;
        var foot = Vector3.Transform(StaffFoot, old[Pole]);
        var planted = 1f - HitRecoilProfile.Smooth((foot.Y - 0.08f) / 0.27f);
        var carried = Vector3.Transform(grip, body);
        var shoulder = Vector3.Transform(old[UpperR].Translation, body);
        var upper = Vector3.Distance(rest[ForeR], rest[UpperR]);
        var lower = Vector3.Distance(rest[HandR], rest[ForeR]);
        var up = grip - foot;

        var wanted = grip + ((carried - grip) * 0.6f);
        var sway = Matrix4x4.CreateRotationX(stance.StaffPitch) * Matrix4x4.CreateRotationZ(stance.StaffRoll);
        var held = foot + Vector3.Transform(Vector3.Normalize(wanted - foot) * up.Length(), sway);
        for (var i = 0; i < 4; i++)
        {
            var reach = (upper + lower) * 0.99f;
            var far = Vector3.Distance(held, shoulder) - reach;
            if (far <= 0f)
            {
                break;
            }

            held = foot + (Vector3.Normalize(held + (Vector3.Normalize(shoulder - held) * far) - foot) * up.Length());
        }

        var target = Vector3.Lerp(carried, held, planted);
        var turn = Quaternion.Slerp(Quaternion.CreateFromRotationMatrix(body), Between(up, held - foot), planted);
        var rotation = Matrix4x4.CreateFromQuaternion(turn);

        // Still out of reach: the hand slides along the staff towards the shoulder, the staff stays where it is.
        var down = Vector3.TransformNormal(Vector3.TransformNormal(-Vector3.UnitY, old[Pole]), rotation);
        var nearest = Math.Clamp(Vector3.Dot(shoulder - target, down), -0.45f, 0.45f);
        var slide = 0f;
        while (MathF.Abs(slide) < MathF.Abs(nearest) && Vector3.Distance(target + (down * slide), shoulder) > (upper + lower) * 0.995f)
        {
            slide += MathF.CopySign(0.005f, nearest);
        }

        var handShift = down * (slide * planted);

        // Neither end of the staff goes into the floor (stretched out after his blow, the fold would push it there).
        foreach (var end in (ReadOnlySpan<Vector3>)[StaffFoot, StaffTop])
        {
            var before = Vector3.Transform(end, old[Pole]);
            var y = (target + Vector3.Transform(before - grip, rotation)).Y;
            target.Y += MathF.Max(0f, MathF.Min(before.Y, 0.03f) - y);
        }

        foreach (var part in (ReadOnlySpan<int>)[HandR, Pole, Lantern])
        {
            var frame = old[part];
            var at = target + Vector3.Transform(frame.Translation - grip, rotation) + (part == HandR ? handShift : Vector3.Zero);
            frame.Translation = Vector3.Zero;
            frame *= rotation;
            frame.Translation = at;
            frames[part] = frame;
        }

        var elbowOld = Vector3.Transform(old[ForeR].Translation, body);
        var outward = elbowOld - ((shoulder + carried) / 2f);
        target += handShift;
        var elbow = Joint(shoulder, target, upper, lower, outward);
        frames[UpperR] = Aim(old[UpperR] * body, elbowOld - shoulder, elbow - shoulder, shoulder);
        frames[ForeR] = Aim(old[ForeR] * body, carried - elbowOld, target - elbow, elbow);
    }

    // Where the middle joint of a limb goes: it keeps bending towards `bend`.
    private static Vector3 Joint(Vector3 from, Vector3 to, float upper, float lower, Vector3 bend)
    {
        var span = to - from;
        var length = Math.Clamp(span.Length(), MathF.Abs(upper - lower) + 0.001f, (upper + lower) - 0.001f);
        var axis = Vector3.Normalize(span);
        bend -= axis * Vector3.Dot(bend, axis);
        bend = Vector3.Normalize(bend);
        var along = ((length * length) + (upper * upper) - (lower * lower)) / (2f * length);
        return from + (axis * along) + (bend * MathF.Sqrt(MathF.Max(0f, (upper * upper) - (along * along))));
    }

    private static Matrix4x4 Aim(Matrix4x4 frame, Vector3 from, Vector3 to, Vector3 at)
    {
        frame.Translation = Vector3.Zero;
        frame *= Matrix4x4.CreateFromQuaternion(Between(from, to));
        frame.Translation = at;
        return frame;
    }

    private static Quaternion Between(Vector3 from, Vector3 to)
    {
        var a = Vector3.Normalize(from);
        var c = Vector3.Normalize(to);
        var cross = Vector3.Cross(a, c);
        return Quaternion.Normalize(new Quaternion(cross, 1f + Vector3.Dot(a, c)));
    }

    private static Matrix4x4 About(Vector3 centre, Matrix4x4 turn, Vector3 move) =>
        Matrix4x4.CreateTranslation(-centre) * turn * Matrix4x4.CreateTranslation(centre + move);

    private static void Spin(Span<Matrix4x4> frames, Vector3 centre, Matrix4x4 turn, ReadOnlySpan<int> parts)
    {
        var all = About(centre, turn, Vector3.Zero);
        foreach (var part in parts)
        {
            frames[part] *= all;
        }
    }

    private static float Rad(float degrees) => degrees * MathF.PI / 180f;
}
