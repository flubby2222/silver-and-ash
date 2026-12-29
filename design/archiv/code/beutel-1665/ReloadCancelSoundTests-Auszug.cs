// Abschrift aus Commit 1fbb2f82 (Wortlaut unveraendert), wird nicht kompiliert. Siehe LIESMICH.md.

// ---- tests/SilverAndAsh.Core.Tests/Audio/ReloadCancelSoundTests.cs
    [Fact]
    public void Swapping_the_weapon_in_the_hand_with_one_from_the_bag_stops_the_reload_sound()
    {
        var world = With("P\n.\n.", WeaponKind.Rifle, WeaponKind.Blunderbuss);
        world.Player.Stow(WeaponKind.Pistol);
        var events = new List<GameEvent>();
        var sounds = new SoundCues(world.Seed);
        var click = PlayerInput.None with { InventoryClick = new InventoryClick(InventoryPlace.Bag, 0) };

        var cues = Play(world, sounds, events, [OpenMenu, Reload, .. Idle(40), click, .. Idle(ReloadTicks)]);

        Assert.Equal(WeaponKind.Pistol, world.Player.Ranged.Kind);
        Assert.Equal(WeaponKind.StakeCrossbow, world.Player.Bag[0]);
        Assert.Single(events.OfType<ReloadCancelled>());
        Assert.Equal([1], Enumerable.Range(0, cues.Count).Where(i => cues[i].Any(StartsReload)));
        Assert.Equal([42], Enumerable.Range(0, cues.Count).Where(i => cues[i].Any(StopsReload)));
    }
