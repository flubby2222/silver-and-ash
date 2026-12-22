using System.Numerics;

namespace SilverAndAsh.Core.Presentation.Coat;

/// <summary>
/// The swinging coat of one hunter (issue #1135), stepped once per tick of the world (60 per second) with where the hunter
/// stands and which way it looks. Every link is pulled back to where it hangs on the body by a damped spring and slowed by
/// the air (Verlet in the world); then, in the body's frame, the links keep their lengths and cones, neighbouring lanes
/// keep their distance, and - while the hunter moves - no link enters legs or body. While it stands still the links leave
/// the body test out (unlike the probe): a link pushed round a thigh would otherwise stay caught between thigh and arm,
/// up to 5 cm off its rest, because its rest lies in a pocket narrower than its margins. The corners of the coat follow
/// the links and are pushed out of legs and body (always) when they are asked for. A port of the probe's <c>simuliere</c> (<c>tools/models/mantel_lib.py</c>,
/// issue #1074) without wind: the game has none. Pure presentation, no rule sees it.
/// </summary>
public sealed class CoatSway
{
    /// <summary>Seconds of one tick.</summary>
    public const double TickSeconds = 1.0 / 60.0;

    // Below this the links count as at rest: the coat is drawn as it hangs still.
    private const double RestTolerance = 1e-4;

    private readonly CoatRig _rig;
    private readonly Point3d[] _now = new Point3d[CoatRig.Points];
    private readonly Point3d[] _before = new Point3d[CoatRig.Points];
    private readonly Point3d[] _goalBefore = new Point3d[CoatRig.Points];
    private readonly Point3d[] _goal = new Point3d[CoatRig.Points];
    private readonly Point3d[] _body = new Point3d[CoatRig.Points];
    private readonly Point3d[] _corners;
    private readonly CornerScratch _scratch;
    private bool _cornersValid;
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
        _cornersValid = false;
        (_lastPosition, _lastYaw) = (position, yaw);
    }

    /// <summary>One tick: the hunter now stands at <paramref name="position"/>, turned by <paramref name="yaw"/>.</summary>
    public void Step(Vector3 position, float yaw)
    {
        var pose = new Pose(position, yaw);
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

        var still = position == _lastPosition && yaw == _lastYaw;
        (_lastPosition, _lastYaw) = (position, yaw);
        CoatLimits.Apply(_rig, _body, body: !still);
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
