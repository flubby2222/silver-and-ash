// Abschrift aus Commit 1fbb2f82 (Wortlaut unveraendert), wird nicht kompiliert. Siehe LIESMICH.md.

// ---- tests/SilverAndAsh.Core.Tests/Gameplay/RangedWaitInHandTests.cs
    [Fact]
    public void Swapping_the_weapon_in_the_hand_for_one_from_the_bag_settles_its_wait_like_putting_it_away()
    {
        var player = FullHandsAfterAShot();
        var pistol = player.Ranged;
        player.Stow(WeaponKind.Rifle);
        player.Tick(PlayerInput.None with { PressMenu = MenuKey.Equipment });

        player.Tick(PlayerInput.None with { InventoryClick = new InventoryClick(InventoryPlace.Bag, 0) });

        Assert.NotSame(pistol, player.Ranged);
        Assert.Equal(1f, pistol.Cooldown.RemainingFraction);
        Assert.Same(pistol, player.BagRanged(0));
    }
