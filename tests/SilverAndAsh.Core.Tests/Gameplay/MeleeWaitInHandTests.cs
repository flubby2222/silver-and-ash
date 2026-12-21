using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1146 (follow-up step): the wait of a melee weapon only runs while the weapon is in the hand, also when it is
/// swapped through the inventory. What is left when it is put away is found unchanged when it is taken again; a weapon
/// that was never struck is ready. Played tick by tick with the real input and <see cref="Balance.Default"/>.
/// </summary>
public class MeleeWaitInHandTests
{
    private static readonly int BladeWait = SimulationClock.SecondsToTicks(Balance.Default.Blade.Cooldown);
    private static readonly PlayerInput Hold = PlayerInput.None with { Melee = true };

    // Blade in the hand, a club in bag place 0.
    private static Player NewPlayer()
    {
        var player = new Player(LevelParser.Parse("P"), new Random(0), balance: Balance.Default);
        player.Stow(WeaponKind.Club, null);
        player.Tick(PlayerInput.None with { PressMenu = MenuKey.Equipment });
        return player;
    }

    private static void Tick(Player player, PlayerInput input, int ticks = 1)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            player.Tick(input);
        }
    }

    private static void Strike(Player player)
    {
        Tick(player, Hold);
        Tick(player, PlayerInput.None);   // letting go swings
    }

    private static void SwapWithBag(Player player) =>
        Tick(player, PlayerInput.None with { InventoryClick = new InventoryClick(InventoryPlace.Bag, 0) });

    [Fact]
    public void A_struck_blade_put_away_keeps_its_remaining_wait_and_does_not_run_down_in_the_bag()
    {
        var player = NewPlayer();
        Strike(player);
        Assert.False(player.MeleeCooldown.IsReady);

        SwapWithBag(player);
        Assert.Equal(WeaponKind.Club, player.Melee);
        Assert.True(player.MeleeCooldown.IsReady, "the club was never struck");
        Assert.Equal(WeaponKind.SilverBlade, player.Bag[0]);

        Tick(player, PlayerInput.None, BladeWait * 3);   // much longer than the whole wait
        SwapWithBag(player);

        Assert.Equal(WeaponKind.SilverBlade, player.Melee);
        Assert.False(player.MeleeCooldown.IsReady, "the wait did not run while the blade was away");
        Assert.InRange(player.MeleeCooldown.RemainingFraction, 0.01f, 1f);
    }

    [Fact]
    public void The_remaining_wait_is_the_same_after_the_swap_back_as_when_put_away()
    {
        var player = NewPlayer();
        Strike(player);
        Tick(player, PlayerInput.None, BladeWait / 3);
        var blade = player.MeleeCooldown;
        var before = blade.RemainingSeconds;
        Assert.True(before > 0f);

        SwapWithBag(player);   // ticks the blade's wait once more before it goes into the bag
        var atPutAway = blade.RemainingSeconds;
        Tick(player, PlayerInput.None, 200);
        SwapWithBag(player);

        Assert.Same(blade, player.MeleeCooldown);
        // The tick of the swap back already counts down in the hand: exactly one tick less, nothing from the ticks away.
        Assert.Equal(atPutAway - SimulationClock.SecondsPerTick, player.MeleeCooldown.RemainingSeconds, 5);
        Assert.True(atPutAway <= before);
    }

    [Fact]
    public void After_the_swap_back_the_blade_runs_down_in_the_hand_and_is_then_ready()
    {
        var player = NewPlayer();
        Strike(player);
        SwapWithBag(player);
        Tick(player, PlayerInput.None, 100);
        SwapWithBag(player);

        var ticks = 0;
        while (!player.MeleeCooldown.IsReady && ticks < BladeWait * 2)
        {
            Tick(player, PlayerInput.None);
            ticks++;
        }

        Assert.True(player.MeleeCooldown.IsReady);
        Assert.InRange(ticks, 1, BladeWait);
    }

    [Fact]
    public void A_weapon_never_struck_is_ready_when_taken_into_the_hand()
    {
        var player = NewPlayer();
        SwapWithBag(player);
        Assert.True(player.MeleeCooldown.IsReady);
        SwapWithBag(player);
        Assert.True(player.MeleeCooldown.IsReady);
    }

    [Fact]
    public void Two_weapons_of_one_kind_each_keep_their_own_wait()
    {
        var player = NewPlayer();
        player.EquipMelee(WeaponKind.Club);
        Strike(player);
        Assert.False(player.MeleeCooldown.IsReady);

        SwapWithBag(player);   // the fresh club in the hand, the struck one in the bag
        Assert.True(player.MeleeCooldown.IsReady);
        SwapWithBag(player);
        Assert.False(player.MeleeCooldown.IsReady);
    }

    [Fact]
    public void A_charge_does_not_go_over_to_the_weapon_taken_into_the_hand()
    {
        var player = NewPlayer();
        Tick(player, Hold, 20);
        Assert.True(player.MeleeCharge.IsCharging);

        SwapWithBag(player);

        Assert.False(player.MeleeCharge.IsCharging);
        Assert.Equal(0f, player.MeleeCharge.Fraction);
    }
}
