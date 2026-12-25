using System.Numerics;
using System.Text.Json;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issues #1279 and #1315: the health bar over an enemy's head. Core says which enemy shows a bar, of which class, how full
/// and where; the game only draws it. Everything runs on worlds built by the real <see cref="GameWorld"/>.
/// </summary>
public class EnemyLifeBarLayoutTests
{
    private static readonly Balance AllVariants = Balance.Default with
    {
        Variants = new VariantsBalance { Ghoul = Balance.Default.Variants.Ghoul with { MinDistance = 0, Chance = 1f, MaxChance = 1f } },
    };

    private static Vector3 Forward => Vector3.UnitZ;

    private static IReadOnlyList<EnemyLifeBar> Bars(GameWorld world, bool barsOn = true) =>
        EnemyLifeBarLayout.Of(world, world.Player.EyePosition, Forward, barsOn);

    // ---- The class of every kind and variant --------------------------------------------------------------------------

    [Fact]
    public void An_ordinary_ghoul_is_normal_and_a_variant_ghoul_is_elite()
    {
        Assert.Equal(EnemyClass.Normal, Assert.Single(new GameWorld(LevelParser.Parse("P\nG"), 1, Balance.Default).Enemies).Class);
        Assert.Equal(EnemyClass.Elite, Assert.Single(new GameWorld(LevelParser.Parse("P\nG"), 1, AllVariants).Enemies).Class);
    }

    [Fact]
    public void A_bat_is_normal()
    {
        Assert.Equal(EnemyClass.Normal, Assert.Single(new GameWorld(LevelParser.Parse("P\n.\nB")).Enemies).Class);
    }

    [Fact]
    public void A_crypt_warden_is_elite_plus()
    {
        var level = LevelParser.Parse("P\n.\n.").WithEnemies([], [], null, [(0, 2)]);

        Assert.Equal(EnemyClass.ElitePlus, Assert.Single(new GameWorld(level).Enemies).Class);
    }

    [Fact]
    public void Gorm_is_the_boss()
    {
        string[] rows = ["...P...", ".......", ".......", "...T...", ".......", ".......", "......."];

        var world = new GameWorld(LevelParser.Parse(string.Join('\n', rows)));

        Assert.Equal(EnemyClass.Boss, Assert.Single(world.Enemies).Class);
    }

    // ---- Who shows a bar ----------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(EnemyClass.Normal, true, true)]
    [InlineData(EnemyClass.Normal, false, false)]
    [InlineData(EnemyClass.Elite, true, true)]
    [InlineData(EnemyClass.Elite, false, false)]
    [InlineData(EnemyClass.ElitePlus, true, true)]
    [InlineData(EnemyClass.ElitePlus, false, false)]
    [InlineData(EnemyClass.Boss, true, false)]
    [InlineData(EnemyClass.Boss, false, false)]
    public void Every_bar_follows_the_setting_and_the_boss_never_shows_one(EnemyClass enemyClass, bool setting, bool shows)
    {
        Assert.Equal(shows, EnemyLifeBarLayout.ShowsBar(enemyClass, setting));
    }

    [Fact]
    public void With_the_setting_off_no_class_shows_a_bar()
    {
        Assert.All(Enum.GetValues<EnemyClass>(), enemyClass => Assert.False(EnemyLifeBarLayout.ShowsBar(enemyClass, barsOn: false)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void An_ordinary_ghoul_in_the_world_has_a_bar_only_with_the_setting_on(bool setting, int expected)
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\nG"));

        Assert.Equal(expected, Bars(world, setting).Count);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void An_elite_ghoul_and_a_crypt_warden_have_a_bar_only_with_the_setting_on(bool setting, int expected)
    {
        var elite = new GameWorld(LevelParser.Parse("P\n.\n.\nG"), 1, AllVariants);
        var warden = new GameWorld(LevelParser.Parse("P\n.\n.\n.").WithEnemies([], [], null, [(0, 3)]));

        Assert.Equal(EnemyClass.Elite, Assert.Single(elite.Enemies).Class);
        Assert.Equal(EnemyClass.ElitePlus, Assert.Single(warden.Enemies).Class);
        Assert.Equal(expected, Bars(elite, setting).Count);
        Assert.Equal(expected, Bars(warden, setting).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gorm_has_no_bar_over_his_head(bool setting)
    {
        string[] rows = ["...P...", ".......", ".......", "...T...", ".......", ".......", "......."];
        var world = new GameWorld(LevelParser.Parse(string.Join('\n', rows)));

        Assert.Empty(Bars(world, setting));
    }

    [Fact]
    public void A_dead_ghoul_has_no_bar()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\nG"));
        Assert.Single(Bars(world));

        world.Ghouls[0].TakeDamage(10_000, []);

        Assert.True(world.Ghouls[0].IsDead);
        Assert.Empty(Bars(world));
    }

    [Fact]
    public void The_share_is_the_life_left_of_the_enemy()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\nG"));
        Assert.Equal(1f, Assert.Single(Bars(world)).Share);

        var ghoul = world.Ghouls[0];
        ghoul.TakeDamage(1, []);

        Assert.True(ghoul.Health < ghoul.MaxHealth);
        Assert.Equal(ghoul.Health / (float)ghoul.MaxHealth, Assert.Single(Bars(world)).Share, 5);
    }

    [Fact]
    public void A_bar_stands_just_over_the_head_of_its_enemy()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\nG"));
        var ghoul = world.Ghouls[0];
        var topOfHead = ghoul.ShotBodies.Max(shot => shot.Position.Y + shot.Height);

        var bar = Assert.Single(Bars(world));

        Assert.Equal(ghoul.Id, bar.EnemyId);
        Assert.Equal(topOfHead + EnemyLifeBarLayout.HeadClearance, bar.Anchor.Y, 4);
        Assert.Equal(ghoul.ShownPosition.X, bar.Anchor.X, 4);
        Assert.Equal(ghoul.ShownPosition.Z, bar.Anchor.Z, 4);
        Assert.Equal(Vector3.Distance(world.Player.EyePosition, bar.Anchor), bar.Distance, 4);
    }

    // ---- Distance, view and walls -------------------------------------------------------------------------------------

    [Fact]
    public void A_bar_beyond_fourteen_metres_is_not_shown_and_one_within_is()
    {
        // Cells are two metres: the ghoul in row 5 stands 10 m away, the one in row 9 stands 18 m away.
        var near = new GameWorld(LevelParser.Parse("P\n.\n.\n.\n.\nG"));
        var far = new GameWorld(LevelParser.Parse("P\n.\n.\n.\n.\n.\n.\n.\n.\nG"));

        Assert.Single(Bars(near));
        Assert.Empty(Bars(far));
    }

    [Fact]
    public void The_limit_is_the_bars_own_and_lies_below_the_sight_of_the_labels()
    {
        // The limit must be what decides here, not ShowroomLabelSight.MaxDistance (16 m): the eye stands exactly 5 cm
        // short of the limit and 5 cm past it from the bar's anchor, in the open row, in front of the camera.
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\n.\n.\n.\n.\n.\n.\nG"));
        var anchor = Assert.Single(EnemyLifeBarLayout.Of(world, world.Player.EyePosition + (Forward * 6f), Forward, true)).Anchor;
        Assert.True(EnemyLifeBarLayout.LimitMetres + 0.05f < 16f);

        var inside = EnemyLifeBarLayout.Of(world, anchor - (Forward * (EnemyLifeBarLayout.LimitMetres - 0.05f)), Forward, true);
        var outside = EnemyLifeBarLayout.Of(world, anchor - (Forward * (EnemyLifeBarLayout.LimitMetres + 0.05f)), Forward, true);

        Assert.Equal(EnemyLifeBarLayout.LimitMetres - 0.05f, Assert.Single(inside).Distance, 3);
        Assert.Empty(outside);
    }

    [Fact]
    public void A_bar_behind_the_camera_is_not_shown()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\nG"));

        Assert.Single(EnemyLifeBarLayout.Of(world, world.Player.EyePosition, Forward, true));
        Assert.Empty(EnemyLifeBarLayout.Of(world, world.Player.EyePosition, -Forward, true));
    }

    [Fact]
    public void An_enemy_behind_a_wall_shows_no_bar()
    {
        var open = new GameWorld(LevelParser.Parse("P\n.\n.\nG"));
        var walled = new GameWorld(LevelParser.Parse("P\n#\n.\nG"));

        Assert.Single(Bars(open));
        Assert.Empty(Bars(walled));
    }

    [Fact]
    public void A_nearer_bar_comes_later_in_the_list_than_a_farther_one()
    {
        var level = LevelParser.Parse("P\n.\n.\n.\n.\nG").WithEnemies([(0, 2), (0, 4), (0, 3)], [], null, null);
        var world = new GameWorld(level);

        var bars = Bars(world);

        Assert.Equal(3, bars.Count);
        Assert.Equal(bars.OrderByDescending(bar => bar.Distance).Select(bar => bar.EnemyId), bars.Select(bar => bar.EnemyId));
        Assert.True(bars[0].Distance > bars[2].Distance);
    }

    // ---- Measures and the strip for damage numbers --------------------------------------------------------------------

    [Theory]
    [InlineData(EnemyClass.Normal, 40, 20)]
    [InlineData(EnemyClass.Elite, 48, 26)]
    [InlineData(EnemyClass.ElitePlus, 58, 32)]
    public void The_bar_is_widest_up_to_four_metres_narrowest_from_ten_and_linear_between(EnemyClass enemyClass, int near, int far)
    {
        Assert.Equal(near, EnemyLifeBarLayout.WidthPx(enemyClass, 1f));
        Assert.Equal(near, EnemyLifeBarLayout.WidthPx(enemyClass, EnemyLifeBarLayout.NearMetres));
        Assert.Equal(far, EnemyLifeBarLayout.WidthPx(enemyClass, EnemyLifeBarLayout.FarMetres));
        Assert.Equal(far, EnemyLifeBarLayout.WidthPx(enemyClass, 14f));
        var middle = (EnemyLifeBarLayout.NearMetres + EnemyLifeBarLayout.FarMetres) / 2f;
        Assert.Equal((int)MathF.Round((near + far) / 2f), EnemyLifeBarLayout.WidthPx(enemyClass, middle));
    }

    [Fact]
    public void Only_the_elite_classes_have_a_gem_and_the_ordinary_bar_has_none()
    {
        Assert.Equal(0, EnemyLifeBarLayout.GemRadiusPx(EnemyClass.Normal, 4f));
        Assert.Equal(4, EnemyLifeBarLayout.GemRadiusPx(EnemyClass.Elite, 4f));
        Assert.Equal(3, EnemyLifeBarLayout.GemRadiusPx(EnemyClass.Elite, 10f));
        Assert.Equal(5, EnemyLifeBarLayout.GemRadiusPx(EnemyClass.ElitePlus, 4f));
        Assert.Equal(4, EnemyLifeBarLayout.GemRadiusPx(EnemyClass.ElitePlus, 10f));
        Assert.Null(EnemyLifeBarLayout.GemColour(EnemyClass.Normal));
        Assert.Null(EnemyLifeBarLayout.GemColour(EnemyClass.Boss));
        Assert.Equal(EnemyLifeBarLayout.EliteGem, EnemyLifeBarLayout.GemColour(EnemyClass.Elite));
        Assert.Equal(EnemyLifeBarLayout.ElitePlusGem, EnemyLifeBarLayout.GemColour(EnemyClass.ElitePlus));
    }

    [Fact]
    public void A_class_without_a_bar_has_no_measures()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EnemyLifeBarLayout.WidthPx(EnemyClass.Boss, 4f));
    }

    [Theory]
    [InlineData(EnemyClass.Normal, 4f, 3, 8)]
    [InlineData(EnemyClass.Elite, 4f, 9, 16)]
    [InlineData(EnemyClass.ElitePlus, 4f, 11, 20)]
    [InlineData(EnemyClass.Elite, 10f, 7, 14)]
    public void The_bar_takes_a_fixed_strip_over_the_head_and_the_strip_for_numbers_stands_above_it(EnemyClass enemyClass, float distance, int bottomLift, int topLift)
    {
        var bar = new EnemyLifeBar(1, enemyClass, 1f, Vector3.Zero, distance);

        Assert.Equal(bottomLift, bar.BottomLiftPx);
        Assert.Equal(topLift, bar.TopLiftPx);
        // The strip for the damage numbers (#343) starts at the top of the bar: the timers start above it.
        Assert.Equal(10, EnemyLifeBarLayout.NumberStripPx);
        Assert.Equal(topLift + 10, bar.TimerLiftPx);
    }

    [Fact]
    public void The_game_lifts_the_timers_by_the_lift_that_leaves_the_strip_free_and_the_bar_by_the_lift_of_the_timers()
    {
        // The drawing is in Game and has no tests: this holds that it asks the layout for the lift with the strip, never for
        // the bar's top alone, and hands the timers' lift (stun sparks, flames) on to the bars.
        var painter = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/WorldPainter.cs"));

        Assert.Contains("bar => bar.TimerLiftPx", painter);
        Assert.DoesNotContain("bar.TopLiftPx", painter);
        Assert.Contains("readout => readout.TimerLift", painter);
    }

    [Fact]
    public void A_bar_stands_as_high_as_the_timers_of_the_enemy_when_the_stun_sparks_lift_them()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\nG"));
        var id = Assert.Single(world.Enemies).Id;
        var plain = Assert.Single(Bars(world)).Anchor;

        var lifted = Assert.Single(EnemyLifeBarLayout.Of(
            world, world.Player.EyePosition, Forward, true, new Dictionary<int, float> { [id] = 0.4f })).Anchor;

        Assert.Equal(plain.Y + 0.4f, lifted.Y, 3);
    }

    // ---- The gem colours of the palette -------------------------------------------------------------------------------

    [Fact]
    public void The_gem_colours_are_the_ones_of_the_palette()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(RepositoryFiles.Find("assets/palette/hauptpalette.json")));
        var entries = json.RootElement.GetProperty("lebensbalken").EnumerateArray().ToDictionary(
            entry => entry.GetProperty("klasse").GetString()!,
            entry => entry.GetProperty("body"));

        static HudColor Colour(JsonElement rgb) => new((byte)rgb[0].GetInt32(), (byte)rgb[1].GetInt32(), (byte)rgb[2].GetInt32());

        Assert.Equal(2, entries.Count);
        Assert.Equal(Colour(entries["Elite"]), EnemyLifeBarLayout.EliteGem);
        Assert.Equal(Colour(entries["Elite plus"]), EnemyLifeBarLayout.ElitePlusGem);
    }
}
