using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What a crypt warden is drawn with: the tick of the blow's film and, over it by <paramref name="CallWeight"/> (0..1),
/// the tick of the film of its call (issue #1567). The reactions make it from the warden's state
/// (<see cref="CryptWardenReactions.FilmOf"/>); the weight is between 0 and 1 only while a broken-off call gives way.
/// </summary>
public readonly record struct WardenFilm(float SwingTick, float CallTick = 0f, float CallWeight = 0f);

// The call of the ghouls (issue #1567, "for the call it raises both arms"): he gathers it from the floor, heaves both arms up
// into a wide V with the lantern crowning his head, strains there while the circle draws in, and tears it all down as the
// ghouls rise, ramming the foot of the staff into the floor. Its own film: 0 to 120 the announcement, 120 the ghouls rise,
// 204 back in the guard. The arms are posed by where the grip of the staff and the left wrist are to be (two-bone IK from
// the shoulders), so the hands stay where they belong whatever the trunk does under them.
public static partial class CryptWardenSwing
{
    /// <summary>Length of the announcement of the call in film ticks (2 s); the ghouls rise at its end.</summary>
    public const float CallTicks = 120f;

    /// <summary>The last tick of the call's film: the recovery after the call, back in the guard.</summary>
    public const float CallEndTick = CallTicks + RecoverTicks;

    /// <summary>The tick of the call at which both arms are up (the overshoot of the heave).</summary>
    public const float CallArmsUpTick = 52f;

    /// <summary>The tick of the call at which the foot of the staff strikes the floor.</summary>
    public const float CallSlamTick = 129f;

    // The columns after the tick: the body as in Keys (pelvis x, y, z, hip turn, chest turn, lean, side lean, nod), then the
    // grip of the staff from where it rests (x, y, z in m), the way the staff points (x, y, z), how far the right elbow bends
    // the raised way (0..1), the left wrist from where it rests (x, y, z) and the same for the left elbow.
    private const int GripColumn = 8;
    private const int StaffColumn = 11;
    private const int RightElbowColumn = 14;
    private const int WristColumn = 15;
    private const int LeftElbowColumn = 18;

    private static readonly double[][] CallKeys =
    [
        //tick px      py      pz    hip yaw lean side nod   grip from rest        staff points       rE    left wrist from rest  lE
        [0,   0,      0,      0,      0, 0,   0,   0,   0,    0,     0,     0,     0,     1,    0,     0,    0,     0,     0,     0],
        [10,  0,      -.04,   -.01,   0, 0,   8,   0,   6,    .06,   -.03,  -.14,  .06,   .95,  .24,   .2,   -.07,  -.04,  -.16,  .2],
        [22,  0,      -.13,   -.03,   0, 0,   18,  0,   14,   .10,   -.04,  -.24,  .12,   .90,  .42,   .4,   -.12,  -.07,  -.28,  .4],
        [40,  0,      -.035,  -.01,   0, 0,   -1,  0,   -4,   .32,   .70,   -.06,  -.36,  .91,  .18,   .9,   -.34,  .74,   .04,   .9],
        [52,  0,      .015,   -.025,  0, 0,   -11, 0,   -18,  .31,   1.44,  -.50,  -.76,  .64,  .11,   1,    -.31,  1.31,  -.26,  1],
        [62,  0,      -.008,  -.02,   0, 0,   -7,  0,   -13,  .34,   1.36,  -.45,  -.78,  .61,  .12,   1,    -.33,  1.23,  -.20,  1],
        [104, 0,      -.008,  -.02,   0, 0,   -8,  0,   -15,  .33,   1.38,  -.47,  -.77,  .62,  .12,   1,    -.32,  1.25,  -.22,  1],
        [116, 0,      .015,   -.03,   0, 0,   -13, 0,   -22,  .28,   1.46,  -.58,  -.75,  .65,  .08,   1,    -.27,  1.33,  -.36,  1],
        [120, 0,      .015,   -.03,   0, 0,   -13, 0,   -22,  .28,   1.46,  -.58,  -.75,  .65,  .08,   1,    -.27,  1.33,  -.36,  1],
        [124, 0,      -.06,   .0,     0, 0,   9,   0,   -4,   .14,   .78,   -.02,  -.28,  .95,  .12,   1,    -.21,  .68,   .10,   1],
        [129, 0,      -.20,   .03,    0, 0,   30,  0,   20,   -.08,  -.014, .14,   0,     1,    0,     1,    -.08,  -.20,  .10,   1],
        [136, 0,      -.16,   .02,    0, 0,   24,  0,   13,   -.08,  .012,  .14,   0,     1,    0,     1,    -.09,  -.14,  .10,   1],
        [156, 0,      -.15,   .02,    0, 0,   22,  0,   7,    -.06,  -.012, .10,   0,     1,    0,     .9,   -.06,  -.12,  .08,   .9],
        [180, 0,      -.035,  0,      0, 0,   6,   0,   0,    -.02,  .02,   .03,   0,     1,    0,     .3,   -.02,  -.01,  .02,   .3],
        [192, 0,      .006,   0,      0, 0,   -2,  0,   -2,   0,     .005,  0,     0,     1,    0,     .05,  0,     .005,  0,     .05],
        [204, 0,      0,      0,      0, 0,   0,   0,   0,    0,     0,     0,     0,     1,    0,     0,    0,     0,     0,     0],
    ];

    private static readonly double[][] CallTangents = TangentsOf(CallKeys);

    // The strain while he holds it: a tremor that grows until the ghouls are about to rise.
    private const double TremorFrom = 66;
    private const double TremorFull = 112;
    private const double TremorPeriod = 8;
    private const double TremorWidth = 0.016;

    /// <summary>Works out where every part stands at <paramref name="tick"/> of the call's film (clamped to 0..204).</summary>
    /// <param name="tick">The tick of the call; 0 is the guard, 120 the tick the ghouls rise.</param>
    /// <param name="pivots">The pivots of the parts in the order of <see cref="CryptWardenLook.Parts"/> (figure space, metres).</param>
    /// <param name="frames">Gets, per part, corner relative to its pivot -> figure space (the floor at the origin).</param>
    public static void PoseCall(float tick, IReadOnlyList<Vector3> pivots, Span<Matrix4x4> frames) =>
        Pose(new WardenFilm(0f, tick, 1f), pivots, frames);

    /// <summary>
    /// Works out where every part stands for <paramref name="film"/>: the blow's film, the call's film, or - while a broken
    /// call gives way - between the two: the trunk the straight way, legs by IK under it, each joint of the arms along its
    /// shortest turn, so nothing comes apart.
    /// </summary>
    public static void Pose(WardenFilm film, IReadOnlyList<Vector3> pivots, Span<Matrix4x4> frames)
    {
        ArgumentNullException.ThrowIfNull(pivots);
        if (film.CallWeight <= 0f)
        {
            Pose(film.SwingTick, pivots, frames);
            return;
        }

        if (pivots.Count != CryptWardenLook.Parts.Count || frames.Length != pivots.Count)
        {
            throw new ArgumentException($"The warden has {CryptWardenLook.Parts.Count} parts.");
        }

        var pivot = PointsOf(pivots);
        var call = CallPlaces(film.CallTick, pivot);
        if (film.CallWeight >= 1f)
        {
            Write(call, frames);
            return;
        }

        var under = SwingPlaces(film.SwingTick, pivot);
        var w = (double)film.CallWeight;
        var from = Sample(Keys, Tangents, film.SwingTick);
        var to = CallSample(film.CallTick);
        var body = new double[GripColumn];
        for (var c = 0; c < GripColumn; c++)
        {
            body[c] = from[c] + ((to[c] - from[c]) * w);
        }

        var places = new Place[pivot.Length];
        Body(body, pivot, places);
        Leg(body, pivot, places, Side.Left);
        Leg(body, pivot, places, Side.Right);
        foreach (var (part, parent) in ArmJoints)
        {
            var a = under[parent].Turn.Transposed * under[part].Turn;
            var b = call[parent].Turn.Transposed * call[part].Turn;
            places[part] = Child(places, pivot, part, parent, places[parent].Turn * M3.Slerp(a, b, w));
        }

        Staff(pivot, places);
        KeepStaffOffTheFloor(places);
        Write(places, frames);
    }

    // Halfway between two ways of the arms the foot of the staff can dip a finger into the floor: the staff then slides up
    // in the fist. At both ends it stays clear of this, so nothing changes there.
    private static void KeepStaffOffTheFloor(Place[] places)
    {
        var staff = places[Pole];
        var foot = staff.Position + (staff.Turn * new V3(0, WardenRecoilPose.StaffFoot.Y, 0));
        var sunk = FootLift + StaffClearance - foot.Y;
        if (sunk <= 0)
        {
            return;
        }

        var up = new V3(0, sunk, 0);
        places[Pole] = new(staff.Turn, staff.Position + up);
        places[Lantern] = new(places[Lantern].Turn, places[Lantern].Position + up);
    }

    // How far above the floor the foot of the staff stays at least while a broken call gives way, in metres.
    private const double StaffClearance = 0.012;

    // Parents before children.
    private static readonly (int Part, int Parent)[] ArmJoints =
    [
        (UpperArmLeft, Torso), (ForearmLeft, UpperArmLeft), (HandLeft, ForearmLeft),
        (UpperArmRight, Torso), (ForearmRight, UpperArmRight), (HandRight, ForearmRight),
    ];

    private static double[] CallSample(float tick)
    {
        var c = Sample(CallKeys, CallTangents, tick);
        var t = Math.Clamp((double)tick, 0, CallEndTick);
        if (t > TremorFrom && t < CallTicks)
        {
            var grown = Math.Min(1, (t - TremorFrom) / (TremorFull - TremorFrom));
            var fading = Math.Min(1, (CallTicks - t) / (CallTicks - TremorFull));
            var amount = grown * grown * fading;
            var wave = Math.Sin((t - TremorFrom) * 2 * Math.PI / TremorPeriod);
            c[GripColumn] += TremorWidth * amount * wave;
            c[GripColumn + 1] += 0.5 * TremorWidth * amount * wave;
            c[WristColumn] -= TremorWidth * amount * wave;
            c[WristColumn + 1] += 0.5 * TremorWidth * amount * wave;
            c[6] += 1.6 * amount * Math.Sin((t - TremorFrom) * Math.PI / TremorPeriod);
        }

        return c;
    }

    private static Place[] CallPlaces(float tick, V3[] pivot)
    {
        var c = CallSample(tick);
        var places = new Place[pivot.Length];
        Body(c, pivot, places);
        Leg(c, pivot, places, Side.Left);
        Leg(c, pivot, places, Side.Right);

        var torso = places[Torso].Turn;

        // Right: the grip is given, and the way the staff points; the wrist follows from the hand's turn.
        var grip = pivot[Pole] + new V3(c[GripColumn], c[GripColumn + 1], c[GripColumn + 2]);
        var staff = new V3(c[StaffColumn], c[StaffColumn + 1], c[StaffColumn + 2]).Unit;
        var pole = torso * ElbowPole(pivot, UpperArmRight, ForearmRight, HandRight, new V3(1, -.15, -.35), c[RightElbowColumn]);
        var held = pivot[Pole] - pivot[HandRight];
        var rest = pivot[HandRight] - pivot[ForearmRight];
        var wrist = grip - held;
        var hand = M3.Identity;
        for (var i = 0; i < 3; i++)
        {
            // The hand turns with the forearm as far as the staff allows: the wrist stays nearly straight. The wrist's place
            // depends on that turn, so a few rounds.
            var (_, forearm) = Reach(pivot, places, UpperArmRight, ForearmRight, HandRight, wrist, pole);
            hand = HandOn(staff, forearm, rest);
            wrist = grip - (hand * held);
        }

        var (upper, fore) = Reach(pivot, places, UpperArmRight, ForearmRight, HandRight, wrist, pole);
        places[UpperArmRight] = Child(places, pivot, UpperArmRight, Torso, upper.Turn);
        places[ForearmRight] = Child(places, pivot, ForearmRight, UpperArmRight, fore);
        places[HandRight] = Child(places, pivot, HandRight, ForearmRight, hand);
        var along = rest.Unit;
        var twist = (places[ForearmRight].Turn.Transposed * places[HandRight].Turn).TwistAboutZ();
        places[ForearmRight] = Child(places, pivot, ForearmRight, UpperArmRight, places[ForearmRight].Turn * M3.About(along, .5 * twist));

        // Left: a bare fist, it goes with its forearm.
        var left = pivot[HandLeft] + new V3(c[WristColumn], c[WristColumn + 1], c[WristColumn + 2]);
        var leftPole = torso * ElbowPole(pivot, UpperArmLeft, ForearmLeft, HandLeft, new V3(-1, -.15, -.35), c[LeftElbowColumn]);
        var (leftUpper, leftFore) = Reach(pivot, places, UpperArmLeft, ForearmLeft, HandLeft, left, leftPole);
        places[UpperArmLeft] = Child(places, pivot, UpperArmLeft, Torso, leftUpper.Turn);
        places[ForearmLeft] = Child(places, pivot, ForearmLeft, UpperArmLeft, leftFore);
        places[HandLeft] = Child(places, pivot, HandLeft, ForearmLeft, leftFore);

        Staff(pivot, places);
        return places;
    }

    // Where the elbow bends to (from the trunk's point of view): from its way at rest towards the raised way.
    private static V3 ElbowPole(V3[] pivot, int upper, int fore, int hand, V3 raised, double share) =>
        ((pivot[fore] - ((pivot[upper] + pivot[hand]) * .5)).Unit * (1 - share)) + (raised.Unit * share);

    // Two-bone IK from the shoulder to the wrist: the turns of upper arm and forearm, the elbow bending towards `bend`.
    private static ((M3 Turn, V3 Elbow) Upper, M3 Fore) Reach(
        V3[] pivot, Place[] places, int upper, int fore, int hand, V3 wrist, V3 bend)
    {
        var shoulder = places[Torso].Position + (places[Torso].Turn * (pivot[upper] - pivot[Torso]));
        var u0 = pivot[fore] - pivot[upper];
        var f0 = pivot[hand] - pivot[fore];
        var (a, b) = (u0.Length, f0.Length);
        var span = wrist - shoulder;
        var far = span.Length;

        // Never quite straight: near its full reach the elbow would snap round. Soft from 93 % on - or from the reach the
        // model itself stands with (its left arm hangs almost straight), so the guard stays exactly the guard.
        var soft = Math.Max(0.93 * (a + b), (pivot[hand] - pivot[upper]).Length);
        var most = Math.Max(0.985 * (a + b), soft + 0.005);
        var d = far <= soft ? far : most - ((most - soft) * Math.Exp(-(far - soft) / (most - soft)));
        d = Math.Max(d, Math.Abs(a - b) + 0.05);
        var axis = span / far;
        var side = (bend - (axis * axis.Dot(bend))).Unit;
        var along = ((d * d) + (a * a) - (b * b)) / (2 * d);
        var elbow = shoulder + (axis * along) + (side * Math.Sqrt(Math.Max(0, (a * a) - (along * along))));
        var u1 = elbow - shoulder;
        var f1 = shoulder + (axis * d) - elbow;
        var n0 = u0.Cross(f0);
        var n1 = u1.Cross(f1);
        return ((M3.Turning(u0, n0, u1, n1), elbow), M3.Turning(f0, n0, f1, n1));
    }

    // The turn of the fist holding the staff: the staff points `staff`, the knuckles as near along the forearm as that allows.
    private static M3 HandOn(V3 staff, M3 forearm, V3 rest) =>
        M3.Turning(new V3(0, 1, 0), Across(new V3(0, 1, 0), rest), staff, Across(staff, forearm * rest));

    private static V3 Across(V3 axis, V3 towards) => (towards - (axis * axis.Dot(towards))).Unit;
}
