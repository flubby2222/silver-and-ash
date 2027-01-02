using System.Numerics;

namespace SilverAndAsh.Core.Input;

/// <summary>
/// What the player wants to do, independent of keyboard, mouse or gamepad.
/// The Game project fills this from Raylib; Core only ever sees this struct.
/// </summary>
/// <param name="Move">
/// Desired walking direction relative to the view: X = right (+) / left (-), Y = forward (+) / back (-).
/// Each component between -1 and 1.
/// </param>
/// <param name="Look">Mouse movement since the last frame in pixels: X = right (+), Y = down (+).</param>
/// <param name="Jump">True while the jump button is held.</param>
/// <param name="Dash">True while the dash button is held (Shift): dash in the air, dodge on the ground.</param>
/// <param name="Melee">True while the button for the silver blade is held (left mouse button).</param>
/// <param name="Shoot">True while the button for the pistol is held (right mouse button).</param>
/// <param name="ChooseBoon">The boon chosen for a waiting level up (X, then 1 - 4 or a click), or null for none.</param>
/// <param name="Interact">
/// True in the one tick after the interaction key (F) was pressed: open the door (later: chest, lock, person) in front.
/// </param>
/// <param name="Reload">True while the reload key (R) is held - pressing it reloads the ranged weapon.</param>
/// <param name="SelectSlot">The ranged weapon place chosen with 1 / 2 / 3 (0, 1, 2), or null.</param>
/// <param name="CycleSlot">The mouse wheel: +1 the next ranged weapon, -1 the one before, 0 none.</param>
/// <param name="PressMenu">
/// The key of the menu pressed (Tab: map page, G: equipment page, Esc: close - issue #348) or the tab clicked (issue #390),
/// in the one tick after it was pressed; null for none.
/// </param>
/// <param name="Paused">
/// True while the player has the Esc menu open. The world only stands still while ALL players have paused - alone
/// that is this one; in online co-op it would go on.
/// </param>
/// <param name="TeleportTo">
/// The teleporter (its number in <c>GameWorld.Teleporters</c>) chosen to travel to, in the one tick after the choice
/// was made; null for none. Only works from another unlocked teleporter (issue #436).
/// </param>
/// <param name="PlainPace">
/// True while this player does not want the faster walk outside combat (issue #1579): the setting "Fast walk out of
/// combat" is off, as delivered. Then the plain walking speed applies with no enemy around, too. The neutral value keeps
/// the rule of issue #978; the game sends the player's choice with every tick.
/// </param>
/// <param name="TravelFromMapTo">
/// The teleporter chosen on the map to travel to, in the one tick after the choice was made; null for none. Works from
/// anywhere, but under its own rules (<c>GameWorld.MapTravelBlockOf</c>, issue #980).
/// </param>
/// <param name="UseSkill">
/// True in the tick the skill button went down: sets off the skill learned at an altar (issue #513), if it is ready.
/// </param>
/// <param name="ChooseSkill">
/// The skill chosen in the window of the Ash Altar, in the one tick after the choice was made; null for none. Counts only
/// while the window is open (<see cref="Gameplay.Player.IsAtAltar"/>) and the skill is on offer.
/// </param>
/// <param name="ChooseEffect">
/// The status effect chosen there for the skill already learned (issue #514), by the same rules as <paramref name="ChooseSkill"/>.
/// </param>
public readonly record struct PlayerInput(
    Vector2 Move, Vector2 Look, bool Jump, bool Dash = false, bool Melee = false, bool Shoot = false,
    Gameplay.Boon? ChooseBoon = null, bool Interact = false, bool Paused = false, bool Reload = false,
    int? SelectSlot = null, int CycleSlot = 0, Gameplay.MenuKey? PressMenu = null,
    int? TeleportTo = null, bool PlainPace = false, int? TravelFromMapTo = null,
    bool UseSkill = false, Gameplay.SkillKind? ChooseSkill = null, Gameplay.StatusKind? ChooseEffect = null)
{
    /// <summary>No input at all.</summary>
    public static PlayerInput None { get; } = new(Vector2.Zero, Vector2.Zero, false);
}
