// Abschrift aus Commit 3c46a079 (Wortlaut unveraendert), wird nicht kompiliert. Siehe LIESMICH.md.

// ---- tests/SilverAndAsh.Core.Tests/Presentation/ShrineTests.cs
    [Fact]
    public void A_weapon_with_pellets_is_compared_by_the_damage_of_the_whole_shot()
    {
        var world = World();
        Assert.True(world.Player.Stow(WeaponKind.Blunderbuss));
        var (spread, pistol) = (Balance.Default.Ranged(WeaponKind.Blunderbuss), Balance.Default.Ranged(WeaponKind.Pistol));

        var damage = ShrineDetail.OfPlace(world, world.Player, FirstOfBag)!.Rows.Single(row => row.Label == "Damage");

        var difference = (spread.Damage * spread.Pellets) - (pistol.Damage * pistol.Pellets);
        Assert.Equal(FormattableString.Invariant($"{difference:+0;-0}"), damage.Delta);
        Assert.Equal(difference > 0, damage.Better);
    }

// ---- tests/SilverAndAsh.Core.Tests/Presentation/ShrineTests.cs
    [Fact]
    public void Into_a_free_place_the_values_stand_beside_the_weapon_in_the_hand()
    {
        var world = World();
        Assert.True(world.Player.Stow(WeaponKind.Rifle));
        var (rifle, pistol) = (Balance.Default.Ranged(WeaponKind.Rifle), Balance.Default.Ranged(WeaponKind.Pistol));

        var detail = ShrineDetail.OfPlace(world, world.Player, FirstOfBag)!;

        Assert.StartsWith("goes into free slot", detail.Note, StringComparison.Ordinal);
        var range = detail.Rows.Single(row => row.Label == "Range");
        Assert.Equal(FormattableString.Invariant($"+{rifle.Range - pistol.Range:0.##} m"), range.Delta);
    }

// ---- tests/SilverAndAsh.Core.Tests/Presentation/ShrineTests.cs
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void With_every_place_taken_the_weapon_in_the_hand_is_replaced_and_compared(int held)
    {
        var world = World();
        for (var slot = 0; slot < Player.RangedSlotCount; slot++)
        {
            world.Player.Equip(slot, slot == held ? WeaponKind.Blunderbuss : WeaponKind.Pistol);
        }

        world.Tick(PlayerInput.None with { SelectSlot = held });
        Assert.Equal(held, world.Player.SelectedSlot);
        Assert.True(world.Player.Stow(WeaponKind.Rifle));
        var (rifle, spread) = (Balance.Default.Ranged(WeaponKind.Rifle), Balance.Default.Ranged(WeaponKind.Blunderbuss));

        var detail = ShrineDetail.OfPlace(world, world.Player, FirstOfBag)!;

        Assert.Equal($"replaces {Weapons.Info(WeaponKind.Blunderbuss).Name} [{held + 1}]", detail.Note);
        var range = detail.Rows.Single(row => row.Label == "Range");
        Assert.Equal(FormattableString.Invariant($"+{rifle.Range - spread.Range:0.##} m"), range.Delta);
    }

// ---- tests/SilverAndAsh.Core.Tests/Presentation/ShrineTests.cs
    [Fact]
    public void A_slower_swing_is_the_worse_one()
    {
        var world = World();
        Assert.True(world.Player.Stow(WeaponKind.HuntersAxe));
        var (axe, blade) = (Balance.Default.Melee(WeaponKind.HuntersAxe), Balance.Default.Melee(WeaponKind.SilverBlade));
        Assert.True(axe.Cooldown > blade.Cooldown);

        var detail = ShrineDetail.OfPlace(world, world.Player, FirstOfBag)!;

        Assert.Equal($"replaces {Weapons.Info(WeaponKind.SilverBlade).Name} [LMB]", detail.Note);
        var swing = detail.Rows.Single(row => row.Label == "Swing");
        Assert.Equal(FormattableString.Invariant($"+{axe.Cooldown - blade.Cooldown:0.##} s"), swing.Delta);
        Assert.False(swing.Better);
    }
