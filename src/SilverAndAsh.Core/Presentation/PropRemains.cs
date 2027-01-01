using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How the remains of a broken prop are turned beside a wall. A round prop turns its broken side to the one who broke it;
/// one whose pieces reach further than it stands from a wall would leave some of them in that wall, so beside one it turns
/// straight out from it instead (issue #1867).
/// </summary>
public static class PropRemains
{
    /// <summary>How far from its middle the pieces of a broken prop reach, for the kinds that are turned out from a wall.</summary>
    public static IReadOnlyDictionary<PropKind, float> Reaches { get; } = new Dictionary<PropKind, float>
    {
        [PropLibrary.Jug] = 0.48f,
    };

    private static readonly (int X, int Z)[] Sides = [(-1, 0), (1, 0), (0, -1), (0, 1)];

    /// <summary>
    /// The turn about the upright axis, in radians, that points the front of the broken model away from the wall within
    /// reach of <paramref name="prop"/> (out of a corner between two); null if it has no reach or no wall is that near.
    /// </summary>
    public static float? TurnFromWall(Level level, Prop prop)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(prop);
        if (!Reaches.TryGetValue(prop.Kind, out var reach))
        {
            return null;
        }

        var away = Vector2.Zero;
        foreach (var (x, z) in Sides)
        {
            var there = prop.Centre + (new Vector2(x, z) * reach);
            if (level.CellAt(new Vector3(there.X, 0f, there.Y)).IsSolid)
            {
                away -= new Vector2(x, z);
            }
        }

        return away == Vector2.Zero ? null : MathF.Atan2(away.X, away.Y);
    }
}
