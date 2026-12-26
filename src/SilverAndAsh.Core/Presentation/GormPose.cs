using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What Gorm is doing, as far as his pose needs it.
/// </summary>
/// <param name="State">His state (<see cref="Gorm.State"/>).</param>
/// <param name="Attack">The attack he winds up or carries out (<see cref="Gorm.Attack"/>).</param>
/// <param name="Progress">How far the state has come, 0..1 (<see cref="Gorm.StateProgress"/>).</param>
/// <param name="Phase2">True in phase 2 (<see cref="Gorm.IsInPhase2"/>): he stands hunched, mouth open.</param>
/// <param name="StridePhase">Where in his stride he is (radians, one stride: 2 pi).</param>
/// <param name="Stride">How much he walks, 0 (stands) .. 1.</param>
/// <param name="SwingAngle">While swinging: where the chain points, in radians from his facing towards his right
/// (-pi/2: his left, the club side; +pi/2: his right, the chain side). Null otherwise.</param>
/// <param name="ChargeTicks">Ticks since the run of his charge began (<see cref="Gorm.ChargeTicks"/>).</param>
/// <param name="ChargeWarned">Whether the run followed a warning (<see cref="Gorm.ChargeWarned"/>).</param>
/// <param name="ChargeEnding">How the last run ended (<see cref="Gorm.ChargeEnding"/>).</param>
/// <param name="StateSeconds">How long the state lasts, as the world counts it (<see cref="Gorm.StateSeconds"/>).</param>
/// <param name="Since">Seconds spent in the state, counted in ticks (<see cref="GormAnimator"/>) - for slamming and
/// throwing, which have no progress of their own.</param>
/// <param name="FromStuck">True in the pause that follows the stuck club.</param>
/// <param name="ThrowSeconds">In the pause after a throw: how long the hook flew (seconds); null: long enough.</param>
/// <param name="SwingHeight">The height above his feet the chain sweeps at (<see cref="Gorm.SwingArea"/>); null: the
/// standard values.</param>
public readonly record struct GormMotion(
    GormState State, GormAttack? Attack, float Progress, bool Phase2, float StridePhase, float Stride, float? SwingAngle,
    int ChargeTicks = 0, bool ChargeWarned = false, GormChargeEnding? ChargeEnding = null,
    float StateSeconds = 0f, float Since = 0f, bool FromStuck = false, float? ThrowSeconds = null, float? SwingHeight = null)
{
    /// <summary>The motion of <paramref name="gorm"/>; stride as counted by the view (it advances with his speed).</summary>
    public static GormMotion Of(Gorm gorm, float stridePhase, float stride)
    {
        ArgumentNullException.ThrowIfNull(gorm);
        float? angle = gorm.SwingDirection is { } sweep ? GormPose.AngleOf(sweep, gorm.Facing) : null;
        var (_, low, high) = gorm.SwingArea;
        return new(
            gorm.State, gorm.Attack, gorm.StateProgress, gorm.IsInPhase2, stridePhase, stride, angle,
            gorm.ChargeTicks, gorm.ChargeWarned, gorm.ChargeEnding,
            StateSeconds: gorm.StateSeconds, SwingHeight: (low + high) / 2f);
    }
}

/// <summary>
/// The parts of Gorm's model (assets/models/gorm.glb, issue #249) and how they are turned. The poses are the
/// grafikdesigner's (hand-over of 2026-11-17); the file holds him standing upright, every angle 0. The origin lies
/// between his feet; he faces +z. His club hand is on +x ("px"), his chain hand on -x ("nx") - Core's "his right" is -x.
/// Where the chain and the hook lie is <see cref="GormChain"/>'s business: always as far as they reach in the game.
/// </summary>
public static class GormPose
{
    public const string Torso = "torso";
    public const string Head = "head";
    public const string Jaw = "jaw";
    public const string ClubUpperArm = "upper_arm_px";
    public const string ClubForearm = "forearm_px";
    public const string Club = "club";
    public const string ChainUpperArm = "upper_arm_nx";
    public const string ChainForearm = "forearm_nx";
    public const string ChainWrap = "wrap_nx";
    public const string ThighClubSide = "thigh_px";
    public const string ShinClubSide = "shin_px";
    public const string ThighChainSide = "thigh_nx";
    public const string ShinChainSide = "shin_nx";

    /// <summary>One link of the chain, a building block at the origin (laid by <see cref="GormChain"/>).</summary>
    public const string ChainLink = "chain_link";

    /// <summary>The hook at the end of the chain, a building block with its eye at the origin.</summary>
    public const string Hook = "hook";

    /// <summary>Where the chain leaves his fist, relative to the pivot of the chain forearm (metres, unturned).</summary>
    public static readonly Vector3 Fist = new(0f, -0.88f, 0.06f);

    /// <summary>How far he bends forward while the club is stuck (torso lift, degrees): his mask goes down with his hit zone.</summary>
    public const float StuckBend = -38f;

    /// <summary>The parts, parents before children - the order of <see cref="Joints"/> and <see cref="Turns"/>.</summary>
    public static IReadOnlyList<RigPart> Parts { get; } =
    [
        new(Torso, null),
        new(Head, Torso),
        new(Jaw, Head),
        new(ClubUpperArm, Torso),
        new(ClubForearm, ClubUpperArm),
        new(Club, ClubForearm),
        new(ChainUpperArm, Torso),
        new(ChainForearm, ChainUpperArm),
        new(ChainWrap, ChainForearm),
        new(ThighClubSide, Torso),
        new(ShinClubSide, ThighClubSide),
        new(ThighChainSide, Torso),
        new(ShinChainSide, ThighChainSide),
        new(ChainLink, null),
        new(Hook, null),
    ];

    /// <summary>Number of parts that make up his body (the rest are the chain's building blocks).</summary>
    public const int BodyPartCount = 13;

    /// <summary>Standing, the club hanging forward (<see cref="GormBody.Rest"/>).</summary>
    public static IReadOnlyDictionary<string, GormJoint> Rest { get; } = ByName(GormBody.Rest);

    /// <summary>Phase 2: hunched forward, mouth open, arms out and bent (<see cref="GormBody.Phase2Rest"/>).</summary>
    public static IReadOnlyDictionary<string, GormJoint> Phase2Rest { get; } = ByName(GormBody.Phase2Rest);

    /// <summary>
    /// The part of the swing wind-up in which he raises his chain arm; only then does he whirl the chain (before it
    /// still hangs).
    /// </summary>
    public const float SwingArmRaised = 0.25f;

    /// <summary>
    /// The angle of every part (order of <see cref="Parts"/>) for <paramref name="motion"/>: rest and walk, the roar of
    /// phase 2 as <see cref="GormRoar"/> has it and the charge as <see cref="GormCharge"/>. Hammer, swing and throw are
    /// not in these angles - they move hips and legs and need the rig: <see cref="GormStrikes"/> (the whole pose comes from
    /// <see cref="GormAnimator"/>).
    /// </summary>
    public static void Joints(GormMotion motion, Span<GormJoint> joints)
    {
        if (joints.Length != Parts.Count)
        {
            throw new ArgumentException($"Gorm has {Parts.Count} parts.", nameof(joints));
        }

        var rest = motion.Phase2 ? Phase2Rest : Rest;
        if (motion.State == GormState.Roaring)
        {
            // Issue #1241: the roar into phase 2 has a motion of its own (the designer's), over the whole state.
            GormRoar.Joints(Math.Clamp(motion.Progress, 0f, 1f), rest, joints);
            return;
        }

        if (GormCharge.Handles(motion))
        {
            // Issue #1241: the charge - the warning, the run and its end - has a motion of its own (the designer's).
            GormCharge.Joints(motion, joints);
            return;
        }

        for (var i = 0; i < Parts.Count; i++)
        {
            joints[i] = rest.GetValueOrDefault(Parts[i].Name);
        }

        if (motion.State == GormState.Walking && motion.Stride > 0f)
        {
            AddStride(motion, joints);
        }
    }

    /// <summary>His walk: his rest with the stride of <paramref name="motion"/> laid over it.</summary>
    internal static void Walking(GormMotion motion, Span<GormJoint> joints)
    {
        var rest = motion.Phase2 ? Phase2Rest : Rest;
        for (var i = 0; i < Parts.Count; i++)
        {
            joints[i] = rest.GetValueOrDefault(Parts[i].Name);
        }

        if (motion.Stride > 0f)
        {
            AddStride(motion, joints);
        }
    }

    // Heavy steps: the legs swing, the knee bends on the way forward, the arms swing against the legs.
    private static void AddStride(GormMotion motion, Span<GormJoint> joints)
    {
        var swing = MathF.Sin(motion.StridePhase) * motion.Stride;
        Add(joints, ThighClubSide, 18f * swing);
        Add(joints, ThighChainSide, -18f * swing);
        Add(joints, ShinClubSide, -20f * MathF.Max(0f, swing));
        Add(joints, ShinChainSide, -20f * MathF.Max(0f, -swing));
        Add(joints, ClubUpperArm, -8f * swing);
        Add(joints, ChainUpperArm, 8f * swing);
    }

    /// <summary>
    /// How far the figure moves up (negative: down), metres, so his boots stay on the floor in the pose of
    /// <paramref name="motion"/>: the roar's crouch (<see cref="GormRoar"/>), the warning and the run of the charge
    /// (<see cref="GormCharge"/>). Zero otherwise.
    /// </summary>
    public static float FigureLift(Rig rig, GormMotion motion) =>
        GormRoar.FigureLift(rig, motion) + GormCharge.FigureLift(rig, motion);

    /// <summary>
    /// How far the chain arm is turned round (degrees) while the chain points <paramref name="swingAngle"/> from his
    /// facing (radians, towards his right): out to his right is 0, straight ahead 90; it goes no further than 120 -
    /// at the start the chain is still on his club side, out of the arm's reach.
    /// </summary>
    public static float ArmTurn(float swingAngle) => Math.Clamp(90f - (swingAngle * 180f / MathF.PI), 0f, 120f);

    /// <summary>The flat direction <paramref name="sweep"/> as an angle from <paramref name="facing"/> towards his right (radians).</summary>
    public static float AngleOf(Vector3 sweep, Vector3 facing)
    {
        var right = new Vector3(-facing.Z, 0f, facing.X);
        return MathF.Atan2(Vector3.Dot(sweep, right), Vector3.Dot(sweep, facing));
    }

    /// <summary>
    /// The turn of each part (order of <see cref="Parts"/>) for <see cref="Rig.Pose"/>: lift, then spread outwards
    /// (to +x on the club side, to -x on the chain side), then turned round the parent's upright axis.
    /// </summary>
    public static void Turns(ReadOnlySpan<GormJoint> joints, Span<Matrix4x4> turns)
    {
        if (joints.Length != Parts.Count || turns.Length != Parts.Count)
        {
            throw new ArgumentException($"Gorm has {Parts.Count} parts.", nameof(turns));
        }

        for (var i = 0; i < Parts.Count; i++)
        {
            var name = Parts[i].Name;
            var side = name.EndsWith("_px", StringComparison.Ordinal) ? 1f : name.EndsWith("_nx", StringComparison.Ordinal) ? -1f : 0f;
            turns[i] = Turn(joints[i], side);
        }
    }

    // One part's turn; `side` is 1 on the club side, -1 on the chain side, 0 in the middle (no spread).
    internal static Matrix4x4 Turn(GormJoint joint, float side) => GormSkeleton.Turn(joint, side);

    /// <summary>Index of a part in <see cref="Parts"/>.</summary>
    public static int IndexOf(string name)
    {
        for (var i = 0; i < Parts.Count; i++)
        {
            if (Parts[i].Name == name)
            {
                return i;
            }
        }

        throw new ArgumentException($"Gorm has no part '{name}'.", nameof(name));
    }

    /// <summary>Lays <paramref name="body"/> onto the parts (order of <see cref="Parts"/>); the club and the chain are not turned.</summary>
    internal static void Lay(GormBody body, Span<GormJoint> joints)
    {
        joints.Clear();
        joints[IndexOf(Torso)] = body.Torso;
        joints[IndexOf(Head)] = body.Head;
        joints[IndexOf(Jaw)] = body.Jaw;
        joints[IndexOf(ChainUpperArm)] = body.ChainUpperArm;
        joints[IndexOf(ChainForearm)] = body.ChainForearm;
        joints[IndexOf(ClubUpperArm)] = body.ClubUpperArm;
        joints[IndexOf(ClubForearm)] = body.ClubForearm;
        joints[IndexOf(ThighChainSide)] = body.ThighChainSide;
        joints[IndexOf(ShinChainSide)] = body.ShinChainSide;
        joints[IndexOf(ThighClubSide)] = body.ThighClubSide;
        joints[IndexOf(ShinClubSide)] = body.ShinClubSide;
    }

    /// <summary>The body the parts are turned to: the other way round than <see cref="Lay"/>.</summary>
    internal static GormBody BodyOf(ReadOnlySpan<GormJoint> joints) => new(
        joints[IndexOf(Torso)], joints[IndexOf(Head)], joints[IndexOf(Jaw)],
        joints[IndexOf(ChainUpperArm)], joints[IndexOf(ChainForearm)], joints[IndexOf(ClubUpperArm)], joints[IndexOf(ClubForearm)],
        joints[IndexOf(ThighChainSide)], joints[IndexOf(ShinChainSide)], joints[IndexOf(ThighClubSide)], joints[IndexOf(ShinClubSide)]);

    private static Dictionary<string, GormJoint> ByName(GormBody body)
    {
        var joints = new GormJoint[Parts.Count];
        Lay(body, joints);
        return Parts.Select((part, i) => (part.Name, Joint: joints[i])).ToDictionary(pair => pair.Name, pair => pair.Joint);
    }

    private static void Add(Span<GormJoint> joints, string name, float lift)
    {
        var index = IndexOf(name);
        joints[index] = joints[index] with { Lift = joints[index].Lift + lift };
    }
}

/// <summary>
/// Where the links of Gorm's chain and its hook lie (issue #249). The rule of the boss (decision record 0007): what is
/// drawn matches what reaches - the chain ends exactly where it hits in the game, never shorter, never longer.
/// The links of the model are laid one by one along a line, every second one turned a quarter round the chain, the
/// last one ending exactly at the far point; the hook (scaled <see cref="HookScale"/>) is laid so its far end lies there.
/// </summary>
public static class GormChain
{
    /// <summary>Length of one link of the model (metres, its long axis is y).</summary>
    public const float LinkLength = 0.35f;

    /// <summary>The links lie at most this far apart (metres), so they hang into each other.</summary>
    public const float Spacing = 0.19f;

    /// <summary>How much bigger the hook is drawn than in the file - big enough to read from afar.</summary>
    public const float HookScale = 1.8f;

    /// <summary>The hook's length in the file (metres, from the eye at the origin down along -y).</summary>
    public const float HookFileLength = 0.446f;

    /// <summary>How long the hook is drawn (metres): from its eye to its far end.</summary>
    public static float HookLength => HookFileLength * HookScale;

    /// <summary>
    /// The frames of the links (corner of a link -> world) from <paramref name="from"/> to <paramref name="to"/>: the first
    /// link starts at <paramref name="from"/>, the last ends at <paramref name="to"/>. <paramref name="first"/>: the turn
    /// of the first link (0 or 1), so two pieces of one chain go on alternating.
    /// </summary>
    public static void Lay(Vector3 from, Vector3 to, ICollection<Matrix4x4> links, int first = 0)
    {
        ArgumentNullException.ThrowIfNull(links);
        var line = to - from;
        var length = line.Length();
        if (length < 0.0001f)
        {
            return;
        }

        var along = line / length;
        var count = length <= LinkLength ? 1 : (int)MathF.Ceiling((length - LinkLength) / Spacing) + 1;
        var step = count > 1 ? (length - LinkLength) / (count - 1) : 0f;
        var start = count > 1 ? LinkLength / 2f : length / 2f;
        var (across, other) = Across(along);
        for (var i = 0; i < count; i++)
        {
            var (x, z) = (i + first) % 2 == 0 ? (across, other) : (other, -across);
            var centre = from + (along * (start + (i * step)));
            links.Add(Frame(x, along, z, centre, 1f));
        }
    }

    /// <summary>
    /// The frame of the hook (corner -> world) so that its far end lies at <paramref name="tip"/>, pointing along
    /// <paramref name="along"/> (from the chain to the tip), its barb towards <paramref name="up"/>.
    /// </summary>
    public static Matrix4x4 HookAt(Vector3 tip, Vector3 along, Vector3 up)
    {
        along = Vector3.Normalize(along);
        var barb = up - (along * Vector3.Dot(up, along));
        barb = barb.LengthSquared() > 0.0001f ? Vector3.Normalize(barb) : Across(along).Across;
        var y = -along;
        var x = Vector3.Cross(y, barb);
        return Frame(x, y, barb, tip - (along * HookLength), HookScale);
    }

    /// <summary>Where the hook's eye is (the chain's end) when its far end lies at <paramref name="tip"/>.</summary>
    public static Vector3 HookEye(Vector3 tip, Vector3 along) => tip - (Vector3.Normalize(along) * HookLength);

    /// <summary>How much chain hangs between his fist and the hook while he winds up the throw (metres).</summary>
    public const float ReadyChain = 0.5f;

    /// <summary>How high above the floor the hook's tip stays while it hangs ready (metres), as the hook at rest.</summary>
    public const float ReadyClearance = 0.03f;

    /// <summary>
    /// The hook hanging ready below his fist while he winds up the throw (it glows): <see cref="ReadyChain"/> of chain,
    /// then the hook, straight down - or, while his fist is still too low for that (he only draws his arm back), reaching
    /// forward along <paramref name="facing"/> to just above the floor at <paramref name="floor"/>, never into it.
    /// Lays the links into <paramref name="links"/> and gives the frame of the hook.
    /// </summary>
    public static Matrix4x4 Ready(Vector3 fist, float floor, Vector3 facing, ICollection<Matrix4x4> links)
    {
        var length = ReadyChain + HookLength;
        var drop = MathF.Max(0f, fist.Y - (floor + ReadyClearance));
        var tip = drop >= length
            ? fist - (Vector3.UnitY * length)
            : (fist with { Y = floor + ReadyClearance }) +
                (Vector3.Normalize(facing with { Y = 0f }) * MathF.Sqrt((length * length) - (drop * drop)));
        var along = Vector3.Normalize(tip - fist);
        Lay(fist, HookEye(tip, along), links);
        return HookAt(tip, along, facing);
    }

    /// <summary>
    /// The far end of the sweeping chain: as far from his upright axis as the swing reaches, at the middle of the
    /// height it hits in (<see cref="Gorm.SwingArea"/>), in the direction it sweeps (<see cref="Gorm.SwingDirection"/>).
    /// </summary>
    public static Vector3 SwingEnd(Vector3 position, Vector3 sweep, (float Reach, float Low, float High) area) =>
        position + new Vector3(0f, (area.Low + area.High) / 2f, 0f) + (Vector3.Normalize(sweep with { Y = 0f }) * area.Reach);

    /// <summary>
    /// The far end of the chain whirled above his head while he winds up the swing: as far from his upright axis as the
    /// swing will reach (so you see how far to stay away), at the height of his fist.
    /// </summary>
    public static Vector3 WhirlEnd(Vector3 position, Vector3 fist, Vector3 direction, float reach) =>
        (position with { Y = fist.Y }) + (Vector3.Normalize(direction with { Y = 0f }) * reach);

    // Two directions across the chain, at right angles to it and to each other.
    private static (Vector3 Across, Vector3 Other) Across(Vector3 along)
    {
        var reference = MathF.Abs(along.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitZ;
        var across = Vector3.Normalize(Vector3.Cross(reference, along));
        return (across, Vector3.Cross(across, along));
    }

    // Rows of a frame: where x, y and z of the part point (scaled), and where its origin lies.
    private static Matrix4x4 Frame(Vector3 x, Vector3 y, Vector3 z, Vector3 origin, float scale) => new(
        x.X * scale, x.Y * scale, x.Z * scale, 0f,
        y.X * scale, y.Y * scale, y.Z * scale, 0f,
        z.X * scale, z.Y * scale, z.Z * scale, 0f,
        origin.X, origin.Y, origin.Z, 1f);
}
