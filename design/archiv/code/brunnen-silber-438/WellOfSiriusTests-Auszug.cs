// Auszug aus WellOfSiriusTests.cs, Stand 33a6ce881 (vor #438): prüfte, dass ein Wurf nichts kostet und nichts gibt.

    [Fact]
    public void F_spends_the_well_once_and_tells_it()
    {
        var world = Corridor();
        StandBeforeWell(world);
        var silver = world.Player.Silver;

        var events = Run(world, PressF, 1);

        Assert.True(world.Well!.IsSpent);
        Assert.Contains(new WellOfSiriusUsed(world.Player.Id), events);
        Assert.Equal(world.Well.Position, events.OfType<WellOfSiriusUsed>().Single().Place); // heard from the well (#491)

        // Provisional (issue #438): nothing paid, nothing given - the rules are not decided yet.
        Assert.Equal(silver, world.Player.Silver);
        Assert.Empty(world.EquipmentDrops);
        Assert.Empty(world.Loot);
        Assert.Empty(world.Pickups);
    }
