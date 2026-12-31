// Auszug aus GameWorld.Interaction.cs, Stand 33a6ce881 (vor #438): der vorläufige Wurf ohne Preis und ohne Stück.

    // Provisional (issue #438): price, what it gives and the most throws are not decided - using the well spends it,
    // and a lucky throw (WellBalance.LuckChance, from the well's own seeded random numbers) is told but hands out nothing
    // yet (issue #815: the sounds hang on these two events). The luck has a generator of its own: a throw must not
    // shift what the fights roll afterwards.
    private void UseWell(WellOfSirius well, Player player)
    {
        if (!well.Use())
        {
            return;
        }

        _events.Add(new WellOfSiriusUsed(player.Id) { Place = well.Position });
        if (_wellRandom.NextDouble() < Balance.Well.LuckChance)
        {
            _events.Add(new WellOfSiriusGave(player.Id) { Place = well.Position });
        }
    }
