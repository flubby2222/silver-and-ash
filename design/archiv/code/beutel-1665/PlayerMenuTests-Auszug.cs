// Abschrift aus Commit 1fbb2f82 (Wortlaut unveraendert), wird nicht kompiliert. Siehe LIESMICH.md.

// ---- tests/SilverAndAsh.Core.Tests/Gameplay/PlayerMenuTests.cs
    [Fact]
    public void A_click_does_nothing_on_the_map_page()
    {
        // The click goes to the equipment page only: on the map page the bag stays as it is.
        var player = NewPlayer();
        player.Stow(WeaponKind.Rifle);
        player.Tick(Press(MenuKey.Map));

        player.Tick(PlayerInput.None with { InventoryClick = new InventoryClick(InventoryPlace.Bag, 0) });

        Assert.Equal(WeaponKind.Rifle, player.Bag[0]);
        Assert.DoesNotContain(player.Events, e => e is WeaponDropped);
    }
