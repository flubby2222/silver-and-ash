using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>Issue #1016: the flash of a combo hit.</summary>
public class ComboFlashesTests
{
    private static readonly int Life = SimulationClock.SecondsToTicks(ComboFlashes.Seconds);

    [Fact]
    public void A_combo_flashes_where_it_struck_ages_and_goes()
    {
        var flashes = new ComboFlashes(0);
        flashes.OnEvent(Combo(0) with { Place = new Vector3(1f, 2f, 3f) });

        var first = Assert.Single(flashes.Current);
        Assert.Equal((new Vector3(1f, 2f, 3f), 0f), (first.Place, first.Age));

        for (var i = 0; i < Life - 1; i++)
        {
            flashes.Tick();
        }

        Assert.InRange(Assert.Single(flashes.Current).Age, 0.5f, 0.999f);
        flashes.Tick();
        Assert.Empty(flashes.Current);
    }

    [Fact]
    public void The_combo_of_another_player_and_one_without_a_place_do_not_flash()
    {
        var flashes = new ComboFlashes(1);

        flashes.OnEvent(Combo(0) with { Place = Vector3.One });
        flashes.OnEvent(Combo(1));

        Assert.Empty(flashes.Current);
    }

    [Fact]
    public void The_flash_grows_smaller_with_the_distance_within_its_limits()
    {
        var near = ComboFlashes.RadiusPx(0.2f, CameraFrame.PictureHeight);
        var middle = ComboFlashes.RadiusPx(4f, CameraFrame.PictureHeight);
        var far = ComboFlashes.RadiusPx(40f, CameraFrame.PictureHeight);

        Assert.Equal(ComboFlashes.MaxRadiusPx, near);
        Assert.InRange(middle, ComboFlashes.MinRadiusPx + 1, ComboFlashes.MaxRadiusPx - 1);
        Assert.Equal(ComboFlashes.MinRadiusPx, far);
    }

    private static ComboLanded Combo(int player) => new(5, player, Weapon.Blade);
}

/// <summary>Issue #1016: the golden frame - on the bar of an enemy or of the boss that is ready for the other hand.</summary>
public class ComboReadyBarTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };

    private static readonly Balance Sturdy = Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 100_000 } };

    [Fact]
    public void The_bar_of_a_ready_enemy_says_so_for_the_player_who_struck_it()
    {
        var world = new GameWorld(LevelParser.Parse("P\nG"), 1, Sturdy);
        var ghoul = Assert.Single(world.Enemies);
        Assert.False(Assert.Single(Bars(world, world.Player.Id)).ComboReady);

        world.Tick(Melee);
        world.Tick(PlayerInput.None);

        Assert.True(world.IsComboReady(ghoul.Id, world.Player.Id));
        Assert.True(Assert.Single(Bars(world, world.Player.Id)).ComboReady);
        Assert.False(Assert.Single(Bars(world, world.Player.Id + 1)).ComboReady);
        Assert.False(Assert.Single(Bars(world, null)).ComboReady);
    }

    [Fact]
    public void The_boss_bar_says_it_too()
    {
        var balance = Balance.Default with { Gorm = Balance.Default.Gorm with { MaxHealth = 100_000 } };
        var world = GormHallWorld(balance: balance);
        EnterGormHall(world);
        var gorm = world.Gorm!;
        Assert.False(HudReadout.Of(world, world.Player).Boss!.Value.ComboReady);

        // Face him and swing until a blow lands.
        for (var tick = 0; tick < 600 && !world.IsComboReady(gorm.Id, world.Player.Id); tick++)
        {
            Face(world, gorm.Body.Position + new Vector3(0f, gorm.Body.Height / 2f, 0f));
            world.Tick(tick % 2 == 0 ? Melee : PlayerInput.None);
        }

        Assert.True(HudReadout.Of(world, world.Player).Boss!.Value.ComboReady);
    }

    [Fact]
    public void Only_a_ready_boss_has_a_glowing_frame_and_it_glows_around_its_body()
    {
        var layout = new HudLayout(
            HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))),
            PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json"))));
        var world = new GameWorld(LevelParser.Parse("P"));
        var calm = HudReadout.Of(world, world.Player) with { Boss = new HudBoss(Gorm.Name, 0.5f) };
        var canvas = new HudCanvas(854, 480);

        var plain = layout.Arrange(calm, null, canvas);
        var ready = layout.Arrange(calm with { Boss = new HudBoss(Gorm.Name, 0.5f, ComboReady: true) }, null, canvas);

        Assert.Null(plain.ComboGlow);
        var frame = Assert.Single(ready.Parts, part => part.Name == "frame_boss");
        Assert.Equal(layout.BodyOf(frame), ready.ComboGlow);
    }

    private static void Face(GameWorld world, Vector3 target)
    {
        var direction = Vector3.Normalize(target - world.Player.EyePosition);
        var yaw = MathF.Atan2(direction.X, direction.Z) - world.Player.View.YawRadians;
        world.Player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                -MathF.IEEERemainder(yaw, MathF.Tau) / ControlSettings.MouseSensitivity,
                -(MathF.Asin(direction.Y) - world.Player.View.PitchRadians) / ControlSettings.MouseSensitivity),
        });
    }

    private static IReadOnlyList<EnemyLifeBar> Bars(GameWorld world, int? playerId) =>
        EnemyLifeBarLayout.Of(world, world.Player.EyePosition, Vector3.UnitZ, true, null, playerId);
}
