using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1017: the arc beside the crosshair - which side shows, how long, how strong, and that it goes the moment the
/// combo does. Played tick by tick with <see cref="Balance.Default"/>; only healths and the magazine are changed.
/// </summary>
public class ComboCrosshairTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput Shot = PlayerInput.None with { Shoot = true };

    // A warden stands still in the blade's reach and hurts nobody.
    private static readonly Balance Still = Balance.Default with
    {
        CryptWarden = Balance.Default.CryptWarden with { MaxHealth = 1_000_000, SightRange = 0.1f, Speed = 0.001f, HitReach = 0.01f, RingTriggerRange = 0.01f },
        Pistol = Balance.Default.Pistol with { MagazineSize = 100 },
    };

    // 854x480, 800x600 (the HUD canvas is 768 wide), 1280x720, 1920x1080, 2560x1440, 3840x2160
    public static TheoryData<float> Scales => new() { 1f, 800f / 768f, 1280f / 854f, 1920f / 854f, 3f, 4.5f };

    [Theory]
    [InlineData(WeaponHand.Ranged, WeaponHand.Melee)]
    [InlineData(WeaponHand.Melee, WeaponHand.Ranged)]
    public void The_other_hand_is_shown_and_its_time_runs_out_tick_by_tick(WeaponHand first, WeaponHand next)
    {
        var (world, crosshair) = AtAWarden();
        Assert.Null(crosshair.Mark(world));

        Hit(world, crosshair, first);

        var full = world.Player.Combo.FullTicks;
        Assert.Equal(full, world.Player.Combo.TicksLeft);
        for (var left = full; left > 0; left--)
        {
            var mark = Assert.NotNull(crosshair.Mark(world));
            Assert.Equal((next, 0, 0f), (mark.Hand, mark.Tier, mark.Flash));
            Assert.Equal((float)left / full, mark.Left, 5);
            Step(world, crosshair, PlayerInput.None);
        }

        Assert.Null(crosshair.Mark(world));
    }

    [Fact]
    public void Every_hit_changes_the_side_and_fills_the_arc_again()
    {
        var (world, crosshair) = AtAWarden();
        for (var hit = 1; hit <= 4; hit++)
        {
            var hand = hit % 2 == 1 ? WeaponHand.Ranged : WeaponHand.Melee;
            Hit(world, crosshair, hand);

            var mark = Assert.NotNull(crosshair.Mark(world));
            Assert.NotEqual(hand, mark.Hand);
            Assert.Equal((1f, 1), (mark.Left, mark.Age));   // the tick of the hit has gone by
        }
    }

    [Fact]
    public void The_same_hand_twice_leaves_a_weak_arc_on_the_same_side()
    {
        var (world, crosshair) = AtAWarden();
        Alternate(world, crosshair, Balance.Default.Combo.FirstTierHits);
        var strong = Assert.NotNull(crosshair.Mark(world));

        Hit(world, crosshair, strong.Hand == WeaponHand.Melee ? WeaponHand.Ranged : WeaponHand.Melee);

        var mark = Assert.NotNull(crosshair.Mark(world));
        Assert.Equal((strong.Hand, 1f, 0, 0f), (mark.Hand, mark.Left, mark.Tier, mark.Flash));
        Assert.Equal(1, strong.Tier);
    }

    [Fact]
    public void Every_new_tier_flashes_once_for_its_time()
    {
        var (world, crosshair) = AtAWarden();
        var values = Balance.Default.Combo;
        for (var hit = 1; hit <= values.ThirdTierHits + 2; hit++)
        {
            Hit(world, crosshair, hit % 2 == 1 ? WeaponHand.Ranged : WeaponHand.Melee);
            var mark = Assert.NotNull(crosshair.Mark(world));
            Assert.Equal(ComboRules.Tier(hit, values), mark.Tier);

            var isNew = hit == values.FirstTierHits || hit == values.SecondTierHits || hit == values.ThirdTierHits;
            Assert.Equal(isNew, mark.Flash > 0f);
            for (var tick = 1; tick < ComboCrosshair.FlashTicks; tick++)
            {
                Assert.Equal(isNew, crosshair.Mark(world)!.Value.Flash > 0f);
                Step(world, crosshair, PlayerInput.None);
            }

            Assert.Equal(0f, crosshair.Mark(world)!.Value.Flash);
        }
    }

    [Fact]
    public void The_arc_stands_while_a_charge_holds_the_time()
    {
        var (world, crosshair) = AtAWarden();
        Hit(world, crosshair, WeaponHand.Ranged);
        for (var tick = 0; tick < 200 && !world.Player.Combo.IsTimeStanding; tick++)
        {
            Step(world, crosshair, Melee);
        }

        Assert.True(world.Player.Combo.IsTimeStanding);
        var left = crosshair.Mark(world)!.Value.Left;
        var stood = 0;
        while (true)
        {
            Step(world, crosshair, Melee);
            if (!world.Player.Combo.IsTimeStanding)
            {
                break;
            }

            Assert.Equal(left, crosshair.Mark(world)!.Value.Left);
            Assert.True(++stood < 200, "the time stands for ever");
        }

        Assert.True(stood > 10, $"stood for {stood} ticks only");
        Step(world, crosshair, Melee);
        Assert.True(crosshair.Mark(world)!.Value.Left < left);
    }

    [Fact]
    public void The_combo_of_another_player_is_not_shown()
    {
        var (world, crosshair) = AtAWarden();
        var other = new ComboCrosshair(world.Player.Id + 1);
        Hit(world, crosshair, WeaponHand.Ranged);

        Assert.NotNull(crosshair.Mark(world));
        Assert.Null(other.Mark(world));
    }

    [Fact]
    public void The_hits_and_tiers_of_another_player_change_nothing()
    {
        var (world, crosshair) = AtAWarden();
        Hit(world, crosshair, WeaponHand.Ranged);
        Step(world, crosshair, PlayerInput.None);
        var before = crosshair.Mark(world);

        crosshair.OnEvent(new ComboCounted(world.Player.Id + 1, 5, WeaponHand.Ranged));
        crosshair.OnEvent(new ComboTierReached(world.Player.Id + 1, 1, 0.25f));

        Assert.Equal(before, crosshair.Mark(world));
    }

    [Fact]
    public void A_dead_player_sees_no_arc()
    {
        var (world, crosshair) = AtAWarden();
        Hit(world, crosshair, WeaponHand.Ranged);
        Assert.NotNull(crosshair.Mark(world));

        world.Player.TakeDamage(world.Player.MaxHealth, []);

        Assert.True(world.Player.IsDead);
        Assert.Null(crosshair.Mark(world));
    }

    [Theory]
    [MemberData(nameof(Scales))]
    public void The_side_alone_tells_the_hand_and_the_arc_keeps_clear_of_the_dot_and_the_texts(float scale)
    {
        var cell = ComboArcShape.CellPx(scale);
        // The lowest window with this scale: one HUD unit is a 480th of the picture's height.
        var height = Math.Max(HudTextLines.SmallestScreenHeight, (int)(HudTextLines.SmallestScreenHeight * scale));
        var hintBelowMiddle = HudTextLines.Of(HudText.ReloadHint, height).Top - (height / 2);
        var dot = 2.2f * scale;

        foreach (var (left, tier, age, flash) in
            from left in new[] { 1f, 0.6f, 0.3f, 0.1f, 0.01f }
            from tier in Enumerable.Range(0, 4)
            from age in new[] { 0, 3, 60 }
            from flash in new[] { 0f, 0.5f, 1f }
            select (left, tier, age, flash))
        {
            var melee = ComboArcShape.Cells(new ComboMark(WeaponHand.Melee, left, tier, age, flash), scale);
            var ranged = ComboArcShape.Cells(new ComboMark(WeaponHand.Ranged, left, tier, age, flash), scale);

            Assert.Contains(melee, at => at.Shade != ComboArcShade.Rim);
            Assert.All(melee, at => Assert.True(at.X + cell <= -dot, $"melee cell at {at.X} is not left of the dot"));
            Assert.All(ranged, at => Assert.True(at.X >= dot, $"ranged cell at {at.X} is not right of the dot"));
            Assert.All(ranged, at => Assert.True(at.Y + cell <= hintBelowMiddle, $"cell at {at.Y} reaches the hint line"));

            // Mirrored left to right, and above the middle as far as below it.
            Assert.Equal(ranged.Select(at => (X: -at.X - cell, at.Y)).Order(), melee.Select(at => (at.X, at.Y)).Order());
            Assert.Equal(ranged.Select(at => (at.X, Y: -at.Y - cell)).Order(), ranged.Select(at => (at.X, at.Y)).Order());
        }
    }

    [Fact]
    public void In_every_window_height_the_arc_ends_above_the_hint_line_and_the_texts_over_the_crosshair_stay_clear()
    {
        for (var height = HudTextLines.SmallestScreenHeight; height <= 2160; height += 8)
        {
            var scale = (float)height / HudTextLines.SmallestScreenHeight;
            var cells = ComboArcShape.Cells(new ComboMark(WeaponHand.Melee, 1f, 3, 0, 1f), scale);
            var bottom = cells.Max(cell => cell.Y) + ComboArcShape.CellPx(scale);

            // One pixel more: the dark outline of the text.
            var hint = HudTextLines.Of(HudText.ReloadHint, height).Top - (height / 2);
            Assert.True(bottom < hint, $"height {height}: the arc ends at {bottom}, the hint starts at {hint}");
            Assert.True(cells.Min(cell => cell.Y) > HudTextLines.Of(HudText.KillNotice, height).Bottom - (height / 2));
        }
    }

    [Theory]
    [MemberData(nameof(Scales))]
    public void The_arc_leaves_the_middle_free_for_the_enemy_a_player_aims_at(float scale)
    {
        var used = MathF.Min(scale, ComboArcShape.MaxScale);
        var middleOfCell = ComboArcShape.CellPx(scale) / 2f;
        for (var tier = 0; tier <= 3; tier++)
        {
            foreach (var left in new[] { 1f, 0.5f, 0.02f })
            {
                var nearest = ComboArcShape.Cells(new ComboMark(WeaponHand.Ranged, left, tier, 60, 0f), scale)
                    .Min(cell => new Vector2(cell.X + middleOfCell, cell.Y + middleOfCell).Length() / used);
                Assert.True(nearest > 8f, $"tier {tier}, {left} left: a cell {nearest} units from the middle");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Scales))]
    public void The_arc_gets_smaller_with_the_time_and_stronger_with_every_tier(float scale)
    {
        for (var tier = 0; tier <= 3; tier++)
        {
            var sizes = new[] { 1f, 0.75f, 0.5f, 0.25f, 0.02f }.Select(left => Size(left, tier)).ToList();
            Assert.Equal(sizes.OrderByDescending(size => size), sizes);
            Assert.True(sizes[^1] < sizes[0] / 4, $"tier {tier}: {sizes[0]} cells at the start, {sizes[^1]} at the end");
            Assert.True(tier == 0 || sizes[0] > Size(1f, tier - 1), $"tier {tier} is no larger than the one before");
        }

        int Size(float left, int tier) =>
            ComboArcShape.Cells(new ComboMark(WeaponHand.Ranged, left, tier, 60, 0f), scale).Count(cell => cell.Shade != ComboArcShade.Rim);
    }

    [Fact]
    public void The_colour_tells_a_combo_without_a_bonus_from_one_with_it_and_flashes()
    {
        Assert.Equal([ComboArcShade.BoneLight, ComboArcShade.BoneShade], Shades(0, 60, 0f));
        for (var tier = 1; tier <= 3; tier++)
        {
            Assert.Equal([ComboArcShade.GoldLight, ComboArcShade.GoldShade], Shades(tier, 60, 0f));
            Assert.Equal([ComboArcShade.Hot], Shades(tier, 60, 0.1f));
            Assert.Equal([ComboArcShade.Hot], Shades(tier, 0, 0f));
        }

        static IEnumerable<ComboArcShade> Shades(int tier, int age, float flash) =>
            ComboArcShape.Cells(new ComboMark(WeaponHand.Melee, 1f, tier, age, flash), 1.5f)
                .Select(cell => cell.Shade).Where(shade => shade != ComboArcShade.Rim).Distinct().Order();
    }

    // The player looks level along +Z at a warden in the blade's reach.
    private static (GameWorld World, ComboCrosshair Crosshair) AtAWarden()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.").WithEnemies([], [], null, [(0, 1)]), 0, Still);
        return (world, new ComboCrosshair(world.Player.Id));
    }

    private static void Alternate(GameWorld world, ComboCrosshair crosshair, int hits)
    {
        for (var hit = 1; hit <= hits; hit++)
        {
            Hit(world, crosshair, hit % 2 == 1 ? WeaponHand.Ranged : WeaponHand.Melee);
        }
    }

    // Waits until the hand is ready, then one attack with it. The blade strikes in the tick after the press, when the
    // button is let go.
    private static void Hit(GameWorld world, ComboCrosshair crosshair, WeaponHand hand)
    {
        var cooldown = hand == WeaponHand.Melee ? world.Player.MeleeCooldown : world.Player.Ranged.Cooldown;
        for (var tick = 0; tick < 200 && !cooldown.IsReady; tick++)
        {
            Step(world, crosshair, PlayerInput.None);
        }

        Step(world, crosshair, hand == WeaponHand.Melee ? Melee : Shot);
        if (hand == WeaponHand.Melee)
        {
            Step(world, crosshair, PlayerInput.None);
        }

        Assert.Single(world.Events.OfType<ComboCounted>());
    }

    // One tick as the game plays it: the world, its events, then the crosshair's own time.
    private static void Step(GameWorld world, ComboCrosshair crosshair, PlayerInput input)
    {
        world.Tick(input);
        foreach (var gameEvent in world.Events)
        {
            crosshair.OnEvent(gameEvent);
        }

        crosshair.Tick();
    }
}
