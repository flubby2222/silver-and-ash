using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Where the loot of a dead crypt warden lies (issue #1546): beside him, front left as a player facing him sees it, where
/// his body does not come to lie and his staff is not - pure geometry over the level, no state, no random numbers. Every
/// piece lies on open floor at his height, so never in a wall, a column, a prop or a pit, and in sight of where he stood.
/// </summary>
public static class CryptWardenLootPlacement
{
    /// <summary>
    /// The places he drops from his belt, in the order of the pieces: metres to his side (x, as the model file has it) and
    /// ahead of him (z). There are as many as he can leave: silver, three vials, a key.
    /// </summary>
    public static IReadOnlyList<Vector3> Spots { get; } =
        [new(-1.25f, 0f, 0.8f), new(-1.3f, 0f, 0.55f), new(-1.15f, 0f, 1.45f), new(-1.35f, 0f, 1.1f), new(-1f, 0f, 0.45f)];

    /// <summary>Pieces keep at least this far apart, in metres.</summary>
    public const float PieceDistance = 0.25f;

    // The rounds searched when neither side of him is free, nearest to the spots first.
    private static readonly float[] Rounds = [1.4f, 1f, 1.8f, 0.6f];

    // The line of sight is checked at this height above the floor.
    private const float SightHeight = 0.5f;

    /// <summary><paramref name="local"/> (x to his side, z ahead) in the world, for a warden at <paramref name="position"/> looking along <paramref name="facing"/>.</summary>
    public static Vector3 ToWorld(Vector3 local, Vector3 position, Vector3 facing) =>
        position + (new Vector3(facing.Z, 0f, -facing.X) * local.X) + (facing * local.Z);

    /// <summary>
    /// The places of <paramref name="count"/> pieces of a warden that died at <paramref name="position"/> looking along
    /// <paramref name="facing"/>. Each piece takes its spot; where that is not free (a wall, a column, a prop, a pit), the same
    /// spot on his other side, then another free spot, then a place in a circle round him. Where nothing is free, it lies
    /// where he stood - he stood there, so it is open floor.
    /// </summary>
    public static IReadOnlyList<Vector3> Places(Level level, Vector3 position, Vector3 facing, int count)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var places = new List<Vector3>(count);
        for (var i = 0; i < count; i++)
        {
            places.Add(FirstFree(level, position, facing, i, places) ?? position);
        }

        return places;
    }

    private static Vector3? FirstFree(Level level, Vector3 position, Vector3 facing, int piece, IReadOnlyList<Vector3> lying)
    {
        foreach (var candidate in Candidates(position, facing, piece))
        {
            if (IsFree(level, position, candidate) && !lying.Any(other => Vector3.Distance(other, candidate) < PieceDistance))
            {
                return candidate;
            }
        }

        return null;
    }

    private static IEnumerable<Vector3> Candidates(Vector3 position, Vector3 facing, int piece)
    {
        var own = Spots[piece % Spots.Count];
        foreach (var spot in Spots.Prepend(own))
        {
            yield return ToWorld(spot, position, facing);
            yield return ToWorld(spot with { X = -spot.X }, position, facing);
        }

        foreach (var distance in Rounds)
        {
            for (var step = 0; step < 16; step++)
            {
                var angle = step * MathF.PI / 8f;
                yield return ToWorld(new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle)) * distance, position, facing);
            }
        }
    }

    private static bool IsFree(Level level, Vector3 death, Vector3 candidate) =>
        !BossLootPlacement.TouchesSolid(level, new Vector2(candidate.X, candidate.Z), BodySizes.Pickup.Radius)
        && BossLootPlacement.OnFloorOf(level, null, candidate, BodySizes.Pickup.Radius, death.Y)
        && LineOfSight.IsClear(level, death + new Vector3(0f, SightHeight, 0f), candidate + new Vector3(0f, SightHeight, 0f));
}
