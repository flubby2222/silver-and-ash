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

/// <summary>
/// Issue #1016: the combo sign - under the bar of an enemy that waits for the other hand, with the bars off as well, and
/// under the boss's bar.
/// </summary>
public class ComboSignTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };

    private static readonly PlayerInput Shot = PlayerInput.None with { Shoot = true };

    private static readonly Balance Sturdy = Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 100_000 } };

    [Theory]
    [InlineData(false, WeaponHand.Ranged)]
    [InlineData(true, WeaponHand.Melee)]
    public void A_struck_enemy_carries_the_sign_of_the_other_hand_for_that_player_until_the_window_ends(bool shoot, WeaponHand next)
    {
        var world = new GameWorld(LevelParser.Parse("P\nG"), 1, Sturdy);
        var ghoul = Assert.Single(world.Enemies);
        Assert.Empty(Signs(world, world.Player.Id));

        Face(world, ghoul.Body.Position + new Vector3(0f, ghoul.Body.Height / 2f, 0f));
        world.Tick(shoot ? Shot : Melee);
        world.Tick(PlayerInput.None);

        var sign = Assert.Single(Signs(world, world.Player.Id));
        Assert.Equal((ghoul.Id, next), (sign.EnemyId, sign.NextHand));
        Assert.Empty(Signs(world, world.Player.Id + 1));

        for (var tick = 0; tick <= SimulationClock.SecondsToTicks(world.Balance.Combo.Window); tick++)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.Empty(Signs(world, world.Player.Id));
    }

    [Fact]
    public void With_the_bars_off_the_sign_stands_where_it_stands_with_them()
    {
        var world = new GameWorld(LevelParser.Parse("P\nG"), 1, Sturdy);
        world.Tick(Melee);
        world.Tick(PlayerInput.None);

        var bar = Assert.Single(EnemyLifeBarLayout.Of(world, world.Player.EyePosition, Vector3.UnitZ, true));
        var sign = Assert.Single(Signs(world, world.Player.Id));

        Assert.Empty(EnemyLifeBarLayout.Of(world, world.Player.EyePosition, Vector3.UnitZ, false));
        Assert.Equal((bar.Anchor, bar.Distance, bar.Class), (sign.Anchor, sign.Distance, sign.Class));
    }

    [Theory]
    [InlineData(EnemyClass.Normal, 3f)]
    [InlineData(EnemyClass.Normal, 12f)]
    [InlineData(EnemyClass.Elite, 3f)]
    [InlineData(EnemyClass.Elite, 12f)]
    [InlineData(EnemyClass.ElitePlus, 3f)]
    [InlineData(EnemyClass.ElitePlus, 12f)]
    public void The_sign_stands_under_the_bar_and_beside_the_gem(EnemyClass enemyClass, float distance)
    {
        const int centre = 400;
        const int anchorRow = 200;
        var bar = new EnemyLifeBar(1, enemyClass, 1f, Vector3.Zero, distance);
        var barBottom = anchorRow - bar.BottomLiftPx;
        // The gem, with the wings of an elite plus, reaches this far from the middle of the bar.
        var gemReach = enemyClass == EnemyClass.ElitePlus ? bar.GemRadiusPx + 3 : bar.GemRadiusPx;

        var (left, top) = ComboSignLayout.Place(
            new ComboSign(1, enemyClass, Vector3.Zero, distance, WeaponHand.Melee), centre, anchorRow);

        Assert.Equal(barBottom + 1, top);
        Assert.True(left > centre + gemReach + 1, $"The sign at {left} covers the gem, which reaches {centre + gemReach}.");
        Assert.InRange(left + ComboSignLayout.SizePx, centre - (bar.WidthPx / 2) + bar.WidthPx, centre + bar.WidthPx);
    }

    [Fact]
    public void The_boss_has_his_sign_in_the_hud_and_none_over_his_head()
    {
        var balance = Balance.Default with { Gorm = Balance.Default.Gorm with { MaxHealth = 100_000 } };
        var world = GormHallWorld(balance: balance);
        EnterGormHall(world);
        var gorm = world.Gorm!;
        Assert.Null(HudReadout.Of(world, world.Player).Boss!.Value.ComboHand);

        // Face him and swing until a blow lands.
        for (var tick = 0; tick < 600 && !world.IsComboReady(gorm.Id, world.Player.Id); tick++)
        {
            Face(world, gorm.Body.Position + new Vector3(0f, gorm.Body.Height / 2f, 0f));
            world.Tick(tick % 2 == 0 ? Melee : PlayerInput.None);
        }

        Assert.Equal(WeaponHand.Ranged, HudReadout.Of(world, world.Player).Boss!.Value.ComboHand);
        Assert.DoesNotContain(Signs(world, world.Player.Id), sign => sign.EnemyId == gorm.Id);
    }

    [Fact]
    public void The_sign_of_the_boss_stands_under_the_middle_of_his_bar_and_clear_of_the_notice_below()
    {
        var layout = new HudLayout(
            HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))),
            PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json"))));
        var world = new GameWorld(LevelParser.Parse("P"));
        var calm = HudReadout.Of(world, world.Player) with { Boss = new HudBoss(Gorm.Name, 0.5f) };
        var canvas = new HudCanvas(854, 480);

        var plain = layout.Arrange(calm, null, canvas);
        var ready = layout.Arrange(calm with { Boss = new HudBoss(Gorm.Name, 0.5f, WeaponHand.Melee) }, null, canvas);

        Assert.Null(plain.ComboSign);
        var sign = Assert.NotNull(ready.ComboSign);
        var frame = layout.Bounds(Assert.Single(ready.Parts, part => part.Name == "frame_boss"));
        Assert.Equal(WeaponHand.Melee, sign.NextHand);
        var bar = layout.Bounds(Assert.Single(ready.Parts, part => part.Name == "boss_empty"));
        Assert.True(sign.Area.Y >= bar.Bottom, $"The sign at {sign.Area.Y} covers the boss's bar, which ends at {bar.Bottom}.");
        Assert.True(sign.Area.Y + sign.Area.Height <= layout.BossBottom + HudLayout.Spacing);
        Assert.InRange(sign.Area.X + (sign.Area.Width / 2) - (frame.X + (frame.Width / 2)), -1, 1);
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

    private static IReadOnlyList<ComboSign> Signs(GameWorld world, int playerId) =>
        ComboSignLayout.Of(world, world.Player.EyePosition, Vector3.UnitZ, null, playerId);
}
