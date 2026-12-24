using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1017: the marks beside the crosshair - which side shows, how long, and that they go the moment the chance
/// does. Played tick by tick with <see cref="Balance.Default"/>; only healths are changed.
/// </summary>
public class ComboCrosshairTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };

    private static readonly PlayerInput Shot = PlayerInput.None with { Shoot = true };

    private static readonly int Window = SimulationClock.SecondsToTicks(Balance.Default.Combo.Window);

    private static readonly Balance Sturdy = Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 100_000 } };

    [Theory]
    [InlineData(false, WeaponHand.Ranged)]
    [InlineData(true, WeaponHand.Melee)]
    public void The_other_hand_is_shown_and_its_time_runs_out_tick_by_tick(bool shoot, WeaponHand next)
    {
        var world = new GameWorld(LevelParser.Parse("P\nD"), 1, Balance.Default);
        var crosshair = new ComboCrosshair(world.Player.Id);
        FaceIt(world, world.Dummies[0]);
        Assert.Empty(crosshair.Marks(world));

        Step(world, crosshair, shoot ? Shot : Melee);
        if (!shoot)
        {
            Step(world, crosshair, PlayerInput.None);   // the swing hits in this tick
        }

        for (var age = 0; age < Window; age++)
        {
            var mark = Assert.Single(crosshair.Marks(world));
            Assert.Equal((next, age, false), (mark.Hand, mark.Age, mark.Fired));
            Assert.Equal((float)(Window - age) / Window, mark.Left, 5);
            Step(world, crosshair, PlayerInput.None);
        }

        Assert.Empty(crosshair.Marks(world));
    }

    [Fact]
    public void A_landed_combo_takes_the_mark_away_and_flares_on_its_side_for_a_moment()
    {
        var world = new GameWorld(LevelParser.Parse("P\nD"), 1, Balance.Default with { Dummy = Balance.Default.Dummy with { MaxHealth = 100_000 } });
        var crosshair = new ComboCrosshair(world.Player.Id);
        var other = new ComboCrosshair(world.Player.Id + 1);
        FaceIt(world, world.Dummies[0]);
        Step(world, crosshair, Melee);
        Step(world, crosshair, PlayerInput.None);

        Step(world, crosshair, Shot);
        foreach (var gameEvent in world.Events)
        {
            other.OnEvent(gameEvent);
        }

        Assert.Null(world.ComboChanceOf(world.Player.Id));
        Assert.Empty(other.Marks(world));
        var flare = Assert.Single(crosshair.Marks(world));
        Assert.Equal((WeaponHand.Ranged, true), (flare.Hand, flare.Fired));

        for (var tick = 0; tick < 7; tick++)
        {
            Step(world, crosshair, PlayerInput.None);
        }

        Assert.Empty(crosshair.Marks(world));
    }

    [Fact]
    public void The_enemy_struck_last_counts_and_no_older_mark_takes_its_place()
    {
        var world = TwoGhouls(Sturdy);
        var (left, right) = (world.Ghouls[0], world.Ghouls[1]);
        var player = world.Player;

        FaceIt(world, left);
        world.Tick(Melee);
        world.Tick(PlayerInput.None);
        Assert.Equal(WeaponHand.Ranged, world.ComboChanceOf(player.Id)!.Value.NextHand);
        Assert.Null(world.ComboChanceOf(player.Id + 1));

        FaceIt(world, right);
        world.Tick(Shot);
        Assert.Equal(WeaponHand.Melee, world.ComboChanceOf(player.Id)!.Value.NextHand);
        Assert.True(world.IsComboReady(left.Id, player.Id));   // the older mark is still open ...

        world.Tick(PlayerInput.None);
        for (var tick = 0; tick < SimulationClock.SecondsToTicks(Balance.Default.Pistol.Cooldown); tick++)
        {
            world.Tick(PlayerInput.None);
        }

        world.Tick(Shot);                                       // ... but the last one struck is the right ghoul
        Assert.Equal(Window, world.ComboChanceOf(player.Id)!.Value.TicksLeft);
    }

    [Fact]
    public void A_dead_enemy_takes_its_mark_with_it()
    {
        // Two blade hits of the same hand: the second kills and would otherwise leave a fresh mark on the dead ghoul.
        var weak = Sturdy with { Ghoul = Sturdy.Ghoul with { MaxHealth = Balance.Default.Blade.Damage + 1, Speed = 0 } };
        var world = new GameWorld(LevelParser.Parse("P\nG"), 1, weak);
        var ghoul = Assert.Single(world.Ghouls);
        var crosshair = new ComboCrosshair(world.Player.Id);
        FaceIt(world, ghoul);
        Step(world, crosshair, Melee);
        Step(world, crosshair, PlayerInput.None);
        Assert.Single(crosshair.Marks(world));

        for (var tick = 0; tick < 120 && !ghoul.IsDead; tick++)
        {
            FaceIt(world, ghoul);
            Step(world, crosshair, tick % 2 == 0 ? Melee : PlayerInput.None);
        }

        Assert.True(ghoul.IsDead);
        Assert.Empty(crosshair.Marks(world));
    }

    [Fact]
    public void A_dead_player_sees_no_mark()
    {
        var deadly = Sturdy with { Player = Sturdy.Player with { MaxHealth = 1 } };
        var world = new GameWorld(LevelParser.Parse("P\nG"), 1, deadly);
        var crosshair = new ComboCrosshair(world.Player.Id);
        var seenMarkAlive = false;
        for (var tick = 0; tick < 1200 && !world.Player.IsDead; tick++)
        {
            FaceIt(world, world.Ghouls[0]);
            Step(world, crosshair, tick % 30 == 0 ? Melee : PlayerInput.None);
            seenMarkAlive |= crosshair.Marks(world).Count > 0 && !world.Player.IsDead;
        }

        Assert.True(seenMarkAlive);
        Assert.True(world.Player.IsDead);
        Assert.Empty(crosshair.Marks(world));
    }

    public static TheoryData<ComboMarkStyle, float> StylesAndScales()
    {
        var data = new TheoryData<ComboMarkStyle, float>();
        foreach (var style in Enum.GetValues<ComboMarkStyle>())
        {
            // 854x480, 800x600 (the HUD canvas is 768 wide), 1280x720, 1920x1080, 2560x1440, 3840x2160
            foreach (var scale in new[] { 1f, 800f / 768f, 1280f / 854f, 1920f / 854f, 3f, 4.5f })
            {
                data.Add(style, scale);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(StylesAndScales))]
    public void The_side_alone_tells_the_hand_and_the_mark_keeps_clear_of_dot_and_hints(ComboMarkStyle style, float scale)
    {
        var cell = ComboMarkShape.CellPx(scale);
        var hint = HudTextLines.Of(HudText.ReloadHint, HudTextLines.SmallestScreenHeight);
        var hintBelowMiddle = hint.Top - (HudTextLines.SmallestScreenHeight / 2);
        var dot = 2.2f * scale;

        for (var age = 0; age < Window; age++)
        {
            foreach (var fired in new[] { false, true })
            {
                if (fired && age >= ComboCrosshair.FireTicks)
                {
                    continue;
                }

                var melee = Fill(style, new ComboMark(WeaponHand.Melee, 1f - ((float)age / Window), age, fired), scale);
                var ranged = Fill(style, new ComboMark(WeaponHand.Ranged, 1f - ((float)age / Window), age, fired), scale);

                Assert.NotEmpty(melee);
                Assert.All(melee, at => Assert.True(at.X + cell <= -dot, $"melee cell at {at.X} is not left of the dot"));
                Assert.All(ranged, at => Assert.True(at.X >= dot, $"ranged cell at {at.X} is not right of the dot"));
                Assert.All(ranged, at => Assert.True(at.Y + (2 * cell) <= hintBelowMiddle, $"cell at {at.Y} reaches the hint line"));

                // Mirrored left to right and top to bottom.
                Assert.Equal(
                    ranged.Select(at => (X: -at.X - cell, at.Y)).Order(), melee.Select(at => (at.X, at.Y)).Order());
                Assert.Equal(
                    ranged.Select(at => (at.X, Y: -at.Y - cell)).Order(), ranged.Select(at => (at.X, at.Y)).Order());
            }
        }
    }

    [Theory]
    [InlineData(ComboMarkStyle.Arc)]
    [InlineData(ComboMarkStyle.Stroke)]
    public void The_mark_gets_smaller_as_the_time_runs_out(ComboMarkStyle style)
    {
        var sizes = new[] { 1f, 0.75f, 0.5f, 0.25f, 0.02f }
            .Select(left => Fill(style, new ComboMark(WeaponHand.Ranged, left, 30, false), 2f).Count)
            .ToList();

        Assert.Equal(sizes.OrderByDescending(size => size), sizes);
        Assert.True(sizes[^1] < sizes[0] / 3, $"{sizes[0]} cells at the start, {sizes[^1]} at the end");
    }

    [Theory]
    [InlineData("combo-mark-ghoul")]
    [InlineData("combo-mark-strong")]
    [InlineData("combo-mark-gorm")]
    public void The_films_show_both_ways_and_one_chance_that_runs_out(string name)
    {
        var templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));
        var scene = MotionScenes.Find(name)!;
        var setup = scene.Build(new PhotoStudio(templates, Balance.Default));
        var player = setup.World.Player;
        var events = new List<GameEvent>();
        var sides = new List<WeaponHand?>();

        setup.Film(scene.FrameEvery, _ => { }, afterTick: () =>
        {
            events.AddRange(setup.World.Events);
            sides.Add(setup.World.ComboChanceOf(player.Id)?.NextHand);
        });

        Assert.Equal(new[] { Weapon.Pistol, Weapon.Blade }, events.OfType<ComboLanded>().Select(combo => combo.Weapon));
        Assert.DoesNotContain(events, gameEvent => gameEvent is PlayerHit);
        var runs = sides.Where((side, i) => i == 0 || side != sides[i - 1]).ToList();
        Assert.Equal(new WeaponHand?[] { null, WeaponHand.Ranged, null, WeaponHand.Melee, null, WeaponHand.Ranged, null }, runs);
        Assert.Equal(Window, sides.AsEnumerable().Reverse().SkipWhile(side => side is null).TakeWhile(side => side is not null).Count());
    }

    private static List<ComboMarkCell> Fill(ComboMarkStyle style, ComboMark mark, float scale) =>
        ComboMarkShape.Cells(style, mark, scale).Where(cell => cell.Shade != ComboMarkShade.Rim).ToList();

    private static void Step(GameWorld world, ComboCrosshair crosshair, PlayerInput input)
    {
        world.Tick(input);
        foreach (var gameEvent in world.Events)
        {
            crosshair.OnEvent(gameEvent);
        }

        crosshair.Tick();
    }

    private static GameWorld TwoGhouls(Balance balance)
    {
        var still = balance with { Ghoul = balance.Ghoul with { Speed = 0, AttackReach = 0.1f, HitReach = 0.1f, KnockbackFactor = 0 } };
        return new GameWorld(LevelParser.Parse("GPG"), 1, still);
    }

    private static void FaceIt(GameWorld world, ITarget target) =>
        PhotoStudio.Face(world.Player, target.Body.Position + new Vector3(0f, target.Body.Height * 0.4f, 0f));
}
