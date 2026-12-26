using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>Attacks that bounce off a target that takes nothing right now (<see cref="ITarget.Deflects"/>, issue #1584).</summary>
public sealed partial class GameWorld
{
    // A shot met the target at `point`, flying in `direction`.
    private void Deflect(ITarget target, int playerId, WeaponKind weapon, Vector3 point, Vector3 direction) =>
        _events.Add(new AttackDeflected(target.Id, playerId, weapon, point, Deflection.Normal(target, point, direction)) { Place = point });

    // A blow from `origin` landed: it bounces off where it met the body.
    private void DeflectBlow(ITarget target, Player attacker, WeaponKind weapon, Vector3 origin)
    {
        var (point, direction) = ContactOf(target, origin);
        Deflect(target, attacker.Id, weapon, point, direction);
    }

    // Where a blow from `origin` meets the target, and which way it goes on, level: where the target's body faces the
    // attacker, at the height it was swung from.
    private static (Vector3 Point, Vector3 Direction) ContactOf(ITarget target, Vector3 origin)
    {
        var body = target.Body;
        var height = Math.Clamp(origin.Y, body.Position.Y, body.Position.Y + body.Height);
        var axis = new Vector3(body.Position.X, height, body.Position.Z);
        var towards = Deflection.Normal(target, origin, origin - axis);
        return (axis + (towards * body.Radius), -towards);
    }
}

/// <summary>Which way the surface of a target faces where something bounces off it.</summary>
internal static class Deflection
{
    /// <summary>
    /// Level and away from the axis of the target's body, through <paramref name="point"/>. On the axis itself: back
    /// against <paramref name="direction"/>.
    /// </summary>
    public static Vector3 Normal(ITarget target, Vector3 point, Vector3 direction)
    {
        var away = point - target.Body.Position;
        away.Y = 0f;
        if (away.LengthSquared() < 1e-6f)
        {
            away = new Vector3(-direction.X, 0f, -direction.Z);
        }

        return away.LengthSquared() < 1e-6f ? Vector3.UnitZ : Vector3.Normalize(away);
    }
}
