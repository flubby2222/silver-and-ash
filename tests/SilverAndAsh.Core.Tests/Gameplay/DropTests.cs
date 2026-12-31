using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #484: silver, keys and consumables come into the world one way each - what lies on the floor and what the
/// events announce are the same, piece for piece.
/// </summary>
public class DropTests
{
    /// <summary>
    /// Every killed enemy drops a consumable, silver and a key. The cap on the keys of a level (issue #1811,
    /// <see cref="KeyCapTests"/>) is put out of the way: the map has no lock.
    /// </summary>
    private static readonly Balance EverythingDrops = Balance.Default with
    {
        Drops = Balance.Default.Drops with { GhoulChance = 1f, BatChance = 1f },
        Silver = Balance.Default.Silver with { GhoulChance = 1f, BatChance = 1f },
        Keys = Balance.Default.Keys with { EnemyChance = 1f, MaxAboveLocks = 100 },
    };

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Every_dropped_piece_is_announced_once_with_its_id_amount_and_place(int seed)
    {
        // Ghouls only: they die on the floor, so nothing falls after the drop. The player stands two cells away.
        var world = new GameWorld(LevelParser.Parse("P.GGG\n..GGG"), seed, EverythingDrops);
        foreach (var ghoul in world.Ghouls)
        {
            ghoul.TakeDamage(10_000, []);
        }

        var events = Run(world, PlayerInput.None, 1);

        var lying = world.Loot.Select(loot => loot.Kind == LootKind.Silver
                ? (GameEvent)new SilverDropped(loot.Id, loot.Amount, loot.Position)
                : new KeyDropped(loot.Id, loot.Position))
            .Concat(world.Pickups.Select(pickup => new PickupDropped(pickup.Id, pickup.Kind, pickup.Position)))
            .ToList();
        var announced = events.Where(e => e is SilverDropped or KeyDropped or PickupDropped).ToList();

        Assert.Equal(6, world.SilverPiles.Count);
        Assert.Equal(6, world.Loot.Count(loot => loot.Kind == LootKind.Key));
        Assert.Equal(6, world.Pickups.Count);
        Assert.Equal(lying.Count, announced.Count);
        Assert.Equal(lying.ToHashSet(), announced.ToHashSet());
    }
}
