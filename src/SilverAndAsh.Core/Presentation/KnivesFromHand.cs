using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// A thrown knife begins where the hand held it (issue #1459): in the picture it leaves the fingers at the same place, the
/// same size and in the same turn, and goes over into its own flight (<see cref="ThrowingKnivesPose.Flying"/>): onto its
/// line before the trail behind it can be seen, into its turn on the first metres - always before the run out of the hand
/// ends (<see cref="TrailHead.Beside"/>), so it arrives where it really hits, without a step to the side. Kept by a view;
/// no game state.
/// </summary>
public sealed class KnivesFromHand
{
    /// <summary>On a free way the knife has gone over into the turn of its flight after this many metres.</summary>
    public const float TurnMetres = 2.5f;

    /// <summary>On a free way the knife flies on the line of its trail after this many metres: from there on the trail is drawn.</summary>
    public static float AsideMetres => FlightTrail.Knife.Clear;

    // What the hand had over the start of the flight: the way to the side and the turn. Null: not out of a hand in the picture.
    private readonly Dictionary<int, (Vector3 Aside, Quaternion Turned)?> _begun = [];

    /// <summary>
    /// The knife as it is drawn, from its file into the world. <paramref name="head"/> is where it is on its way,
    /// <paramref name="held"/> the knife as the hand of its thrower holds it at rest (from its file into the world, as it
    /// is drawn) and <paramref name="eye"/> the eyes that see it - read when the knife is first drawn; null if that hand is
    /// not in the picture.
    /// </summary>
    public Matrix4x4 Place(ThrownKnife knife, TrailHead head, Matrix4x4? held, Vector3 eye)
    {
        ArgumentNullException.ThrowIfNull(knife);
        var rangeLeft = knife.RangeLeft + head.StillToFly;
        var flying = ThrowingKnivesPose.Flying(head.Point, head.Direction, rangeLeft);
        if (!_begun.TryGetValue(knife.Id, out var begun))
        {
            _begun[knife.Id] = begun = head.Beside > 0f && held is { } inHand
                ? Begin(ThrowingKnivesPose.Flying(head.Point - (head.Direction * (knife.Range - rangeLeft)), head.Direction, knife.Range), inHand, eye)
                : null;
        }

        var turnShare = HandShare(head.Beside, TurnMetres);
        if (begun is not var (aside, turned) || turnShare <= 0f)
        {
            return flying;
        }

        Matrix4x4.Decompose(flying, out var size, out var turn, out var place);
        return Matrix4x4.CreateScale(size) *
            Matrix4x4.CreateFromQuaternion(Quaternion.Slerp(Quaternion.Identity, turned, turnShare) * turn) *
            Matrix4x4.CreateTranslation(place + (aside * HandShare(head.Beside, AsideMetres)));
    }

    /// <summary>Forgets the knives that are no longer in <paramref name="flying"/>.</summary>
    public void Keep(IReadOnlyList<ThrownKnife> flying)
    {
        ArgumentNullException.ThrowIfNull(flying);
        foreach (var id in _begun.Keys.Where(id => flying.All(knife => knife.Id != id)).ToList())
        {
            _begun.Remove(id);
        }
    }

    /// <summary>
    /// How much of the hand is still in the picture of the knife with <paramref name="beside"/> of its run ahead: 1 in the
    /// hand, 0 in its own flight, which it reaches after <paramref name="metres"/> of a free way.
    /// </summary>
    public static float HandShare(float beside, float metres)
    {
        var u = Math.Clamp((1f - beside) * FlightTrail.Knife.Converge / metres, 0f, 1f);
        return 1f - (u * u * (3f - (2f * u)));
    }

    // A knife in flight is drawn larger than the one in the hand. Seen from the eye it is the same picture if it is as much
    // farther away as it is larger: from there it begins.
    private static (Vector3 Aside, Quaternion Turned)? Begin(Matrix4x4 start, Matrix4x4 held, Vector3 eye)
    {
        if (!Matrix4x4.Decompose(held, out var heldSize, out var heldTurn, out var heldPlace) ||
            !Matrix4x4.Decompose(start, out var size, out var turn, out var place))
        {
            return null;
        }

        var inPicture = eye + ((heldPlace - eye) * (size.X / heldSize.X));
        return (inPicture - place, heldTurn * Quaternion.Inverse(turn));
    }
}
