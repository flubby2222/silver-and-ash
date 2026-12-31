using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The loot of the crypt wardens (issues #1304, #1546): rolled when a warden dies, but it comes into the world only when
/// it falls from his belt, <see cref="WardenLootDelayTicks"/> later, beside his body.
/// </summary>
public sealed partial class GameWorld
{
    /// <summary>So many ticks after its death the loot of a crypt warden appears: in its death he is down on his knees then.</summary>
    public const int WardenLootDelayTicks = 38;

    private readonly List<WardenLoot> _wardenLoot = [];

    /// <summary>
    /// He always leaves silver and blood vials (<see cref="DropsBalance.CryptWardenVialsMin"/> to Max), and a key with <see cref="KeysBalance.CryptWardenChance"/>.
    /// All three come from the loot's own random generator, rolled at once: the wait shifts no later roll. Whether the rolled
    /// key still comes is decided when the loot falls (<see cref="MayGiveChanceKey"/>, issue #1811).
    /// </summary>
    private void HoldWardensLoot(CryptWarden warden)
    {
        // Seen in the tick it died, its event is still there; died after this step of the tick before, it is not.
        var died = _events.Any(e => e is CryptWardenDied dead && dead.WardenId == warden.Id) ? Ticks : Ticks - 1;
        var silver = _lootRandom.Next(Balance.Silver.CryptWardenMin, Balance.Silver.CryptWardenMax + 1);
        var vials = _lootRandom.Next(Balance.Drops.CryptWardenVialsMin, Balance.Drops.CryptWardenVialsMax + 1);
        var key = _lootRandom.NextDouble() < Balance.Keys.CryptWardenChance;
        _wardenLoot.Add(new WardenLoot(warden.Id, died + WardenLootDelayTicks, warden.Position, warden.Facing, silver, vials, key));
    }

    /// <summary>Lays down the loot whose time has come.</summary>
    private void LayWardensLoot()
    {
        foreach (var loot in _wardenLoot.Where(loot => Ticks >= loot.DueAt))
        {
            LayDown(loot);
        }

        _wardenLoot.RemoveAll(loot => Ticks >= loot.DueAt);
    }

    private void LayDown(WardenLoot loot)
    {
        // The key lies in the last place, so without it (the level's cap, issue #1811) the other pieces lie as with it.
        var key = loot.Key && MayGiveChanceKey;
        var pieces = (loot.Silver > 0 ? 1 : 0) + loot.Vials + (key ? 1 : 0);
        var places = CryptWardenLootPlacement.Places(Level, loot.Position, loot.Facing, pieces);
        var (next, firstLoot, firstPickup) = (0, _nextLootId, _nextPickupId);
        if (loot.Silver > 0)
        {
            Drop(LootKind.Silver, loot.Silver, places[next++]);
        }

        for (var i = 0; i < loot.Vials; i++)
        {
            Drop(ConsumableKind.BloodVial, places[next++]);
        }

        if (key)
        {
            Drop(LootKind.Key, 1, places[next]);
        }

        _events.Add(new CryptWardenLootFell(
            loot.WardenId, loot.Position, loot.Facing,
            [.. Enumerable.Range(firstLoot, _nextLootId - firstLoot)],
            [.. Enumerable.Range(firstPickup, _nextPickupId - firstPickup)]));
    }

    private readonly record struct WardenLoot(int WardenId, long DueAt, Vector3 Position, Vector3 Facing, int Silver, int Vials, bool Key);
}
