using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>Attacks that bounce off a target that takes nothing right now (<see cref="ITarget.Deflects"/>, issue #1584).</summary>
public sealed partial class GameWorld
{
    // A shot met the target at `point`, flying in `direction`.
    private void Deflect(ITarget target, int playerId, WeaponKind weapon, Vector3 point, Vector3 direction) =>
        _events.Add(new AttackDeflected(target.Id, playerId, weapon, point, Deflection.Normal(target.Body, point, direction)) { Place = point });

    // A blow from `origin` landed: it bounces off where it met the body.
    private void DeflectBlow(ITarget target, Player attacker, WeaponKind weapon, Vector3 origin)
    {
        var (point, direction) = ContactOf(target.Body, origin);
        Deflect(target, attacker.Id, weapon, point, direction);
    }

    // A hit that counted has met the target at `point`, going in `direction`: if its guard took most of it, the picture says so.
    private void SayGuarded(ITarget target, Player attacker, WeaponKind weapon, Vector3 point, Vector3 direction)
    {
        if (GuardAgainst(target, Weapons.ForDamage(weapon), attacker) < 1f)
        {
            _events.Add(new HitGuarded(target.Id, attacker.Id, weapon, point, Deflection.Normal(target.Body, point, direction)) { Place = point });
        }
    }

    // Where a blow from `origin` meets a target, and which way it goes on, level: where the target's body faces the
    // attacker, at the height it was swung from.
    private static (Vector3 Point, Vector3 Direction) ContactOf(CylinderBody body, Vector3 origin)
    {
        var height = Math.Clamp(origin.Y, body.Position.Y, body.Position.Y + body.Height);
        var axis = new Vector3(body.Position.X, height, body.Position.Z);
        var towards = Deflection.Normal(body, origin, origin - axis);
        return (axis + (towards * body.Radius), -towards);
    }
}

/// <summary>Which way the surface of a target faces where something bounces off it.</summary>
internal static class Deflection
{
    /// <summary>
    /// Level and away from the axis of <paramref name="body"/>, the target's, through <paramref name="point"/>. On the axis itself: back
    /// against <paramref name="direction"/>.
    /// </summary>
    public static Vector3 Normal(CylinderBody body, Vector3 point, Vector3 direction)
    {
        var away = point - body.Position;
        away.Y = 0f;
        if (away.LengthSquared() < 1e-6f)
        {
            away = new Vector3(-direction.X, 0f, -direction.Z);
        }

        return away.LengthSquared() < 1e-6f ? Vector3.UnitZ : Vector3.Normalize(away);
    }
}
