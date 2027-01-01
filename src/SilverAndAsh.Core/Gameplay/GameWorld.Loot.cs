using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The loot of this world: what lies in the level (consumables, silver, keys, equipment), what the dead and Gorm drop,
/// and how players take it. Moved out of GameWorld.cs and GameWorld.Interaction.cs unchanged (issue #1164); the lists of
/// dummies and ghouls moved on to GameWorld.Combat.cs.
/// </summary>
public sealed partial class GameWorld
{
    /// <summary>Consumables lying in the level (taken ones are removed after each tick).</summary>
    public IReadOnlyList<Pickup> Pickups => _pickups;

    /// <summary>
    /// Blood vials lying in rooms already discovered - the map shows them, so a vial left behind is easy to find again.
    /// Hand-made levels have no rooms and so no map.
    /// </summary>
    public IEnumerable<Pickup> KnownBloodVials => _pickups.Where(pickup =>
        pickup.Kind == ConsumableKind.BloodVial
        && RoomAt(pickup.Position) is { IsDiscovered: true });

    /// <summary>
    /// Unopened chests in rooms already discovered that are there to see - one that still waits under the floor for
    /// its room to be cleared is not (yet), an opened one no longer. The map shows them with their tier and lock.
    /// </summary>
    public IEnumerable<Chest> KnownChests => _chests.Where(chest =>
        !chest.IsOpen
        && chest.RiseFraction > 0f
        && RoomAt(chest.Position) is { IsDiscovered: true });

    /// <summary>Silver and keys lying in the level (taken ones are removed after each tick).</summary>
    public IReadOnlyList<Loot> Loot => _loot;

    /// <summary>Equipment lying in the level - weapons and items, in the order they came there. Taken with F (#317).</summary>
    public IReadOnlyList<EquipmentDrop> EquipmentDrops => _equipmentDrops;

    /// <summary>The weapons among <see cref="EquipmentDrops"/> - e.g. dropped from an inventory (#193).</summary>
    public IReadOnlyList<WeaponDrop> WeaponDrops => _equipmentDrops.OfType<WeaponDrop>().ToList();

    /// <summary>The silver among <see cref="Loot"/>.</summary>
    public IReadOnlyList<Loot> SilverPiles => _loot.Where(loot => loot.Kind == LootKind.Silver).ToList();

    /// <summary>
    /// Every enemy that died since the last tick gets exactly one chance to drop a consumable (its own chance from
    /// <see cref="DropsBalance"/>, rolled with the world's random generator; the crypt warden is the exception: it
    /// rolls everything with the loot's generator, see <c>HoldWardensLoot</c>) and may drop silver
    /// (<see cref="SilverBalance"/>) and a key (<see cref="KeysBalance"/>), both rolled with the loot's own random
    /// generator. Everything appears where it died - the crypt warden's a little later and beside it. Keys and silver come from the dead and from cleared rooms, never from
    /// chests (issue #1304): an ordinary enemy drops no key, an elite ghoul and the crossbow skeleton their own chance, the crypt warden its sure share.
    /// A key that was rolled only comes if the level may still give one (<see cref="MayGiveChanceKey"/>, issue #1811).
    /// </summary>
    private void DropFromTheDead()
    {
        foreach (var ghoul in _ghouls.Where(ghoul => ghoul.IsDead && ghoul.SummonedBy is null && _dropsRolled.Add(ghoul.Id)))
        {
            MaybeDrop(Balance.Drops.GhoulChance, ghoul.Position);
            MaybeDropSilver(Balance.Silver.GhoulChance, Balance.Silver.GhoulMin, Balance.Silver.GhoulMax, ghoul.Position);
            MaybeDropKey(ghoul.KeyChance, ghoul.Position);
        }

        foreach (var warden in _wardens.Where(warden => warden.IsDead && _dropsRolled.Add(warden.Id)))
        {
            HoldWardensLoot(warden);
        }

        LayWardensLoot();

        foreach (var bat in _bats.Where(bat => bat.IsDead && _dropsRolled.Add(bat.Id)))
        {
            MaybeDrop(Balance.Drops.BatChance, bat.Position);
            MaybeDropSilver(Balance.Silver.BatChance, Balance.Silver.BatMin, Balance.Silver.BatMax, bat.Position);
            MaybeDropKey(Balance.Keys.EnemyChance, bat.Position);
        }

        DropFromTheSkeletons();
    }

    /// <summary>
    /// Once Gorm is dead: a big silver pile, a blood vial and a piece of equipment where he fell (decision record 0007).
    /// He rolls Epic or Vampiric (decision record 0008); a weapon he owes may come from a tier above (issue #1799).
    /// </summary>
    private void DropGormsLoot()
    {
        if (_gorm is not { IsDead: true } || _gormLootDropped)
        {
            return;
        }

        _gormLootDropped = true;
        LayGormDown();
        var places = BossLootPlacement.Places(
            Level, BossCells, _gorm.Position, _gorm.Facing, Balance.Gorm.VialDistance, _gorm.CorpseSlide);
        Drop(LootKind.Silver, _lootRandom.Next(Balance.Gorm.SilverMin, Balance.Gorm.SilverMax + 1), places.Silver);
        Drop(ConsumableKind.BloodVial, places.Vial);

        // The tier and the draw come from the loot pool's own generator; the tier is already rolled, so no bonus.
        var tier = LootPool.Roll(Balance.Gorm.EquipmentVampiricChance) ? ItemTier.Vampiric : ItemTier.Epic;
        // Issue #974: the kind is not rolled - a weapon if none has dropped in this run yet, else an item; the plan may name
        // it (issue #1042). A weapon he owes comes from the next tier up if the rolled one has none left (issue #1799: the
        // hunting axe is the only Epic weapon, and Sirius' Relief may have given it); with no weapon from the rolled tier
        // up he gives an item.
        var item = _lootGuarantee.GormItem ?? _weaponDropped;
        DropEquipment(LootPool.Draw(tier, mayRise: false, item: item, exact: _lootGuarantee.GormItem is not null || !item), Balance.Gorm.ExtraSilver, places.Equipment);
        if (_lootGuarantee.GormSecondItem is { } second)
        {
            // Both kinds missing outside the secret rooms (issue #1042): a second piece, of the other kind.
            DropEquipment(LootPool.Draw(tier, mayRise: false, item: second, exact: true), Balance.Gorm.ExtraSilver, places.SecondEquipment);
        }
    }

    // Where a dead Gorm comes to lie, fixed while his room is still shut: before the loot, and before the rooms clear
    // for one who died after it in this tick (burning).
    private void LayGormDown() => _gorm?.LayDown(Level, BossCells);

    /// <summary>Gap between Gorm's piece and the staircase's box; see <see cref="BossLootPlacement.StairsClearance"/>.</summary>
    public const float StairsClearance = BossLootPlacement.StairsClearance;

    /// <summary>Gap between Gorm's loot and a standing column; see <see cref="BossLootPlacement.ColumnClearance"/>.</summary>
    public const float ColumnClearance = BossLootPlacement.ColumnClearance;

    // The boss room's cells for BossLootPlacement, or null in a level without a boss room.
    private IReadOnlySet<(int X, int Z)>? BossCells => _rooms.FirstOrDefault(room => room.Kind == RoomKind.Boss)?.Cells;

    /// <summary>
    /// With <paramref name="chance"/>, drops a pile worth between <paramref name="min"/> and <paramref name="max"/>
    /// (both included) - nothing for 0.
    /// </summary>
    private void MaybeDropSilver(float chance, int min, int max, Vector3 position)
    {
        if (_lootRandom.NextDouble() >= chance)
        {
            return;
        }

        Drop(LootKind.Silver, _lootRandom.Next(min, max + 1), position);
    }

    /// <summary>With <paramref name="chance"/>, drops one key by chance at <paramref name="position"/> (<see cref="DropChanceKey"/>).</summary>
    private void MaybeDropKey(float chance, Vector3 position)
    {
        if (_lootRandom.NextDouble() < chance)
        {
            DropChanceKey(position);
        }
    }

    /// <summary>
    /// The one way silver and keys come into the world (issue #484): the loot is made, laid at <paramref name="place"/>
    /// and announced with its event - nothing for an <paramref name="amount"/> of 0 or less. Loot laid with the level
    /// (<see cref="Lay"/>) is no drop and has no event.
    /// </summary>
    internal void Drop(LootKind kind, int amount, Vector3 place)
    {
        if (amount <= 0)
        {
            return;
        }

        _events.Add(Dropped(Add(kind, amount, place)));
    }

    /// <summary>
    /// Puts loot into the level, dropped or laid with it. Every key that comes into the world passes here and is counted
    /// (issue #1811).
    /// </summary>
    private Loot Add(LootKind kind, int amount, Vector3 place)
    {
        var loot = new Loot(_nextLootId++, kind, amount, place);
        _loot.Add(loot);
        if (kind == LootKind.Key)
        {
            _keysGiven += amount;
        }

        return loot;
    }

    /// <summary>The event that announces dropped <paramref name="loot"/>: a new kind of loot is one more line here.</summary>
    private static GameEvent Dropped(Loot loot) => loot.Kind switch
    {
        LootKind.Silver => new SilverDropped(loot.Id, loot.Amount, loot.Position),
        LootKind.Key => new KeyDropped(loot.Id, loot.Position),
        _ => throw new ArgumentOutOfRangeException(nameof(loot), loot.Kind, "No event for this kind of loot."),
    };

    /// <summary>
    /// The one way a consumable comes into the world (issue #484): the pickup is made, laid at <paramref name="place"/>
    /// and announced with <see cref="PickupDropped"/>.
    /// </summary>
    private void Drop(ConsumableKind kind, Vector3 place)
    {
        var pickup = new Pickup(_nextPickupId++, kind, place);
        _pickups.Add(pickup);
        _events.Add(new PickupDropped(pickup.Id, kind, place));
    }

    /// <summary>
    /// A cleared room may leave a key, on the floor cell nearest to its middle - and leaves at least as many as the loot
    /// plan holds for it (issue #974). The chance is rolled either way, so the plan shifts no later roll. A rolled key is
    /// one of the planned ones; only in a room without any is it a key by chance, under the level's cap (issue #1811).
    /// </summary>
    private void MaybeDropKeyIn(RoomState room)
    {
        var (x, z) = PlacementMath.MiddleCell(room.Cells);
        var floor = Level.CellCenter(x, z);
        var rolled = _lootRandom.NextDouble() < Balance.Keys.RoomChance;
        var sure = _guaranteedKeys.GetValueOrDefault(room.Index);
        for (var i = 0; i < sure; i++)
        {
            Drop(LootKind.Key, 1, floor);
        }

        if (rolled && sure == 0)
        {
            DropChanceKey(floor);
        }
    }

    /// <summary>Loot falls to the floor; a living player who touches it takes it (always - nothing of value is wasted).</summary>
    private void MoveLoot()
    {
        foreach (var loot in _loot)
        {
            if (!FlySilver(loot))
            {
                loot.Fall(Level, Balance.Player.Gravity);
            }

            var taker = Players.FirstOrDefault(player => !player.IsDead && BodiesTouch(player.Body, loot.Body));
            if (taker is null)
            {
                continue;
            }

            loot.IsTaken = true;
            switch (loot.Kind)
            {
                case LootKind.Silver:
                    taker.AddSilver(loot.Amount);
                    _events.Add(new SilverTaken(loot.Id, taker.Id, loot.Amount));
                    break;
                case LootKind.Key:
                    taker.AddKeys(loot.Amount);
                    _events.Add(new KeyTaken(loot.Id, taker.Id));
                    break;
            }
        }

        _loot.RemoveAll(loot => loot.IsTaken);
    }

    /// <summary>
    /// Issue #1041: silver in a cleared room flies to the nearest living player (<see cref="SilverMagnet"/>) once the
    /// delay is over, and keeps flying even when it leaves the room. Returns false when this piece does not fly.
    /// </summary>
    private bool FlySilver(Loot loot)
    {
        var starts = loot.Kind == LootKind.Silver && RoomAt(loot.Position) is { IsCleared: true } room
            && Ticks - room.ClearedAtTick >= SimulationClock.SecondsToTicks(Balance.Silver.CollectDelay);
        if (!loot.IsFlying && !starts)
        {
            return false;
        }

        if (SilverMagnet.Nearest(loot.Position, Players) is not { } target)
        {
            return false;
        }

        loot.FlyTowards(target.Position, Balance.Silver.FlySpeed * SimulationClock.SecondsPerTick);
        return true;
    }

    private void MaybeDrop(float chance, Vector3 position)
    {
        if (_random.NextDouble() >= chance)
        {
            return;
        }

        // Which consumable: a second roll, only for a drop (so a kill without a drop costs one number, as before).
        var kind = _random.NextDouble() < Balance.Drops.ConsecratedAmmoShare ? ConsumableKind.ConsecratedAmmo : ConsumableKind.BloodVial;
        Drop(kind, position);
    }

    /// <summary>
    /// Pickups fall to the floor; a living player who touches one takes it - if it does them any good
    /// (a blood vial stays lying while the player's health is full; consecrated ammunition is always taken).
    /// </summary>
    private void MovePickups()
    {
        foreach (var pickup in _pickups)
        {
            pickup.Fall(Level, Balance.Player.Gravity);
            var taker = Players.FirstOrDefault(player => !player.IsDead && BodiesTouch(player.Body, pickup.Body) && CanUse(player, pickup));
            if (taker is null)
            {
                continue;
            }

            pickup.IsTaken = true;
            _events.Add(new PickupTaken(pickup.Id, taker.Id, pickup.Kind));
            Use(taker, pickup);
        }

        _pickups.RemoveAll(pickup => pickup.IsTaken);
    }

    private static bool CanUse(Player player, Pickup pickup) => pickup.Kind switch
    {
        ConsumableKind.BloodVial => player.Health < player.MaxHealth,
        _ => true,
    };

    private void Use(Player player, Pickup pickup)
    {
        switch (pickup.Kind)
        {
            case ConsumableKind.BloodVial:
                player.Heal(player.VialHeal(Balance.BloodVial.Heal), _events);
                break;
            case ConsumableKind.ConsecratedAmmo:
                player.Consecrate(Balance.ConsecratedAmmo.Duration);
                break;
        }
    }

    /// <summary>Do two upright cylinders touch? (Close enough on the ground and overlapping in height.)</summary>
    private static bool BodiesTouch(CylinderBody a, CylinderBody b) =>
        new Vector2(a.Position.X - b.Position.X, a.Position.Z - b.Position.Z).Length() <= a.Radius + b.Radius
        && a.Position.Y <= b.Position.Y + b.Height
        && b.Position.Y <= a.Position.Y + a.Height;

    /// <summary>
    /// Lays <paramref name="piece"/> at <paramref name="place"/> - or, if the loot pool had nothing left
    /// (<paramref name="piece"/> is null), <paramref name="extraSilver"/> instead (decision record 0006); 0 = nothing
    /// (chests pass 0: they never give silver, issue #1304).
    /// </summary>
    private EquipmentDrop? DropEquipment(Equipment? piece, int extraSilver, Vector3 place)
    {
        if (piece is null)
        {
            Drop(LootKind.Silver, extraSilver, place);
            return null;
        }

        if (piece.Weapon is { } found)
        {
            WeaponEffects.RollFind(found);
            _weaponDropped = true;
        }

        return LayEquipment(piece, place);
    }

    // The piece itself comes to lie at the place and is announced.
    private EquipmentDrop LayEquipment(Equipment piece, Vector3 place)
    {
        EquipmentDrop drop = piece.Weapon is { } weapon
            ? new WeaponDrop(_nextEquipmentDropId++, weapon, place)
            : new ItemDrop(_nextEquipmentDropId++, piece.Item!.Value, place);
        _equipmentDrops.Add(drop);
        _events.Add(new EquipmentDropped(drop.Id, piece, place));
        return drop;
    }
}
