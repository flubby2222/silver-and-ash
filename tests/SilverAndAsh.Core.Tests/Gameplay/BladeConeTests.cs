using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>The blade's thrust is narrow and long (issue #977): the cone of the hit is 60 degrees, the real swing runs on it.</summary>
public class BladeConeTests
{
    private static readonly MeleeBalance Blade = Balance.Default.Blade;
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };

    // An open room (cells of 2 m); the player stands in its middle looking along +Z.
    private const string Room = ".......\n.......\n.......\n...P...\nG.....G\nG.....G\n.......";

    /// <summary>Ghouls that neither see nor walk, so they stand where they were put, and survive, so a hit shows in their health.</summary>
    private static readonly Balance StillGhouls = Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 10_000, SightRange = 0f } };

    /// <summary>The ghoul stands <paramref name="ahead"/> metres in front of the eyes and <paramref name="aside"/> metres to the right.</summary>
    private static int HealthLostAfterSwing(float ahead, float aside, bool charged = false)
    {
        var world = new GameWorld(LevelParser.Parse(Room), 1, StillGhouls);
        world.Player.EquipMelee(WeaponKind.SilverBlade);
        var forward = Vector3.Normalize(world.Player.View.Forward with { Y = 0f });
        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        var ghoul = world.Ghouls[0];
        ghoul.PlaceAt((world.Player.EyePosition + forward * ahead + right * aside) with { Y = world.Player.Position.Y });
        Run(world, Melee, charged ? SimulationClock.SecondsToTicks(Blade.ChargeTime) + 2 : 1);
        Run(world, PlayerInput.None, 1);
        return StillGhouls.Ghoul.MaxHealth - ghoul.Health;
    }

    [Fact]
    public void The_cone_of_the_blade_is_the_narrow_one_of_the_thrust()
    {
        Assert.Equal(60f, Blade.Angle);
        Assert.Equal(2.5f, Blade.Range);
    }

    [Fact]
    public void A_ghoul_straight_ahead_at_the_edge_of_the_reach_is_hit_by_the_swing()
    {
        Assert.True(HealthLostAfterSwing(Blade.Range, 0f) > 0);
    }

    [Fact]
    public void A_ghoul_close_in_front_of_the_player_is_still_hit()
    {
        // One metre ahead, straight: close enough that the cone's tip behind the eyes matters, and in the middle.
        Assert.True(HealthLostAfterSwing(1.0f, 0.0f) > 0);
    }

    [Fact]
    public void A_ghoul_to_the_side_outside_the_new_cone_is_no_longer_hit_the_charged_thrust_included()
    {
        // 1.4 m ahead, 1.5 m aside: 36 degrees off the looking direction seen from the tip - inside the old cone of 90, outside 60.
        Assert.Equal(0, HealthLostAfterSwing(1.4f, 1.5f));
        Assert.Equal(0, HealthLostAfterSwing(1.4f, 1.5f, charged: true));
        // The same distance nearer to the middle is hit, by the swing and by the charged thrust.
        Assert.True(HealthLostAfterSwing(1.4f, 0.8f) > 0);
        Assert.True(HealthLostAfterSwing(1.4f, 0.8f, charged: true) > 0);
    }
}
