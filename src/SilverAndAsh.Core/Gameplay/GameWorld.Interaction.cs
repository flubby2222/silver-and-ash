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

    // Internal: the tests drive a second player through it (co-op).
    internal void Interact(Player player)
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
            case WellOfSirius well when well.OfferFor(player).IsPossible:
                ThrowIntoWell(well, player);
                break;
        }
    }

    // Issue #438: the player pays, the well counts the throw and may give a piece. Everything a throw rolls comes from
    // the well's own generator (SeedStream.WellGifts): it must not shift what the fights, the chests or Gorm roll.
    private void ThrowIntoWell(WellOfSirius well, Player player)
    {
        player.SpendSilver(well.Price);
        var gift = DrawFromWell();
        well.Throw(player, gift);
        _events.Add(new WellOfSiriusUsed(player.Id, gift is not null, well.IsSpent ? 0 : well.ThrowsLeft) { Place = well.Position });
        if (gift is not null)
        {
            GiveFromWell(gift, well, player);
        }
    }

    // Hit, tier and kind are rolled at every throw, hit or not, so one throw always uses the same numbers.
    private Equipment? DrawFromWell()
    {
        var hit = _wellRandom.NextDouble() < Balance.Well.HitChance;
        var tier = ChestPlacement.PickTier(Balance.Well.Shares, ItemTier.Vampiric, _wellRandom);
        var item = _wellRandom.NextDouble() < Balance.Loot.ItemShare;
        return hit ? LootPool.DrawGift(tier, item, _wellRandom) : null;
    }

    // The piece is there from the throw, but rises out of the water first and can be taken once it rests at the rim
    // (WellThrowTiming.SettleTick). It is on top of the level's loot: it does not count as the run's first weapon
    // (Gorm's kind), and a weapon's effect is rolled with the well's generator, so the effects of later finds stay what
    // they were.
    private void GiveFromWell(Equipment gift, WellOfSirius well, Player player)
    {
        if (gift.Weapon is { } weapon)
        {
            WeaponEffects.RollFind(weapon, _wellRandom);
        }

        var drop = LayEquipment(gift, WellThrowTiming.RestPlace(well.Position, well.LastThrow!.Angle));
        drop.BeginReveal(chestId: -1, ticks: WellThrowTiming.SettleTick(gift.Tier));
        well.Holds(drop.Id);
        _events.Add(new WellOfSiriusGave(player.Id, drop.Id, gift) { Place = well.Position });
    }

    // Whoever takes a piece first gets it: it leaves the floor at once, so in online co-op a second player pressing F
    // in the same tick (later in the order of Players) finds nothing there any more. A weapon goes with its magazine into
    // a free ranged place (issue #434), and without one - a melee one always - into the hand (issue #1576); an item
    // needs no place.
    private void Take(EquipmentDrop drop, Player taker)
    {
        var swapped = drop is WeaponDrop full && !taker.HasRoomFor(full.Kind) ? full : null;
        if (swapped is null && !Receive(taker, drop.Piece, (drop as WeaponDrop)?.Ranged))
        {
            return;
        }

        _equipmentDrops.Remove(drop);
        _events.Add(new EquipmentTaken(drop.Id, taker.Id, drop.Piece, drop.Position)
        {
            Effect = drop.Piece.Weapon is { } kind ? WeaponEffects.Of(kind) : null,
        });
        if (swapped is not null)
        {
            Swap(swapped, taker);
        }
    }

    // No free place (issue #1576): the weapon goes into the hand and the one from there lies where it lay - hovering over its
    // chest if that one did, not falling into it.
    private void Swap(WeaponDrop drop, Player taker)
    {
        var told = taker.Events.Count;
        taker.SwapIntoHand(drop.Kind, drop.Ranged, drop.Position, drop.Wait);
        foreach (var gameEvent in taker.Events.Skip(told).ToList())
        {
            _events.Add(gameEvent);
            if (gameEvent is WeaponDropped dropped)
            {
                var left = new WeaponDrop(_nextEquipmentDropId++, dropped.Kind, dropped.Position, dropped.Ranged, dropped.Wait);
                if (drop.Hovers)
                {
                    left.BeginReveal(drop.ChestId, 0);
                }

                _equipmentDrops.Add(left);
            }
        }
    }

    // F starts the opening: a locked chest unlatches, then the lid slams open (issue #1338). The world runs on meanwhile;
    // the contents come out when the lid is open (DropChestContents, called from TickFixtures).
    private void OpenChest(Chest chest, Player opener)
    {
        chest.Open(opener.Position);
        _events.Add(new ChestOpened(chest.Id, opener.Id) { Place = chest.Position });
    }

    // The contents are revealed above the chest (issue #1339, ChestReveal): the piece is there from the tick the lid is open,
    // but hovers over the chest and cannot be taken until the reveal is over. A chest holds equipment only: no silver and
    // no blood vial (issue #1304) - those come from the dead.
    private void DropChestContents(Chest chest)
    {
        // Equipment from the loot pool (decision record 0008), at least of the tier planned for the chest (below it only if
        // nothing from that tier up is left, issue #1568) and never above its highest (Vampiric only from a chest made locked, issue #1306) - if the loot plan of the run gave this chest
        // some (issue #974). The draw comes from the pool's own generator, so keys, silver and
        // fights do not shift with it (chests roll no silver or vials any more, issue #1304).
        var chosen = _chestPieces.GetValueOrDefault(chest.Id);
        if (chosen is null && !_chestsWithEquipment.Contains(chest.Id))
        {
            return;
        }

        var kind = _lootGuarantee.ChestKinds.TryGetValue(chest.Id, out var isItem) ? isItem : (bool?)null;
        var piece = chosen ?? LootPool.Draw(chest.Plan.Tier, item: kind, exact: kind is not null, highestTier: chest.Plan.HighestTier, orLower: true);
        if (piece is null)
        {
            // The rule for a pool with nothing left for this chest (issue #1568): it stays open and empty - no silver
            // and no vial instead (issue #1304). The pool holds far more than the chests of a level can draw.
            return;
        }

        var drop = DropEquipment(piece, 0, chest.Position + new Vector3(0f, ChestRevealTiming.HoverHeight, 0f));
        drop?.BeginReveal(chest.Id, ChestRevealTiming.TotalTicks(drop.Piece.Tier));

        if (drop is not null)
        {
            _events.Add(new ChestRevealStarted(chest.Id, drop.Piece.Tier) { Place = chest.Position });
        }
    }

    /// <summary>
    /// Makes chest <paramref name="chest"/> hold <paramref name="piece"/> instead of a draw from the loot pool (for the
    /// photo scenes and tests of the reveal, issue #1339: the piece's tier decides how long the reveal is).
    /// </summary>
    internal void FillChest(Chest chest, Equipment piece) => _chestPieces[chest.Id] = piece;
}
