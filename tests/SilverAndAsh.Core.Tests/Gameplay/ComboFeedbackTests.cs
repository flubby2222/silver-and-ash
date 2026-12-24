using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1016: what Core tells about the combo of both hands - the event of the second hit, and whether a target is
/// ready for it (the golden frame). Played tick by tick with <see cref="Balance.Default"/>; only the dummy's health is
/// raised.
/// </summary>
public class ComboFeedbackTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };

    private static readonly Balance Sturdy = Balance.Default with { Dummy = Balance.Default.Dummy with { MaxHealth = 100_000 } };

    private static readonly int Window = SimulationClock.SecondsToTicks(Balance.Default.Combo.Window);

    [Fact]
    public void The_second_hit_reports_the_combo_at_the_middle_of_the_target()
    {
        var world = AtADummy(Sturdy);

        var first = Swing(world);
        var second = Run(world, Shoot, 1);

        Assert.Empty(first.OfType<ComboLanded>());
        var combo = Assert.Single(second.OfType<ComboLanded>());
        Assert.Equal(new ComboLanded(world.Dummies[0].Id, world.Player.Id, Weapon.Pistol), combo);
        var body = world.Dummies[0].Body;
        Assert.Equal(body.Position + new Vector3(0f, body.Height / 2f, 0f), combo.Place);
    }

    [Fact]
    public void All_pellets_of_the_completing_shot_report_one_combo()
    {
        var world = AtADummy(Sturdy);
        world.Player.Equip(0, WeaponKind.Blunderbuss);
        Swing(world);

        var events = Run(world, Shoot, 1);

        Assert.True(events.OfType<DummyHit>().Count() > 1);
        Assert.Single(events.OfType<ComboLanded>());
    }

    [Fact]
    public void A_switched_off_combo_reports_nothing_and_readies_nothing()
    {
        var off = Sturdy with { Combo = Sturdy.Combo with { DamageMultiplier = 1 } };
        var world = AtADummy(off);

        Swing(world);
        Assert.False(world.IsComboReady(world.Dummies[0].Id, world.Player.Id));
        var events = Run(world, Shoot, 1);

        Assert.Empty(events.OfType<ComboLanded>());
    }

    // The frame glows exactly while a hit in the next tick would still complete the combo.
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void Ready_says_what_a_shot_in_the_next_tick_does(int fromWindow)
    {
        var world = AtADummy(Sturdy);
        world.Tick(Melee);
        world.Tick(PlayerInput.None);   // the swing hits in this tick
        RunTicks(world, PlayerInput.None, Window + fromWindow);
        var ready = world.IsComboReady(world.Dummies[0].Id, world.Player.Id);

        var events = Run(world, Shoot, 1);

        Assert.Equal(fromWindow < 0, ready);
        Assert.Equal(ready, Assert.Single(events.OfType<DummyHit>()).Critical);
        Assert.Equal(ready, events.OfType<ComboLanded>().Any());
    }

    [Fact]
    public void Ready_is_used_up_by_the_combo_and_belongs_to_one_player_and_one_target()
    {
        var world = AtADummy(Sturdy);
        var dummy = world.Dummies[0].Id;
        Swing(world);

        Assert.True(world.IsComboReady(dummy, world.Player.Id));
        Assert.False(world.IsComboReady(dummy, world.Player.Id + 1));
        Assert.False(world.IsComboReady(dummy + 1, world.Player.Id));
        Run(world, Shoot, 1);

        Assert.False(world.IsComboReady(dummy, world.Player.Id));
    }

    private static GameWorld AtADummy(Balance balance)
    {
        var world = new GameWorld(LevelParser.Parse("P\nD"), 0, balance);
        var body = world.Dummies[0].Body;
        var direction = Vector3.Normalize(body.Position + new Vector3(0f, body.Height / 2f, 0f) - world.Player.EyePosition);
        world.Player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                -(MathF.Atan2(direction.X, direction.Z) - world.Player.View.YawRadians) / ControlSettings.MouseSensitivity,
                -(MathF.Asin(direction.Y) - world.Player.View.PitchRadians) / ControlSettings.MouseSensitivity),
        });
        return world;
    }

    private static List<GameEvent> Swing(GameWorld world)
    {
        var events = Run(world, Melee, 1);
        events.AddRange(Run(world, PlayerInput.None, 1));
        return events;
    }
}
