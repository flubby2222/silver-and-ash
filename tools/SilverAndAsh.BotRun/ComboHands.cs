using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;

namespace SilverAndAsh.BotRun;

/// <summary>
/// The two hands of a bot that never breaks its combo (issue #1877): it presses only the hand the combo wants next. While
/// the ranged weapon reloads and it is its turn, the bot waits; the reload starts as soon as the magazine is empty. A
/// press lasts one tick, the next tick lets go (a melee swing flies on the release). The state of one run.
/// </summary>
internal sealed class ComboHands
{
    private bool _pressed;

    /// <summary>
    /// <paramref name="input"/> with the button of this tick added: none right after a press. <paramref name="meleeReaches"/>
    /// and <paramref name="shotClear"/> say what the target allows.
    /// </summary>
    public PlayerInput Press(Player player, bool meleeReaches, bool shotClear, PlayerInput input)
    {
        if (_pressed)
        {
            _pressed = false;
            return input;
        }

        var magazine = player.Ranged.Magazine;
        if (magazine.Rounds == 0 && !magazine.IsReloading)
        {
            _pressed = true;
            return input with { Reload = true };
        }

        var next = player.Combo.NextHand;
        var canShoot = shotClear && magazine.Rounds > 0 && !magazine.IsReloading && player.Ranged.Cooldown.IsReady;
        var canSwing = meleeReaches && player.MeleeCooldown.IsReady && !player.MeleeCharge.IsCharging;
        if (next != WeaponHand.Melee && canShoot)
        {
            _pressed = true;
            return input with { Shoot = true };
        }

        if (next != WeaponHand.Ranged && canSwing)
        {
            _pressed = true;
            return input with { Melee = true };
        }

        return input;
    }

    /// <summary>
    /// What another bot's <paramref name="input"/> becomes if it must not break the combo: no new swing while the ranged
    /// hand is next, and a reload as soon as the magazine is empty.
    /// </summary>
    public static PlayerInput Keep(Player player, PlayerInput input)
    {
        var magazine = player.Ranged.Magazine;
        var reload = input.Reload || (magazine.Rounds == 0 && !magazine.IsReloading);
        var melee = input.Melee && (player.Combo.NextHand != WeaponHand.Ranged || player.MeleeCharge.IsCharging);
        return input with { Melee = melee, Reload = reload };
    }
}
