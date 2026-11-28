using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How the trail behind one kind of flying thing looks (issue #831). Presentation, not balancing: a trail changes
/// nothing in the game.
/// </summary>
/// <param name="Length">Metres of the way behind the thing that the trail covers.</param>
/// <param name="Width">Metres across: the trail is a band with hard edges, as thick as it is wide.</param>
/// <param name="Behind">The trail begins this far behind the thing's point (metres), so it does not cover the thing itself.</param>
/// <param name="Clear">The first metres of the way stay without a trail: there it would stand right before the thrower's eyes.</param>
/// <param name="Hand">
/// Where the way begins in the picture of who threw, seen along the throw: metres to the right (x) and down (y) of the
/// line the thing really flies on - out of the hand, not out of the eyes. Zero for things nobody holds.
/// </param>
/// <param name="Converge">After this many metres the drawn way has reached the real one (see <paramref name="Hand"/>).</param>
/// <param name="Red">Colour of the trail, red.</param>
/// <param name="Green">Colour of the trail, green.</param>
/// <param name="Blue">Colour of the trail, blue.</param>
/// <param name="Opacity">
/// The trail's pieces from the thing backwards, each with one fixed opacity (0 to 255): steps, no gradient (art bible,
/// "Effekte": hard pixels, no soft glow). All pieces are equally long.
/// </param>
public sealed record TrailLook(
    float Length, float Width, float Behind, float Clear, Vector2 Hand, float Converge, byte Red, byte Green, byte Blue, IReadOnlyList<byte> Opacity);

/// <summary>One straight piece of a trail: a band from <paramref name="From"/> to <paramref name="To"/> at one <paramref name="Opacity"/> (0 to 255).</summary>
public readonly record struct TrailPiece(Vector3 From, Vector3 To, byte Opacity);

/// <summary>
/// Where a flying thing is drawn between two ticks: its <paramref name="Point"/> on its way, the
/// <paramref name="Direction"/> it flies there (length 1) and the metres of this tick's way it has
/// <paramref name="StillToFly"/> from there.
/// </summary>
public readonly record struct TrailHead(Vector3 Point, Vector3 Direction, float StillToFly);

/// <summary>A point the way of the flying thing <paramref name="Id"/> ran over in this tick: where it glanced off or where it ended.</summary>
public readonly record struct TrailTurn(int Id, Vector3 Point);

/// <summary>
/// The trail behind things that fly (issue #831): the looks of every kind - one entry each, all numbers in this one
/// place -, which events bend or end a way, and the pure sums: the point a way has reached after so many metres and
/// the pieces of the trail behind it. The ways themselves are kept by <see cref="FlightTrails"/>.
/// <para>
/// Only things that really fly through the world have a trail: the throwing knives and the blood bolts of the bats.
/// Pistol, rifle, blunderbuss and stake crossbow hit in the tick of the shot - nothing flies, so nothing leaves a trail.
/// </para>
/// </summary>
public static class FlightTrail
{
    /// <summary>The throwing knife: a pale, narrow band, 2 m long, out of the right hand.</summary>
    public static readonly TrailLook Knife = new(
        Length: 2f, Width: 0.04f, Behind: 0.12f, Clear: 0.8f, Hand: new Vector2(0.16f, 0.14f), Converge: 6f,
        Red: 232, Green: 236, Blue: 244, Opacity: [150, 95, 50]);

    /// <summary>The blood bolt of a bat: the same band in dark red, shorter, since the bolt is slower.</summary>
    public static readonly TrailLook BloodBolt = new(
        Length: 0.9f, Width: 0.05f, Behind: 0.1f, Clear: 0f, Hand: Vector2.Zero, Converge: 0f,
        Red: 190, Green: 24, Blue: 30, Opacity: [150, 95, 50]);

    /// <summary>What <paramref name="gameEvent"/> says about the way of a throwing knife: where it glanced off or stuck. Null for every other event.</summary>
    public static TrailTurn? OfKnife(GameEvent gameEvent) => gameEvent switch
    {
        KnifeRicocheted glanced => new TrailTurn(glanced.KnifeId, glanced.Point),
        KnifeStuck stuck => new TrailTurn(stuck.KnifeId, stuck.Point),
        _ => null,
    };

    /// <summary>What <paramref name="gameEvent"/> says about the way of a blood bolt: where it hit or was shattered. Null for every other event.</summary>
    public static TrailTurn? OfBloodBolt(GameEvent gameEvent) => gameEvent switch
    {
        ProjectileImpact impact => new TrailTurn(impact.ProjectileId, impact.Point),
        ProjectileHitPlayer hit => new TrailTurn(hit.ProjectileId, hit.Point),
        ProjectileParried parried => new TrailTurn(parried.ProjectileId, parried.Point),
        _ => null,
    };

    /// <summary>The length of <paramref name="way"/>, corner by corner.</summary>
    public static float LengthOf(IReadOnlyList<Vector3> way)
    {
        ArgumentNullException.ThrowIfNull(way);
        var length = 0f;
        for (var i = 1; i < way.Count; i++)
        {
            length += Vector3.Distance(way[i - 1], way[i]);
        }

        return length;
    }

    /// <summary>
    /// The point <paramref name="metres"/> along <paramref name="way"/> (a line through its points, at least one), over
    /// every corner - never across one. Before the start it is the first point, beyond the end the last one.
    /// </summary>
    public static Vector3 PointAt(IReadOnlyList<Vector3> way, float metres)
    {
        ArgumentNullException.ThrowIfNull(way);
        for (var i = 1; i < way.Count; i++)
        {
            var stretch = Vector3.Distance(way[i - 1], way[i]);
            if (metres <= stretch)
            {
                return Vector3.Lerp(way[i - 1], way[i], stretch > 0f ? MathF.Max(metres, 0f) / stretch : 0f);
            }

            metres -= stretch;
        }

        return way[^1];
    }

    /// <summary>
    /// The direction (length 1) of <paramref name="way"/> at <paramref name="metres"/> along it; exactly on a corner the
    /// one that leads to it. Null if the way has no stretch yet.
    /// </summary>
    public static Vector3? DirectionAt(IReadOnlyList<Vector3> way, float metres)
    {
        ArgumentNullException.ThrowIfNull(way);
        Vector3? last = null;
        for (var i = 1; i < way.Count; i++)
        {
            var stretch = Vector3.Distance(way[i - 1], way[i]);
            if (stretch <= 0f)
            {
                continue;
            }

            last = (way[i] - way[i - 1]) / stretch;
            if (metres <= stretch)
            {
                break;
            }

            metres -= stretch;
        }

        return last;
    }

    /// <summary>
    /// The trail on <paramref name="way"/> behind a thing whose point has come <paramref name="head"/> metres along it
    /// (more than the way is long once it has ended: then the trail runs out into the end). From the thing backwards one
    /// piece per entry of <see cref="TrailLook.Opacity"/>, each cut at the corners of the way, so the trail bends where
    /// the way does; nothing on the first <see cref="TrailLook.Clear"/> metres and nothing beyond the way's end.
    /// </summary>
    public static IReadOnlyList<TrailPiece> Pieces(IReadOnlyList<Vector3> way, float head, TrailLook look)
    {
        ArgumentNullException.ThrowIfNull(way);
        ArgumentNullException.ThrowIfNull(look);
        var pieces = new List<TrailPiece>();
        var end = LengthOf(way);
        var step = look.Length / look.Opacity.Count;
        var front = head - look.Behind;
        for (var i = 0; i < look.Opacity.Count; i++)
        {
            var to = MathF.Min(front - (i * step), end);
            var from = MathF.Max(front - ((i + 1) * step), look.Clear);
            if (to - from > Shortest)
            {
                Cut(way, from, to, look.Opacity[i], pieces);
            }
        }

        return pieces;
    }

    /// <summary>
    /// The box of <paramref name="piece"/> in the world: its middle at the origin, its length along z. Draw a box of
    /// <see cref="TrailLook.Width"/> x <see cref="TrailLook.Width"/> x the piece's length with it.
    /// </summary>
    public static Matrix4x4 Box(TrailPiece piece)
    {
        var along = Vector3.Normalize(piece.To - piece.From);
        var side = Vector3.Cross(MathF.Abs(along.Y) > 0.99f ? Vector3.UnitX : Vector3.UnitY, along);
        side = Vector3.Normalize(side);
        var up = Vector3.Cross(along, side);
        var middle = (piece.From + piece.To) / 2f;
        return new Matrix4x4(
            side.X, side.Y, side.Z, 0f,
            up.X, up.Y, up.Z, 0f,
            along.X, along.Y, along.Z, 0f,
            middle.X, middle.Y, middle.Z, 1f);
    }

    /// <summary>
    /// How far the drawn way of a thing thrown along <paramref name="direction"/> (length 1) lies beside the real one
    /// after <paramref name="flown"/> metres: at the start <see cref="TrailLook.Hand"/> - to the right and down, seen
    /// along the throw -, then less and less, and nothing from <see cref="TrailLook.Converge"/> on.
    /// </summary>
    public static Vector3 FromHand(TrailLook look, Vector3 direction, float flown)
    {
        ArgumentNullException.ThrowIfNull(look);
        if (look.Converge <= 0f || flown >= look.Converge)
        {
            return Vector3.Zero;
        }

        var right = Vector3.Cross(direction, Vector3.UnitY);
        right = right.LengthSquared() > 1e-6f ? Vector3.Normalize(right) : Vector3.UnitX;
        var down = Vector3.Cross(direction, right);
        return ((right * look.Hand.X) + (down * look.Hand.Y)) * (1f - (MathF.Max(flown, 0f) / look.Converge));
    }

    // Pieces shorter than this are left out (metres): nothing to see, and no direction to draw them along.
    internal const float Shortest = 1e-4f;

    // The part of `way` between `from` and `to` metres along it, as one piece per stretch of the way.
    private static void Cut(IReadOnlyList<Vector3> way, float from, float to, byte opacity, List<TrailPiece> pieces)
    {
        var start = 0f;
        for (var i = 1; i < way.Count && start < to; i++)
        {
            var stretch = Vector3.Distance(way[i - 1], way[i]);
            var first = MathF.Max(from, start);
            var last = MathF.Min(to, start + stretch);
            if (last - first > Shortest)
            {
                pieces.Add(new TrailPiece(
                    Vector3.Lerp(way[i - 1], way[i], (first - start) / stretch),
                    Vector3.Lerp(way[i - 1], way[i], (last - start) / stretch),
                    opacity));
            }

            start += stretch;
        }
    }
}

/// <summary>
/// The ways of the flying things of one kind, for their trails (issue #831) - kept by a view, fed like one: every event
/// of a tick (<see cref="OnEvent"/>), then once per tick the things in flight (<see cref="Step"/>). Each way runs from
/// where the thing was first seen over every point it glanced off (taken from the events, so a way never cuts a
/// corner) to where it is now; when the thing is gone, the trail runs out into the end of its way. Between two ticks
/// (<c>alpha</c>) the thing moves evenly along its way. No game state: the world does not know of it.
/// </summary>
public sealed class FlightTrails(TrailLook look, Func<GameEvent, TrailTurn?> turnOf)
{
    private readonly Dictionary<int, Way> _flying = [];
    private readonly List<Way> _ended = [];
    private readonly List<TrailTurn> _turns = [];

    /// <summary>The look of these trails.</summary>
    public TrailLook Look { get; } = look ?? throw new ArgumentNullException(nameof(look));

    /// <summary>How many trails there are: those of things in flight and those still running out.</summary>
    public int Count => _flying.Count + _ended.Count;

    /// <summary>Call for every event of a tick, before <see cref="Step"/>.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        if (turnOf(gameEvent) is { } turn)
        {
            _turns.Add(turn);
        }
    }

    /// <summary>One tick for the throwing knives in flight.</summary>
    public void Step(IReadOnlyList<ThrownKnife> knives)
    {
        ArgumentNullException.ThrowIfNull(knives);
        Step(knives.Select(knife => (knife.Id, knife.PreviousPosition, knife.Position)));
    }

    /// <summary>One tick for the blood bolts in flight.</summary>
    public void Step(IReadOnlyList<Projectile> bolts)
    {
        ArgumentNullException.ThrowIfNull(bolts);
        Step(bolts.Where(bolt => !bolt.IsGone).Select(bolt => (bolt.Id, bolt.PreviousPosition, bolt.Position)));
    }

    /// <summary>
    /// One tick: <paramref name="flying"/> are the things in flight after it, each with its number, where it was before
    /// the tick and where it is now. The points of this tick's events come between the two. A thing that is no longer
    /// among them has ended - at the last point an event named, or where it was.
    /// </summary>
    public void Step(IEnumerable<(int Id, Vector3 Previous, Vector3 Position)> flying)
    {
        ArgumentNullException.ThrowIfNull(flying);

        // The trails that ended earlier run on at the pace their thing had, until nothing of them is left.
        foreach (var way in _ended)
        {
            way.RunOut();
        }

        _ended.RemoveAll(way => way.PreviousLead - Look.Behind - Look.Length >= way.Length);

        var seen = new HashSet<int>();
        foreach (var (id, previous, position) in flying)
        {
            seen.Add(id);
            if (_flying.TryGetValue(id, out Way? way) && Vector3.Distance(way.Last, previous) > FlightTrail.Shortest)
            {
                // Not the thing this way belongs to: a new world counts its things from 0 again.
                _ended.Add(way);
                way = null;
            }

            if (way is null)
            {
                way = new Way(Look, previous);
                _flying[id] = way;
            }

            way.Fly(Turns(id), position);
        }

        foreach (var id in _flying.Keys.Where(id => !seen.Contains(id)).ToList())
        {
            var way = _flying[id];
            way.Fly(Turns(id), null);
            _flying.Remove(id);
            _ended.Add(way);
        }

        _turns.Clear();
    }

    /// <summary>
    /// Where the thing <paramref name="id"/> is drawn between the last two ticks (<paramref name="alpha"/> 0 to 1): on
    /// its way, over every corner of this tick. Null if it is not in flight or has not moved yet.
    /// </summary>
    public TrailHead? Head(int id, float alpha)
    {
        if (!_flying.TryGetValue(id, out var way))
        {
            return null;
        }

        var head = way.LeadAt(alpha);
        return FlightTrail.DirectionAt(way.Points, head) is { } direction
            ? new TrailHead(FlightTrail.PointAt(way.Points, head), direction, way.Length - head)
            : null;
    }

    /// <summary>The pieces of every trail between the last two ticks (<paramref name="alpha"/> 0 to 1).</summary>
    public IReadOnlyList<TrailPiece> Pieces(float alpha)
    {
        var pieces = new List<TrailPiece>();
        foreach (var way in _flying.Values.Concat(_ended))
        {
            pieces.AddRange(FlightTrail.Pieces(way.Points, way.LeadAt(alpha), Look));
        }

        return pieces;
    }

    private IEnumerable<Vector3> Turns(int id) => _turns.Where(turn => turn.Id == id).Select(turn => turn.Point);

    // The way of one thing as it is drawn, and how far along it the thing is (Lead) and was a tick ago (PreviousLead).
    private sealed class Way(TrailLook look, Vector3 start)
    {
        private readonly List<Vector3> _points = [start];

        // The direction of the throw, known with the first stretch; metres really flown (the drawn way out of the hand
        // is a little longer); and whether the drawn way still comes out of the hand: from the first point an event
        // names on it is the real one.
        private Vector3? _thrown;
        private float _flown;
        private bool _fromHand = true;
        private float _pace;

        public IReadOnlyList<Vector3> Points => _points;

        /// <summary>Where the thing really was at the end of the last tick.</summary>
        public Vector3 Last { get; private set; } = start;

        public float Length { get; private set; }

        public float Lead { get; private set; }

        public float PreviousLead { get; private set; }

        public float LeadAt(float alpha) => PreviousLead + ((Lead - PreviousLead) * Math.Clamp(alpha, 0f, 1f));

        // One tick of flight: over `turns` to `position`, or - without one - to the end of the way.
        public void Fly(IEnumerable<Vector3> turns, Vector3? position)
        {
            PreviousLead = Lead;
            foreach (var turn in turns)
            {
                Add(turn, turned: true);
            }

            if (position is { } now)
            {
                Add(now, turned: false);
            }

            Lead = Length;
            _pace = MathF.Max(_pace, Lead - PreviousLead);
        }

        public void RunOut()
        {
            PreviousLead = Lead;
            Lead += _pace;
        }

        private void Add(Vector3 point, bool turned)
        {
            var real = Vector3.Distance(Last, point);
            if (_thrown is null && real > FlightTrail.Shortest)
            {
                // The first stretch: now the throw has a direction, and the way begins in the hand.
                _thrown = (point - Last) / real;
                _points[0] += FlightTrail.FromHand(look, _thrown.Value, 0f);
            }

            _flown += real;
            Last = point;
            _fromHand &= !turned;
            var drawn = _fromHand && _thrown is { } thrown ? point + FlightTrail.FromHand(look, thrown, _flown) : point;
            var stretch = Vector3.Distance(_points[^1], drawn);
            if (stretch > FlightTrail.Shortest)
            {
                _points.Add(drawn);
                Length += stretch;
            }
        }
    }
}
