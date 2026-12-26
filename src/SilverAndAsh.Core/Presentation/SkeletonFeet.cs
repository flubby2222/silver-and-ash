using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The feet of the crossbow skeleton (issue #334) in the world: a foot that carries weight stays where it is, whatever the
/// body does, and steps when its place under the body has moved on. One tick at a time.
/// </summary>
internal sealed class SkeletonFeet
{
    private const float AnkleHeight = 0.09f;

    // Standing: a foot steps when it is this far (metres, degrees) from its place ...
    private const float FarOff = 0.12f;
    private const float FarRound = 28f;

    // ... or, right after it was given a new place, when it is off at all.
    private const float Off = 0.02f;
    private const float Round = 3f;

    private readonly Foot _left = new(1f);
    private readonly Foot _right = new(-1f);

    private Vector3 _body;
    private float _yaw;
    private float _turning;
    private bool _known;

    /// <summary>Where the feet are in the figure's space.</summary>
    public (SkeletonFoot Left, SkeletonFoot Right) InFigure => (InFigureOf(_left), InFigureOf(_right));

    /// <summary>The ankles in the world and whether they stand (for the tests).</summary>
    public IEnumerable<(Vector3 Ankle, bool Stands)> InWorld => [(_left.Place, _left.Swing is null), (_right.Place, _right.Swing is null)];

    /// <summary>The body is now at <paramref name="body"/>, turned by <paramref name="yaw"/> degrees. <paramref name="carried"/>: it was pushed, the feet slide along.</summary>
    public void Follow(Vector3 body, float yaw, bool carried)
    {
        var moved = body - _body;
        if (!_known || moved.Length() > 0.5f)
        {
            (_body, _yaw, _turning, _known) = (body, yaw, 0f, true);
            foreach (var foot in (ReadOnlySpan<Foot>)[_left, _right])
            {
                foot.Stand(Ground(foot.StandsAt), yaw);
            }

            return;
        }

        _turning = Wrap(yaw - _yaw);
        (_body, _yaw) = (body, _yaw + _turning);     // counts on beyond 180: a foot in the air must not turn back half way
        if (carried)
        {
            _left.Shift(moved with { Y = 0f });
            _right.Shift(moved with { Y = 0f });
        }
    }

    /// <summary>The places of the feet in the figure (across, forward) change: each steps there once, one shortly after the other.</summary>
    public void TakeStance(Vector2 left, Vector2 right, int ticks, float lift, int later)
    {
        Give(_left, left, ticks, lift, 0);
        Give(_right, right, ticks, lift, later);
    }

    /// <summary>One foot gets a new place in the figure and steps there after <paramref name="later"/> ticks.</summary>
    public void Step(bool left, Vector2 place, int ticks, float lift, int later = 0) => Give(left ? _left : _right, place, ticks, lift, later);

    /// <summary>A step of walking: the foot lifts now and comes down where the hip will be in the middle of its time on the ground.</summary>
    public void Stride(bool left, float across, int ticks, int stands, float lift)
    {
        var foot = left ? _left : _right;
        foot.StandsAt = new Vector2(left ? across : -across, 0f);
        foot.Due = null;
        Lift(foot, ticks, lift, stands / 2f);
    }

    /// <summary>
    /// One tick on: feet in the air fly on; while the figure stands (not <paramref name="strides"/>), a foot too far from its
    /// place steps after it. <paramref name="velocity"/> is that of the body in metres a second.
    /// </summary>
    public void Tick(bool strides, Vector3 velocity)
    {
        foreach (var foot in (ReadOnlySpan<Foot>)[_left, _right])
        {
            var other = foot == _left ? _right : _left;
            if (foot.Due is { } due && !strides)
            {
                foot.Due = due with { Later = due.Later - 1 };
                if (due.Later <= 0 && IsOff(foot, Off, Round))
                {
                    Lift(foot, due.Ticks, due.Lift, null);
                    foot.Due = null;
                }
                else if (due.Later <= 0 && foot.Swing is null)
                {
                    foot.Due = null;
                }
            }
            else if (!strides && foot.Swing is null && other.Swing is not { Done: < 0.45f } && IsOff(foot, FarOff, FarRound))
            {
                Lift(foot, 7, 0.1f, null);
            }

            Fly(foot, velocity with { Y = 0f });
            foot.Place = foot.Place with { Y = MathF.Max(foot.Place.Y, _body.Y + AnkleHeight) };
        }
    }

    private static void Give(Foot foot, Vector2 place, int ticks, float lift, int later)
    {
        if (foot.Swing is { Beyond: null } swing && swing.To == place)
        {
            return;     // already on its way there
        }

        foot.StandsAt = place;
        foot.Due = new Coming(ticks, lift, later);
    }

    // From here it turns the short way round to where the body looks.
    private void Lift(Foot foot, int ticks, float height, float? beyond) =>
        foot.Swing = new Swinging(0, ticks, height, foot.Place, _yaw - Wrap(_yaw - foot.Yaw), foot.StandsAt, beyond, foot.Swing is null ? null : foot.Speed);

    private bool IsOff(Foot foot, float far, float round) =>
        Vector2.Distance(Flat(foot.Place), Flat(Ground(foot.StandsAt))) > far || MathF.Abs(Wrap(_yaw - foot.Yaw)) > round;

    private void Fly(Foot foot, Vector3 velocity)
    {
        if (foot.Swing is not { } swing)
        {
            foot.Pitch = 0f;
            return;
        }

        // The goal goes along with the body as it moves and turns, so the foot never has to jump when it comes down.
        var share = MathF.Min(1f, (swing.Tick + 1f) / swing.Ticks);
        var left = swing.Ticks - swing.Tick - 1;
        var yaw = _yaw + (_turning * MathF.Min(left, 4f));
        var goal = Ground(swing.To, yaw) + (swing.Beyond is { } beyond ? velocity / 60f * (left + beyond) : Vector3.Zero);
        var on = CrossbowSkeletonActs.Smooth((share - 0.16f) / 0.68f);
        var height = swing.Height * MathF.Pow(MathF.Sin(MathF.PI * MathF.Min(share, 0.9999f)), swing.Speed is null ? 0.55f : 1f);
        var from = swing.From + ((swing.Speed ?? Vector3.Zero) * (swing.Tick + 1f) * (1f - share));
        var before = foot.Place;
        foot.Place = Vector3.Lerp(from, goal, on) + new Vector3(0f, height, 0f);
        foot.Speed = foot.Place - before;
        foot.Yaw = swing.FromYaw + ((yaw - swing.FromYaw) * on);

        // Toes down when it lifts, up when it comes down - only as far as the foot is high.
        var most = MathF.Asin(Math.Clamp((height - 0.03f) / 0.19f, 0f, 1f)) * 180f / MathF.PI;
        foot.Pitch = Math.Clamp(30f * MathF.Sin(2f * MathF.PI * share), -most, most);
        foot.Swing = share >= 1f ? null : swing with { Tick = swing.Tick + 1 };
    }

    private Vector3 Ground(Vector2 place, float? yaw = null) =>
        _body + Vector3.Transform(new Vector3(place.X, AnkleHeight, place.Y), Quaternion.CreateFromAxisAngle(Vector3.UnitY, (yaw ?? _yaw) * MathF.PI / 180f));

    private SkeletonFoot InFigureOf(Foot foot) =>
        new(Vector3.Transform(foot.Place - _body, Quaternion.CreateFromAxisAngle(Vector3.UnitY, -_yaw * MathF.PI / 180f)), Wrap(foot.Yaw - _yaw), foot.Pitch);

    private static Vector2 Flat(Vector3 point) => new(point.X, point.Z);

    private static float Wrap(float degrees) => degrees - (360f * MathF.Floor((degrees + 180f) / 360f));

    // A step that waits: `Later` ticks from now.
    private sealed record Coming(int Ticks, float Lift, int Later);

    // A step on its way. `Beyond`: a stride - it comes down where the body will be so many ticks after that; null: a step on the spot.
    // `Speed`: it was in the air already and flew that far per tick - it does not stop there first.
    private sealed record Swinging(int Tick, int Ticks, float Height, Vector3 From, float FromYaw, Vector2 To, float? Beyond, Vector3? Speed)
    {
        public float Done => (float)Tick / Ticks;
    }

    private sealed class Foot(float side)
    {
        public Vector2 StandsAt { get; set; } = new(0.11f * side, side > 0f ? 0.1f : -0.06f);

        public Vector3 Place { get; set; }

        public float Yaw { get; set; }

        public float Pitch { get; set; }

        /// <summary>The way of the last tick while it is in the air.</summary>
        public Vector3 Speed { get; set; }

        public Swinging? Swing { get; set; }

        public Coming? Due { get; set; }

        public void Stand(Vector3 place, float yaw) => (Place, Yaw, Pitch, Swing, Due) = (place, yaw, 0f, null, null);

        public void Shift(Vector3 by)
        {
            Place += by;
            if (Swing is { } swing)
            {
                Swing = swing with { From = swing.From + by };
            }
        }
    }
}
