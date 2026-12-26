using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #889: Cleansing Flame on an enemy as probe c2 of #616 round 4 - 16 small flames of their own on the figure, a brass
/// tint, a few sparks and glints. The fire goes on through the world (<see cref="GameWorld.ApplyStatus"/>) and the world runs
/// tick by tick with <see cref="Balance.Default"/>; where the flames stand comes from the readout, how they look from
/// <see cref="FlameLook.FlamesOf"/>.
/// </summary>
public class FlameLookTests
{
    private static readonly CleansingFlameBalance Values = Balance.Default.StatusEffects.CleansingFlame;

    public static TheoryData<string> Kinds => ["ghoul", "bat", "gorm", "skeleton"];

    private static (GameWorld World, IEnemy Enemy) Burning(string kind)
    {
        GameWorld world;
        IEnemy enemy;
        switch (kind)
        {
            case "ghoul":
                world = new GameWorld(LevelParser.Parse("P\n.\n.\n.\nG"));
                enemy = world.Ghouls[0];
                break;
            case "bat":
                world = new GameWorld(LevelParser.Parse("P\n.\n.\nB"));
                enemy = world.Bats[0];
                break;
            case "skeleton":
                world = new GameWorld(LevelParser.Parse("P\n.\n.\n.\n.").WithEnemies([], [], skeletonCells: [(0, 4)]));
                enemy = world.CrossbowSkeletons[0];
                break;
            default:
                world = GormHallWorld();
                enemy = world.Gorm!;
                break;
        }

        Assert.True(world.ApplyStatus(enemy, StatusKind.CleansingFlame, world.Player));
        return (world, enemy);
    }

    private static int ExpectedFlames(string kind) => kind == "bat" ? 8 : 16;

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_kind_shows_its_flames_on_every_tick_of_the_fire_and_nothing_the_tick_it_ends(string kind)
    {
        var (world, enemy) = Burning(kind);
        var ticks = CleansingFlame.DurationTicks(Values);
        Assert.True(ticks > 1, "The fire of the balance file must last more than one tick for this test.");

        var shown = 0;
        while (enemy.Status.Has(StatusKind.CleansingFlame))
        {
            var readout = Assert.Single(EnemyStatusReadout.Of(world));
            var line = Assert.Single(readout.Lines);
            Assert.Equal(StatusForm.Flame, line.Form);
            Assert.Equal(ExpectedFlames(kind), readout.FlameSpots.Count);
            Assert.NotEmpty(FlameLook.FlamesOf(readout, world.Ticks, world.Player.Position));
            Assert.True(readout.TimerLift > 0f);
            shown++;
            world.Tick(PlayerInput.None);
        }

        Assert.Equal(ticks, shown);                       // from the tick it lands to its last tick
        Assert.Empty(EnemyStatusReadout.Of(world));       // gone with the effect
        Assert.Null(StatusLooks.TintOf(enemy, StatusLooks.All));
    }

    [Fact]
    public void The_clip_ghoul_burn_2s_covers_the_whole_fire_of_the_balance_file_and_ends_with_it()
    {
        // The picture sequence over the whole effect (issue #889): the length of the clip follows the duration of the
        // balance file (no fixed number); the flames stand on every tick of the fire and are gone in the clip's last tick.
        var studio = new SilverAndAsh.Core.Photos.PhotoStudio(
            RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Balance.Default);
        var setup = SilverAndAsh.Core.Photos.MotionScenes.Find("ghoul-burn-2s")!.Build(studio);
        var fire = CleansingFlame.DurationTicks(Values);
        Assert.True(setup.Ticks > fire, "The clip must run past the end of the fire.");

        var world = setup.World;
        var withFlames = 0;
        for (var tick = 0; tick < setup.Ticks; tick++)
        {
            if (EnemyStatusReadout.Of(world).Any(readout => readout.FlameSpots.Count > 0))
            {
                withFlames++;
            }

            world.Tick(PlayerInput.None);
        }

        Assert.Equal(fire, withFlames);
        Assert.Empty(EnemyStatusReadout.Of(world));
    }

    [Fact]
    public void A_ghoul_with_no_fire_has_no_flames_and_the_flames_do_not_leak_to_the_other_effects()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\n.\nG"));
        Assert.True(world.ApplyStatus(world.Ghouls[0], StatusKind.GraveChill, world.Player));

        var readout = Assert.Single(EnemyStatusReadout.Of(world));

        Assert.Empty(readout.FlameSpots);
        Assert.DoesNotContain(readout.Lines, line => line.Form == StatusForm.Flame);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void The_flames_sit_on_the_figure_and_follow_it_when_it_moves(string kind)
    {
        var (world, enemy) = Burning(kind);
        var before = Assert.Single(EnemyStatusReadout.Of(world)).FlameSpots;
        var from = enemy.ShownPosition;
        for (var i = 0; i < 40; i++)
        {
            world.Tick(PlayerInput.None);
        }

        var after = Assert.Single(EnemyStatusReadout.Of(world)).FlameSpots;
        var moved = enemy.ShownPosition - from;

        Assert.Equal(before.Count, after.Count);
        if (moved.LengthSquared() > 1e-4f)
        {
            // Flames keep their place on the body: every one moved with it (the bat bobs and turns, so only its height is free).
            for (var i = 0; i < before.Count; i++)
            {
                var shift = after[i].Foot - before[i].Foot;
                Assert.True(Vector2.Distance(new Vector2(shift.X, shift.Z), new Vector2(moved.X, moved.Z)) < 0.05f || kind == "bat",
                    $"Flame {i} of the {kind} did not move with it.");
            }
        }

        // No flame stands outside the reach of the figure: sideways within twice its body radius, up to its height plus a head.
        foreach (var spot in after)
        {
            var offset = spot.Foot - enemy.ShownPosition;
            Assert.InRange(offset.Y, -0.01f, enemy.Body.Height + 0.1f);
            Assert.InRange(new Vector2(offset.X, offset.Z).Length() + MathF.Abs(spot.Across), 0f, (2f * enemy.Body.Radius) + 0.6f);
        }
    }

    [Fact]
    public void The_highest_flame_on_every_kind_is_the_large_one_and_the_sizes_are_mixed()
    {
        foreach (var kind in new[] { "ghoul", "bat", "gorm" })
        {
            var (world, _) = Burning(kind);
            var spots = Assert.Single(EnemyStatusReadout.Of(world)).FlameSpots;

            var highest = spots.MaxBy(spot => spot.Foot.Y + (FlameLook.TexelsOf(spot.Size).Height * FlameLook.Texel))!;

            Assert.Equal(FlameSize.Large, highest.Size);
            Assert.Equal(3, spots.Select(spot => spot.Size).Distinct().Count());
            Assert.True(spots.Select(spot => spot.Phase).Distinct().Count() >= 4, "The flames must not beat in step.");
        }
    }

    [Fact]
    public void The_three_sizes_are_those_of_the_probe_in_texels()
    {
        Assert.Equal((6, 11), FlameLook.TexelsOf(FlameSize.Large));
        Assert.Equal((5, 8), FlameLook.TexelsOf(FlameSize.Medium));
        Assert.Equal((4, 6), FlameLook.TexelsOf(FlameSize.Small));
        Assert.Equal(0.015f, FlameLook.Texel);
    }

    [Fact]
    public void A_flame_has_five_frames_that_change_every_sixth_tick_and_loop_in_one_second()
    {
        Assert.Equal(5, FlameLook.FrameCount);
        Assert.Equal(60 / 10, FlameLook.TicksPerFrame);              // 0.1 s per frame at 60 ticks per second
        Assert.Equal(FlameLook.FrameCount * FlameLook.TicksPerFrame, 30);

        for (var tick = 0; tick < 5; tick++)
        {
            Assert.Equal(0, FlameLook.FrameOf(0, tick));
        }

        Assert.Equal(1, FlameLook.FrameOf(0, 6));
        Assert.Equal(4, FlameLook.FrameOf(0, 29));
        Assert.Equal(0, FlameLook.FrameOf(0, 30));
        Assert.Equal(FlameLook.FrameOf(3, 0), FlameLook.FrameOf(0, 18));   // a phase is a shift of frames
        Assert.NotEqual(FlameLook.SpriteOf(FlameSize.Large, 0, 0), FlameLook.SpriteOf(FlameSize.Large, 0, 6));
    }

    [Fact]
    public void Every_second_frame_tears_a_tongue_off_the_top()
    {
        // The odd frames of the large and medium sprites have the top rows separated by an empty row (as in the probe).
        foreach (var size in new[] { FlameSize.Large, FlameSize.Medium })
        {
            var frame = FlameLook.SpriteOf(size, 0, FlameLook.TicksPerFrame);   // frame 1
            Assert.Contains(frame, row => row.All(c => c == '.'));
        }
    }

    [Fact]
    public void The_colours_are_the_four_steps_of_the_brass_row_of_the_palette()
    {
        Assert.Equal((238, 228, 160), FlameLook.ColourOf(0));
        Assert.Equal((227, 202, 111), FlameLook.ColourOf(1));
        Assert.Equal((188, 135, 45), FlameLook.ColourOf(2));
        Assert.Equal((149, 100, 39), FlameLook.ColourOf(3));

        var (world, _) = Burning("ghoul");
        var readout = Assert.Single(EnemyStatusReadout.Of(world));
        var allowed = new[] { FlameLook.Core, FlameLook.Body, FlameLook.Rim, FlameLook.Tip };
        for (long tick = 0; tick < 60; tick += 7)
        {
            Assert.All(FlameLook.FlamesOf(readout, tick, world.Player.Position), box => Assert.Contains(box.Colour, allowed));
        }
    }

    [Fact]
    public void The_texel_is_a_whole_number_of_pixels_of_the_picture_as_in_the_probe_and_never_less_than_one()
    {
        // The probe draws a texel as max(1, round(1.5 cm * pixels per metre)) pixels: one pixel at 4 m and at 8 m.
        Assert.Equal(FlameLook.PixelAt(4f), FlameLook.TexelAt(1f, 4f), 6);
        Assert.Equal(FlameLook.PixelAt(8f), FlameLook.TexelAt(1f, 8f), 6);
        Assert.Equal(FlameLook.PixelAt(12f), FlameLook.TexelAt(1f, 12f), 6);      // far away still one pixel, never less
        Assert.Equal(2f * FlameLook.PixelAt(3f), FlameLook.TexelAt(1f, 3f), 6);   // 1.5 cm is 1.8 pixels at 3 m
        Assert.Equal(3f * FlameLook.PixelAt(4f), FlameLook.TexelAt(FlameLook.ScaleFor(BodySizes.Gorm.Radius), 4f), 6);   // Gorm: 3.4 cm
        foreach (var distance in new[] { 1.5f, 2f, 2.5f, 3f, 4f, 6f, 8f, 10f })
        {
            var pixels = FlameLook.TexelAt(1f, distance) / FlameLook.PixelAt(distance);
            Assert.Equal(MathF.Round(pixels), pixels, 4);
            Assert.True(pixels >= 1f);
        }
    }

    [Fact]
    public void A_bigger_figure_gets_bigger_texels_in_proportion_to_its_body()
    {
        Assert.Equal(1f, FlameLook.ScaleFor(BodySizes.Ghoul.Radius));
        Assert.Equal(BodySizes.Gorm.Radius / BodySizes.Ghoul.Radius, FlameLook.ScaleFor(BodySizes.Gorm.Radius));
    }

    [Fact]
    public void The_flames_look_the_same_in_the_last_tick_as_in_the_first_apart_from_their_beat()
    {
        // No gradient over the time of the effect (art bible): the number of flame spots and the tint do not change.
        var (world, enemy) = Burning("ghoul");
        var first = Assert.Single(EnemyStatusReadout.Of(world));
        var tintFirst = StatusLooks.TintOf(enemy, StatusLooks.All);
        while (enemy.Status.Get(StatusKind.CleansingFlame) is { TicksLeft: > 1 })
        {
            world.Tick(PlayerInput.None);
        }

        var last = Assert.Single(EnemyStatusReadout.Of(world));

        Assert.Equal(first.FlameSpots.Count, last.FlameSpots.Count);
        Assert.Equal(tintFirst, StatusLooks.TintOf(enemy, StatusLooks.All));
        Assert.NotNull(tintFirst);
    }

    [Fact]
    public void The_sparks_rise_two_at_a_time_from_three_and_four_glints_sit_on_the_body()
    {
        var (world, _) = Burning("ghoul");
        var readout = Assert.Single(EnemyStatusReadout.Of(world));
        var eye = world.Player.Position;

        var sparkEdge = MathF.Max(FlameLook.SparkSize, 2f * FlameLook.PixelAt(Vector3.Distance(eye, readout.Feet + new Vector3(0f, readout.Height / 2f, 0f))));
        var sparks = 0;
        for (long tick = 0; tick < FlameLook.TicksPerSparkRound; tick++)
        {
            sparks = Math.Max(sparks, FlameLook.FlamesOf(readout, tick, eye).Count(box => IsSpark(box, sparkEdge)));
        }

        // As in the probe: three sparks a second, each alive for 0.6 s, a third of a second apart - two are in the air at once.
        Assert.Equal(2, sparks);
        Assert.Equal(3, FlameLook.SparkCount);
        Assert.Equal(4, FlameLook.GlintCount);
    }

    private static bool IsSpark(FlameBox box, float sparkEdge) => MathF.Abs(box.Texel - sparkEdge) < 1e-4f && box.Length == box.Texel;

    [Fact]
    public void The_tint_of_the_flame_is_the_tip_brass_of_the_probe_at_thirty_percent()
    {
        // Derived from the art bible / trial piece c2 (#616 round 4): the darkest step of the flames, (149,100,39), at 0.30.
        Assert.Equal(new StatusTint((149, 100, 39), 0.30f), FlameLook.Tint);
        var look = StatusLooks.All.Single(l => l.Kind == StatusKind.CleansingFlame);
        Assert.Equal(StatusForm.Flame, look.Form);
        Assert.Equal(FlameLook.Tint, look.Tint);
    }

    [Fact]
    public void The_timers_stand_above_the_flames()
    {
        foreach (var kind in new[] { "ghoul", "bat", "gorm" })
        {
            var (world, enemy) = Burning(kind);
            var readout = Assert.Single(EnemyStatusReadout.Of(world));
            var highestTip = readout.FlameSpots.Max(spot => spot.Foot.Y)
                + (FlameLook.TexelsOf(FlameSize.Large).Height * FlameLook.Texel * FlameLook.ScaleFor(enemy.Body.Radius));

            Assert.True(readout.Feet.Y + readout.Height + readout.TimerLift >= highestTip, $"The timer of the {kind} sits inside its flames.");
        }
    }
}
