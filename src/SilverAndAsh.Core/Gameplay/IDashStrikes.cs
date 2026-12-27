using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// What the dash of a player does to the breakable props in its way (issue #1737). The player only knows how their body
/// moves; the props belong to the world, which strikes them in the very part of the move that meets them.
/// </summary>
internal interface IDashStrikes
{
    /// <summary>
    /// <paramref name="player"/>, dashing with <paramref name="velocity"/> over the ground, would come to
    /// <paramref name="feet"/>: hits every prop that would stop them there. Returns the level as it stands afterwards.
    /// </summary>
    Level Aside(Player player, Vector3 feet, Vector3 velocity);

    /// <summary>
    /// The dash of <paramref name="player"/> up or down was stopped at <paramref name="feet"/>: hits every prop that did it.
    /// Returns whether one of them is gone, so that the dash can go on.
    /// </summary>
    bool UpOrDown(Player player, Vector3 feet);
}
