using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The two versions of the marks beside the crosshair offered for the choice after the film (issue #1017).</summary>
public enum ComboMarkStyle
{
    /// <summary>A thin arc on each side of the dot that draws in from both ends.</summary>
    Arc,

    /// <summary>A short straight stroke from the dot outwards that draws back towards the dot.</summary>
    Stroke,
}

/// <summary>
/// One mark beside the crosshair: left of the dot for <see cref="WeaponHand.Melee"/> (the left mouse button), right of it
/// for <see cref="WeaponHand.Ranged"/> (the right one). <paramref name="Left"/> is the share of the window that is left
/// (1 to 0), <paramref name="Age"/> the ticks since the mark appeared or the combo landed, <paramref name="Fired"/> true
/// for the short flare of a landed combo.
/// </summary>
public readonly record struct ComboMark(WeaponHand Hand, float Left, int Age, bool Fired);

/// <summary>
/// What the crosshair of one player shows of the combo of both hands (issue #1017): the side whose hand is next while the
/// enemy struck last carries the chance, drawing in as the window runs out - and a short flare of the side that landed the
/// combo. The chance comes from the world (<see cref="GameWorld.ComboChanceOf"/>), the flare from
/// <see cref="ComboLanded"/>; counted in ticks, so it stands still with the world. The game only draws it.
/// </summary>
/// <param name="playerId">The player whose screen this is.</param>
public sealed class ComboCrosshair(int playerId)
{
    /// <summary>How long the flare of a landed combo lasts.</summary>
    public const int FireTicks = 8;

    private WeaponHand _fired;
    private int _fireAge = FireTicks;

    /// <summary>Starts the flare if <paramref name="gameEvent"/> is a combo of this player.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        if (gameEvent is ComboLanded combo && combo.PlayerId == playerId && WeaponCombo.HandOf(combo.Weapon) is { } hand)
        {
            _fired = hand;
            _fireAge = 0;
        }
    }

    /// <summary>One simulation tick goes by.</summary>
    public void Tick()
    {
        if (_fireAge < FireTicks)
        {
            _fireAge++;
        }
    }

    /// <summary>
    /// The marks to draw now; none for a dead player. The flare gives way to a new chance on the same side.
    /// </summary>
    public IReadOnlyList<ComboMark> Marks(GameWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        var marks = new List<ComboMark>(2);
        if (world.Players.FirstOrDefault(player => player.Id == playerId) is not { IsDead: false })
        {
            return marks;
        }

        var chance = world.ComboChanceOf(playerId);
        if (_fireAge < FireTicks && chance?.NextHand != _fired)
        {
            marks.Add(new ComboMark(_fired, 1f, _fireAge, Fired: true));
        }

        if (chance is { } open)
        {
            marks.Add(new ComboMark(
                open.NextHand, (float)open.TicksLeft / open.WindowTicks, open.WindowTicks - open.TicksLeft, Fired: false));
        }

        return marks;
    }
}
