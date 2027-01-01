namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The rule for players who are higher up than the enemy (issue #1780): whoever stands is hit, whoever jumps gets away.
/// An attack one can jump over must not turn a chair into a safe place. So it is not the height above the enemy that
/// counts but the height above the surface the player stands on or has left last (<see cref="Player.LastStoodAt"/>):
/// on a prop the same jump at the same moment gets out of the way as on the floor. Falling off an edge is no jump.
/// </summary>
internal static class RaisedStand
{
    /// <summary>
    /// Whether an attack of an enemy on <paramref name="enemyFloor"/> reaches up to <paramref name="player"/>: the surface is at
    /// most <see cref="RaisedStandBalance.Reach"/> above that floor, and the player less than <paramref name="strikeHeight"/>
    /// above the surface - as high as the attack strikes on the floor. Only up and down; how far away, the enemy checks itself.
    /// </summary>
    public static bool IsStruck(Player player, float enemyFloor, float strikeHeight, RaisedStandBalance values) =>
        player.LastStoodAt - enemyFloor <= values.Reach && player.Position.Y - player.LastStoodAt < strikeHeight;
}
