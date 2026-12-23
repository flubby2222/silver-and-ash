using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The fall of a dead ghoul (probe of issue #1264). The plan says how high the chest and the hips still are above the floor,
/// how the trunk turns and which hand or foot lets go when. Everything else follows from the body: the trunk lies on its own
/// corners, a hand or foot on the floor stays where it is, and elbows and knees sink between them, bending only the way a hinge
/// can. A hand or foot that could not stay without tearing a joint lets go in time and comes down where it can lie.
/// It starts from any pose; the whole fall is worked out once at the start. No randomness, no static state.
/// Lengths are those of the model, before the size scale.
/// </summary>
public sealed class GhoulDeathFall
{
    /// <summary>After so many ticks nothing moves any more.</summary>
    public const int RestTicks = 84;

    // What the pose at death brings along (a gap at the hip, a foot slightly in the floor) closes over so many ticks.
    private const float CloseTicks = 14f;

    // Nothing starts at full speed: over so many ticks the fall gets going, whatever its keys say.
    private const float StartTicks = 4f;

    /// <summary>What a crawling ghoul still has of its speed dies away over so many ticks.</summary>
    public const float GlideTicks = 8f;

    // Corners of a forearm or shin farther from the elbow or knee than this (squared) belong to the hand or foot.
    private const float Far = 0.06f;

    // How fast the floor may push the head up, in degrees a tick.
    private const float HeadGives = 5f;

    // The search for the way of an elbow or knee: how many directions around the line from shoulder to hand.
    private const int Finalists = 10;
    private const int Coarse = 24;
    private const int Fine = 120;

    // How fast a limb may swing around that line, in degrees a tick, and how much faster it may get from tick to tick at the start.
    private const float SwingMost = 12f;
    private const float SwingGains = 1.2f;

    // Upper and lower part of the limbs in the order of GhoulDeathPlan.Limbs.
    private static readonly (int Upper, int Lower)[] Limbs = [(3, 4), (5, 6), (7, 8), (9, 10)];

    // How far elbow and knee bend: the lift of the lower part, stretched and folded.
    private static readonly (float Stretched, float Folded) Elbow = (-29f, 112f);
    private static readonly (float Stretched, float Folded) Knee = (108f, -28f);

    private readonly GhoulDeathPlan _plan;
    private readonly Vector3[] _pivots;
    private readonly Vector3[][] _points;
    private readonly float _pace;
    private readonly float _speed;
    private readonly float _ownWay;
    private readonly Vector3 _along;
    private readonly int[][] _corners;
    private readonly int[][] _tips;
    private readonly Vector3[] _front;
    private readonly Vector3[] _rear;
    private readonly (Vector3 Place, float Radius)[] _shoulder;
    private readonly (Vector3 Place, float Radius)[] _hip;
    private readonly float _length;
    private readonly Matrix4x4[,] _frames = new Matrix4x4[RestTicks + 1, 11];
    private readonly Quaternion[] _turns = new Quaternion[11];
    private readonly Vector3[] _places = new Vector3[11];
    private readonly Limb[] _limbs = new Limb[4];
    private readonly List<int> _done = [];
    private readonly Vector3 _skull;
    private readonly Vector3 _chin;

    private readonly Vector3 _startPlace;
    private readonly float _startYaw;
    private readonly float _startRoll;
    private readonly float _startFront;
    private readonly float _startRear;
    private readonly Vector3 _startHead;
    private readonly Vector3 _startJaw;
    private readonly (Quaternion Turn, Vector3 Place)[] _course;
    private readonly (float Side, float Under, float Over)[] _girth = new (float, float, float)[8];
    private readonly (float From, float To) _reach;
    private readonly Vector3 _belly;
    private float _rise;
    private float _height;

    /// <param name="plan">The course of the fall.</param>
    /// <param name="strong">Whether this is the body of the stronger ghoul.</param>
    /// <param name="start">The frames of the parts as last shown, in the figure's space (before size, facing and place).</param>
    /// <param name="scale">The size of the figure: a larger body falls slower.</param>
    /// <param name="speed">How far the body moved ahead in the last tick before death: it does not stop dead but glides out.</param>
    public GhoulDeathFall(GhoulDeathPlan plan, bool strong, ReadOnlySpan<Matrix4x4> start, float scale, float speed = 0f)
    {
        ArgumentNullException.ThrowIfNull(plan);
        _plan = plan;
        _pivots = strong ? GhoulDeathBody.StrongPivots : GhoulDeathBody.OrdinaryPivots;
        _points = strong ? GhoulDeathBody.StrongPoints : GhoulDeathBody.OrdinaryPoints;
        _pace = 1f / MathF.Sqrt(scale);
        _speed = speed;
        // The way ahead that the plan has anyway takes the glide in, but at least half of the plan's own way stays.
        var planned = plan.Ahead.At(RestTicks, 0f);
        _ownWay = Math.Clamp((planned - Glide(RestTicks)) / planned, 0.5f, 1f);
        for (var i = 0; i < _turns.Length; i++)
        {
            _turns[i] = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(start[i]));
            _places[i] = start[i].Translation;
        }

        // The trunk: its long axis from the hips to the shoulders, and which corners carry it in front and behind.
        _along = Vector3.Normalize((_pivots[1] - _pivots[0]) with { X = 0f });
        var middle = _points[0].Average(p => Vector3.Dot(p, _along));
        // The root of the neck belongs to the chest: it lands with it, whatever the head does.
        _front = [.. _points[0].Where(p => Vector3.Dot(p, _along) > middle), .. _points[1].Where(p => p.LengthSquared() < 0.008f).Select(p => p + _pivots[1] - _pivots[0])];
        _rear = [.. _points[0].Where(p => Vector3.Dot(p, _along) <= middle)];
        _corners = [.. Limbs.Select(l => Enumerable.Range(0, _points[l.Lower].Length).Where(k => _points[l.Lower][k].LengthSquared() >= Far).OrderByDescending(k => _points[l.Lower][k].LengthSquared()).ToArray())];
        _tips = [.. Limbs.Select((l, i) => _corners[i].Take(_points[l.Lower].Length / 3).ToArray())];
        _shoulder = [.. new[] { 3, 5 }.Select(i => Ball(i))];
        _hip = [.. new[] { 7, 9 }.Select(i => Ball(i))];
        _length = _front.Average(p => Vector3.Dot(p, _along)) - _rear.Average(p => Vector3.Dot(p, _along));
        _belly = Vector3.Cross(Vector3.UnitX, _along);
        _belly = _belly.Y > 0f ? -_belly : _belly;
        _reach = (_points[0].Min(p => Vector3.Dot(p, _along)), _points[0].Max(p => Vector3.Dot(p, _along)));
        Measure();
        var axis = Vector3.Transform(_along, _turns[0]);
        _rise = MathF.Asin(Math.Clamp(axis.Y, -1f, 1f));
        _startYaw = Degrees(MathF.Atan2(axis.X, axis.Z));
        var rest = Quaternion.Conjugate(TrunkTurn(_startYaw, _rise, 0f)) * _turns[0];
        _startRoll = Degrees(2f * MathF.Atan2(Vector3.Dot(new(rest.X, rest.Y, rest.Z), _along), rest.W));
        _startRoll = MathF.IEEERemainder(_startRoll, 360f);
        _startPlace = _places[0];
        _height = _startPlace.Y;
        _startFront = Lowest(_front, _shoulder, _turns[0]) + _height;
        _startRear = Lowest(_rear, _hip, _turns[0]) + _height;
        _startHead = AnglesOf(Quaternion.Conjugate(_turns[0]) * _turns[1]);
        _startJaw = AnglesOf(Quaternion.Conjugate(_turns[1]) * _turns[2]);
        _skull = (_points[1].Aggregate(Vector3.Min) + _points[1].Aggregate(Vector3.Max)) / 2f;
        _chin = (_points[2].Aggregate(Vector3.Min) + _points[2].Aggregate(Vector3.Max)) / 2f;
        for (var i = 0; i < 4; i++)
        {
            _limbs[i] = NewLimb(i);
        }

        // Trunk and head do not ask the limbs: their whole course is known first, so a hand that cannot stay is seen in time.
        _course = new (Quaternion Turn, Vector3 Place)[RestTicks + 1];
        _course[0] = (_turns[0], _places[0]);
        for (var i = 0; i <= RestTicks; i++)
        {
            if (i > 0)
            {
                Trunk(Time(i), Glide(i));
                _course[i] = (_turns[0], _places[0]);
            }
        }

        // The floor lifts the head: it starts to give before it touches, so it never snaps up.
        var lifts = Enumerable.Range(0, RestTicks + 1).Select(i => i == 0 ? _startHead.X : HeadLift(i)).ToArray();
        for (var i = 0; i <= RestTicks; i++)
        {
            if (i > 0)
            {
                var gives = Enumerable.Range(1, RestTicks).Max(k => lifts[k] - (HeadGives * Math.Abs(k - i)));
                Head(i, float.Lerp(lifts[i], gives, Smooth(i / 12f)));
            }

            for (var part = 0; part < _turns.Length; part++)
            {
                Keep(i, part, _turns[part], _places[part]);
            }
        }

        // Limbs the plan leads first, the others keep out of their way.
        foreach (var i in Enumerable.Range(0, 4).OrderBy(i => plan.Limbs[i].LetsGo ? 0 : 1))
        {
            Lead(i);
            _done.Add(i);
        }
    }

    /// <summary>How many ticks the fall has run.</summary>
    public int Ticks { get; private set; }

    /// <summary>The frames of all parts in the figure's space, in the order of <see cref="GhoulPose.Parts"/>.</summary>
    public void Frames(Span<Matrix4x4> frames)
    {
        for (var i = 0; i < _turns.Length; i++)
        {
            frames[i] = _frames[Ticks, i];
        }
    }

    /// <summary>One tick further.</summary>
    public void Step() => Ticks = Math.Min(RestTicks, Ticks + 1);

    /// <summary>Lift, yaw and roll in degrees of a turn relative to the parent, as <see cref="GhoulPose"/> puts them together.</summary>
    public static Vector3 AnglesOf(Quaternion turn)
    {
        var m = Matrix4x4.CreateFromQuaternion(turn);
        return new(
            Degrees(MathF.Atan2(m.M32, m.M33)),
            Degrees(MathF.Asin(Math.Clamp(m.M31, -1f, 1f))),
            Degrees(MathF.Atan2(-m.M21, m.M11)));
    }

    // The time of the plan in a tick: a larger body falls slower, and every fall starts from standstill.
    private float Time(int tick)
    {
        var time = tick * _pace;
        return time < StartTicks ? time * time / (2f * StartTicks) : time - (StartTicks / 2f);
    }

    // How far the body has glided on after so many ticks: at first as fast as it crawled, then ever slower.
    private float Glide(int tick)
    {
        var left = 1f - Math.Clamp(tick / GlideTicks, 0f, 1f);
        return _speed * GlideTicks / 3f * (1f - (left * left * left));
    }

    // The trunk hangs over the floor with its chest and its hips as high as the plan says, measured at its lowest corners.
    private void Trunk(float tick, float glide)
    {
        var yaw = _plan.Yaw.At(tick, _startYaw);
        var roll = _plan.Roll.At(tick, _startRoll);
        var front = _plan.Chest.At(tick, 1f) * _startFront;
        var rear = _plan.Hips.At(tick, 1f) * _startRear;
        for (var round = 0; round < 12; round++)
        {
            var turn = TrunkTurn(yaw, _rise, roll);
            var offFront = front - (Lowest(_front, _shoulder, turn) + _height);
            var offRear = rear - (Lowest(_rear, _hip, turn) + _height);
            _height += offRear + ((offFront - offRear) * 0.1f);
            _rise += MathF.Atan((offFront - offRear) / _length) * 0.8f;
        }

        _turns[0] = TrunkTurn(yaw, _rise, roll);
        _height += MathF.Max(0f, -(MathF.Min(Lowest(_front, _shoulder, _turns[0]), Lowest(_rear, _hip, _turns[0])) + _height));
        _places[0] = new(_startPlace.X + _plan.Side.At(tick, 0f), _height, _startPlace.Z + (_ownWay * _plan.Ahead.At(tick, 0f)) + glide);
    }

    // The neck gives way later than the trunk; the floor stops the head, and the jaw. How far it is lifted in that tick at least.
    private float HeadLift(int tick)
    {
        (_turns[0], _places[0]) = _course[tick];
        var aim = HeadAim(Time(tick));
        var place = Anchor(1, 0);
        var jaw = _pivots[2] - _pivots[1];
        var (best, most) = (aim.X, float.MinValue);
        for (var lift = aim.X; lift < MathF.Max(aim.X, 59.5f) && most < 0f; lift += 0.5f)
        {
            var turn = Quaternion.Normalize(_turns[0] * TurnOf(aim with { X = lift }));
            var low = MathF.Min(Lowest(_points[1], turn), Lowest(_points[2], turn) + Vector3.Transform(jaw, turn).Y) + place.Y;
            (best, most) = low > most + 0.0002f ? (lift, low) : (best, most);
        }

        return best;
    }

    private Vector3 HeadAim(float time) => new(_plan.HeadLift.At(time, _startHead.X), _plan.HeadYaw.At(time, _startHead.Y), _plan.HeadRoll.At(time, _startHead.Z));

    private void Head(int tick, float lift)
    {
        (_turns[0], _places[0]) = _course[tick];
        var time = Time(tick);
        _places[1] = Anchor(1, 0);
        _turns[1] = Quaternion.Normalize(_turns[0] * TurnOf(HeadAim(time) with { X = lift }));
        _places[2] = Anchor(2, 1);
        var open = _plan.Jaw.At(time, _startJaw.X);
        for (var step = 0; step < 80; step++)
        {
            _turns[2] = Quaternion.Normalize(_turns[1] * TurnOf(new(open, 0f, 0f)));
            if (Lowest(_points[2], _turns[2]) + _places[2].Y >= 0f || open >= 0f)
            {
                break;
            }

            open = MathF.Min(0f, open + 0.5f);
        }
    }

    private void Keep(int tick, int part, Quaternion turn, Vector3 place)
    {
        _frames[tick, part] = Matrix4x4.CreateFromQuaternion(turn);
        _frames[tick, part].Translation = place;
    }

    // The limb at death: where its lowest corner is, and what its joints have that a plain hinge has not (that fades out).
    private Limb NewLimb(int index)
    {
        var (upper, lower) = Limbs[index];
        var (turn, place) = (_turns[lower], _places[lower]);
        var corner = _corners[index].MinBy(k => Vector3.Transform(_points[lower][k], turn).Y);
        var hinge = Quaternion.Normalize(Quaternion.Conjugate(_turns[upper]) * turn);
        var angles = AnglesOf(hinge);
        return new()
        {
            Corner = corner,
            Spot = place + Vector3.Transform(_points[lower][corner], turn),
            Gap = Vector3.Transform(_places[upper] - Anchor(upper, 0), Quaternion.Conjugate(_turns[0])),
            Lift = angles.X,
            Extra = Quaternion.Normalize(Quaternion.Conjugate(TurnOf(new(angles.X, 0f, 0f))) * hinge),
            Slip = Vector3.Transform(place - _places[upper], Quaternion.Conjugate(_turns[upper])) - (_pivots[lower] - _pivots[upper]),
            Turn = _turns[upper],
            Sunk = MathF.Max(0f, -MathF.Min(
                _points[upper].Min(p => Vector3.Transform(p, _turns[upper]).Y) + _places[upper].Y,
                _points[lower].Where(p => p.LengthSquared() < Far).Min(p => Vector3.Transform(p, turn).Y) + place.Y)),
        };
    }

    // The course of one hand or foot and of its elbow or knee: tries when to let go and where to come down, and keeps the best.
    private void Lead(int index)
    {
        var (limb, plan) = (_limbs[index], _plan.Limbs[index]);
        var ways = new List<Way>();
        var aloft = limb.Spot.Y > 0.03f;
        if (aloft || plan.LetsGo)
        {
            // From the air it may also come down much sooner: a long flight over a trunk that tips away crosses the chest.
            foreach (var (early, later) in aloft ? new[] { (0f, 0f), (0f, 4f), (0f, 10f), (0f, -4f), (0f, -8f), (0f, -13f), (0f, -18f) } : new[] { (0f, 0f), (0f, 4f), (-4f, 0f), (-4f, 4f), (-8f, 6f), (-12f, 10f), (4f, 0f), (4f, 5f), (7f, -3f) })
            {
                var leaves = aloft ? 0f : MathF.Max(0.5f, plan.From - early);
                var lands = MathF.Max(leaves + 10f, plan.To + later);
                foreach (var higher in aloft ? new[] { 0f } : [0f, 0.05f, 0.1f])
                {
                    foreach (var shorter in aloft ? new[] { 0f } : [0f, 0.35f])
                    {
                        ways.AddRange(Spots(index, Vector3.Lerp(plan.Spot, limb.Spot, shorter), lands).Select(g => new Way(leaves, lands, MathF.Max(plan.Arch, 0.02f) + higher, g.Spot, g.Corner, g.Cost + (30f * MathF.Abs(early)) + (1500f * higher) + (600f * shorter))));
                    }
                }
            }
        }

        if (!aloft && (index >= 2 || !plan.LetsGo))
        {
            ways.Add(new(float.MaxValue, float.MaxValue, 0f, limb.Spot with { Y = 0f }, limb.Corner, plan.LetsGo ? 300f : 0f));
            foreach (var leaves in new[] { 1f, 4f, 7f, 10f, 13f, 16f, 20f, 25f })
            {
                foreach (var takes in new[] { 8f, 12f, 16f })
                {
                    ways.AddRange(Spots(index, Vector3.Lerp(limb.Spot, plan.Spot, 0.5f), leaves + takes).Select(g => new Way(leaves, leaves + takes, 0.035f, g.Spot, g.Corner, g.Cost + 300f)));
                }
            }
        }

        // The search is coarse; the best few ways are worked out to the end and judged by what one would see.
        var least = float.MaxValue;
        var (upper, lower) = Limbs[index];
        var kept = new (Matrix4x4 Upper, Matrix4x4 Lower)[RestTicks + 1];
        foreach (var way in ways.OrderBy(w => w.Cost + Swing(index, w, 4, Coarse).Cost).Take(Finalists))
        {
            var angles = Swing(index, way, 2, Fine).Angles;
            Smoothen(index, way, angles);
            Settle(index, way, angles);
            var cost = way.Cost + Seen(index, way, angles);
            if (cost < least)
            {
                least = cost;
                for (var t = 1; t <= RestTicks; t++)
                {
                    kept[t] = (_frames[t, upper], _frames[t, lower]);
                }
            }
        }

        for (var t = 1; t <= RestTicks; t++)
        {
            (_frames[t, upper], _frames[t, lower]) = kept[t];
        }
    }

    // What a finished course costs: its poses, a hand or foot that slides on the floor, and a part that suddenly gets faster.
    private float Seen(int index, Way way, float[] angles)
    {
        var arms = Course(index, way, 1);
        var (upper, lower) = Limbs[index];
        var total = 0f;
        var (before, step) = (Ends(0), 0f);
        for (var t = 1; t <= RestTicks; t++)
        {
            var now = Ends(t);
            var (slide, far) = (float.MaxValue, 0f);
            for (var i = 0; i < now.Length; i++)
            {
                var way_ = Vector3.Distance(now[i], before[i]) * 1000f;
                far = MathF.Max(far, way_);
                if (i >= _points[upper].Length && now[i].Y < 0.002f && before[i].Y < 0.002f)
                {
                    slide = MathF.Min(slide, way_);
                }
            }

            slide = slide == float.MaxValue ? 0f : MathF.Max(0f, slide - 1f);
            var jerk = MathF.Max(0f, far - step - 25f);
            total += Cost(index, t, arms[t], angles[t], Path(index, way, t).Floor) + MathF.Min(slide * slide * 20f, slide * 300f) + (jerk * jerk * 8f);
            (before, step) = (now, far);
        }

        return total;

        Vector3[] Ends(int t) => [.. _points[upper].Select(p => Vector3.Transform(p, _frames[t, upper])), .. _points[lower].Select(p => Vector3.Transform(p, _frames[t, lower]))];
    }

    // The best few places to come down at near the wished one, one for each corner of the hand or foot.
    private List<(Vector3 Spot, int Corner, float Cost)> Spots(int index, Vector3 wish, float lands)
    {
        var landing = Math.Min(RestTicks, (int)MathF.Ceiling((lands + (StartTicks / 2f)) / _pace));
        var spots = Enumerable.Range(0, 81).Select(i => new Vector3(((i % 9) - 4) * 0.07f, 0f, ((i / 9) - 4) * 0.07f)).OrderBy(p => p.LengthSquared()).ToArray();
        var found = new List<(Vector3 Spot, int Corner, float Cost)>();
        foreach (var corner in _corners[index])
        {
            var (least, at) = (float.MaxValue, Vector3.Zero);
            foreach (var off in spots)
            {
                var far = off.LengthSquared() * 8000f;
                if (far >= least)
                {
                    break;
                }

                var spot = (wish with { Y = 0f }) + off;
                var cost = far + Strain(index, RestTicks, spot, corner);
                if (cost < least && (cost += 0.5f * Strain(index, landing, spot, corner)) < least)
                {
                    (least, at) = (cost, spot);
                }
            }

            found.Add((at, corner, least));
        }

        return [.. found.OrderBy(f => f.Cost).Take(3)];
    }

    // What it costs at best to have the hand or foot lie at that spot in that tick.
    private float Strain(int index, int tick, Vector3 spot, int corner)
    {
        var arm = Bones(index, tick, spot, _points[Limbs[index].Lower][corner], Vector3.UnitY);
        var least = float.MaxValue;
        for (var i = 0; i < Coarse; i++)
        {
            least = MathF.Min(least, Cost(index, tick, arm, i * MathF.Tau / Coarse, 0f));
        }

        return least;
    }

    // Where the hand or foot is in a tick: on the floor, or on its way through the air. Its leading point wanders from the corner
    // it stood on to the one it comes down on.
    private (Vector3 Spot, Vector3 End, float Floor, float? Bend) Path(int index, Way way, int tick)
    {
        var limb = _limbs[index];
        var points = _points[Limbs[index].Lower];
        var time = Time(tick);
        var close = 1f - Smooth(time / CloseTicks);
        if (time <= way.Leaves)
        {
            return (limb.Spot with { Y = limb.Spot.Y * close }, points[limb.Corner], MathF.Min(0f, limb.Spot.Y * close), null);
        }

        if (time >= way.Lands)
        {
            return (way.Goal, points[way.Corner], 0f, null);
        }

        var u = (time - way.Leaves) / (way.Lands - way.Leaves);
        var from = limb.Spot.Y * (way.Leaves > 0f ? close : 1f);
        var height = (from * (1f - Smooth(4f * u))) + (way.Arch * 4f * u * (1f - u));
        // Off the floor first, then away: otherwise it would scrape along.
        var on = way.Leaves > 0f ? Smooth((u - 0.15f) / 0.85f) : Smooth(u);
        var spot = Vector3.Lerp(limb.Spot, way.Goal, on) with { Y = height };
        var end = Vector3.Lerp(points[limb.Corner], points[way.Corner], on);
        if (way.Leaves == 0f)
        {
            // From the air it swings down around the shoulder instead of taking the straight way, which would tear the arm.
            var anchor = Joint(index, tick);
            var (then, last) = (limb.Spot - Joint(index, 0), way.Goal - anchor);
            var turn = Quaternion.Slerp(Quaternion.Identity, Between(Vector3.Normalize(then), Vector3.Normalize(last)), Smooth(u));
            var bend = float.Lerp(limb.Lift, Bend(index, tick, end, last.Length()), Smooth(u));
            spot = anchor + (Vector3.Transform(Vector3.Normalize(then), turn) * Reach(index, tick, end, bend).Length());

            // Clear of the floor until it comes down.
            var clear = 0.03f * MathF.Min(1f, 4f * (1f - u));
            clear = float.Lerp(MathF.Min(limb.Spot.Y, clear), clear, Smooth(3f * u));
            return spot.Y < clear ? (spot with { Y = clear }, end, clear, null) : (spot, end, clear, bend);
        }

        return (spot, end, MathF.Min(0.02f, MathF.Min(height, way.Arch * 4f * u * (1f - u))), null);
    }

    // The limb in every `stride`th tick, fixed but for the turn around the line from shoulder to hand. That line's own turning is
    // followed from the pose at death, so a turn of 0 always means "as at death".
    private Arm[] Course(int index, Way way, int stride)
    {
        var arms = new Arm[(RestTicks / stride) + 1];
        var limb = _limbs[index];
        var side = Vector3.Zero;
        var before = Vector3.Zero;
        for (var i = 0; i < arms.Length; i++)
        {
            var (spot, end, _, bend) = Path(index, way, i * stride);
            arms[i] = Bones(index, i * stride, spot, end, side, i == 0 ? limb.Lift : bend);
            var n = arms[i].Way;
            side = i == 0
                ? Vector3.Transform(Upright(arms[i].Reach, Vector3.UnitX), limb.Turn)
                : Vector3.Transform(side, Between(before, n));
            side = Upright(n, side);
            before = n;
            arms[i] = arms[i] with { Straight = Frame(arms[i].Reach, n, side) };
        }

        return arms;
    }

    // The cheapest way of the elbow or knee from the pose at death to rest: all ways are compared, not only the next step.
    private (float Cost, float[] Angles) Swing(int index, Way way, int stride, int directions)
    {
        var arms = Course(index, way, stride);
        var step = 360f / directions;
        var cost = new float[directions];
        Array.Fill(cost, 1e9f);
        cost[0] = 0f;
        var from = new int[arms.Length, directions];
        for (var i = 1; i < arms.Length; i++)
        {
            var next = new float[directions];
            var floor = Path(index, way, i * stride).Floor;
            var reach = Math.Max(1, (int)(SwingLimit(i * stride) * stride / step));
            for (var d = 0; d < directions; d++)
            {
                var least = float.MaxValue;
                for (var k = -reach; k <= reach; k++)
                {
                    var c = cost[(d + k + directions) % directions] + (k * k * step * step * 0.6f / stride);
                    if (c < least)
                    {
                        (least, from[i, d]) = (c, k);
                    }
                }

                next[d] = least + (stride * Cost(index, i * stride, arms[i], Radians(d * step), floor));
            }

            cost = next;
        }

        var at = Array.IndexOf(cost, cost.Min());
        var total = cost[at];
        var turns = new float[arms.Length];
        var angle = 0f;
        for (var i = arms.Length - 1; i > 0; i--)
        {
            turns[i] = -from[i, at] * step;
            at = (at + from[i, at] + directions) % directions;
        }

        var angles = new float[RestTicks + 1];
        for (var t = 1; t <= RestTicks; t++)
        {
            angle += turns[Math.Min(arms.Length - 1, ((t - 1) / stride) + 1)] / stride;
            angles[t] = Radians(angle);
        }

        return (total, angles);
    }

    private static float SwingLimit(int tick) => MathF.Min(SwingMost, SwingGains * tick);

    // The steps of the search become one smooth swing: each tick moves to where it costs least between its neighbours.
    private void Smoothen(int index, Way way, float[] angles)
    {
        var arms = Course(index, way, 1);
        for (var round = 0; round < 100; round++)
        {
            var width = Radians(round < 30 ? 2f : round < 60 ? 0.7f : 0.2f);
            for (var t = 1; t <= RestTicks; t++)
            {
                var floor = Path(index, way, t).Floor;
                var now = Total(angles[t]);
                foreach (var angle in new[] { angles[t] - width, angles[t] + width })
                {
                    if (MathF.Abs(angle - angles[t - 1]) > Radians(SwingLimit(t)))
                    {
                        continue;
                    }

                    var cost = Total(angle);
                    if (cost < now)
                    {
                        (now, angles[t]) = (cost, angle);
                    }
                }

                float Total(float angle) => Cost(index, t, arms[t], angle, floor) + (6f * (Bend(t, angle) + Bend(t - 1, angle) + Bend(t + 1, angle)));

                // How sharply the swing changes its speed around tick `at` if tick t had that angle.
                float Bend(int at, float angle)
                {
                    float Of(int k) => k == t ? angle : angles[Math.Clamp(k, 0, RestTicks)];
                    var bend = Degrees(Of(at - 1) - (2f * Of(at)) + Of(at + 1));
                    return at < 0 || at > RestTicks ? 0f : bend * bend;
                }
            }
        }
    }

    // Puts the limb into the frames. No corner of the hand or foot is ever below the floor. A hand that rolls from one corner onto
    // another turns around the one it then stands on: whatever would slide moves the hand back, until it is through the air.
    private void Settle(int index, Way way, float[] angles)
    {
        var (upper, lower) = Limbs[index];
        var arms = Course(index, way, 1);
        var rolled = Vector3.Zero;
        for (var t = 1; t <= RestTicks; t++)
        {
            var path = Path(index, way, t);
            var time = Time(t);
            var flies = time > way.Leaves && time < way.Lands;
            rolled = time >= way.Lands && Time(t - 1) < way.Lands ? Vector3.Zero : rolled;
            var before = flies ? rolled * (1f - Smooth((time - way.Leaves) / (way.Lands - way.Leaves))) : rolled;

            var side = Vector3.Transform(Upright(arms[t].Reach, Vector3.UnitX), arms[t].Straight);
            Place(before);
            for (var round = 0; round < 3; round++)
            {
                var slide = Slide(t);
                if (slide.LengthSquared() < 1e-8f)
                {
                    break;
                }

                before -= slide;
                Place(before);
            }

            rolled = flies ? rolled : before;

            void Place(Vector3 off)
            {
                var spot = path.Spot + off;
                var arm = off == Vector3.Zero ? arms[t] : Bones(index, t, spot, path.End, side, path.Bend);
                for (var round = 0; ; round++)
                {
                    var turn = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(arm.Way, angles[t]) * arm.Straight);
                    var hand = Quaternion.Normalize(turn * arm.Hinge);
                    var elbow = arm.Anchor + Vector3.Transform(arm.Bone, turn);
                    Keep(t, upper, turn, arm.Anchor);
                    Keep(t, lower, hand, elbow);
                    var low = _corners[index].Min(k => Vector3.Transform(_points[lower][k], hand).Y) + elbow.Y - path.Floor;
                    if (round == 5 || low > -0.0003f)
                    {
                        break;
                    }

                    spot.Y -= low;
                    arm = Bones(index, t, spot, path.End, side);
                }
            }
        }

        // How far the hand or foot slides over the floor from the last tick to this one: the way of the corner that moves least.
        Vector3 Slide(int t)
        {
            var (least, most) = (Vector3.Zero, float.MaxValue);
            foreach (var k in _corners[index])
            {
                var (then, now) = (Vector3.Transform(_points[lower][k], _frames[t - 1, lower]), Vector3.Transform(_points[lower][k], _frames[t, lower]));
                var way_ = (now - then) with { Y = 0f };
                if (then.Y < 0.002f && now.Y < 0.002f && way_.LengthSquared() < most)
                {
                    (least, most) = (way_, way_.LengthSquared());
                }
            }

            return least;
        }
    }

    // Shoulder or hip; a gap it has at death closes.
    private Vector3 Joint(int index, int tick)
    {
        var (turn, place) = _course[tick];
        return place + Vector3.Transform(_pivots[Limbs[index].Upper] - _pivots[0] + (_limbs[index].Gap * (1f - Smooth(Time(tick) / CloseTicks))), turn);
    }

    // How far elbow or knee is bent when the hand or foot is that far from shoulder or hip.
    private float Bend(int index, int tick, Vector3 end, float length)
    {
        var lift = _limbs[index].Lift;
        var (stretched, folded) = index < 2 ? Elbow : Knee;
        stretched = index < 2 ? MathF.Min(stretched, lift) : MathF.Max(stretched, lift);
        folded = index < 2 ? MathF.Max(folded, lift) : MathF.Min(folded, lift);
        for (var i = 0; i < 18; i++)
        {
            var middle = (stretched + folded) / 2f;
            (stretched, folded) = Reach(index, tick, end, middle).Length() > length ? (middle, folded) : (stretched, middle);
        }

        return (stretched + folded) / 2f;
    }

    private Vector3 Reach(int index, int tick, Vector3 end, float bend)
    {
        var (upper, lower) = Limbs[index];
        return _pivots[lower] - _pivots[upper] + (_limbs[index].Slip * (1f - Smooth(Time(tick) / CloseTicks))) + Vector3.Transform(end, Hinge(index, tick, bend));
    }

    private Quaternion Hinge(int index, int tick, float bend) =>
        Quaternion.Normalize(TurnOf(new(bend, 0f, 0f)) * Quaternion.Slerp(Quaternion.Identity, _limbs[index].Extra, 1f - Smooth(Time(tick) / CloseTicks)));

    // The triangle of the two bones between the shoulder (or hip) and the hand (or foot).
    private Arm Bones(int index, int tick, Vector3 spot, Vector3 end, Vector3 side, float? bend = null)
    {
        var (upper, lower) = Limbs[index];
        var limb = _limbs[index];
        var close = 1f - Smooth(Time(tick) / CloseTicks);
        var anchor = Joint(index, tick);
        var way = spot - anchor;
        var length = MathF.Max(way.Length(), 1e-4f);
        var bone = _pivots[lower] - _pivots[upper] + (limb.Slip * close);
        var hinge = Hinge(index, tick, bend ?? Bend(index, tick, end, length));
        var reach = bone + Vector3.Transform(end, hinge);
        var n = way / length;
        return new(anchor, bone, hinge, Frame(reach, n, Upright(n, side)), n, reach, MathF.Max(0f, MathF.Abs(reach.Length() - length) - 0.0005f));
    }

    // What a pose of the limb costs: pain first, then its weight, then the wish of the plan.
    private float Cost(int index, int tick, Arm arm, float angle, float floor)
    {
        var limp = Smooth((Time(tick) - 4f) / 16f);
        var turn = Quaternion.CreateFromAxisAngle(arm.Way, angle) * arm.Straight;
        var bone = Vector3.Transform(arm.Bone, turn);
        var out_ = Upright(arm.Way, bone);
        var wish = Upright(arm.Way, _plan.Limbs[index].Bend);
        var off = Degrees(MathF.Acos(Math.Clamp(Vector3.Dot(out_, wish), -1f, 1f)));
        // What the pose at death already hurts may ease off, it does not have to jump away.
        var ease = Smooth(Time(tick) / 14f);
        var (joints, contact) = Hurt(index, tick, arm, turn, floor);
        return (joints * ease) + contact + (arm.Miss * arm.Miss * 1e7f)
            + (index < 2 ? 0f : TipsUp(index, arm, turn, floor) * limp)
            + (off * off * 0.012f * limp) + (MathF.Max(0f, arm.Anchor.Y + bone.Y) * 300f * limp);
    }

    // A dead foot does not stand on its heel: what it costs when its toes are off the floor (or off the way through the air).
    private float TipsUp(int index, Arm arm, Quaternion turn, float floor)
    {
        var hand = Quaternion.Normalize(turn * arm.Hinge);
        var low = float.MaxValue;
        foreach (var k in _tips[index])
        {
            low = MathF.Min(low, Vector3.Transform(_points[Limbs[index].Lower][k], hand).Y);
        }

        low = MathF.Max(0f, low + arm.Anchor.Y + Vector3.Transform(arm.Bone, turn).Y - floor - 0.004f);
        return low * low * 8e5f;
    }

    // How badly a pose of the limb hurts. Joints: beyond their range, or in the body or another limb. Floor: bones in the floor. 0 = fine.
    private (float Joints, float Floor) Hurt(int index, int tick, Arm arm, Quaternion turn, float floor)
    {
        var (upper, lower) = Limbs[index];
        var trunk = _course[tick];
        var inTrunk = Quaternion.Normalize(Quaternion.Conjugate(trunk.Turn) * turn);
        var side = index % 2 == 0 ? -1f : 1f;
        var axis = Vector3.Normalize(arm.Bone);
        var d = Vector3.Transform(axis, inTrunk);
        var (up, out_, back) = (Degrees(MathF.Acos(Math.Clamp(-Vector3.Dot(d, _along), -1f, 1f))), Degrees(MathF.Asin(Math.Clamp(d.X * side, -1f, 1f))), -Degrees(MathF.Asin(Math.Clamp(Vector3.Dot(d, _belly), -1f, 1f))));
        var twist = Degrees(MathF.IEEERemainder(2f * MathF.Atan2(Vector3.Dot(new(inTrunk.X, inTrunk.Y, inTrunk.Z), axis), inTrunk.W), MathF.Tau));
        var hurt = index < 2
            ? Over(back, 50f) + Over(-out_, 40f) + Over(MathF.Abs(twist), 85f)
            : Over(up, 122f) + Over(back, 22f) + Over(-out_, 25f) + Over(out_, 68f) + Over(MathF.Abs(twist), 75f);

        var elbow = arm.Anchor + Vector3.Transform(arm.Bone, turn);
        var hand = Quaternion.Normalize(turn * arm.Hinge);
        // What already is in the floor at death may stay in it while the gap closes, nothing else may go there, not even at the start.
        var sunk = _limbs[index].Sunk * (1f - Smooth(Time(tick) / CloseTicks));
        var under = 0f;
        foreach (var point in _points[upper])
        {
            under += InFloor(sunk + arm.Anchor.Y + Vector3.Transform(point, turn).Y);
        }

        foreach (var point in _points[lower])
        {
            var place = elbow + Vector3.Transform(point, hand);
            under += InFloor(place.Y + (point.LengthSquared() < Far ? sunk - Math.Clamp(floor, 0f, 0.008f) : -floor));
            hurt += InTrunk(trunk, place);
        }

        hurt += InTrunk(trunk, elbow) + InTrunk(trunk, Vector3.Lerp(arm.Anchor, elbow, 0.7f));
        var wrist = elbow + Vector3.Transform(_points[lower][_corners[index][0]], hand);
        for (var i = 1; i < 4; i++)
        {
            hurt += InTrunk(trunk, Vector3.Lerp(elbow, wrist, i / 4f));
        }

        var skull = Vector3.Transform(_skull, _frames[tick, 1]);
        var chin = Vector3.Transform(_chin, _frames[tick, 2]);
        hurt += Near(Gap(arm.Anchor, elbow, skull, chin), 0.13f) + Near(Gap(elbow, wrist, skull, chin), 0.13f);
        foreach (var other in _done)
        {
            var (u, l) = Limbs[other];
            var (a, b, c) = (_frames[tick, u].Translation, _frames[tick, l].Translation, Vector3.Transform(_points[l][_corners[other][0]], _frames[tick, l]));
            hurt += Near(Gap(Vector3.Lerp(arm.Anchor, elbow, 0.3f), elbow, a, b), 0.075f) + Near(Gap(Vector3.Lerp(arm.Anchor, elbow, 0.3f), elbow, b, c), 0.07f)
                + Near(Gap(elbow, wrist, a, b), 0.07f) + Near(Gap(elbow, wrist, b, c), index >= 2 && other >= 2 ? 0.1f : 0.065f);
        }

        return (hurt, under);

        static float Near(float gap, float most) => gap < most ? (most - gap) * (most - gap) * 2e5f : 0f;
        static float Over(float value, float most) => value > most ? (value - most) * (value - most) * 10f : 0f;
        static float InFloor(float y) => y < 0f ? y * y * 1.5e7f : 0f;
    }

    // The distance of two segments, by going back and forth between them.
    private static float Gap(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        var on = (c + d) / 2f;
        var at = on;
        for (var i = 0; i < 4; i++)
        {
            at = Nearest(a, b, on);
            on = Nearest(c, d, at);
        }

        return Vector3.Distance(at, on);

        static Vector3 Nearest(Vector3 from, Vector3 to, Vector3 p)
        {
            var way = to - from;
            return from + (way * Math.Clamp(Vector3.Dot(p - from, way) / MathF.Max(way.LengthSquared(), 1e-8f), 0f, 1f));
        }
    }

    // How deep a point is inside the trunk (with a little flesh around the bone), as a cost.
    private float InTrunk((Quaternion Turn, Vector3 Place) trunk, Vector3 point)
    {
        var p = Vector3.Transform(point - trunk.Place, Quaternion.Conjugate(trunk.Turn));
        var s = (Vector3.Dot(p, _along) - _reach.From) / (_reach.To - _reach.From) * (_girth.Length - 1);
        if (s < 0f || s > _girth.Length - 1)
        {
            return 0f;
        }

        var girth = _girth[(int)MathF.Round(s)];
        var h = Vector3.Dot(p, _belly);
        var middle = (girth.Under + girth.Over) / 2f;
        var (x, y) = (p.X / (girth.Side + 0.025f), (h - middle) / (((girth.Under - girth.Over) / 2f) + 0.025f));
        var r = MathF.Sqrt((x * x) + (y * y));
        return r < 1f ? (1f - r) * (1f - r) * 4000f : 0f;
    }

    // The trunk in slices from the hips to the neck: half its width, how far it reaches to the belly and to the back.
    private void Measure()
    {
        for (var i = 0; i < _girth.Length; i++)
        {
            var (side, under, over) = (0.03f, -1f, 1f);
            foreach (var point in _points[0])
            {
                var s = (Vector3.Dot(point, _along) - _reach.From) / (_reach.To - _reach.From) * (_girth.Length - 1);
                if (MathF.Abs(s - i) <= 1f)
                {
                    var h = Vector3.Dot(point, _belly);
                    (side, under, over) = (MathF.Max(side, MathF.Abs(point.X)), MathF.Max(under, h), MathF.Min(over, h));
                }
            }

            _girth[i] = (side, under, over);
        }
    }

    private Vector3 Anchor(int part, int parent) => _places[parent] + Vector3.Transform(_pivots[part] - _pivots[parent], _turns[parent]);

    private Quaternion TrunkTurn(float yaw, float rise, float roll)
    {
        var level = MathF.Atan2(_along.Y, _along.Z);
        return Quaternion.CreateFromAxisAngle(Vector3.UnitY, Radians(yaw))
            * Quaternion.CreateFromAxisAngle(Vector3.UnitX, level - rise)
            * Quaternion.CreateFromAxisAngle(_along, Radians(roll));
    }

    // The joint of an arm or leg is as thick as the limb there: the trunk lies on it, not in it.
    private (Vector3 Place, float Radius) Ball(int upper)
    {
        var axis = Vector3.Normalize(_pivots[upper + 1] - _pivots[upper]);
        var near = _points[upper].Where(p => p.LengthSquared() < 0.01f).Select(p => (p - (axis * Vector3.Dot(axis, p))).Length()).DefaultIfEmpty(0.03f).Max();
        return (_pivots[upper] - _pivots[0], near);
    }

    private static float Lowest(Vector3[] points, (Vector3 Place, float Radius)[] balls, Quaternion turn) =>
        MathF.Min(Lowest(points, turn), balls.Min(b => Vector3.Transform(b.Place, turn).Y - b.Radius));

    private static float Lowest(Vector3[] points, Quaternion turn)
    {
        var low = float.MaxValue;
        foreach (var point in points)
        {
            low = MathF.Min(low, Vector3.Transform(point, turn).Y);
        }

        return low;
    }

    // The part of v that stands upright on n, as a direction.
    private static Vector3 Upright(Vector3 n, Vector3 v)
    {
        n = Vector3.Normalize(n);
        v -= n * Vector3.Dot(n, v);
        return v.LengthSquared() < 1e-9f ? Vector3.Normalize(Vector3.Cross(n, MathF.Abs(n.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX)) : Vector3.Normalize(v);
    }

    // The turn that takes the reach of the bent limb to the way, and the axis of its hinge to `side`.
    private static Quaternion Frame(Vector3 reach, Vector3 way, Vector3 side)
    {
        var first = Between(Vector3.Normalize(reach), way);
        var now = Vector3.Transform(Upright(reach, Vector3.UnitX), first);
        return Quaternion.Normalize(Quaternion.CreateFromAxisAngle(way, MathF.Atan2(Vector3.Dot(way, Vector3.Cross(now, side)), Vector3.Dot(now, side))) * first);
    }

    private static Quaternion Between(Vector3 from, Vector3 to)
    {
        var w = 1f + Vector3.Dot(from, to);
        return w < 1e-5f ? Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI) : Quaternion.Normalize(new(Vector3.Cross(from, to), w));
    }

    private static Quaternion TurnOf(Vector3 angles) =>
        Quaternion.CreateFromAxisAngle(Vector3.UnitX, -Radians(angles.X))
        * Quaternion.CreateFromAxisAngle(Vector3.UnitY, Radians(angles.Y))
        * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, Radians(angles.Z));

    private static float Degrees(float radians) => radians * 180f / MathF.PI;

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - (2f * x));
    }

    // One limb in one tick: Straight takes it from the trunk's rest pose to the line from shoulder to hand.
    private readonly record struct Arm(Vector3 Anchor, Vector3 Bone, Quaternion Hinge, Quaternion Straight, Vector3 Way, Vector3 Reach, float Miss);

    // When a hand or foot lets go, when and where it comes down, and on which corner.
    private sealed record Way(float Leaves, float Lands, float Arch, Vector3 Goal, int Corner, float Cost);

    private sealed class Limb
    {
        public required int Corner { get; init; }

        public required Vector3 Spot { get; init; }

        public required Vector3 Gap { get; init; }

        public required float Lift { get; init; }

        public required Quaternion Extra { get; init; }

        public required Vector3 Slip { get; init; }

        public required Quaternion Turn { get; init; }

        public required float Sunk { get; init; }
    }
}
