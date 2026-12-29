// Abschrift aus Commit 1fbb2f82 (Wortlaut unveraendert), wird nicht kompiliert. Siehe LIESMICH.md.

// ---- tests/SilverAndAsh.Core.Tests/Presentation/ShrineTests.cs
    private static readonly InventoryClick FirstOfBag = new(InventoryPlace.Bag, 0);

// ---- tests/SilverAndAsh.Core.Tests/Presentation/ShrineTests.cs
    [Fact]
    public void A_weapon_of_the_bag_stands_beside_the_worn_one_with_the_values_of_the_balancing()
    {
        var world = World();
        world.Player.Equip(1, WeaponKind.Pistol);
        world.Player.Equip(2, WeaponKind.Pistol);
        world.Player.Equip(0, WeaponKind.Pistol);
        Assert.True(world.Player.Stow(WeaponKind.Rifle));
        var (rifle, pistol) = (Balance.Default.Ranged(WeaponKind.Rifle), Balance.Default.Ranged(WeaponKind.Pistol));

        var detail = ShrineDetail.OfPlace(world, world.Player, FirstOfBag)!;

        Assert.Equal("replaces Pistol [1]", detail.Note);
        var shot = detail.Rows.Single(row => row.Label == "Shot");
        Assert.Equal(FormattableString.Invariant($"{rifle.Cooldown:0.##} s"), shot.Value);
        Assert.Equal(FormattableString.Invariant($"+{rifle.Cooldown - pistol.Cooldown:0.##} s"), shot.Delta);
        Assert.False(shot.Better); // a longer wait between shots is the worse thing
        var range = detail.Rows.Single(row => row.Label == "Range");
        Assert.Equal(FormattableString.Invariant($"+{rifle.Range - pistol.Range:0.##} m"), range.Delta);
        Assert.True(range.Better);
    }

// ---- tests/SilverAndAsh.Core.Tests/Presentation/ShrineTests.cs
    [Fact]
    public void The_note_names_the_place_the_click_then_really_takes()
    {
        var world = World();
        Assert.True(world.Player.Stow(WeaponKind.Rifle));

        var detail = ShrineDetail.OfPlace(world, world.Player, FirstOfBag)!;
        var free = Enumerable.Range(0, Player.RangedSlotCount).First(slot => world.Player.RangedSlots[slot] is null);
        world.Tick(PlayerInput.None with { PressMenu = MenuKey.Equipment });
        world.Tick(PlayerInput.None with { InventoryClick = FirstOfBag });

        Assert.Equal($"goes into free slot [{free + 1}]", detail.Note);
        Assert.Equal(WeaponKind.Rifle, world.Player.RangedSlots[free]!.Kind);
    }

// ---- tests/SilverAndAsh.Core.Tests/Presentation/ShrineTests.cs
    [Fact]
    public void A_weapon_in_hand_shows_its_values_without_a_difference()
    {
        var world = World();

        var detail = ShrineDetail.OfPlace(world, world.Player, new InventoryClick(InventoryPlace.Melee, 0))!;

        Assert.Equal(4, detail.Rows.Count);
        Assert.All(detail.Rows, row => Assert.Equal(string.Empty, row.Delta));
        Assert.All(detail.Rows, row => Assert.Null(row.Better));
    }
