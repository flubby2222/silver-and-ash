using System.Numerics;
using SilverAndAsh.Core.Discovery;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Discovery;

/// <summary>
/// Issue #1312: what counts as a discovered piece and when a chest shows a first find. The worlds are the photo studio's chest
/// (the same chest, the same ticks as the game), run tick by tick with <see cref="Balance.Default"/>; the files live in temporary folders.
/// </summary>
public sealed class PieceDiscoveryTests : IDisposable
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"discovery-{Guid.NewGuid():N}");

    private string FilePath => Path.Combine(_folder, "discovered.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    // A chest at the start of its reveal (the lid just open) holding an Epic piece.
    private static GameWorld Chest() => new PhotoStudio(Templates, Balance.Default).ChestRevealing(ItemTier.Epic, 0);

    // The elapsed reveal ticks at which the observer reported an unlock, over a whole reveal.
    private static List<int> UnlockTicks(PieceDiscovery discovery, GameWorld world)
    {
        var found = new List<int>();
        for (var tick = 0; tick < ChestRevealTiming.TotalTicks(ItemTier.Epic) + 20; tick++)
        {
            var drop = world.EquipmentDrops.FirstOrDefault(d => d.ChestId >= 0);
            var elapsed = drop?.RevealElapsed ?? -1;
            world.Tick(PlayerInput.None);
            discovery.Observe(world);
            found.AddRange(discovery.Unlocks.Select(_ => elapsed));
        }

        return found;
    }

    [Fact]
    public void A_new_piece_is_unlocked_once_when_the_filter_bursts()
    {
        var world = Chest();
        var piece = world.EquipmentDrops.Single().Piece;
        var discovery = PieceDiscovery.InMemory();
        Assert.False(discovery.IsDiscovered(piece));

        var ticks = UnlockTicks(discovery, world);

        Assert.Single(ticks);
        Assert.InRange(ticks[0], ChestRevealTiming.BurstTick(ItemTier.Epic) - 2, ChestRevealTiming.BurstTick(ItemTier.Epic));
        Assert.True(discovery.IsDiscovered(piece));
    }

    [Fact]
    public void The_unlock_names_the_piece_and_the_chest_and_its_place()
    {
        var world = Chest();
        var drop = world.EquipmentDrops.Single();
        var discovery = PieceDiscovery.InMemory();
        PieceUnlock? unlock = null;
        for (var tick = 0; tick < ChestRevealTiming.TotalTicks(ItemTier.Epic) && unlock is null; tick++)
        {
            world.Tick(PlayerInput.None);
            discovery.Observe(world);
            unlock = discovery.Unlocks.Select(found => (PieceUnlock?)found).FirstOrDefault();
        }

        Assert.NotNull(unlock);
        Assert.Equal(drop.Piece, unlock.Value.Piece);
        Assert.Equal(drop.ChestId, unlock.Value.ChestId);
        Assert.Equal(drop.Position, unlock.Value.Position);
    }

    [Fact]
    public void The_second_find_of_the_same_kind_shows_nothing_even_after_a_restart_over_the_same_file()
    {
        var first = PieceDiscovery.FromFile(FilePath);
        Assert.Single(UnlockTicks(first, Chest()));
        Assert.False(first.SaveFailed);
        Assert.True(File.Exists(FilePath));

        // The game is started again: a new tracker reads the file.
        var second = PieceDiscovery.FromFile(FilePath);
        Assert.Empty(UnlockTicks(second, Chest()));
    }

    [Fact]
    public void Counter_test_an_empty_or_a_missing_file_makes_the_same_find_new_again()
    {
        Assert.Single(UnlockTicks(PieceDiscovery.FromFile(FilePath), Chest()));
        File.Delete(FilePath);

        Assert.Single(UnlockTicks(PieceDiscovery.FromFile(FilePath), Chest()));
    }

    [Fact]
    public void A_piece_a_player_carries_counts_as_found_without_an_unlock()
    {
        var world = Chest();
        var discovery = PieceDiscovery.InMemory();
        Assert.False(discovery.IsDiscovered(Equipment.Of(world.Player.Melee)));

        world.Tick(PlayerInput.None);
        discovery.Observe(world);

        Assert.True(discovery.IsDiscovered(Equipment.Of(world.Player.Melee)));
        foreach (var slot in world.Player.RangedSlots.Where(slot => slot is not null))
        {
            Assert.True(discovery.IsDiscovered(Equipment.Of(slot!.Kind)));
        }

        Assert.Empty(discovery.Unlocks);
    }

    [Fact]
    public void A_weapon_taken_from_the_floor_into_the_bag_counts_as_found()
    {
        var world = FloorWorld(weapon: WeaponKind.Rifle);
        for (var slot = 0; slot < Player.RangedSlotCount; slot++)
        {
            if (world.Player.RangedSlots[slot] is null)
            {
                world.Player.Equip(slot, WeaponKind.Blunderbuss);
            }
        }

        var discovery = PieceDiscovery.InMemory();
        world.Tick(TakeIt);
        discovery.Observe(world);

        Assert.Equal(WeaponKind.Rifle, world.Player.Bag[0]);
        Assert.True(discovery.IsDiscovered(Equipment.Of(WeaponKind.Rifle)));
        Assert.Empty(discovery.Unlocks);
    }

    [Fact]
    public void An_item_taken_from_the_floor_counts_as_found()
    {
        var world = FloorWorld(item: ItemKind.Leech);
        var discovery = PieceDiscovery.InMemory();
        Assert.False(discovery.IsDiscovered(Equipment.Of(ItemKind.Leech)));

        world.Tick(TakeIt);
        discovery.Observe(world);

        Assert.Equal([ItemKind.Leech], world.Player.Items);
        Assert.True(discovery.IsDiscovered(Equipment.Of(ItemKind.Leech)));
        Assert.Empty(discovery.Unlocks);
    }

    [Fact]
    public void A_piece_that_is_not_taken_from_the_floor_stays_unfound()
    {
        var world = FloorWorld(weapon: WeaponKind.Rifle);
        var discovery = PieceDiscovery.InMemory();

        world.Tick(PlayerInput.None);
        discovery.Observe(world);

        Assert.False(discovery.IsDiscovered(Equipment.Of(WeaponKind.Rifle)));
    }

    [Fact]
    public void A_piece_that_is_found_by_another_route_before_the_burst_has_no_unlock_in_the_chest()
    {
        var world = Chest();
        var discovery = PieceDiscovery.InMemory();
        discovery.Pieces.Add(world.EquipmentDrops.Single().Piece);

        Assert.Empty(UnlockTicks(discovery, world));
    }

    [Fact]
    public void A_failed_write_does_not_stop_the_unlock_and_is_reported()
    {
        Directory.CreateDirectory(_folder);
        Directory.CreateDirectory(FilePath + ".tmp");
        var discovery = PieceDiscovery.FromFile(FilePath);

        Assert.Single(UnlockTicks(discovery, Chest()));

        Assert.True(discovery.SaveFailed);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void An_unknown_name_in_the_file_stays_after_a_find_is_saved()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, """{ "pieces": [ "Weapon.FutureCannon" ] }""");

        Assert.Single(UnlockTicks(PieceDiscovery.FromFile(FilePath), Chest()));

        Assert.Contains("Weapon.FutureCannon", DiscoveredPiecesFile.Load(FilePath).Names);
    }

    [Fact]
    public void Photo_mode_and_bots_start_with_everything_found_and_never_write()
    {
        var discovery = PieceDiscovery.AllFound();

        Assert.Empty(UnlockTicks(discovery, Chest()));
        Assert.False(Directory.Exists(_folder));
    }

    [Fact]
    public void The_list_does_not_change_the_run_an_empty_and_a_full_list_give_the_same_world_tick_by_tick()
    {
        var empty = PieceDiscovery.InMemory();
        var full = PieceDiscovery.AllFound();
        var a = Chest();
        var b = Chest();
        var unlocksWithEmpty = 0;

        for (var tick = 0; tick < ChestRevealTiming.TotalTicks(ItemTier.Epic) + 40; tick++)
        {
            a.Tick(PlayerInput.None);
            b.Tick(PlayerInput.None);
            empty.Observe(a);
            full.Observe(b);
            unlocksWithEmpty += empty.Unlocks.Count;
            Assert.Equal(Snapshot(a), Snapshot(b));
        }

        // Counter-test: the two lists did see the world differently - the empty one found something new, the full one nothing.
        Assert.Equal(1, unlocksWithEmpty);
    }

    [Fact]
    public void The_piece_can_be_taken_at_the_same_tick_with_an_empty_and_a_full_list()
    {
        var withEmpty = FirstTickToTake(PieceDiscovery.InMemory());
        var withFull = FirstTickToTake(PieceDiscovery.AllFound());

        Assert.Equal(withFull, withEmpty);
        Assert.Equal(ChestRevealTiming.TotalTicks(ItemTier.Epic), withEmpty);
    }

    private static int FirstTickToTake(PieceDiscovery discovery)
    {
        var world = Chest();
        for (var tick = 1; tick < 1000; tick++)
        {
            world.Tick(PlayerInput.None);
            discovery.Observe(world);
            if (world.EquipmentDrops.Single().CanInteract)
            {
                return tick;
            }
        }

        throw new InvalidOperationException("The piece never could be taken.");
    }

    private static readonly PlayerInput TakeIt = PlayerInput.None with { Interact = true };

    // A small room whose floor holds one piece at the player's feet; the player looks down at it (as EquipmentPickupTests do).
    private static GameWorld FloorWorld(WeaponKind? weapon = null, ItemKind? item = null)
    {
        var level = LevelParser.Parse("...\n.P.\n...\n...\n...");
        var feet = level.CellCenter(1, 1);
        var world = new GameWorld(level, 1)
        {
            Showroom = new ShowroomExhibits(null, [], [],
                weapon is { } kind ? [new ExhibitWeapon(kind, feet)] : [],
                item is { } found ? [new ExhibitItem(found, feet)] : []),
        };
        world.Player.Look(PlayerInput.None with { Look = new Vector2(0f, 85f * MathF.PI / 180f / ControlSettings.MouseSensitivity) });
        return world;
    }

    private static string Snapshot(GameWorld world) =>
        string.Join("|", world.Ticks, world.Player.Position, world.Events.Count,
            string.Join(",", world.EquipmentDrops.Select(drop => $"{drop.Id}:{drop.Position}:{drop.RevealElapsed}:{drop.CanInteract}")));
}
