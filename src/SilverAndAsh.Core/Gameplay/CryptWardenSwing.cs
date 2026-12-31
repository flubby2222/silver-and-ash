using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The crypt warden's blow as the animation designer Astra drew it (issue #1026, accepted 2026-12-20, curves in
/// design/proben/animation/gruftwaechter-schlag-astra-1026/astra.py): a sideways sweep with the lantern. The curves
/// run in "film ticks" of 60 per second: 0 to 60 the wind-up with the red eye, <see cref="HitTick"/> the blow, 60 to
/// 144 the recovery. Where the model's parts stand at a film tick is computed here from its pivots; the feet stay
/// where they are (two-bone leg IK as in the sample). Pure computation - when the blow lands is decided by
/// <see cref="CryptWarden"/>; <see cref="TickOf"/> turns its state into the film tick. The one source for both (issue #1802):
/// the picture draws these poses, and the rules find the wound on his back in them (<see cref="WardenWound"/>).
/// </summary>
public static partial class CryptWardenSwing
{
    /// <summary>Length of the wind-up in film ticks (1 s): the eye is red from 0 up to here.</summary>
    public const float WindUpTicks = 60f;

    /// <summary>The tick of the blow itself - the last tick of the wind-up, the first of the recovery.</summary>
    public const float HitTick = 60f;

    /// <summary>Length of the recovery in film ticks (1.4 s); the film ends at <see cref="EndTick"/>, back in the guard.</summary>
    public const float RecoverTicks = 84f;

    /// <summary>The last tick of the swing: from here on the warden stands as at rest.</summary>
    public const float EndTick = WindUpTicks + RecoverTicks;

    /// <summary>The tick at which the body is twisted furthest back, the eye still red (the pose of the "announce" stance).</summary>
    public const float WidestTick = 49f;

    /// <summary>How many parts he has, in the order of <see cref="Presentation.CryptWardenLook.Parts"/>.</summary>
    public const int PartCount = 18;

    /// <summary>The model's lowest point above its origin (the sole of the right foot in the file): the pose is lowered by it so the soles lie on the floor.</summary>
    public const float FootLift = 0.0065538f;

    // The columns of Keys after the tick: pelvis x, y, z (m), hip turn, chest turn, lean, side lean, nod, right upper arm
    // forward and out, elbow, right hand in space (Y, X, Z), left upper arm forward, out, elbow (all degrees).
    private static readonly double[][] Keys =
    [
        [-24, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
        [-11, 0, 0, 0, 0, 0, -1, 0, 1, 1, 0, 0, 0, 0, 0, 1, 0, 0],
        [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
        [15, .025, -.03, -.02, 5, 12, 4, -3, -5, 14, 6, 6, 10, 0, -10, 14, 4, 8],
        [40, .11, -.135, -.105, 16, 46, 9, -10, -11, 45, 25, 10, 19, -18, -59, 44, 10, 18],
        [49, .12, -.16, -.11, 18, 51, 10, -10, -12, 49, 26, 8, 20, -20, -65, 47, 11, 18],
        [54, .04, -.11, .01, 2, 27, 12, -4, -12, 51, 20, -7, 16, -15, -50, 27, 16, 10],
        [59, -.035, -.095, .09, -9, -9, 16, 3, -14, 58, 9, -32, 6, 40, 11, -9, 21, 0],
        [62, -.08, -.09, .135, -15, -24, 18, 6, -14, 68, 4, -35, 4, 21, 54, -22, 22, 0],
        [67, -.13, -.14, .11, -20, -52, 24, 11, 5, 66, 1, -29, -14, 22, 78, -44, 34, -8],
        [73, -.11, -.14, .11, -16, -43, 18, 8, 9, 60, 6, -21, -12, 24, 73, -35, 32, -4],
        [91, -.085, -.17, .055, -12, -32, 24, 9, 16, 51, 12, -15, -9, 25, 72, -29, 30, 1],
        [110, -.04, -.14, .02, -6, -13, 15, 6, -4, 39, 14, -4, -4, 22, 47, -12, 22, 5],
        [132, .01, -.025, -.01, 2, 4, 2, -1, -5, 11, 5, 3, 3, 5, 6, 6, 5, 3],
        [144, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
        [156, 0, 0, 0, 0, 0, -1, 0, 1, 1, 0, 0, 0, 0, 0, 1, 0, 0],
        [168, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
    ];

    // Slopes at the keys: the harmonic mean of the slopes either side where they agree in sign, otherwise flat (turning points).
    private static readonly double[][] Tangents = TangentsOf(Keys);

    /// <summary>
    /// The tick of the blow's film to draw <paramref name="warden"/> at: while it draws back 0 to 60 by its progress, in the
    /// recovery 60 to 144, otherwise 0 (guard). The time of the blow is Core's - the film follows it, also if the balance
    /// changes the two durations. While it calls ghouls it has a film of its own over this one (<see cref="WardenFilm"/>).
    /// </summary>
    public static float TickOf(CryptWarden warden)
    {
        ArgumentNullException.ThrowIfNull(warden);
        return warden.State switch
        {
            CryptWardenState.WindingUp => WindUpTicks * warden.WindUpProgress,
            CryptWardenState.Recovering => HitTick + (RecoverTicks * warden.RecoverProgress),
            _ => 0f,
        };
    }

    /// <summary>
    /// Works out where every part stands at <paramref name="tick"/> (clamped to the film, -24 to 168).
    /// </summary>
    /// <param name="tick">The film tick; 0 is the guard (as the file).</param>
    /// <param name="pivots">The pivots of the parts in the order of <see cref="Presentation.CryptWardenLook.Parts"/> (figure space, metres).</param>
    /// <param name="frames">Gets, per part, corner relative to its pivot -> figure space (the floor at the origin).</param>
    public static void Pose(float tick, IReadOnlyList<Vector3> pivots, Span<Matrix4x4> frames)
    {
        ArgumentNullException.ThrowIfNull(pivots);
        if (pivots.Count != PartCount || frames.Length != pivots.Count)
        {
            throw new ArgumentException($"The warden has {PartCount} parts.");
        }

        Write(SwingPlaces(tick, PointsOf(pivots)), frames);
    }

    private static V3[] PointsOf(IReadOnlyList<Vector3> pivots) => [.. pivots.Select(p => new V3(p.X, p.Y, p.Z))];

    private static Place[] SwingPlaces(float tick, V3[] pivot)
    {
        var curve = Sample(Keys, Tangents, tick);
        var places = new Place[pivot.Length];
        Body(curve, pivot, places);
        foreach (var side in new[] { Side.Left, Side.Right })
        {
            Leg(curve, pivot, places, side);
            Arm(curve, pivot, places, side);
        }

        Staff(pivot, places);
        return places;
    }

    private static void Write(Place[] places, Span<Matrix4x4> frames)
    {
        for (var i = 0; i < places.Length; i++)
        {
            frames[i] = places[i].AsFrame(FootLift);
        }
    }

    // The curves at a tick: the values of the keys, blended with a smoothstep and the slopes as a correction.
    private static double[] Sample(double[][] keys, double[][] tangents, float tick)
    {
        var t = Math.Clamp((double)tick, keys[0][0], keys[^1][0]);
        var i = 0;
        while (i < keys.Length - 2 && keys[i + 1][0] < t)
        {
            i++;
        }

        var h = keys[i + 1][0] - keys[i][0];
        var u = (t - keys[i][0]) / h;
        var k = u * u * (3 - (2 * u));
        var values = new double[keys[i].Length - 1];
        for (var c = 0; c < values.Length; c++)
        {
            values[c] = ((1 - k) * keys[i][c + 1]) + (k * keys[i + 1][c + 1])
                + (h * u * (1 - u) * (((1 - u) * tangents[i][c]) - (u * tangents[i + 1][c])));
        }

        return values;
    }

    private static double[][] TangentsOf(double[][] keys)
    {
        var columns = keys[0].Length - 1;
        var tangents = new double[keys.Length][];
        for (var i = 0; i < keys.Length; i++)
        {
            tangents[i] = new double[columns];
        }

        for (var i = 1; i < keys.Length - 1; i++)
        {
            for (var c = 0; c < columns; c++)
            {
                var before = (keys[i][c + 1] - keys[i - 1][c + 1]) / (keys[i][0] - keys[i - 1][0]);
                var after = (keys[i + 1][c + 1] - keys[i][c + 1]) / (keys[i + 1][0] - keys[i][0]);
                tangents[i][c] = before * after > 0 ? 2 * before * after / (before + after) : 0;
            }
        }

        return tangents;
    }

    private static void Body(double[] c, V3[] pivot, Place[] places)
    {
        var (x, y, z, hip, yaw, lean, side, nod) = (c[0], c[1], c[2], c[3], c[4], c[5], c[6], c[7]);
        var torso = pivot[Torso];
        var body = M3.Y(yaw) * M3.Z(side) * M3.X(lean);
        places[Torso] = new Place(body, torso + new V3(x, y, z));
        places[Head] = Child(places, pivot, Head, Torso, body * M3.X(nod) * M3.Y(-yaw * .74));
        places[Eyes] = Child(places, pivot, Eyes, Head, places[Head].Turn);
        places[Tabard] = Child(places, pivot, Tabard, Torso, M3.Y(hip) * M3.X(-lean * .5));
    }

    private static void Leg(double[] c, V3[] pivot, Place[] places, Side side)
    {
        var (thigh, shin, foot) = side == Side.Left ? (ThighLeft, ShinLeft, FootLeft) : (ThighRight, ShinRight, FootRight);
        var sign = side == Side.Left ? -1 : 1;
        var hip = c[3];

        // Two-bone IK: the foot stays where the file has it, the knee always bends forward of the line hip - ankle.
        var hipPlace = places[Torso].Position + (M3.Y(hip) * (pivot[thigh] - pivot[Torso]));
        var span = pivot[foot] - hipPlace;
        var length = span.Length;
        var axis = span / length;
        var forward = (M3.Y((hip * .5) + (sign * 7))).Column(2);
        forward -= axis * axis.Dot(forward);
        forward = forward.Unit;
        var upper = pivot[shin] - pivot[thigh];
        var lower = pivot[foot] - pivot[shin];
        var along = ((length * length) + upper.Dot(upper) - lower.Dot(lower)) / (2 * length);
        var knee = hipPlace + (axis * along) + (forward * Math.Sqrt(upper.Dot(upper) - (along * along)));
        places[thigh] = new Place(M3.Between(upper, knee - hipPlace), hipPlace);
        places[shin] = new Place(M3.Between(lower, pivot[foot] - knee), knee);
        places[foot] = new Place(M3.Identity, pivot[foot]);
    }

    private static void Arm(double[] c, V3[] pivot, Place[] places, Side side)
    {
        var body = places[Torso].Turn;
        if (side == Side.Left)
        {
            var (lift, spread, flex) = (c[14], -c[15], c[16]);
            places[UpperArmLeft] = Child(places, pivot, UpperArmLeft, Torso, body * M3.Z(spread) * M3.X(-lift));
            places[ForearmLeft] = Child(places, pivot, ForearmLeft, UpperArmLeft, places[UpperArmLeft].Turn * M3.X(-flex));
            places[HandLeft] = Child(places, pivot, HandLeft, ForearmLeft, places[ForearmLeft].Turn);
            return;
        }

        // The right hand's turn is given in space (it holds the staff), the elbow follows.
        var (up, outward, bend) = (c[8], c[9], c[10]);
        places[UpperArmRight] = Child(places, pivot, UpperArmRight, Torso, body * M3.Z(outward) * M3.X(-up));
        places[ForearmRight] = Child(places, pivot, ForearmRight, UpperArmRight, places[UpperArmRight].Turn * M3.X(-bend));
        places[HandRight] = Child(places, pivot, HandRight, ForearmRight, M3.Y(c[11]) * M3.X(c[12]) * M3.Z(c[13]));

        // The forearm turns about its own length with the grip, three quarters of the hand's twist.
        var along = (pivot[HandRight] - pivot[ForearmRight]).Unit;
        var twist = (places[ForearmRight].Turn.Transposed * places[HandRight].Turn).TwistAboutZ();
        places[ForearmRight] = Child(places, pivot, ForearmRight, UpperArmRight, places[ForearmRight].Turn * M3.About(along, .75 * twist));
    }

    private static void Staff(V3[] pivot, Place[] places)
    {
        places[Pole] = Child(places, pivot, Pole, HandRight, places[HandRight].Turn);
        places[Lantern] = Child(places, pivot, Lantern, Pole, places[Pole].Turn);
    }

    // A part that hangs on its parent: its pivot goes with the parent's turn.
    private static Place Child(Place[] places, V3[] pivot, int part, int parent, M3 turn) =>
        new(turn, places[parent].Position + (places[parent].Turn * (pivot[part] - pivot[parent])));

    private enum Side
    {
        Left,
        Right,
    }

    // The order of CryptWardenLook.Parts.
    private const int Torso = 0;
    private const int Head = 1;
    private const int Eyes = 2;
    private const int Tabard = 3;
    private const int ThighLeft = 4;
    private const int ShinLeft = 5;
    private const int FootLeft = 6;
    private const int ThighRight = 7;
    private const int ShinRight = 8;
    private const int FootRight = 9;
    private const int UpperArmLeft = 10;
    private const int ForearmLeft = 11;
    private const int HandLeft = 12;
    private const int UpperArmRight = 13;
    private const int ForearmRight = 14;
    private const int HandRight = 15;
    private const int Pole = 16;
    private const int Lantern = 17;

    /// <summary>Where a part's pivot is and how it is turned (turn about its pivot, then moved there).</summary>
    private readonly record struct Place(M3 Turn, V3 Position)
    {
        public Matrix4x4 AsFrame(double lowered)
        {
            // System.Numerics rows: where the x, y and z axes of the part go, then where its pivot lands.
            var t = Turn;
            return new Matrix4x4(
                (float)t.M00, (float)t.M10, (float)t.M20, 0f,
                (float)t.M01, (float)t.M11, (float)t.M21, 0f,
                (float)t.M02, (float)t.M12, (float)t.M22, 0f,
                (float)Position.X, (float)(Position.Y - lowered), (float)Position.Z, 1f);
        }
    }

    private readonly record struct V3(double X, double Y, double Z)
    {
        public double Length => Math.Sqrt(Dot(this));

        public V3 Unit => this / Length;

        public double Dot(V3 other) => (X * other.X) + (Y * other.Y) + (Z * other.Z);

        public V3 Cross(V3 o) => new((Y * o.Z) - (Z * o.Y), (Z * o.X) - (X * o.Z), (X * o.Y) - (Y * o.X));

        public static V3 operator +(V3 a, V3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

        public static V3 operator -(V3 a, V3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        public static V3 operator *(V3 a, double s) => new(a.X * s, a.Y * s, a.Z * s);

        public static V3 operator /(V3 a, double s) => new(a.X / s, a.Y / s, a.Z / s);
    }

    // A turn (3 x 3, a column holds where an axis goes), angles in degrees, right-handed as in Blender.
    private readonly record struct M3(
        double M00, double M01, double M02, double M10, double M11, double M12, double M20, double M21, double M22)
    {
        public static M3 Identity { get; } = new(1, 0, 0, 0, 1, 0, 0, 0, 1);

        public M3 Transposed => new(M00, M10, M20, M01, M11, M21, M02, M12, M22);

        public static M3 X(double degrees)
        {
            var (s, c) = Math.SinCos(degrees * Math.PI / 180);
            return new(1, 0, 0, 0, c, -s, 0, s, c);
        }

        public static M3 Y(double degrees)
        {
            var (s, c) = Math.SinCos(degrees * Math.PI / 180);
            return new(c, 0, s, 0, 1, 0, -s, 0, c);
        }

        public static M3 Z(double degrees)
        {
            var (s, c) = Math.SinCos(degrees * Math.PI / 180);
            return new(c, -s, 0, s, c, 0, 0, 0, 1);
        }

        /// <summary>The turn by <paramref name="radians"/> about the unit vector <paramref name="axis"/>.</summary>
        public static M3 About(V3 axis, double radians)
        {
            var (s, c) = Math.SinCos(radians);
            var k = 1 - c;
            return new(
                c + (axis.X * axis.X * k), (axis.X * axis.Y * k) - (axis.Z * s), (axis.X * axis.Z * k) + (axis.Y * s),
                (axis.Y * axis.X * k) + (axis.Z * s), c + (axis.Y * axis.Y * k), (axis.Y * axis.Z * k) - (axis.X * s),
                (axis.Z * axis.X * k) - (axis.Y * s), (axis.Z * axis.Y * k) + (axis.X * s), c + (axis.Z * axis.Z * k));
        }

        /// <summary>The shortest turn that takes the direction of <paramref name="from"/> to that of <paramref name="to"/>.</summary>
        public static M3 Between(V3 from, V3 to)
        {
            var a = from.Unit;
            var b = to.Unit;
            var cross = a.Cross(b);
            var cosine = a.Dot(b);
            if (cross.Length < 1e-12)
            {
                return Identity;
            }

            var k = 1 / (1 + cosine);
            return new(
                1 - (k * ((cross.Y * cross.Y) + (cross.Z * cross.Z))), (k * cross.X * cross.Y) - cross.Z, (k * cross.X * cross.Z) + cross.Y,
                (k * cross.X * cross.Y) + cross.Z, 1 - (k * ((cross.X * cross.X) + (cross.Z * cross.Z))), (k * cross.Y * cross.Z) - cross.X,
                (k * cross.X * cross.Z) - cross.Y, (k * cross.Y * cross.Z) + cross.X, 1 - (k * ((cross.X * cross.X) + (cross.Y * cross.Y))));
        }

        /// <summary>The turn that takes the direction <paramref name="from"/> to <paramref name="to"/>, and with it the
        /// plane it spans with <paramref name="side"/> to that of <paramref name="toSide"/>.</summary>
        public static M3 Turning(V3 from, V3 side, V3 to, V3 toSide)
        {
            var (a, b) = (Basis(from, side), Basis(to, toSide));
            return b * a.Transposed;

            static M3 Basis(V3 along, V3 side)
            {
                var x = along.Unit;
                var y = (side - (x * x.Dot(side))).Unit;
                var z = x.Cross(y);
                return new M3(x.X, y.X, z.X, x.Y, y.Y, z.Y, x.Z, y.Z, z.Z);
            }
        }

        /// <summary>The turn <paramref name="share"/> of the shortest way from <paramref name="a"/> to <paramref name="b"/>.</summary>
        public static M3 Slerp(M3 a, M3 b, double share)
        {
            var q = Quaternion.Slerp(a.ToQuaternion(), b.ToQuaternion(), (float)share);
            var m = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(q));
            return new(m.M11, m.M21, m.M31, m.M12, m.M22, m.M32, m.M13, m.M23, m.M33);
        }

        private Quaternion ToQuaternion() => Quaternion.CreateFromRotationMatrix(new Matrix4x4(
            (float)M00, (float)M10, (float)M20, 0f,
            (float)M01, (float)M11, (float)M21, 0f,
            (float)M02, (float)M12, (float)M22, 0f,
            0f, 0f, 0f, 1f));

        public V3 Column(int index) => index switch
        {
            0 => new V3(M00, M10, M20),
            1 => new V3(M01, M11, M21),
            _ => new V3(M02, M12, M22),
        };

        /// <summary>The angle (radians) of the part of this turn that goes about the z axis, as the twist of its quaternion.</summary>
        public double TwistAboutZ()
        {
            var w = Math.Sqrt(Math.Max(0, 1 + M00 + M11 + M22)) / 2;
            var z = w > 1e-9 ? (M10 - M01) / (4 * w) : 0;
            return 2 * Math.Atan2(z, w);
        }

        public static M3 operator *(M3 a, M3 b) => new(
            (a.M00 * b.M00) + (a.M01 * b.M10) + (a.M02 * b.M20), (a.M00 * b.M01) + (a.M01 * b.M11) + (a.M02 * b.M21), (a.M00 * b.M02) + (a.M01 * b.M12) + (a.M02 * b.M22),
            (a.M10 * b.M00) + (a.M11 * b.M10) + (a.M12 * b.M20), (a.M10 * b.M01) + (a.M11 * b.M11) + (a.M12 * b.M21), (a.M10 * b.M02) + (a.M11 * b.M12) + (a.M12 * b.M22),
            (a.M20 * b.M00) + (a.M21 * b.M10) + (a.M22 * b.M20), (a.M20 * b.M01) + (a.M21 * b.M11) + (a.M22 * b.M21), (a.M20 * b.M02) + (a.M21 * b.M12) + (a.M22 * b.M22));

        public static V3 operator *(M3 m, V3 v) => new(
            (m.M00 * v.X) + (m.M01 * v.Y) + (m.M02 * v.Z),
            (m.M10 * v.X) + (m.M11 * v.Y) + (m.M12 * v.Z),
            (m.M20 * v.X) + (m.M21 * v.Y) + (m.M22 * v.Z));
    }
}
