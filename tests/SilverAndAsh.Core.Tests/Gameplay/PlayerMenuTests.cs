using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The menu with two pages (issue #348): Tab opens the map page, G the equipment page; the same key closes, the other
/// turns the page; Esc closes.
/// </summary>
public class PlayerMenuTests
{
    private static Player NewPlayer() => new(LevelParser.Parse("P"), new Random(0));

    private static PlayerInput Press(MenuKey key) => PlayerInput.None with { PressMenu = key };

    // Every page (null: closed) and every key, with the page after it.
    [Theory]
    [InlineData(null, MenuKey.Map, PlayerMenuPage.Map)]
    [InlineData(null, MenuKey.Equipment, PlayerMenuPage.Equipment)]
    [InlineData(null, MenuKey.Close, null)]
    [InlineData(PlayerMenuPage.Map, MenuKey.Map, null)]
    [InlineData(PlayerMenuPage.Map, MenuKey.Equipment, PlayerMenuPage.Equipment)]
    [InlineData(PlayerMenuPage.Map, MenuKey.Close, null)]
    [InlineData(PlayerMenuPage.Equipment, MenuKey.Map, PlayerMenuPage.Map)]
    [InlineData(PlayerMenuPage.Equipment, MenuKey.Equipment, null)]
    [InlineData(PlayerMenuPage.Equipment, MenuKey.Close, null)]
    // A click on a tab (issue #390) only turns the page of an open menu: it never opens nor closes it.
    [InlineData(null, MenuKey.MapTab, null)]
    [InlineData(null, MenuKey.EquipmentTab, null)]
    [InlineData(PlayerMenuPage.Map, MenuKey.MapTab, PlayerMenuPage.Map)]
    [InlineData(PlayerMenuPage.Map, MenuKey.EquipmentTab, PlayerMenuPage.Equipment)]
    [InlineData(PlayerMenuPage.Equipment, MenuKey.MapTab, PlayerMenuPage.Map)]
    [InlineData(PlayerMenuPage.Equipment, MenuKey.EquipmentTab, PlayerMenuPage.Equipment)]
    public void A_key_turns_the_menu_to_its_page(PlayerMenuPage? page, MenuKey key, PlayerMenuPage? after)
    {
        var menu = new PlayerMenu(page).Press(key);

        Assert.Equal(after, menu.Page);
        Assert.Equal(after is not null, menu.IsOpen);
    }

    [Fact]
    public void A_new_player_has_the_menu_closed()
    {
        Assert.Equal(PlayerMenu.Closed, NewPlayer().Menu);
        Assert.False(NewPlayer().Menu.IsOpen);
    }

    [Fact]
    public void Tab_and_G_turn_the_pages_both_ways_and_the_key_of_the_open_page_closes()
    {
        var player = NewPlayer();

        player.Tick(Press(MenuKey.Map));
        Assert.Equal(PlayerMenuPage.Map, player.Menu.Page);
        Assert.False(player.IsInventoryOpen);

        player.Tick(Press(MenuKey.Equipment));
        Assert.Equal(PlayerMenuPage.Equipment, player.Menu.Page);
        Assert.True(player.IsInventoryOpen);

        player.Tick(Press(MenuKey.Map));
        Assert.Equal(PlayerMenuPage.Map, player.Menu.Page);

        player.Tick(PlayerInput.None);
        Assert.Equal(PlayerMenuPage.Map, player.Menu.Page);

        player.Tick(Press(MenuKey.Map));
        Assert.False(player.Menu.IsOpen);
    }

    [Fact]
    public void Clicks_on_the_tabs_turn_the_pages_in_the_world_tick()
    {
        // Issue #390: the click on a tab comes into the tick as input, like Tab and G.
        var world = new GameWorld(LevelParser.Parse("P"));

        world.Tick(Press(MenuKey.EquipmentTab));
        Assert.False(world.Player.Menu.IsOpen);

        world.Tick(Press(MenuKey.Map));
        world.Tick(Press(MenuKey.EquipmentTab));
        Assert.Equal(PlayerMenuPage.Equipment, world.Player.Menu.Page);

        world.Tick(Press(MenuKey.MapTab));
        Assert.Equal(PlayerMenuPage.Map, world.Player.Menu.Page);

        world.Tick(Press(MenuKey.MapTab));
        Assert.Equal(PlayerMenuPage.Map, world.Player.Menu.Page);
    }

    [Theory]
    [InlineData(MenuKey.Map)]
    [InlineData(MenuKey.Equipment)]
    public void Esc_closes_either_page(MenuKey open)
    {
        var player = NewPlayer();
        player.Tick(Press(open));
        Assert.True(player.Menu.IsOpen);

        player.Tick(Press(MenuKey.Close));

        Assert.False(player.Menu.IsOpen);
    }

    [Fact]
    public void A_click_does_nothing_on_the_map_page()
    {
        // The click goes to the equipment page only: on the map page the bag stays as it is.
        var player = NewPlayer();
        player.Stow(WeaponKind.Rifle);
        player.Tick(Press(MenuKey.Map));

        player.Tick(PlayerInput.None with { InventoryClick = new InventoryClick(InventoryPlace.Bag, 0, Drop: true) });

        Assert.Equal(WeaponKind.Rifle, player.Bag[0]);
        Assert.DoesNotContain(player.Events, e => e is WeaponDropped);
    }

    [Theory]
    [InlineData(null, MenuKey.Equipment)]
    [InlineData(PlayerMenuPage.Map, MenuKey.Equipment)]
    [InlineData(PlayerMenuPage.Map, MenuKey.Close)]
    public void A_menu_key_in_a_paused_tick_does_nothing(PlayerMenuPage? page, MenuKey key)
    {
        // Tab and G over the pause or settings menu (issue #349): the world stands still, the menu stays as it was -
        // the game drops the key after the paused tick, so it does not come back once the pause ends.
        var world = new GameWorld(LevelParser.Parse("P"));
        if (page is { } open)
        {
            world.Tick(Press(open == PlayerMenuPage.Map ? MenuKey.Map : MenuKey.Equipment));
        }

        world.Tick(Press(key) with { Paused = true });

        Assert.Equal(page, world.Player.Menu.Page);
    }

    [Fact]
    public void A_dead_player_has_the_menu_closed_and_cannot_open_it()
    {
        var player = NewPlayer();
        player.Tick(Press(MenuKey.Map));
        player.TakeDamage(player.MaxHealth, []);

        player.Tick(PlayerInput.None);
        Assert.False(player.Menu.IsOpen);

        player.Tick(Press(MenuKey.Map));
        Assert.False(player.Menu.IsOpen);
    }
}
