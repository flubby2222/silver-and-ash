// Abschrift aus Commit 1fbb2f82 (Wortlaut unveraendert), wird nicht kompiliert. Siehe LIESMICH.md.

// ---- tests/SilverAndAsh.Core.Tests/GiveOptionsTests.cs
    [Fact]
    public void Wielding_a_weapon_that_is_not_in_the_bag_changes_nothing()
    {
        var world = new GameWorld(Corridor);
        var before = world.Player.Melee;

        Assert.False(world.Wield(world.Player, WeaponKind.Club));
        Assert.Equal(before, world.Player.Melee);
    }

// ---- tests/SilverAndAsh.Core.Tests/GiveOptionsTests.cs
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void A_given_piece_lands_where_it_lands_when_taken_from_the_floor(bool rangedPlacesFull, bool bagFull)
    {
        // Issue #483: --give knows no shortcut. Each piece is once given and once taken from the floor with F - a melee
        // weapon then taken from the bag into the hand with a left click in the inventory, as --give does with it.
        Assert.All(Equipment.All, piece =>
        {
            var given = FloorWorld(null, rangedPlacesFull, bagFull);
            var taken = FloorWorld(piece, rangedPlacesFull, bagFull);

            GiveOptions.GiveTo(given, [piece]);
            TakeFromTheFloor(taken, piece);

            Assert.Equal(Carried(taken.Player), Carried(given.Player));
        });
    }
