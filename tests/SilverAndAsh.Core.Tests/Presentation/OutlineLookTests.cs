using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #890: Marked (version B of round 2) and Leech (version b1 of round 3) of the effects trial piece on an enemy - a ring
/// round the figure, for Leech also a tint, streaks, a thread, beads and drops. The ring's rules (width, shifts, pattern) live
/// in <see cref="OutlineLook"/>, the parts of Leech in <see cref="LeechLook"/>, which effect gets which look in
/// <see cref="StatusLooks"/>. Marked goes on through the world; Leech never sits on an enemy in the game (the world refuses
/// it, it heals the shooter), so the tests put it on by hand.
/// </summary>
public class OutlineLookTests
{
    public static TheoryData<string> Kinds => ["ghoul", "bat", "gorm"];

    private static (GameWorld World, IEnemy Enemy) Enemy(string kind)
    {
        switch (kind)
        {
            case "ghoul":
                var ghouls = new GameWorld(LevelParser.Parse("P\n.\n.\n.\nG"));
                return (ghouls, ghouls.Ghouls[0]);
            case "bat":
                var bats = new GameWorld(LevelParser.Parse("P\n.\n.\nB"));
                return (bats, bats.Bats[0]);
            default:
                var hall = GormHallWorld();
                return (hall, hall.Gorm!);
        }
    }

    private static void PutOn(GameWorld world, IEnemy enemy, StatusKind kind)
    {
        if (kind == StatusKind.Leech)
        {
            enemy.Status.Apply(kind, 90, world.Player.Id);
        }
        else
        {
            Assert.True(world.ApplyStatus(enemy, kind, world.Player));
        }
    }

    private static StatusOutline? OutlineOf(IEnemy enemy) => enemy switch
    {
        Ghoul ghoul => StatusLooks.OutlineOf(ghoul),
        Bat bat => StatusLooks.OutlineOf(bat),
        Gorm gorm => StatusLooks.OutlineOf(gorm),
        _ => throw new ArgumentException("Unknown enemy."),
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Marked_gives_a_ring_on_every_tick_of_the_mark_and_none_the_tick_it_ends(string kind)
    {
        var (world, enemy) = Enemy(kind);
        PutOn(world, enemy, StatusKind.Marked);
        var shown = 0;
        var left = enemy.Status.Get(StatusKind.Marked)!.Value.TicksLeft;
        while (enemy.Status.Has(StatusKind.Marked))
        {
            Assert.Equal(MarkedLook.Outline, OutlineOf(enemy));
            Assert.Equal(StatusForm.Outline, Assert.Single(EnemyStatusReadout.Of(world)).Lines[0].Form);
            shown++;
            world.Tick(PlayerInput.None);
        }

        Assert.Equal(left, shown);
        Assert.Null(OutlineOf(enemy));
        Assert.Empty(EnemyStatusReadout.Of(world));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Leech_gives_ring_and_tint_while_it_sits_and_nothing_after(string kind)
    {
        var (world, enemy) = Enemy(kind);
        PutOn(world, enemy, StatusKind.Leech);
        var shown = 0;
        while (enemy.Status.Has(StatusKind.Leech))
        {
            Assert.Equal(LeechLook.Outline, OutlineOf(enemy));
            shown++;
            world.Tick(PlayerInput.None);
        }

        Assert.Equal(90, shown);
        Assert.Null(OutlineOf(enemy));
    }

    [Fact]
    public void The_clip_ghoul_marked_3s_covers_the_whole_mark_of_the_balance_file_and_ends_with_it()
    {
        var studio = new SilverAndAsh.Core.Photos.PhotoStudio(
            RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Balance.Default);
        var setup = SilverAndAsh.Core.Photos.MotionScenes.Find("ghoul-marked-3s")!.Build(studio);
        var world = setup.World;
        var mark = world.Ghouls[0].Status.Get(StatusKind.Marked)!.Value.TicksLeft;
        Assert.True(setup.Ticks > mark, "The clip must run past the end of the mark.");

        var withRing = 0;
        for (var tick = 0; tick < setup.Ticks; tick++)
        {
            withRing += StatusLooks.OutlineOf(world.Ghouls[0]) is null ? 0 : 1;
            world.Tick(PlayerInput.None);
        }

        Assert.Equal(mark, withRing);
        Assert.Null(StatusLooks.OutlineOf(world.Ghouls[0]));
    }

    [Fact]
    public void The_clip_ghoul_leech_1s_covers_the_whole_time_of_the_leech_and_ends_with_it()
    {
        var studio = new SilverAndAsh.Core.Photos.PhotoStudio(
            RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Balance.Default);
        var setup = SilverAndAsh.Core.Photos.MotionScenes.Find("ghoul-leech-1s")!.Build(studio);
        var world = setup.World;
        Assert.True(setup.Ticks > SilverAndAsh.Core.Photos.PhotoScenes.LeechPhotoTicks, "The clip must run past the end of the leech.");

        var withLook = 0;
        for (var tick = 0; tick < setup.Ticks; tick++)
        {
            withLook += EnemyStatusReadout.Of(world).Count;
            world.Tick(PlayerInput.None);
        }

        Assert.Equal(SilverAndAsh.Core.Photos.PhotoScenes.LeechPhotoTicks, withLook);
        Assert.Empty(EnemyStatusReadout.Of(world));
    }

    [Fact]
    public void An_enemy_with_no_effect_or_with_another_one_has_no_ring()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\n.\nG"));
        Assert.Null(StatusLooks.OutlineOf(world.Ghouls[0]));
        Assert.True(world.ApplyStatus(world.Ghouls[0], StatusKind.GraveChill, world.Player));
        Assert.Null(StatusLooks.OutlineOf(world.Ghouls[0]));
    }

    [Fact]
    public void Marked_has_no_tint_and_Leech_a_violet_one_that_does_not_win_over_nothing_else()
    {
        Assert.Null(StatusLooks.Of(StatusKind.Marked, StatusLooks.All).Tint);
        var tint = StatusLooks.Of(StatusKind.Leech, StatusLooks.All).Tint;
        Assert.Equal(new StatusTint(LeechLook.Deep, 0.45f), tint);
    }

    [Fact]
    public void Every_colour_of_the_two_looks_is_a_step_of_the_ramp_the_look_names()
    {
        var marked = StatusLooks.Of(StatusKind.Marked, StatusLooks.All);
        var leech = StatusLooks.Of(StatusKind.Leech, StatusLooks.All);
        Assert.Equal(EffectColours.Bone, marked.Ramp);
        Assert.Equal(EffectColours.Violet, leech.Ramp);
        Assert.Equal(StatusForm.Outline, marked.Form);
        Assert.Equal(StatusForm.Leech, leech.Form);
        Assert.True(marked.ShowsTimer);
        Assert.False(leech.ShowsTimer);
        Assert.Equal(MarkedLook.Bright, marked.Colour);
        Assert.Equal(LeechLook.Bright, leech.Colour);
    }

    [Fact]
    public void The_ring_is_two_to_three_pixels_for_Marked_and_one_to_two_for_Leech_at_eight_and_four_metres()
    {
        Assert.Equal(2, OutlineLook.WidthOf(MarkedLook.Outline, 8f));
        Assert.Equal(3, OutlineLook.WidthOf(MarkedLook.Outline, 4f));
        Assert.Equal(1, OutlineLook.WidthOf(LeechLook.Outline, 8f));
        Assert.Equal(2, OutlineLook.WidthOf(LeechLook.Outline, 4f));
    }

    [Fact]
    public void The_ring_never_gets_narrower_than_its_minimum_far_away()
    {
        Assert.Equal(2, OutlineLook.WidthOf(MarkedLook.Outline, 40f));
        Assert.Equal(1, OutlineLook.WidthOf(LeechLook.Outline, 40f));
    }

    [Fact]
    public void Eight_shifts_lie_on_a_square_across_the_view_as_far_out_as_the_ring_is_wide()
    {
        var eye = new Vector3(0f, 1.6f, 0f);
        var middle = new Vector3(0f, 1f, -8f);
        var shifts = OutlineLook.ShiftsOf(3, eye, middle);
        var step = 3 * FlameLook.PixelAt(Vector3.Distance(eye, middle));

        Assert.Equal(8, shifts.Count);
        Assert.Equal(8, shifts.Distinct().Count());
        Assert.All(shifts, shift =>
        {
            Assert.Equal(0f, shift.Z, 4);   // across the view, never toward the eye
            Assert.Equal(step, Math.Max(Math.Abs(shift.X), Math.Abs(shift.Y)), 4);
        });
    }

    [Fact]
    public void The_stripes_wander_six_pixels_a_second_and_the_checker_stands_still()
    {
        Assert.Equal(0, OutlineLook.PhaseAt(OutlinePattern.Stripes, 0));
        Assert.Equal(6, OutlineLook.PhaseAt(OutlinePattern.Stripes, SimulationClock.TicksPerSecond));
        Assert.Equal(3, OutlineLook.PhaseAt(OutlinePattern.Stripes, SimulationClock.TicksPerSecond / 2));
        Assert.Equal(0, OutlineLook.PhaseAt(OutlinePattern.Checker, 500));
    }

    [Fact]
    public void The_stripes_are_three_wide_in_every_third_diagonal_and_the_checker_takes_every_second_pixel()
    {
        Assert.True(OutlineLook.IsAlt(OutlinePattern.Stripes, 0, 0, 0));
        Assert.True(OutlineLook.IsAlt(OutlinePattern.Stripes, 2, 0, 0));
        Assert.False(OutlineLook.IsAlt(OutlinePattern.Stripes, 3, 0, 0));
        Assert.False(OutlineLook.IsAlt(OutlinePattern.Stripes, 6, 0, 0));
        Assert.True(OutlineLook.IsAlt(OutlinePattern.Stripes, 9, 0, 0));
        Assert.False(OutlineLook.IsAlt(OutlinePattern.Checker, 0, 0, 0));
        Assert.True(OutlineLook.IsAlt(OutlinePattern.Checker, 1, 0, 0));
        Assert.True(OutlineLook.IsAlt(OutlinePattern.Checker, 0, 1, 0));
        Assert.False(OutlineLook.IsAlt(OutlinePattern.Checker, 1, 1, 0));
    }

    [Fact]
    public void The_shader_counts_the_pattern_the_same_way_as_the_rule_in_core()
    {
        var shader = File.ReadAllText(RepositoryFiles.Find("assets/shaders/level.fs"));
        Assert.Contains("(((pixel.x - pixel.y + 4797 + patternPhase) / 3) % 3) == 0", shader);
        Assert.Contains("((pixel.x + pixel.y) % 2) == 1", shader);
    }

    [Fact]
    public void The_colours_of_the_looks_are_steps_of_the_palette_file()
    {
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(RepositoryFiles.Find("assets/palette/hauptpalette.json")));
        var colours = new HashSet<(int, int, int)>();
        void Walk(System.Text.Json.JsonElement element)
        {
            if (element.ValueKind == System.Text.Json.JsonValueKind.Array)
            {
                var items = element.EnumerateArray().ToList();
                if (items.Count == 3 && items.All(item => item.ValueKind == System.Text.Json.JsonValueKind.Number))
                {
                    colours.Add((items[0].GetInt32(), items[1].GetInt32(), items[2].GetInt32()));
                    return;
                }

                items.ForEach(Walk);
            }
            else if (element.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    Walk(property.Value);
                }
            }
        }

        Walk(json.RootElement);
        foreach (var (r, g, b) in new[] { LeechLook.Dark, LeechLook.Deep, LeechLook.Mid, LeechLook.Bright, LeechLook.Glint, MarkedLook.Bright, MarkedLook.Wand, MarkedLook.Contour })
        {
            Assert.Contains((r, g, b), colours);
        }
    }

    [Fact]
    public void Leech_gives_the_same_forty_eight_parts_on_the_same_tick_and_others_on_the_next()
    {
        var (world, enemy) = Enemy("ghoul");
        PutOn(world, enemy, StatusKind.Leech);
        var readout = Assert.Single(EnemyStatusReadout.Of(world));
        var eye = world.Player.Position;

        var first = LeechLook.PartsOf(readout, 7, eye);
        var again = LeechLook.PartsOf(readout, 7, eye);
        var later = LeechLook.PartsOf(readout, 19, eye);

        Assert.Equal(48, LeechLook.PartCount);
        Assert.Equal(LeechLook.PartCount, first.Count);
        Assert.Equal(first, again);
        Assert.NotEqual(first, later);
        Assert.Equal(first.Count, later.Count);
    }

    [Fact]
    public void Leech_repeats_every_second_and_all_its_boxes_are_whole_pixels_big()
    {
        var (world, enemy) = Enemy("ghoul");
        PutOn(world, enemy, StatusKind.Leech);
        var readout = Assert.Single(EnemyStatusReadout.Of(world));
        var eye = world.Player.Position;
        // The look measures at the middle of the figure, not at its feet.
        var pixel = FlameLook.PixelAt(Vector3.Distance(eye, readout.Feet + new Vector3(0f, readout.Height / 2f, 0f)));

        Assert.Equal(LeechLook.PartsOf(readout, 5, eye), LeechLook.PartsOf(readout, 5 + LeechLook.TicksPerRound, eye));
        foreach (var box in LeechLook.PartsOf(readout, 5, eye))
        {
            foreach (var size in new[] { box.Length, box.Texel, box.HeightOrTexel })
            {
                var pixels = size / pixel;
                Assert.True(pixels > 0.5f && Math.Abs(pixels - MathF.Round(pixels)) < 0.01f, $"A box side of {pixels} pixels is not whole.");
            }
        }
    }

    [Fact]
    public void Nothing_of_Marked_is_drawn_beside_the_figure()
    {
        var look = StatusLooks.Of(StatusKind.Marked, StatusLooks.All);
        Assert.Equal(StatusForm.Outline, look.Form);
        Assert.Null(look.Tint);
    }
}
