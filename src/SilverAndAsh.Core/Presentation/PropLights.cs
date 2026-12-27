using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The lights and flames of props as one sees them (issue #1446). The world takes a prop and its light away in the tick
/// of the blow that breaks it, but the eye sees the blow arrive only <see cref="PropImpact.DelayTicks"/> later: until then
/// the piece still stands, burns and shines. An instance, because it keeps the level it made last: a level that stays the
/// same object is not built anew for the shader.
/// </summary>
public sealed class PropLights
{
    /// <summary>
    /// A piece that burns takes this much of the room's lights, its own included: right under its flames wax and iron would
    /// turn white and swallow them (accepted trial piece #1419).
    /// </summary>
    public const float OwnShare = 0.4f;

    /// <summary>And it counts how it faces a light less by this much (<see cref="RoomLightLook.Wrap"/>).</summary>
    public const float OwnWrap = 0.7f;

    private Level? _from;
    private Level? _seen;
    private List<RoomLight> _lingering = [];

    /// <summary>True while the flames on <paramref name="piece"/> are seen at <paramref name="tick"/>.</summary>
    public static bool Burns(PropPiece piece, long tick, Balance balance)
    {
        ArgumentNullException.ThrowIfNull(piece);
        ArgumentNullException.ThrowIfNull(balance);
        return piece.Prop.Kind.Light is not null && (piece.IsStanding || IsNotYetSeenBroken(piece, tick, balance));
    }

    /// <summary>
    /// <see cref="GameWorld.Level"/> with the lights of the pieces that are broken but not yet seen to break; the level
    /// itself when there are none.
    /// </summary>
    public Level Seen(GameWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        var lingering = world.Props
            .Where(piece => piece.Prop.Kind.Light is not null && IsNotYetSeenBroken(piece, world.Ticks, world.Balance))
            .Select(piece => piece.Prop.Light!.Value)
            .ToList();
        if (lingering.Count == 0)
        {
            return world.Level;
        }

        if (!ReferenceEquals(world.Level, _from) || !lingering.SequenceEqual(_lingering))
        {
            (_from, _lingering) = (world.Level, lingering);
            _seen = world.Level.WithLights([.. world.Level.Lights(), .. lingering]);
        }

        return _seen!;
    }

    private static bool IsNotYetSeenBroken(PropPiece piece, long tick, Balance balance) =>
        piece.Condition == PropCondition.Broken
        && piece.HitBy is { } weapon
        && tick < piece.HitTick + PropImpact.DelayTicks(weapon, balance);
}
