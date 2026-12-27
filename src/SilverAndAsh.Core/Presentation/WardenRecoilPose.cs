using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The crypt warden's answer to a blow (issue #1686), braced on his staff: the blow throws the trunk a little away, the
/// knees give, the weight arrives after it (he sinks as the chest comes back), the free arm and the cloth trail, the head
/// turns heavily to where it came from. The foot of the staff stays where it stands, so the lantern on top sways; his feet
/// do not move. Added on top of the frames of <see cref="CryptWardenSwing"/>, so it also works over the recovery of his
/// own blow. Picture only; its time comes from <see cref="HitRecoilProfile.Warden"/>.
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
    /// <param name="recoil">From <see cref="CryptWardenReactions.RecoilOf"/>.</param>
    /// <param name="rest">The pivots of the parts in the order of <see cref="CryptWardenLook.Parts"/>: the lengths of the limbs.</param>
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
        var strength = recoil.Strength;
        var b = r.Body * strength;
        var h = r.Head * strength;
        var trail = MathF.Max(0f, h - b);       // the weight that arrives after the jolt
        var kick = r.Kick * strength;
        var (px, pz) = (r.Push.X, r.Push.Z);    // the way of the blow in his own space, z to the front

        // A blow from the front or behind lands in one shoulder: without it the whole jolt would run into the depth of the
        // picture, where nobody sees it.
        var shoulderHit = recoil.Shoulder * (1f - MathF.Min(1f, MathF.Abs(px)));
        var across = px + shoulderHit;
        // A blow from the side pushes along the player's line of sight: there he also folds forward, which shows in profile.
        var fold = MathF.Abs(px);

        // The trunk about the hips: back from a blow in front, stumbling forward from one behind, over to the side, twisted.
        var lean = Rad(((pz < 0f ? 9f : 11f) * pz) + (13f * fold)) * b;
        var roll = Rad((-10f * px) - (8f * shoulderHit)) * b;
        var twist = Rad((-13f * px) + (17f * shoulderHit)) * b;
        var turn = Matrix4x4.CreateRotationY(twist) * Matrix4x4.CreateRotationX(lean + (Rad(4f) * trail))
            * Matrix4x4.CreateRotationZ(roll);
        var hips = (old[ThighL].Translation + old[ThighR].Translation) / 2f;
        var moved = new Vector3(((px * 0.08f) + (shoulderHit * 0.06f)) * b, (-0.05f * b) - (0.11f * trail), pz * 0.08f * b);
        var body = About(hips, turn, moved);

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

        HeadOf(recoil, frames, b, h, kick, shoulderHit, fold);

        // The free arm is dead weight: it trails the trunk and swings wide.
        var shoulder = frames[UpperL].Translation;
        var spread = Rad(-24f) * h * MathF.Min(1f, MathF.Abs(px) + (0.7f * MathF.Abs(pz)));
        Spin(frames, shoulder, Matrix4x4.CreateRotationX(Rad((19f * pz) + (26f * fold)) * h) * Matrix4x4.CreateRotationZ(spread), [UpperL, ForeL, HandL]);
        Spin(frames, frames[ForeL].Translation, Matrix4x4.CreateRotationX(Rad(-24f) * MathF.Max(0f, h)), [ForeL, HandL]);

        // The cloth hangs: it does not lean with him, and swings on.
        Spin(frames, frames[Tabard].Translation, Matrix4x4.CreateRotationX((-lean * 0.8f) + (Rad(12f * pz) * trail)), [Tabard]);

        Staff(old, frames, body, rest, b, trail, across, pz);
    }

    /// <summary>
    /// His fall blends out of the pose he died in. Out of a reaction that way can swing an end of the staff through the
    /// floor: hand, staff and lantern are lifted by as much. Call after <see cref="CryptWardenDeathLook.Pose"/>.
    /// </summary>
    public static void KeepStaffUp(in WardenRecoil recoil, CryptWardenDeathTable table, float ticks, Span<Matrix4x4> frames)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (!recoil.Frame.Active)
        {
            return;
        }

        Span<Matrix4x4> fall = stackalloc Matrix4x4[frames.Length];
        table.Frames(ticks, fall);
        var lift = 0f;
        foreach (var end in (ReadOnlySpan<Vector3>)[StaffFoot, StaffTop])
        {
            // Where the fall itself lays the staff a little into the floor, it may.
            var floor = MathF.Min(0f, Vector3.Transform(end, fall[Pole]).Y);
            lift = MathF.Max(lift, floor - Vector3.Transform(end, frames[Pole]).Y);
        }

        foreach (var part in (ReadOnlySpan<int>)[HandR, Pole, Lantern])
        {
            frames[part] *= Matrix4x4.CreateTranslation(0f, lift, 0f);
        }
    }

    // Chin up with the jolt, lags to the side the blow came from, then turns heavily towards it.
    private static void HeadOf(in WardenRecoil recoil, Span<Matrix4x4> frames, float b, float h, float kick, float shoulderHit, float fold)
    {
        var r = recoil.Frame;
        var px = r.Push.X;
        var back = -r.Push;
        var round = MathF.Atan2(back.X, back.Z);
        // From straight behind he looks round over the free shoulder; the two ways meet without a cut.
        var behind = HitRecoilProfile.Smooth((MathF.Abs(round) - Rad(150f)) / Rad(30f));
        var near = Math.Clamp(round, -Rad(34f), Rad(34f));
        round = near + (((recoil.Shoulder * Rad(34f)) - near) * behind);
        var glance = Math.Clamp(1.8f * MathF.Max(0f, h) * (1f - MathF.Max(0f, b)), 0f, 1f);
        var headTurn = Matrix4x4.CreateRotationZ((Rad((11f * px) + (13f * shoulderHit)) * b) + (Rad(9f * r.Side) * kick))
            * Matrix4x4.CreateRotationX(Rad(-14f + (30f * fold)) * b)
            * Matrix4x4.CreateRotationY(round * glance);
        Spin(frames, frames[Head].Translation, headTurn, [Head, Eyes]);
    }

    // The right arm and the staff: the foot of the staff stays on the floor, the grip follows the body part of the way.
    private static void Staff(
        ReadOnlySpan<Matrix4x4> old, Span<Matrix4x4> frames, Matrix4x4 body, IReadOnlyList<Vector3> rest,
        float b, float trail, float across, float pz)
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
        var sway = Matrix4x4.CreateRotationX(Rad((3f * pz * b) + (4f * pz * trail)))
            * Matrix4x4.CreateRotationZ(Rad(-5f * across * b) + Rad(-6f * across * trail));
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
