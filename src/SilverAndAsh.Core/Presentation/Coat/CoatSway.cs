using System.Numerics;

namespace SilverAndAsh.Core.Presentation.Coat;

/// <summary>
/// The swinging coat of one hunter (issue #1135), stepped once per tick of the world (60 per second) with where the hunter
/// stands and which way it looks. Every link is pulled back to where it hangs on the body by a damped spring and slowed by
/// the air (Verlet in the world); then, in the body's frame, the links keep their lengths and cones, neighbouring lanes
/// keep their distance, and no link enters legs or body. The corners of the coat follow the links and are pushed out of
/// legs and body when they are asked for. A port of the probe's <c>simuliere</c> (<c>tools/models/mantel_lib.py</c>,
/// issue #1074) without wind: the game has none. One addition: once the hunter stands and the coat has stopped swinging
/// (no link moves more than <see cref="QuietTolerance"/> in a tick), the links glide straight back to their rest places
/// (<see cref="CoatBalance.Settle"/> of the way per tick), the corners still pushed out of legs and body. Without it links
/// caught round a thigh, held there by their lengths and neighbours, stay up to 5 cm off their rest for good. Pure
/// presentation, no rule sees it.
/// </summary>
public sealed class CoatSway
{
    /// <summary>Seconds of one tick.</summary>
    public const double TickSeconds = 1.0 / 60.0;

    // Below this the links count as at rest: the coat is drawn as it hangs still.
    private const double RestTolerance = 1e-4;

    /// <summary>Metres a link may move in a tick and still count as no longer swinging (a centimetre per second).</summary>
    internal const double QuietTolerance = 1.0 / 6000.0;

    private readonly CoatRig _rig;
    private readonly Point3d[] _now = new Point3d[CoatRig.Points];
    private readonly Point3d[] _before = new Point3d[CoatRig.Points];
    private readonly Point3d[] _goalBefore = new Point3d[CoatRig.Points];
    private readonly Point3d[] _goal = new Point3d[CoatRig.Points];
    private readonly Point3d[] _body = new Point3d[CoatRig.Points];
    private readonly Point3d[] _corners;
    private readonly CornerScratch _scratch;
    private bool _cornersValid;
    private bool _settling;
    private Vector3 _lastPosition;
    private float _lastYaw;

    /// <summary>A coat hanging at rest on a hunter at the origin, looking along +z.</summary>
    public CoatSway(CoatRig rig)
    {
        _rig = rig;
        _corners = new Point3d[rig.CornerCount];
        _scratch = new CornerScratch(rig.CornerCount, rig.Triangles.Count / 3, rig.SupportWeight.Length / 3);
        Reset(Vector3.Zero, 0f);
    }

    /// <summary>Whether every link hangs where it rests on the body (closer than a tenth of a millimetre): the coat hangs still.</summary>
    public bool AtRest { get; private set; }

    /// <summary>Hangs the coat at rest on a hunter at <paramref name="position"/> turned by <paramref name="yaw"/> (radians, 0 = +z).</summary>
    public void Reset(Vector3 position, float yaw)
    {
        var pose = new Pose(position, yaw);
        for (var p = 0; p < CoatRig.Points; p++)
        {
            _now[p] = _before[p] = _goalBefore[p] = pose.ToWorld(_rig.RestPoints[p]);
            _body[p] = _rig.RestPoints[p];
        }

        AtRest = true;
        _settling = false;
        _cornersValid = false;
        (_lastPosition, _lastYaw) = (position, yaw);
    }

    /// <summary>One tick: the hunter now stands at <paramref name="position"/>, turned by <paramref name="yaw"/>.</summary>
    public void Step(Vector3 position, float yaw)
    {
        var pose = new Pose(position, yaw);
        var still = position == _lastPosition && yaw == _lastYaw;
        (_lastPosition, _lastYaw) = (position, yaw);
        _settling = still && (_settling || Quiet());
        if (_settling)
        {
            Settle(pose);
            return;
        }

        var values = _rig.Values;
        var dt2 = TickSeconds * TickSeconds;
        for (var p = 0; p < CoatRig.Points; p++)
        {
            _goal[p] = pose.ToWorld(_rig.RestPoints[p]);
        }

        for (var p = 0; p < CoatRig.Points; p++)
        {
            if (p % CoatRig.PerLane == 0)
            {
                _body[p] = _rig.RestPoints[p];
                continue;
            }

            var moved = _now[p] - _before[p];
            var air = Point3d.Zero - (moved / TickSeconds);
            var normal = pose.Turn(_rig.LaneNormals[p / CoatRig.PerLane]);
            var facing = 0.35 + (0.65 * Math.Abs(Point3d.Dot(air / Math.Max(air.Length, 1e-9), normal)));
            var a = (-(_rig.Omega[p] * _rig.Omega[p]) * (_now[p] - _goal[p])) + (values.AirDrag * facing * air);
            var relative = moved - (_goal[p] - _goalBefore[p]);
            _body[p] = pose.ToBody(_now[p] + moved - (_rig.Damp[p] * relative) + (a * dt2));
        }

        CoatLimits.Apply(_rig, _body);
        var rest = true;
        for (var p = 0; p < CoatRig.Points; p++)
        {
            _before[p] = _now[p];
            _now[p] = pose.ToWorld(_body[p]);
            _goalBefore[p] = _goal[p];
            rest &= (_body[p] - _rig.RestPoints[p]).MaxAbs < RestTolerance;
        }

        AtRest = rest;
        _cornersValid = false;
    }

    /// <summary>
    /// The corners of the coat as they hang now, in model coordinates (left half first, as in <see cref="CoatRig.LeftCount"/>).
    /// At rest always the same: the model's corners pushed out of legs and body once (<see cref="CoatRig.Hanging"/>).
    /// </summary>
    public void Corners(Span<Vector3> into)
    {
        if (into.Length != _corners.Length)
        {
            throw new ArgumentException($"The coat has {_corners.Length} corners, the span {into.Length}.", nameof(into));
        }

        if (!_cornersValid)
        {
            Deform();
            _cornersValid = true;
        }

        for (var c = 0; c < _corners.Length; c++)
        {
            into[c] = _corners[c].ToVector3();
        }
    }

    /// <summary>Where link point <paramref name="point"/> (lane * 5 + level) hangs now, in the hunter's frame.</summary>
    internal Point3d Link(int point) => _body[point];

    // No link moved more than the quiet tolerance in the last tick: the coat has stopped swinging.
    private bool Quiet()
    {
        for (var p = 0; p < CoatRig.Points; p++)
        {
            if ((_now[p] - _before[p]).MaxAbs > QuietTolerance)
            {
                return false;
            }
        }

        return true;
    }

    // The hunter stands and the coat no longer swings: every link glides a share of the way back to its rest place and
    // stops there once it is closer than the rest tolerance. Nothing keeps moving afterwards. The glide passes no deeper
    // into a thigh than the limits already leave a link while swinging (4.7 mm against 4.2 mm, measured for #1135), and
    // the corners are pushed out of the body as always: the links need no body test here.
    private void Settle(Pose pose)
    {
        if (AtRest)
        {
            return;
        }

        var share = _rig.Values.Settle;
        var rest = true;
        for (var p = 0; p < CoatRig.Points; p++)
        {
            var home = _rig.RestPoints[p];
            var at = p % CoatRig.PerLane == 0 ? home : _body[p] + ((home - _body[p]) * share);
            if ((at - home).MaxAbs < RestTolerance)
            {
                at = home;
            }
            else
            {
                rest = false;
            }

            _body[p] = at;
            _now[p] = _before[p] = _goal[p] = _goalBefore[p] = pose.ToWorld(at);
        }

        AtRest = rest;
        _cornersValid = false;
    }

    private void Deform()
    {
        var rig = _rig;
        if (AtRest)
        {
            Array.Copy(rig.Hanging, _corners, _corners.Length);
            return;
        }

        for (var c = 0; c < _corners.Length; c++)
        {
            var shift = Point3d.Zero;
            for (var i = rig.WeightStart[c]; i < rig.WeightStart[c + 1]; i++)
            {
                var p = rig.WeightPoint[i];
                shift += (_body[p] - rig.RestPoints[p]) * rig.WeightValue[i];
            }

            _corners[c] = rig.Corners[c] + (shift * rig.Free[c]);
        }

        CoatLimits.PushCornersOut(rig, _corners, _scratch);
    }

    // Where the hunter stands and how it is turned: body frame to world and back (front +z turns to (sin yaw, 0, cos yaw)).
    private readonly struct Pose(Vector3 position, float yaw)
    {
        private readonly double _cos = Math.Cos(yaw);
        private readonly double _sin = Math.Sin(yaw);
        private readonly Point3d _at = Point3d.From(position);

        public Point3d Turn(Point3d p) => new((_cos * p.X) + (_sin * p.Z), p.Y, (-_sin * p.X) + (_cos * p.Z));

        public Point3d ToWorld(Point3d p) => Turn(p) + _at;

        public Point3d ToBody(Point3d w)
        {
            var d = w - _at;
            return new Point3d((_cos * d.X) - (_sin * d.Z), d.Y, (_sin * d.X) + (_cos * d.Z));
        }
    }
}
