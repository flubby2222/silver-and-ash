using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>
/// What the fight bot knows of the props in a room (issue #1443): that nobody walks through a crate, that the way leads
/// round it, and that the head of an enemy shows above a barrel which hides his middle. The straight ways of the
/// <see cref="Pathfinder"/> know walls and floors only. In a level without props every answer is as if it was not asked.
/// </summary>
internal static class FightProps
{
    // A way that only grazes a prop, by less than this, passes it.
    private const float Graze = 0.001f;

    // How high up its body an enemy is looked at above a prop (share of its height): the head.
    private const float HeadShare = 0.9f;

    /// <summary>
    /// True if no prop stands in the straight way of the player from <paramref name="from"/> to <paramref name="to"/>. One
    /// he leans against bars only the ways into it.
    /// </summary>
    public static bool LetPass(Level level, Vector3 from, Vector3 to)
    {
        var (start, end) = (Flat(from), Flat(to));
        foreach (var prop in level.Props)
        {
            if (prop.WayRoundBox(from.Y, BodySizes.Player.Height, BodySizes.Player.StepHeight) is not { } box)
            {
                continue;
            }

            var growth = MathF.Min(BodySizes.Player.Radius, box.Outside(start)) - Graze;
            if (growth >= -Graze && box.Entry(start, end, growth) is not null)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True if a prop leaves the player, whose feet are <paramref name="feet"/> high, no room to stand at <paramref name="spot"/>.</summary>
    public static bool Fill(Level level, Vector2 spot, float feet) => level.Props.Any(prop =>
        prop.WayRoundBox(feet, BodySizes.Player.Height, BodySizes.Player.StepHeight) is { } box && box.Outside(spot) < BodySizes.Player.Radius - Graze);

    /// <summary>Where to walk to get from <paramref name="from"/> to <paramref name="to"/>: past the corner of a prop in the way, as the enemies do.</summary>
    public static Vector3 Around(Level level, Vector3 from, Vector3 to) => level.Props.Count == 0
        ? to
        : BoxDetour.Around(level, from, to, BodySizes.Player.Radius, BodySizes.Player.Height, BodySizes.Player.StepHeight);

    /// <summary>
    /// The point of <paramref name="enemy"/> that shows from <paramref name="eye"/>: its middle, or its head where a prop
    /// hides the middle. Null if neither does. What hides stops bullets, too: a shot at this point meets no prop.
    /// </summary>
    public static Vector3? PointInSight(Level level, Vector3 eye, ITarget enemy)
    {
        var middle = Middle(enemy);
        if (LineOfSight.IsClear(level, eye, middle))
        {
            return middle;
        }

        var head = enemy.Body.Position + new Vector3(0f, enemy.Body.Height * HeadShare, 0f);
        return level.Props.Count > 0 && LineOfSight.IsClear(level, eye, head) ? head : null;
    }

    /// <summary>Where to aim at <paramref name="enemy"/>: what of it is in sight, else its middle.</summary>
    public static Vector3 AimAt(Level level, Vector3 eye, ITarget enemy) => PointInSight(level, eye, enemy) ?? Middle(enemy);

    /// <summary>
    /// The nearest prop that can be broken within <paramref name="reach"/> of the body of a player at <paramref name="from"/>
    /// who walks towards <paramref name="to"/>, or null.
    /// </summary>
    public static Prop? BreakableInTheWay(Level level, Vector3 from, Vector3 to, float reach)
    {
        var (start, way) = (Flat(from), Flat(to) - Flat(from));
        return level.Props
            .Where(prop => prop.Kind.Breaks && Vector2.Dot(prop.Centre - start, way) > 0f
                && prop.WayRoundBox(from.Y, BodySizes.Player.Height, BodySizes.Player.StepHeight) is { } box && box.Outside(start) < BodySizes.Player.Radius + reach)
            .MinBy(prop => Vector2.Distance(prop.Centre, start));
    }

    private static Vector3 Middle(ITarget enemy) => enemy.Body.Position + new Vector3(0f, enemy.Body.Height / 2f, 0f);

    private static Vector2 Flat(Vector3 value) => new(value.X, value.Z);
}
