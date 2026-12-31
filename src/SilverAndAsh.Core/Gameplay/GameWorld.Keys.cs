using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// How many keys a level gives (issue #1811): the sure ones of the loot plan (<see cref="LootPlan.GuaranteedKeys"/>)
/// always, and keys by chance only as long as the level stays within its locks plus
/// <see cref="KeysBalance.MaxAboveLocks"/>. It is one count for the whole level, so for all its players: every key that
/// came into the world, lying, taken or used up. Keys a player brought along are not part of it, and the next level is a
/// new world that counts anew.
/// </summary>
public sealed partial class GameWorld
{
    private int _keysGiven;

    // The sure keys still to come: those of the combat rooms not cleared yet.
    private int SureKeysToCome =>
        _rooms.Where(room => !room.IsCleared).Sum(room => _guaranteedKeys.GetValueOrDefault(room.Index));

    /// <summary>
    /// The one rule for every key by chance: the level may give one more if the keys it gave and the sure ones still to
    /// come stay below the cap with it - so a key by chance never takes the place of a sure one.
    /// </summary>
    private bool MayGiveChanceKey =>
        _keysGiven + SureKeysToCome - LootPlan.Locks(_chestPlan, _doorPlan) < Balance.Keys.MaxAboveLocks;

    /// <summary>
    /// Drops a key by chance at <paramref name="place"/>, or nothing at all if the level has no room for one. The roll for
    /// it is made before, so the cap changes no other loot and no later roll.
    /// </summary>
    private void DropChanceKey(Vector3 place)
    {
        if (MayGiveChanceKey)
        {
            Drop(LootKind.Key, 1, place);
        }
    }
}
