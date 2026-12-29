// Abschrift aus Commit 1fbb2f82 (Wortlaut unveraendert), wird nicht kompiliert. Siehe LIESMICH.md.

// ---- tests/SilverAndAsh.Core.Tests/Gameplay/InventoryTests.cs
    private static List<GameEvent> Click(Player player, InventoryPlace place, int index)
    {
        player.Tick(PlayerInput.None with { InventoryClick = new InventoryClick(place, index) });
        return [.. player.Events];
    }

// ---- tests/SilverAndAsh.Core.Tests/Gameplay/InventoryTests.cs
    [Fact]
    public void A_click_does_nothing_while_the_inventory_is_closed()
    {
        var player = NewPlayer();
        player.Stow(WeaponKind.Club);

        Click(player, InventoryPlace.Bag, 0);

        Assert.Equal(WeaponKind.SilverBlade, player.Melee);
        Assert.Equal(WeaponKind.Club, player.Bag[0]);
    }

// ---- tests/SilverAndAsh.Core.Tests/Gameplay/InventoryTests.cs
    [Fact]
    public void The_bag_has_six_places_and_takes_no_seventh_weapon()
    {
        var player = NewPlayer();
        Assert.Equal(Player.InventorySlotCount, player.Bag.Count);
        Assert.All(player.Bag, place => Assert.Null(place));

        for (var i = 0; i < Player.InventorySlotCount; i++)
        {
            Assert.True(player.Stow(WeaponKind.Rifle));
        }

        Assert.False(player.Stow(WeaponKind.Club));
        Assert.Equal(Player.InventorySlotCount, player.Bag.Count);
        Assert.DoesNotContain(WeaponKind.Club, player.Bag);
    }

// ---- tests/SilverAndAsh.Core.Tests/Gameplay/InventoryTests.cs
    [Fact]
    public void A_left_click_on_a_melee_weapon_swaps_it_with_the_one_in_the_hand()
    {
        var player = OpenPlayer();
        player.Stow(WeaponKind.Club);

        Click(player, InventoryPlace.Bag, 0);

        Assert.Equal(WeaponKind.Club, player.Melee);
        Assert.Equal(WeaponKind.SilverBlade, player.Bag[0]);
    }

// ---- tests/SilverAndAsh.Core.Tests/Gameplay/InventoryTests.cs
    [Fact]
    public void A_left_click_on_a_ranged_weapon_puts_it_into_the_first_free_ranged_place()
    {
        var player = OpenPlayer();
        player.Stow(WeaponKind.Rifle);

        Click(player, InventoryPlace.Bag, 0);

        Assert.Equal(WeaponKind.Rifle, player.RangedSlots[1]!.Kind);
        Assert.Null(player.Bag[0]);
        Assert.Equal(WeaponKind.Pistol, player.Ranged.Kind);
    }

// ---- tests/SilverAndAsh.Core.Tests/Gameplay/InventoryTests.cs
    [Fact]
    public void With_all_ranged_places_taken_a_left_click_swaps_with_the_weapon_in_the_hand()
    {
        var player = OpenPlayer();
        player.Equip(1, WeaponKind.Rifle);
        player.Equip(2, WeaponKind.Blunderbuss);
        player.Tick(PlayerInput.None with { SelectSlot = 1 });
        player.Stow(WeaponKind.Pistol);

        var events = Click(player, InventoryPlace.Bag, 0);

        Assert.Equal(1, player.SelectedSlot);
        Assert.Equal(WeaponKind.Pistol, player.Ranged.Kind);
        Assert.Equal(WeaponKind.Rifle, player.Bag[0]);
        Assert.Equal(WeaponKind.Pistol, player.RangedSlots[0]!.Kind);
        Assert.Equal(WeaponKind.Blunderbuss, player.RangedSlots[2]!.Kind);
        Assert.Contains(new WeaponSwitched(player.Id, 1, WeaponKind.Pistol), events);
    }

// ---- tests/SilverAndAsh.Core.Tests/Gameplay/InventoryTests.cs
    [Fact]
    public void A_click_on_an_equipped_ranged_weapon_leaves_it_in_the_hand()
    {
        var player = OpenPlayer();

        var events = Click(player, InventoryPlace.Ranged, 0);

        Assert.Equal(WeaponKind.Pistol, player.Ranged.Kind);
        Assert.Same(player.RangedSlots[0], player.Ranged);
        Assert.DoesNotContain(events, gameEvent => gameEvent is WeaponDropped);
    }

// ---- tests/SilverAndAsh.Core.Tests/Gameplay/InventoryTests.cs
    [Fact]
    public void The_melee_hand_is_never_empty()
    {
        var player = OpenPlayer();

        var events = Click(player, InventoryPlace.Melee, 0);

        Assert.Equal(WeaponKind.SilverBlade, player.Melee);
        Assert.DoesNotContain(events, gameEvent => gameEvent is WeaponDropped);
    }

// ---- tests/SilverAndAsh.Core.Tests/Gameplay/InventoryTests.cs
    [Fact]
    public void Clicks_on_empty_or_unknown_places_do_nothing()
    {
        var player = OpenPlayer();

        Click(player, InventoryPlace.Bag, 0);
        Click(player, InventoryPlace.Bag, Player.InventorySlotCount);
        Click(player, InventoryPlace.Ranged, -1);
        Click(player, InventoryPlace.Ranged, 1);

        Assert.All(player.Bag, place => Assert.Null(place));
        Assert.Equal(WeaponKind.Pistol, player.Ranged.Kind);
        Assert.True(player.IsInventoryOpen);
    }
