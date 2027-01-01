using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Where a knife that hits a figure goes into its drawn skin (issue #1875): in <paramref name="Part"/>, at
/// <paramref name="Point"/>; <paramref name="Inward"/> (length 1) leads into the figure there.
/// </summary>
public readonly record struct KnifeSeat(int Part, Vector3 Point, Vector3 Inward)
{
    /// <summary>The line of the knife is looked along so far beyond the point where it met the body of the rules (metres): through the thickest figure.</summary>
    public const float Ahead = 2f;

    /// <summary>... and at most so far before it, where the drawn figure reaches out of that body (an arm, a crossbow).</summary>
    public const float Before = 0.5f;

    /// <summary>The blade goes into the skin at most so far from straight (degrees): a knife that only grazed is seen to stick, not to lie on it.</summary>
    public const float MostSlantDegrees = 50f;

    // From the point where the blade goes in to the end of the handle, and how far behind that the thrower's view of it is kept clear (metres).
    private const float Outside = 0.24f;
    private const float View = 1.2f;

    /// <summary>
    /// The seat in <paramref name="figure"/> of a knife that hit at <paramref name="point"/> (on the body of the rules)
    /// flying along <paramref name="direction"/> (length 1): where its line first goes through the drawn skin, and if it goes
    /// past it, the skin nearest to it. It looks back no further than the knife has <paramref name="flown"/>. Null without a skin.
    /// </summary>
    public static KnifeSeat? Find(DrawnFigure figure, Vector3 point, Vector3 direction, float flown = Before)
    {
        ArgumentNullException.ThrowIfNull(figure);
        if (figure.Skin is not { } skin)
        {
            return null;
        }

        var from = point - (direction * Math.Clamp(flown, 0f, Before));
        var to = point + (direction * Ahead);
        return (skin.Crossed(figure.Frames, from, to) ?? skin.Nearest(figure.Frames, from, to)) is { } found
            ? new KnifeSeat(found.Part, found.Point, found.Inward)
            : null;
    }

    /// <summary>
    /// The knife <paramref name="id"/>, which flew along <paramref name="direction"/>, in this seat of <paramref name="figure"/>,
    /// from its file into the world. Its handle hangs as in stone (<see cref="ThrowingKnivesPose.Stuck"/>), but the blade goes
    /// through the very point of the skin; where another part of the figure would hide the handle it hangs to the other side
    /// or not at all.
    /// </summary>
    public Matrix4x4 PoseIn(DrawnFigure figure, Vector3 direction, int id)
    {
        ArgumentNullException.ThrowIfNull(figure);
        var into = Steepened(Hanging(direction, id), Inward);
        if (!IsSeen(figure, into, direction))
        {
            var otherSide = Steepened(Hanging(direction, id + 1), Inward);
            var straight = Steepened(direction, Inward);
            into = IsSeen(figure, otherSide, direction) ? otherSide : IsSeen(figure, straight, direction) ? straight : into;
        }

        return ThrowingKnivesPose.Flying(Point + (into * ThrowingKnivesPose.ThrownStuckDepth), into, 0f);
    }

    // The way the blade points when the knife sticks in stone.
    private static Vector3 Hanging(Vector3 direction, int id) =>
        Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, ThrowingKnivesPose.Stuck(Vector3.Zero, direction, id)));

    // Whether the handle of a knife that goes in along `into` is outside the figure, and in view from where it came.
    private bool IsSeen(DrawnFigure figure, Vector3 into, Vector3 direction)
    {
        var (near, end) = (Point - (into * 0.01f), Point - (into * Outside));
        var middle = (near + end) / 2f;
        return figure.Skin!.Crossed(figure.Frames, near, end) is null
            && figure.Skin.Crossed(figure.Frames, end, end - (direction * View)) is null
            && figure.Skin.Crossed(figure.Frames, middle, middle - (direction * View)) is null;
    }

    // `direction`, turned towards `inward` if it is more than MostSlantDegrees away from it.
    private static Vector3 Steepened(Vector3 direction, Vector3 inward)
    {
        var most = MostSlantDegrees * MathF.PI / 180f;
        var aside = direction - (inward * Vector3.Dot(direction, inward));
        return Vector3.Dot(direction, inward) >= MathF.Cos(most) || aside.LengthSquared() < 1e-8f
            ? direction
            : Vector3.Normalize((inward * MathF.Cos(most)) + (Vector3.Normalize(aside) * MathF.Sin(most)));
    }
}

/// <summary>
/// How a knife came to the figure it hit, in the picture: it was drawn towards <paramref name="Point"/> along
/// <paramref name="Direction"/> (length 1), after <paramref name="Flown"/> metres.
/// </summary>
public readonly record struct KnifeHit(Vector3 Point, Vector3 Direction, float Flown);

/// <summary>A knife as it is drawn in a figure: from its file into the world (<paramref name="Pose"/>) and where it goes into the skin.</summary>
public readonly record struct SeatedKnife(Matrix4x4 Pose, Vector3 Point);

/// <summary>
/// The knives that stick in figures, as the picture shows them (issue #1875): each sits in the drawn skin of the part it
/// hit and goes with that part - with the limb, the throw of a hit, the tremble and the hit-stop. Where Core has the knife
/// (<see cref="StuckKnife.Point"/>) stays what it is. Kept by a view; no game state.
/// </summary>
public sealed class StuckKnifeSeats(DrawnFigures figures)
{
    // Per knife: the part it sits in, and the knife and its point in the space of that part.
    private readonly Dictionary<int, (int Part, Matrix4x4 InPart, Vector3 Point)> _seats = [];
    private readonly List<int> _gone = [];

    /// <summary>
    /// <paramref name="knife"/> as it sits in the figure it hit, or null if it sticks in stone or
    /// the figure is not drawn in this picture. The first time it is asked for it gets its seat (<see cref="KnifeSeat.Find"/>):
    /// on the way it was drawn on (<paramref name="hit"/>, <see cref="FlightTrails.HitOf"/>), or else on its line in the rules.
    /// </summary>
    public SeatedKnife? Of(StuckKnife knife, KnifeHit? hit = null)
    {
        ArgumentNullException.ThrowIfNull(knife);
        if (knife.TargetId is not { } id || figures.InThisPicture(id) is not { } figure)
        {
            return null;
        }

        if (!_seats.TryGetValue(knife.Id, out var seat))
        {
            var came = hit ?? new KnifeHit(knife.Point, knife.Direction, KnifeSeat.Before);
            if (KnifeSeat.Find(figure, came.Point, came.Direction, came.Flown) is not { } found
                || !Matrix4x4.Invert(figure.Frames[found.Part], out var intoPart))
            {
                return null;
            }

            _seats[knife.Id] = seat = (
                found.Part, found.PoseIn(figure, knife.Direction, knife.Id) * intoPart, Vector3.Transform(found.Point, intoPart));
        }

        var frame = figure.Frames[seat.Part];
        return new SeatedKnife(seat.InPart * frame, Vector3.Transform(seat.Point, frame));
    }

    /// <summary>Once per tick: forgets the knives that are not among <paramref name="stuck"/> any more.</summary>
    public void Keep(IReadOnlyList<StuckKnife> stuck)
    {
        ArgumentNullException.ThrowIfNull(stuck);
        _gone.Clear();
        foreach (var id in _seats.Keys)
        {
            if (!Contains(stuck, id))
            {
                _gone.Add(id);
            }
        }

        foreach (var id in _gone)
        {
            _seats.Remove(id);
        }

        static bool Contains(IReadOnlyList<StuckKnife> knives, int id)
        {
            for (var i = 0; i < knives.Count; i++)
            {
                if (knives[i].Id == id)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
