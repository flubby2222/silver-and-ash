// Abschrift aus Commit 1fbb2f82 (Wortlaut unveraendert), wird nicht kompiliert. Siehe LIESMICH.md.

// ---- tests/SilverAndAsh.Core.Tests/Gameplay/WeaponSwapTests.cs
    [Fact]
    public void A_struck_melee_weapon_still_waits_when_it_is_taken_back_into_the_bag()
    {
        // The bag is full with a pistol among its weapons, ranged places are free: the blade is swapped away, the pistol
        // then goes into a ranged place, and the blade is taken up again into the freed bag place (issue #1576).
        var world = new GameWorld(LevelParser.Parse(Map), 1)
        {
            Showroom = new ShowroomExhibits(null, [], [], [new ExhibitWeapon(WeaponKind.Club, Feet)], []),
        };
        var player = world.Player;
        Assert.True(player.Stow(WeaponKind.Pistol));
        while (player.HasBagRoom)
        {
            Assert.True(player.Stow(WeaponKind.Whip));
        }

        player.Look(PlayerInput.None with { Look = new Vector2(0f, 85f * MathF.PI / 180f / ControlSettings.MouseSensitivity) });
        var toggle = PlayerInput.None with { PressMenu = MenuKey.Equipment };
        static PlayerInput ClickBag(int index) => PlayerInput.None with { InventoryClick = new InventoryClick(InventoryPlace.Bag, index) };
        Run(world, HoldMelee, PlayerInput.None);
        var wait = player.MeleeCooldown;
        world.Tick(PressF);
        var leftAt = wait.RemainingSeconds;
        Run(world, toggle, ClickBag(0), toggle);
        Assert.True(player.HasBagRoom);

        world.Tick(PressF);
        Assert.Equal(WeaponKind.SilverBlade, player.Bag[0]);
        Assert.Empty(world.EquipmentDrops);
        Run(world, toggle, ClickBag(0));

        Assert.Equal(WeaponKind.SilverBlade, player.Melee);
        Assert.Same(wait, player.MeleeCooldown);
        // Only the tick of the click counts down again, in the hand.
        Assert.Equal(leftAt - SimulationClock.SecondsPerTick, player.MeleeCooldown.RemainingSeconds, 5);
        Assert.False(player.MeleeCooldown.IsReady);
    }

// ---- tests/SilverAndAsh.Core.Tests/Gameplay/WeaponSwapTests.cs
    [Fact]
    public void No_click_into_the_inventory_throws_a_weapon_away()
    {
        var world = new GameWorld(LevelParser.Parse(Map), 1);
        var player = world.Player;
        player.Equip(1, WeaponKind.Rifle);
        Assert.True(player.Stow(WeaponKind.Club));
        Assert.True(player.Stow(WeaponKind.Whip));
        List<WeaponKind> Carried() =>
            [.. new[] { player.Melee }.Concat(player.RangedSlots.OfType<RangedWeapon>().Select(weapon => weapon.Kind)).Concat(player.Bag.OfType<WeaponKind>()).Order()];
        var before = Carried();
        world.Tick(PlayerInput.None with { PressMenu = MenuKey.Equipment });
        InventoryClick[] places =
        [
            new(InventoryPlace.Melee, 0),
            .. Enumerable.Range(0, Player.RangedSlotCount).Select(slot => new InventoryClick(InventoryPlace.Ranged, slot)),
            .. Enumerable.Range(0, Player.InventorySlotCount).Select(index => new InventoryClick(InventoryPlace.Bag, index)),
        ];

        foreach (var place in places)
        {
            world.Tick(PlayerInput.None with { InventoryClick = place });

            Assert.Empty(world.EquipmentDrops);
            Assert.Equal(before, Carried());
        }
    }
