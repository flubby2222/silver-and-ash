using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Aim help for melee blows (issue #1029, an experiment for the playtest): a blow that met nobody may still take ONE enemy
/// that stands just outside the cone of the weapon - <see cref="MeleeAssistBalance.ExtraAngle"/> degrees beside it or
/// <see cref="MeleeAssistBalance.ExtraRange"/> metres beyond its reach. It asks <see cref="MeleeStrike"/> with that wider
/// cone, so whatever stops a blow there stops it here. It turns nobody's view, and it holds for the swing of one player.
/// Who calls it decides when the blow has met nobody, and gives the helped blow no weak spot.
/// </summary>
public static class MeleeAssist
{
    /// <summary>
    /// The enemy the help takes for a swing from <paramref name="eye"/> in <paramref name="direction"/> (length 1) with
    /// <paramref name="weapon"/>, or null: of all that can take the blow, the one nearest to where the player looks (by
    /// angle), then the nearer one, then the lower number. Never a dead one, one that cannot be hit or one the blow would
    /// bounce off.
    /// </summary>
    public static ITarget? Pick(
        Level level, Vector3 eye, Vector3 direction, IEnumerable<ITarget> targets, MeleeBalance weapon, MeleeAssistBalance assist)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(weapon);
        ArgumentNullException.ThrowIfNull(assist);
        if (assist.ExtraAngle <= 0f && assist.ExtraRange <= 0f)
        {
            return null;
        }

        // The angle of a cone is its full width: the extra goes to every side.
        var wider = weapon with { Angle = weapon.Angle + (2f * assist.ExtraAngle), Range = weapon.Range + assist.ExtraRange };
        var forward = Vector3.Normalize(direction);
        return targets.OfType<IEnemy>()   // a training dummy is no enemy
            .Where(enemy => !enemy.IsDead && enemy.IsHittable && !enemy.Deflects
                && MeleeStrike.Hits(level, eye, forward, enemy.Body, wider))
            .OrderByDescending(enemy => Vector3.Dot(forward, Vector3.Normalize(Middle(eye, enemy) - eye)))
            .ThenBy(enemy => Vector3.Distance(eye, Middle(eye, enemy)))
            .ThenBy(enemy => enemy.Id)
            .FirstOrDefault();
    }

    // The point of the enemy's middle line nearest to the eyes in height - the one the cone is asked about.
    private static Vector3 Middle(Vector3 eye, IEnemy enemy)
    {
        var body = enemy.Body;
        return body.Position with { Y = Math.Clamp(eye.Y, body.Position.Y, body.Position.Y + body.Height) };
    }
}
