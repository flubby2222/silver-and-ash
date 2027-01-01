using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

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
/// Where the thing begins in the picture of who threw, seen along the throw: metres to the right (x) and down (y) of
/// the line it really flies on - out of the hand, not out of the eyes. Zero for things nobody holds. From there the
/// thing and its trail are drawn in one straight run onto the real line - seen by the thrower the trail then is a
/// line through the picture, not a dot on the crosshair.
/// </param>
/// <param name="Converge">
/// After this many metres at the latest the run out of the <paramref name="Hand"/> has reached the real line. If
/// something stops the thing before that - stone or a target -, the run ends in that very point: the thing arrives
/// where it really hits, without a step to the side.
/// </param>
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
/// <paramref name="StillToFly"/> from there. <paramref name="Beside"/> is how much of the run out of the hand is still
/// ahead of it (<see cref="TrailLook.Hand"/>): 1 at its start, 0 where the run has reached the real line.
/// </summary>
public readonly record struct TrailHead(Vector3 Point, Vector3 Direction, float StillToFly, float Beside = 0f);

/// <summary>
/// A point the way of the flying thing <paramref name="Id"/> ran over in this tick: where it glanced off or where it ended.
/// <paramref name="IntoFigure"/> is the direction (length 1) it flew in if it ended in somebody, null everywhere else.
/// </summary>
public readonly record struct TrailTurn(int Id, Vector3 Point, Vector3? IntoFigure = null);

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
    /// <summary>The throwing knife: a pale, narrow band, 4 m long (issue #844: it was 2 m; the one place the length stands). It begins in the picture where the hand holds the knife (issue #1459, <see cref="KnifeHandPose.HeldAtRest"/>, tested).</summary>
    public static readonly TrailLook Knife = new(
        Length: 4f, Width: 0.04f, Behind: 0.12f, Clear: 0.8f, Hand: new Vector2(0.206f, 0.054f), Converge: 6f,
        Red: 232, Green: 236, Blue: 244, Opacity: [150, 95, 50]);

    /// <summary>The blood bolt of a bat: the same band in dark red, shorter, since the bolt is slower.</summary>
    public static readonly TrailLook BloodBolt = new(
        Length: 0.9f, Width: 0.05f, Behind: 0.1f, Clear: 0f, Hand: Vector2.Zero, Converge: 0f,
        Red: 190, Green: 24, Blue: 30, Opacity: [150, 95, 50]);

    /// <summary>What <paramref name="gameEvent"/> says about the way of a throwing knife: where it glanced off or stuck. Null for every other event.</summary>
    public static TrailTurn? OfKnife(GameEvent gameEvent) => gameEvent switch
    {
        KnifeRicocheted glanced => new TrailTurn(glanced.KnifeId, glanced.Point),
        KnifeStuck stuck => new TrailTurn(stuck.KnifeId, stuck.Point, stuck.TargetId is null ? null : stuck.Direction),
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
    public static IReadOnlyList<TrailPiece> Pieces(IReadOnlyList<Vector3> way, float head, TrailLook look) =>
        Pieces(way, head, look, [], _ => Vector3.Zero);

    /// <summary>
    /// The same trail, drawn beside the way: the point <c>metres</c> along the way is drawn <paramref name="beside"/>
    /// (metres) away from it. That offset runs straight between the <paramref name="bends"/> (metres along the way, in
    /// rising order) - the pieces are cut there too, so each of them is straight.
    /// </summary>
    internal static IReadOnlyList<TrailPiece> Pieces(
        IReadOnlyList<Vector3> way, float head, TrailLook look, IReadOnlyList<float> bends, Func<float, Vector3> beside)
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
            foreach (var (first, last) in Between(from, to, bends))
            {
                Cut(way, first, last, look.Opacity[i], beside, pieces);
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
    /// How far a thing thrown along <paramref name="direction"/> (length 1) is drawn beside its real way at the start:
    /// <see cref="TrailLook.Hand"/> - to the right and down, seen along the throw.
    /// </summary>
    public static Vector3 FromHand(TrailLook look, Vector3 direction)
    {
        ArgumentNullException.ThrowIfNull(look);
        var right = Vector3.Cross(direction, Vector3.UnitY);
        right = right.LengthSquared() > 1e-6f ? Vector3.Normalize(right) : Vector3.UnitX;
        var down = Vector3.Cross(direction, right);
        return (right * look.Hand.X) + (down * look.Hand.Y);
    }

    // Pieces shorter than this are left out (metres): nothing to see, and no direction to draw them along.
    internal const float Shortest = 1e-4f;

    // The metres from `from` to `to`, cut at every one of `bends` in between.
    private static IEnumerable<(float From, float To)> Between(float from, float to, IReadOnlyList<float> bends)
    {
        foreach (var bend in bends)
        {
            if (bend > from && bend < to)
            {
                yield return (from, bend);
                from = bend;
            }
        }

        if (to - from > Shortest)
        {
            yield return (from, to);
        }
    }

    // The part of `way` between `from` and `to` metres along it, as one piece per stretch of the way, each end drawn
    // `beside` its point.
    private static void Cut(IReadOnlyList<Vector3> way, float from, float to, byte opacity, Func<float, Vector3> beside, List<TrailPiece> pieces)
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
                    Vector3.Lerp(way[i - 1], way[i], (first - start) / stretch) + beside(first),
                    Vector3.Lerp(way[i - 1], way[i], (last - start) / stretch) + beside(last),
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
/// (<c>alpha</c>) the thing moves evenly along its way. A thing out of a hand (<see cref="TrailLook.Hand"/>) is
/// drawn beside the start of its way, with its trail: in one straight run from the hand to where it will first hit
/// (<see cref="TrailLook.Converge"/>). A knife about to hit a figure is drawn into the skin of that figure (issue #1875):
/// its way bends there over the last metres. No game state: the world does not know of it.
/// <para>
/// Feed it only after ticks in which the world went on. A thing that stands where it stood (a paused world) keeps its
/// way all the same - but the trails that are running out cannot know of a pause.
/// </para>
/// </summary>
public sealed class FlightTrails(TrailLook look, Func<GameEvent, TrailTurn?> turnOf)
{
    /// <summary>A knife leaves its line for the place where it will sit in a figure at most so many metres before it (issue #1875).</summary>
    public const float BendMetres = 3f;

    private readonly Dictionary<int, Way> _flying = [];
    private readonly List<Way> _ended = [];
    private readonly List<TrailTurn> _turns = [];

    // Where every target stood at the last tick of the knives, by its number: what it moved since is its pace.
    private readonly Dictionary<int, Vector3> _stood = [];

    // Whether there was a picture since the last tick: until then a way that ended keeps the number of its thing.
    private bool _shown;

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

    /// <summary>
    /// One tick for the throwing knives in flight. <paramref name="level"/> and <paramref name="targets"/> are what
    /// can stop a knife: a knife out of the hand is drawn straight to the first of them it will meet on its line -
    /// asked anew every tick, and with every target going on as it went in this tick (issue #842), so one that walks
    /// into the line does not surprise the knife. With <paramref name="figures"/> a knife about to hit one of them bends to
    /// where it will sit in its drawn skin (<see cref="KnifeSeat"/>), over the last <see cref="BendMetres"/>.
    /// </summary>
    public void Step(IReadOnlyList<ThrownKnife> knives, Level level, IEnumerable<ITarget> targets, DrawnFigures? figures = null)
    {
        ArgumentNullException.ThrowIfNull(knives);
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(targets);
        var now = targets.ToList();
        Step(
            knives.Select(knife => (knife.Id, knife.PreviousPosition, knife.Position)),
            (from, direction, perTick) => ThrownKnives.FreeAhead(level, now, from, direction, Look.Converge, perTick, MovedInThisTick, knives.FirstOrDefault(knife => knife.Position == from)));
        if (figures is not null)
        {
            foreach (var knife in knives)
            {
                if (_flying.TryGetValue(knife.Id, out var way))
                {
                    var (free, aside) = SeatAhead(knife, way, level, now, figures);
                    way.BendTo(way.Length + free, aside);
                }
            }
        }

        _stood.Clear();
        foreach (var target in now)
        {
            _stood[target.Id] = target.Body.Position;
        }
    }

    /// <summary>
    /// The knife <paramref name="id"/>, which ended since the last picture, sits at <paramref name="seat"/> in the picture, not
    /// where it hit in the rules (issue #1875): its trail ends there too. Nothing for a thing these trails do not know.
    /// </summary>
    public void EndAt(int id, Vector3 seat)
    {
        foreach (var way in _ended)
        {
            if (way.EndedAs == id)
            {
                way.BendTo(way.Length, seat - way.Last);
            }
        }
    }

    /// <summary>
    /// How the knife <paramref name="id"/>, which ended since the last picture (<see cref="Shown"/>) flying along
    /// <paramref name="direction"/>, was drawn when it came to where it hit; null for one these trails do not know. What it was
    /// drawn towards counts, not its line: so it goes straight on into the limb before it, though that has moved since.
    /// </summary>
    public KnifeHit? HitOf(int id, Vector3 direction)
    {
        foreach (var way in _ended)
        {
            if (way.EndedAs == id)
            {
                return Hit(way.EndOnLine(direction), direction, way.Length, way.Aside, way.Before + way.BesideAt(way.StretchStart));
            }
        }

        return null;
    }

    /// <summary>
    /// Call at the end of every picture. The next tick then forgets which knives have ended; two ticks in one picture do not,
    /// so that a knife that ended in the first of them still gets its seat (<see cref="HitOf"/>, <see cref="EndAt"/>).
    /// </summary>
    public void Shown() => _shown = true;

    // How many metres `knife` still has before the figure it will hit and how far beside that point of its line it will sit
    // in the drawn skin. If none is that near: back onto its line in one tick.
    private (float Free, Vector3 Aside) SeatAhead(ThrownKnife knife, Way way, Level level, List<ITarget> targets, DrawnFigures figures)
    {
        var before = way.Aside;
        way.Aside = Vector3.Zero;
        var perTick = knife.Speed * SimulationClock.SecondsPerTick;
        var free = ThrownKnives.FreeAhead(level, targets, knife.Position, knife.Direction, BendMetres, perTick, MovedInThisTick, knife);
        if (free < MathF.Min(BendMetres, knife.RangeLeft))
        {
            // The figures were last drawn before this tick moved the targets: one step more than the knife has ticks to fly.
            var steps = MathF.Ceiling(free / perTick) + 1f;
            var hit = knife.Position + (knife.Direction * free);
            if ((MetAt(targets, hit, steps, 0.02f) ?? MetAt(targets, hit, steps, knife.Width.Enemies + 0.02f)) is { } met
                && figures.InTheLastPicture(met.Id) is { } figure)
            {
                var point = hit - (MovedInThisTick(met) * steps);
                var at = knife.Position + way.BesideAt(way.Length) + point - hit;
                if (KnifeSeat.Find(figure, Hit(point, knife.Direction, way.Length + free, before, at)) is { } seat)
                {
                    way.Aside = seat.Point - point;
                    return (free, way.Aside);
                }
            }
        }

        return (perTick, Vector3.Zero);
    }

    // A knife that hits at `point` in the rules and is drawn at `at`, on the way to `aside` of that point; when it is as good as there, along `direction` as in the rules.
    private static KnifeHit Hit(Vector3 point, Vector3 direction, float flown, Vector3 aside, Vector3 at)
    {
        var ahead = point + aside - at;
        return new KnifeHit(point, direction, flown, point + aside, Vector3.Dot(ahead, direction) > 0.2f ? Vector3.Normalize(ahead) : direction);
    }

    // The target that will have `point` in one of its bodies, or no more than `within` metres outside, when it has moved on `steps` ticks.
    private ITarget? MetAt(List<ITarget> targets, Vector3 point, float steps, float within)
    {
        foreach (var target in targets)
        {
            if (!target.IsHittable || target.Deflects)
            {
                continue;
            }

            var place = point - (MovedInThisTick(target) * (steps - 1f));
            foreach (var body in target.ShotBodies)
            {
                if (body.Contains(place, within))
                {
                    return target;
                }
            }
        }

        return null;
    }

    // How far `target` has moved since the last tick these trails saw; nothing for one they see for the first time.
    private Vector3 MovedInThisTick(ITarget target) =>
        _stood.TryGetValue(target.Id, out var stood) ? target.Body.Position - stood : Vector3.Zero;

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
    /// <paramref name="freeAhead"/> says how many metres a thing that is at a point now and flies in a direction
    /// (length 1), so many metres each tick, has free from there before something stops it, as far as that is known
    /// now (null: not known). It is asked every tick for each thing still on its run out of a hand (issue #842): if
    /// the answer has changed, the run bends towards the new end from where the thing was drawn when this tick began -
    /// a little every tick instead of all in the last one. Without it, or if it was wrong to the end, the thing still
    /// arrives where it really hits: it comes in from where it was drawn over the stretch of that last tick.
    /// </summary>
    public void Step(IEnumerable<(int Id, Vector3 Previous, Vector3 Position)> flying, Func<Vector3, Vector3, float, float?>? freeAhead = null)
    {
        ArgumentNullException.ThrowIfNull(flying);

        // The trails that ended earlier run on at the pace their thing had, until nothing of them is left.
        foreach (var way in _ended)
        {
            way.RunOut();
            way.EndedAs = _shown ? null : way.EndedAs;
        }

        _shown = false;

        _ended.RemoveAll(way => way.PreviousLead - Look.Behind - Look.Length >= way.Length);

        var seen = new HashSet<int>();
        foreach (var (id, previous, position) in flying)
        {
            seen.Add(id);
            if (_flying.TryGetValue(id, out Way? way) && Vector3.Distance(way.Last, position) <= FlightTrail.Shortest)
            {
                // It stands where it stood - the world did not go on. Still the same thing on the same way.
                way.Stand();
                continue;
            }

            if (way is not null && Vector3.Distance(way.Last, previous) > FlightTrail.Shortest)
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

            way.Fly(Turns(id), position, freeAhead);
        }

        foreach (var id in _flying.Keys.Where(id => !seen.Contains(id)).ToList())
        {
            var way = _flying[id];
            way.Fly(Turns(id), null, null);
            way.EndedAs = id;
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
            ? new TrailHead(FlightTrail.PointAt(way.Points, head) + way.BesideAt(head), way.Drawn(direction, head), way.Length - head, way.ShareAt(head))
            : null;
    }

    /// <summary>The pieces of every trail between the last two ticks (<paramref name="alpha"/> 0 to 1).</summary>
    public IReadOnlyList<TrailPiece> Pieces(float alpha)
    {
        var pieces = new List<TrailPiece>();
        foreach (var way in _flying.Values.Concat(_ended))
        {
            pieces.AddRange(FlightTrail.Pieces(way.Points, way.LeadAt(alpha), Look, way.Bends, way.BesideAt));
        }

        return pieces;
    }

    private IEnumerable<TrailTurn> Turns(int id) => _turns.Where(turn => turn.Id == id);

    // The way of one thing as it really flew, and how far along it the thing is (Lead) and was a tick ago (PreviousLead).
    private sealed class Way(TrailLook look, Vector3 start)
    {
        private readonly List<Vector3> _points = [start];

        // Where the thing is drawn beside the start of its way and the direction it was thrown in (both known with the
        // first stretch: only then has the throw a direction), and how it comes from there onto the way: `_run` are
        // the corners of that run, in rising order - metres along the way and the share of the offset left there,
        // straight in between, from the whole offset at 0 metres to nothing at the last corner. If what was foreseen
        // at the throw holds, these two are all; every time it changes, the run gets a corner (RunInto).
        private readonly List<(float At, float Share)> _run = [];
        private Vector3 _hand;
        private Vector3 _thrown;
        private float _pace;

        // How it leaves its line for its seat in a figure (issue #1875): metres along the way and how far beside it there,
        // straight in between, nothing before the first corner. Empty for most.
        private readonly List<(float At, Vector3 Beside)> _bend = [];
        private readonly List<float> _bends = [];

        public IReadOnlyList<Vector3> Points => _points;

        /// <summary>Where the thing really was at the end of the last tick.</summary>
        public Vector3 Last { get; private set; } = start;

        public float Length { get; private set; }

        public float Lead { get; private set; }

        public float PreviousLead { get; private set; }

        /// <summary>How far beside the point where it will hit in the rules this way is to end, as last foreseen (issue #1875).</summary>
        public Vector3 Aside { get; set; }

        /// <summary>The number of the thing whose way ended since the last picture; null for a way in flight or one that ended earlier.</summary>
        public int? EndedAs { get; set; }

        /// <summary>
        /// Where the last straight stretch of this way began, in metres along it: with the last tick, or where it glanced off in that.
        /// With the tick before, if somebody walked into the thing and it flew nothing in the last one.
        /// </summary>
        public float StretchStart { get; private set; }

        /// <summary>The point of the way where its last stretch began.</summary>
        public Vector3 Before => _points.Count > 1 ? _points[^2] : Last;

        /// <summary>
        /// Where the thing ended on its line, flying along <paramref name="direction"/>: one that only grazed somebody was put on their
        /// body (issue #1028), which is beside it.
        /// </summary>
        public Vector3 EndOnLine(Vector3 direction) => Before + (direction * Vector3.Dot(Last - Before, direction));

        public float LeadAt(float alpha) => PreviousLead + ((Lead - PreviousLead) * Math.Clamp(alpha, 0f, 1f));

        /// <summary>Where along the way the run out of the hand or the bend into a figure has a corner or ends - in rising order.</summary>
        public IReadOnlyList<float> Bends => _bends;

        // One tick of flight: over `turns` to `position`, or - without one - to the end of the way. Afterwards the run
        // out of the hand ends where this tick says it must: in a point an event named, or where `freeAhead` now
        // foresees the first hit.
        public void Fly(IEnumerable<TrailTurn> turns, Vector3? position, Func<Vector3, Vector3, float, float?>? freeAhead)
        {
            PreviousLead = Lead;
            var turned = false;
            foreach (var turn in turns)
            {
                var before = Length;
                Add(turn.Point);
                turned = true;

                // In stone on its line. In a figure where it was drawn towards: EndAt says where it sits there, but nobody asks
                // for the seat of a knife whose hit was deadly.
                if (Length > before)
                {
                    BendTo(Length, turn.IntoFigure is { } into && Aside != Vector3.Zero ? EndOnLine(into) + Aside - Last : Vector3.Zero);
                }

                if (IsOnRun(Length) && Length - PreviousLead > FlightTrail.Shortest)
                {
                    RunInto(PreviousLead, Length);
                }
            }

            if (position is { } now)
            {
                Add(now);
            }

            Lead = Length;
            _pace = MathF.Max(_pace, Lead - PreviousLead);
            if (!IsOnRun(Lead))
            {
                return;
            }

            if (turned)
            {
                ComeInAtOnce();
            }
            else if (position is not null && freeAhead is not null)
            {
                Foresee(freeAhead);
            }
        }

        public void RunOut()
        {
            PreviousLead = Lead;
            Lead += _pace;
        }

        // A tick in which the thing did not move: it is where it was.
        public void Stand() => PreviousLead = Lead;

        /// <summary>How far beside its way the thing is drawn when it has come <paramref name="lead"/> metres along it.</summary>
        public Vector3 BesideAt(float lead) => (_hand * ShareAt(lead)) + BentAt(lead);

        /// <summary>
        /// From where the thing was drawn when its last stretch began its way bends, to be <paramref name="aside"/> beside it at
        /// <paramref name="end"/> metres: what is drawn of this tick bends, nothing jumps.
        /// </summary>
        public void BendTo(float end, Vector3 aside)
        {
            if (end - StretchStart <= FlightTrail.Shortest || (_bend.Count == 0 && aside == Vector3.Zero))
            {
                return;
            }

            var beside = BentAt(StretchStart);
            if (aside == Vector3.Zero && beside == Vector3.Zero && _bend[^1].Beside == Vector3.Zero)
            {
                return;   // back on its line already; the corners behind it are still those of its trail
            }

            while (_bend.Count > 0 && _bend[^1].At >= StretchStart)
            {
                _bend.RemoveAt(_bend.Count - 1);   // they lie in order; a predicate would be new memory in every picture
            }
            _bend.Add((StretchStart, beside));
            _bend.Add((end, aside));
            FindBends();
        }

        /// <summary>
        /// The direction the thing is drawn along at <paramref name="lead"/> metres, where its way has the direction
        /// <paramref name="ofWay"/>: on the run out of the hand along that run, afterwards along the way. At a bend of
        /// the run the direction that leads to it.
        /// </summary>
        public Vector3 Drawn(Vector3 ofWay, float lead)
        {
            var drawn = ofWay;
            for (var i = 1; i < _run.Count; i++)
            {
                if (lead <= _run[i].At)
                {
                    var perMetre = (_run[i - 1].Share - _run[i].Share) / (_run[i].At - _run[i - 1].At);
                    drawn -= _hand * perMetre;
                    break;
                }
            }

            for (var i = 1; i < _bend.Count; i++)
            {
                if (lead <= _bend[i].At)
                {
                    drawn += lead > _bend[i - 1].At ? (_bend[i].Beside - _bend[i - 1].Beside) / (_bend[i].At - _bend[i - 1].At) : Vector3.Zero;
                    break;
                }
            }

            return drawn == ofWay ? ofWay : Vector3.Normalize(drawn);
        }

        /// <summary>The share of the offset at the hand that is left at <paramref name="lead"/> metres: 1 at 0, 0 behind the run.</summary>
        public float ShareAt(float lead)
        {
            lead = MathF.Max(lead, 0f);
            for (var i = 1; i < _run.Count; i++)
            {
                if (lead < _run[i].At)
                {
                    var (from, to) = (_run[i - 1], _run[i]);
                    return to.Share + ((from.Share - to.Share) * (to.At - lead) / (to.At - from.At));
                }
            }

            return 0f;
        }

        // How far beside its line the thing is for its seat in a figure, `lead` metres along the way.
        private Vector3 BentAt(float lead)
        {
            for (var i = 0; i < _bend.Count; i++)
            {
                if (lead <= _bend[i].At)
                {
                    return i == 0
                        ? Vector3.Zero
                        : Vector3.Lerp(_bend[i - 1].Beside, _bend[i].Beside, (lead - _bend[i - 1].At) / (_bend[i].At - _bend[i - 1].At));
                }
            }

            return _bend.Count > 0 ? _bend[^1].Beside : Vector3.Zero;
        }

        private void FindBends()
        {
            _bends.Clear();
            foreach (var (at, _) in _run)
            {
                _bends.Add(at);
            }

            foreach (var (at, _) in _bend)
            {
                _bends.Add(at);
            }

            _bends.Sort();
        }

        // Whether a thing `lead` metres along the way is still drawn beside it.
        private bool IsOnRun(float lead) => _run.Count > 0 && lead < _run[^1].At;

        // From `from` metres on the run goes straight to nothing at `to` metres; up to `from` it stays as it was drawn.
        private void RunInto(float from, float to)
        {
            var share = ShareAt(from);
            _run.RemoveAll(corner => corner.At >= from);
            _run.Add((from, share));
            _run.Add((to, 0f));
            FindBends();
        }

        // What `freeAhead` foresees now, from where the thing is: if the first hit is not where the run ends, the run
        // goes there from where the thing was drawn when this tick began - what is drawn of this tick bends, nothing
        // jumps. Never beyond TrailLook.Converge; if it is not known, the run stays as it is.
        private void Foresee(Func<Vector3, Vector3, float, float?> freeAhead)
        {
            var free = freeAhead(Last, _thrown, Lead - PreviousLead) ?? (_run[^1].At - Lead);
            var end = MathF.Min(Lead + MathF.Max(free, 0f), look.Converge);
            if (MathF.Abs(end - _run[^1].At) > FlightTrail.Shortest)
            {
                RunInto(PreviousLead, end);
            }
        }

        // An event of this tick named a point, the thing is past it or in it, and the run was not brought in there:
        // the event came with (almost) no stretch after the tick began. A thing that flew on in this tick comes in
        // over the stretch it flew - it does not jump. One that flew nothing has nothing to come in on: then the
        // whole run goes from the hand into the point, so at least its trail ends where it sticks.
        private void ComeInAtOnce()
        {
            if (Lead - PreviousLead > FlightTrail.Shortest)
            {
                RunInto(PreviousLead, Lead);
            }
            else if (Lead > FlightTrail.Shortest)
            {
                RunInto(0f, Lead);
            }
        }

        private void Add(Vector3 point)
        {
            Last = point;
            var stretch = Vector3.Distance(_points[^1], point);
            if (stretch <= FlightTrail.Shortest)
            {
                return;
            }

            if (_points.Count == 1)
            {
                _thrown = (point - _points[0]) / stretch;
                _hand = FlightTrail.FromHand(look, _thrown);
                if (_hand != Vector3.Zero && look.Converge > FlightTrail.Shortest)
                {
                    _run.Add((0f, 1f));
                    _run.Add((look.Converge, 0f));
                    FindBends();
                }
            }

            _points.Add(point);
            StretchStart = Length;
            Length += stretch;
        }
    }
}
