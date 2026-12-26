// Abschrift aus Commit 1fbb2f82 (Wortlaut unveraendert), wird nicht kompiliert. Siehe LIESMICH.md.

// ---- tests/SilverAndAsh.Core.Tests/Gameplay/EquipmentPickupTests.cs
    private static void FillBag(Player player)
    {
        while (player.HasBagRoom)
        {
            Assert.True(player.Stow(WeaponKind.Club));
        }
    }

// ---- tests/SilverAndAsh.Core.Tests/Gameplay/EquipmentPickupTests.cs
    [Fact]
    public void With_a_full_bag_a_free_ranged_place_still_takes_a_ranged_weapon()
    {
        var world = World(weapons: [new ExhibitWeapon(WeaponKind.Rifle, Feet)]);
        FillBag(world.Player);
        LookAtFeet(world.Player);
        var bag = world.Player.Bag;
        Assert.Equal(new InteractionOffer("Take Rifle (Rare)", true, ItemTier.Rare), world.EquipmentDrops[0].OfferFor(world.Player));

        world.Tick(PressF);

        Assert.Empty(world.EquipmentDrops);
        Assert.Equal(WeaponKind.Rifle, world.Player.RangedSlots[1]?.Kind);
        Assert.Equal(bag, world.Player.Bag);
    }

// ---- tests/SilverAndAsh.Core.Tests/Gameplay/EquipmentPickupTests.cs
    [Fact]
    public void A_melee_weapon_goes_into_the_bag_even_with_free_ranged_places()
    {
        // The melee hand is never empty, so there is no free melee place to fill (issue #434).
        var world = World(weapons: [new ExhibitWeapon(WeaponKind.Club, Feet)]);
        LookAtFeet(world.Player);

        world.Tick(PressF);

        Assert.Empty(world.EquipmentDrops);
        Assert.Equal(WeaponKind.Club, world.Player.Bag[0]);
        Assert.Equal(WeaponKind.SilverBlade, world.Player.Melee);
        Assert.Equal([WeaponKind.Pistol, null, null], world.Player.RangedSlots.Select(slot => slot?.Kind));
    }
