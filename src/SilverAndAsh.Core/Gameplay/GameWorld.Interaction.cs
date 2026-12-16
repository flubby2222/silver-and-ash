using System.Numerics;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// What a player uses with F (doors, the stairs, chests, equipment on the floor, the well) and what comes out of a
/// chest. Moved out of GameWorld.cs unchanged (issue #1164).
/// </summary>
public sealed partial class GameWorld
{
    /// <summary>
    /// What <paramref name="player"/> would use with F right now: the nearest usable thing they look at, within
    /// <see cref="ControlSettings.InteractionReach"/> and not behind a wall - or null. The HUD shows its prompt.
    /// </summary>
    public IInteractable? InteractionTarget(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        if (player.IsDead)
        {
            return null;
        }

        var eye = player.EyePosition;
        var direction = player.View.Forward;
        var reach = ControlSettings.InteractionReach;

        // A closed door is wall in Level, so the wall hit is its own front - a small margin lets it count.
        var wall = Raycast.AgainstLevel(Level, eye, direction, reach)?.Distance ?? float.MaxValue;
        IInteractable? nearest = null;
        var nearestDistance = float.MaxValue;
        foreach (var thing in Interactables.Where(thing => thing.CanInteract))
        {
            if (Raycast.AgainstBox(eye, direction, thing.BoxMin, thing.BoxMax) is { } distance
                && distance <= reach && distance <= wall + 0.01f && distance < nearestDistance)
            {
                nearest = thing;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    /// <summary>Everything that can be used with F: doors, chests, the stairs and equipment on the floor; people later.</summary>
    // The showroom's staircase is only on display: it is never offered (no level change there).
    private IEnumerable<IInteractable> Interactables =>
        _doors.Concat<IInteractable>(_chests).Concat(_equipmentDrops).Concat(_stairs is null || IsShowroom ? [] : [_stairs])
            .Concat(Well is null ? [] : [Well]);

    private void Interact(Player player)
    {
        switch (InteractionTarget(player))
        {
            case Door door when door.OfferFor(player).IsPossible:
                if (door.Kind == DoorKind.Locked)
                {
                    player.UseKey();
                    _events.Add(new DoorUnlocked(door.Id, player.Id));
                }

                OpenDoor(door, player);
                break;
            case Stairs stairs when stairs.CanInteract && !IsWon:
                IsWon = true;
                _events.Add(new StairsClimbed(player.Id));
                _events.Add(new RunWon());
                break;
            case Chest chest when chest.OfferFor(player).IsPossible:
                if (chest.IsLocked)
                {
                    player.UseKey();
                    chest.Unlock();
                    _events.Add(new ChestUnlocked(chest.Id, player.Id));
                }

                OpenChest(chest, player);
                break;
            case EquipmentDrop drop when drop.OfferFor(player).IsPossible:
                Take(drop, player);
                break;
            case WellOfSirius well:
                UseWell(well, player);
                break;
        }
    }

    // Provisional (issue #438): price, what it gives and the most throws are not decided - using the well spends it,
    // and a lucky throw (WellBalance.LuckChance, from the well's own seeded random numbers) is told but hands out nothing
    // yet (issue #815: the sounds hang on these two events). The luck has a generator of its own: a throw must not
    // shift what the fights roll afterwards.
    private void UseWell(WellOfSirius well, Player player)
    {
        if (!well.Use())
        {
            return;
        }

        _events.Add(new WellOfSiriusUsed(player.Id) { Place = well.Position });
        if (_wellRandom.NextDouble() < Balance.Well.LuckChance)
        {
            _events.Add(new WellOfSiriusGave(player.Id) { Place = well.Position });
        }
    }

    // Whoever takes a piece first gets it: it leaves the floor at once, so in online co-op a second player pressing F
    // in the same tick (later in the order of Players) finds nothing there any more. A weapon goes with its magazine into
    // a free ranged place, otherwise into the bag (issue #434); an item needs no place.
    private void Take(EquipmentDrop drop, Player taker)
    {
        if (!Receive(taker, drop.Piece, (drop as WeaponDrop)?.Ranged))
        {
            return;
        }

        _equipmentDrops.Remove(drop);
        _events.Add(new EquipmentTaken(drop.Id, taker.Id, drop.Piece, drop.Position)
        {
            Effect = drop.Piece.Weapon is { } kind ? WeaponEffects.Of(kind) : null,
        });
    }

    // The contents jump out towards the opener and fall to the floor in front of the chest - still in its cell, so
    // never into a wall: silver straight towards them, a blood vial a little to one side, equipment to the other.
    private void OpenChest(Chest chest, Player opener)
    {
        chest.Open();
        _events.Add(new ChestOpened(chest.Id, opener.Id, chest.Tier) { Place = chest.Position });

        var towards = FacingTowards(chest.Position, opener.Position);
        var lid = new Vector3(0f, Chest.Height, 0f);
        const float Out = 0.8f;
        Drop(LootKind.Silver, chest.Plan.Silver, chest.Position + (towards * Out) + lid);
        if (chest.Plan.HasBloodVial)
        {
            var side = Vector3.Transform(towards, Matrix4x4.CreateRotationY(MathF.PI / 5f));
            Drop(ConsumableKind.BloodVial, chest.Position + (side * Out) + lid);
        }

        // Equipment from the loot pool (decision record 0008), at least of the chest's tier - if the loot plan of the
        // run gave this chest some (issue #974). The draw comes from the pool's own generator, so silver, keys and
        // fights roll as before.
        if (_chestsWithEquipment.Contains(chest.Id))
        {
            var side = Vector3.Transform(towards, Matrix4x4.CreateRotationY(-MathF.PI / 5f));
            var kind = _lootGuarantee.ChestKinds.TryGetValue(chest.Id, out var isItem) ? isItem : (bool?)null;
            DropEquipment(LootPool.Draw(chest.Tier.LootTier(), item: kind, exact: kind is not null), chest.Plan.Silver, chest.Position + (side * Out) + lid);
        }
    }

    /// <summary>
    /// Lays <paramref name="piece"/> at <paramref name="place"/> - or, if the loot pool had nothing left
    /// (<paramref name="piece"/> is null), <paramref name="extraSilver"/> instead (decision record 0006).
    /// </summary>
    private void DropEquipment(Equipment? piece, int extraSilver, Vector3 place)
    {
        if (piece is null)
        {
            Drop(LootKind.Silver, extraSilver, place);
            return;
        }

        if (piece.Weapon is { } found)
        {
            WeaponEffects.RollFind(found);
            _weaponDropped = true;
        }

        EquipmentDrop drop = piece.Weapon is { } weapon
            ? new WeaponDrop(_nextEquipmentDropId++, weapon, place)
            : new ItemDrop(_nextEquipmentDropId++, piece.Item!.Value, place);
        _equipmentDrops.Add(drop);
        _events.Add(new EquipmentDropped(drop.Id, piece, place));
    }

    // A cleared combat room lets its chest rise from the floor.
    private void RaiseChestsIn(RoomState room)
    {
        foreach (var chest in _chests.Where(chest => chest.Plan.Room == room.Index && chest.StartRising()))
        {
            _events.Add(new ChestRose(chest.Id));
        }
    }
}
