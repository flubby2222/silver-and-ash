using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// A player's dash hits the breakable props it runs into (issue #1737), as a blow would: each once per dash, for
/// <see cref="PropsBalance.DashDamage"/> hits. One that breaks does not slow the dash, one that holds stops it as ever.
/// A dodge and the enemies hit nothing.
/// </summary>
public sealed partial class GameWorld : IDashStrikes
{
    // A dash that loses less of its speed than this share to a prop only slides along it.
    private const float GrazingShare = 0.01f;

    // How close the feet are to the top (or the head to the bottom) of the prop that stopped them there: rounding.
    private const float StoppedAt = 0.001f;

    Level IDashStrikes.Aside(Player player, Vector3 feet, Vector3 velocity)
    {
        // One after the other: one that holds keeps the body off what stands behind it, as a column does.
        var held = HeldBack(player, feet);
        while (NextInTheWay(player, held, velocity) is { } piece)
        {
            StrikeWithDash(player, piece, held);
            held = HeldBack(player, feet);
        }

        return Level;
    }

    bool IDashStrikes.UpOrDown(Player player, Vector3 feet)
    {
        var before = Level;
        DashInto(player, feet, prop => HasStopped(prop, feet, player.CollisionHeight));
        return Level != before;
    }

    // Hits every standing prop that is `met`, the lower ones first: what stands on one that breaks falls and is not hit.
    private void DashInto(Player player, Vector3 feet, Func<Prop, bool> met)
    {
        var pieces = _props
            .Where(piece => piece.IsStanding && piece.Prop.Kind.Breaks && !player.PropsDashedInto.Contains(piece.Id) && met(piece.Prop))
            .OrderBy(piece => piece.Prop.Foot).ThenBy(piece => piece.Id)
            .ToList();
        foreach (var piece in pieces.Where(piece => piece.IsStanding))
        {
            StrikeWithDash(player, piece, feet);
        }
    }

    private void StrikeWithDash(Player player, PropPiece piece, Vector3 feet)
    {
        player.PropsDashedInto.Add(piece.Id);
        var spot = WhereTheBodyMeets(piece.Prop, feet, player.CollisionHeight);
        for (var hit = 0; hit < Balance.Props.DashDamage && piece.IsStanding; hit++)
        {
            StrikeProp(piece, spot, player.DashHeading, weapon: null, player);
        }
    }

    // The prop a body at `feet` met first of those this dash has not hit yet: the lowest, then the one it is deepest in.
    private PropPiece? NextInTheWay(Player player, Vector3 feet, Vector3 velocity) => _props
        .Where(piece => piece.IsStanding && piece.Prop.Kind.Breaks && !player.PropsDashedInto.Contains(piece.Id)
            && WouldSlow(piece.Prop, feet, velocity, player.CollisionHeight))
        .OrderBy(piece => piece.Prop.Foot).ThenByDescending(piece => DepthIn(piece.Prop, feet, player.CollisionHeight))
        .ThenBy(piece => piece.Id)
        .FirstOrDefault();

    // Where the props that held against this dash keep the body.
    private Vector3 HeldBack(Player player, Vector3 feet)
    {
        var velocity = Vector3.Zero;
        foreach (var piece in _props.Where(piece => piece.IsStanding && player.PropsDashedInto.Contains(piece.Id)))
        {
            piece.Prop.PushOut(ref feet, ref velocity, BodySizes.Player.Radius, player.CollisionHeight, BodySizes.Player.StepHeight);
        }

        return feet;
    }

    private static float DepthIn(Prop prop, Vector3 feet, float height)
    {
        var (outside, velocity) = (feet, Vector3.Zero);
        prop.PushOut(ref outside, ref velocity, BodySizes.Player.Radius, height, stepHeight: 0f);
        return Vector3.Distance(outside, feet);
    }

    // Whether the prop takes speed from a body there. A low one counts too, although the dash could step onto it (#1420):
    // from the air almost every crate is such a step.
    private static bool WouldSlow(Prop prop, Vector3 feet, Vector3 velocity, float height)
    {
        var slowed = velocity;
        return prop.PushOut(ref feet, ref slowed, BodySizes.Player.Radius, height, stepHeight: 0f)
            && (velocity - slowed).Length() > GrazingShare * velocity.Length();
    }

    // Whether the body stands on the prop, or its head touches the bottom.
    private static bool HasStopped(Prop prop, Vector3 feet, float height) =>
        MathF.Abs(prop.TopUnder(feet, BodySizes.Player.Radius, StoppedAt) - feet.Y) < StoppedAt
        || MathF.Abs(prop.BottomOver(feet, BodySizes.Player.Radius, height) - (feet.Y + height)) < StoppedAt;

    // On the surface of the prop, halfway up the part of it the body runs into.
    private static Vector3 WhereTheBodyMeets(Prop prop, Vector3 feet, float height)
    {
        var low = MathF.Max(feet.Y, prop.Foot);
        var high = MathF.Min(feet.Y + height, prop.Top);
        return PropStrike.Nearest(prop, feet with { Y = (low + high) / 2f });
    }
}
