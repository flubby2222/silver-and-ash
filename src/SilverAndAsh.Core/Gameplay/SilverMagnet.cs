using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Whom silver flies to (issue #1041, provisional co-op rule): the nearest living player, the one with the smaller id
/// at equal distance. A dead player is never a target, so a piece changes its target when its player dies on the way.
/// </summary>
internal static class SilverMagnet
{
    /// <summary>The living player nearest to <paramref name="from"/>, or null when nobody lives.</summary>
    public static Player? Nearest(Vector3 from, IEnumerable<Player> players)
    {
        ArgumentNullException.ThrowIfNull(players);
        return players
            .Where(player => !player.IsDead)
            .OrderBy(player => Vector3.DistanceSquared(from, player.Position))
            .ThenBy(player => player.Id)
            .FirstOrDefault();
    }
}
