using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1579: the faster walk outside combat (issue #978) is a setting, off as delivered. It goes into every tick as
/// the input of the player (<see cref="PlayerInput.PlainPace"/>), so the world never reads a setting. Driven through the
/// world's tick with the input the game builds, <see cref="GameSettings.Applied"/>.
/// </summary>
public class FastWalkSettingTests
{
    private static readonly PlayerBalance Values = Balance.Default.Player;

    // A long corridor along the walking direction, and behind a wall beside it a ghoul that never reaches the player.
    private static GameWorld World()
    {
        var rows = Enumerable.Repeat(".#.", 160).ToList();
        rows[0] = "P#G";
        return new GameWorld(LevelParser.Parse(string.Join('\n', rows)), 1, Balance.Default);
    }

    private static GameWorld EmptiedWorld()
    {
        var world = World();
        world.Ghouls[0].TakeDamage(10_000, []);
        return world;
    }

    private static float SpeedAfterWalking(GameWorld world, GameSettings settings, int ticks = 40)
    {
        RunTicks(world, settings.Applied(JumpTestKit.Forward), ticks);
        return world.Player.HorizontalSpeed;
    }

    [Fact]
    public void As_delivered_the_player_walks_at_the_plain_speed_with_no_enemy_left()
    {
        var world = EmptiedWorld();

        Assert.Equal(Values.MaxSpeed, SpeedAfterWalking(world, GameSettings.Default), 0.01f);
        Assert.True(world.Player.LevelIsEmpty);
        Assert.Equal(Values.MaxSpeed, world.Player.CurrentWalkSpeed, 0.001f);
    }

    [Fact]
    public void Switched_on_the_player_walks_with_the_factor_from_the_balance_and_with_an_enemy_at_the_plain_speed()
    {
        var on = new GameSettings { FastWalkOutOfCombat = true };

        Assert.Equal(Values.MaxSpeed * Values.EmptyLevelSpeedFactor, SpeedAfterWalking(EmptiedWorld(), on), 0.01f);
        Assert.Equal(Values.MaxSpeed, SpeedAfterWalking(World(), on), 0.01f);
    }

    [Fact]
    public void The_switch_counts_from_the_next_tick_on_in_the_same_run()
    {
        var world = EmptiedWorld();
        var on = new GameSettings { FastWalkOutOfCombat = true };

        Assert.Equal(Values.MaxSpeed * Values.EmptyLevelSpeedFactor, SpeedAfterWalking(world, on), 0.01f);
        Assert.Equal(Values.MaxSpeed, SpeedAfterWalking(world, GameSettings.Default), 0.01f);
        Assert.Equal(Values.MaxSpeed * Values.EmptyLevelSpeedFactor, SpeedAfterWalking(world, on), 0.01f);
    }

    [Fact]
    public void The_hands_bob_by_the_share_of_the_plain_speed_while_the_switch_is_off()
    {
        var world = EmptiedWorld();
        var hands = new HandsMotion(world.Player.Id);

        SpeedAfterWalking(world, GameSettings.Default);
        hands.Step(1f, world.Player);

        Assert.Equal(1f, hands.BobStrength, 0.001f);
    }

    [Fact]
    public void The_setting_is_off_by_default_and_survives_a_restart()
    {
        var folder = Path.Combine(Path.GetTempPath(), "silver-and-ash-fastwalk-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(folder, "settings.json");
        try
        {
            Assert.False(GameSettings.Default.FastWalkOutOfCombat);
            Assert.False(SettingsFile.Load(path).FastWalkOutOfCombat);

            Assert.True(SettingsFile.Save(new GameSettings { FastWalkOutOfCombat = true }, path));
            Assert.True(SettingsFile.Load(path).FastWalkOutOfCombat);

            // A file from before the setting keeps it off.
            File.WriteAllText(path, """{ "mouseSensitivity": 1.5 }""");
            Assert.False(SettingsFile.Load(path).FastWalkOutOfCombat);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData(true, "On")]
    [InlineData(false, "Off")]
    public void The_settings_page_has_a_row_for_it(bool on, string shown)
    {
        var layout = new MenuLayout((text, scale) => text.Length * 6 * scale, capHeight: 7, sheetTop: 101);
        var picture = layout.Settings(MenuCanvas.For(854, 480), MenuLayout.FastWalkRow, new GameSettings { FastWalkOutOfCombat = on });
        var row = picture.Rows[MenuLayout.FastWalkRow];

        Assert.Equal(["Fast walk out of combat", shown], picture.Texts.Where(text => row.Encloses(layout.Bounds(text))).Select(text => text.Text));
    }
}
