using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The way a bolt of the crossbow skeleton takes (issue #334): from the crossbow, which is lower than its eyes, in front of
/// them and to one side, to the chest of a player. What it sees it need not hit: a corner or the mirrors of a teleporter can
/// stop the bolt and leave the line between the eyes free.
/// </summary>
internal static class CrossbowBoltLine
{
    // It aims at this share of a player's height.
    private const float AimsAt = 0.65f;

    /// <summary>
    /// Where the bolt starts if the skeleton stands at <paramref name="position"/> and looks along <paramref name="facing"/>
    /// (length 1). Close to a wall the crossbow would reach into the stone, and close to a grille
    /// through it, although it sees what is behind (issue #1475): then the bolt starts at its chest.
    /// </summary>
    public static Vector3 Origin(Level level, Vector3 position, Vector3 facing)
    {
        var chest = position + new Vector3(0f, BodySizes.CrossbowSkeleton.MuzzleHeight, 0f);
        var muzzle = chest + (facing * BodySizes.CrossbowSkeleton.MuzzleForward)
            + (new Vector3(facing.Z, 0f, -facing.X) * BodySizes.CrossbowSkeleton.MuzzleSide);
        return LineOfSight.IsClearForShots(level, chest, muzzle) ? muzzle : chest;
    }

    /// <summary>The point of <paramref name="target"/> it aims at.</summary>
    public static Vector3 Goal(Player target) => target.Position + new Vector3(0f, target.Body.Height * AimsAt, 0f);

    /// <summary>
    /// True if a bolt of <paramref name="radius"/> shot from <paramref name="position"/> at <paramref name="target"/> gets
    /// there: nothing stops it (<see cref="LineOfSight.IsClearForShots"/>, as in its flight), neither from the middle of the
    /// crossbow nor from its edges - and not from up to <paramref name="spare"/> metres to either side, for a skeleton that
    /// is still going to that position. It looks straight at the target then, as it does when it shoots.
    /// </summary>
    public static bool IsFree(Level level, Vector3 position, Player target, float radius, float spare = 0f)
    {
        var look = (target.Position - position) with { Y = 0f };
        if (look.LengthSquared() < 0.0001f)
        {
            return true;
        }

        var facing = Vector3.Normalize(look);
        var origin = Origin(level, position, facing);
        var goal = Goal(target);

        // It is there when it touches his body, not in the middle of it: he may stand right beside a mirror.
        var length = Vector3.Distance(origin, goal);
        var end = Vector3.Lerp(origin, goal, MathF.Max(0f, 1f - ((target.Body.Radius + radius) / MathF.Max(length, 0.01f))));
        var left = new Vector3(facing.Z, 0f, -facing.X);
        if (!Passes(Vector3.Zero) || !Passes(new Vector3(0f, radius, 0f)) || !Passes(new Vector3(0f, -radius, 0f)))
        {
            return false;
        }

        // Close together, so that nothing thin stands unseen between two of the lines.
        for (var aside = radius; aside <= radius + spare + 0.001f; aside += radius)
        {
            if (!Passes(left * aside) || !Passes(-left * aside))
            {
                return false;
            }
        }

        return true;

        bool Passes(Vector3 shift) =>
            !LineOfSight.IsInsideGeometry(level, origin + shift) && LineOfSight.IsClearForShots(level, origin + shift, end);
    }
}
