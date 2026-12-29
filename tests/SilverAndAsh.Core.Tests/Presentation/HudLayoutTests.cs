using System.Globalization;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Where the HUD draws what (issue #369): the approved design A3 (854 x 480) with its groups at the corners and in the
/// middle, kept apart on every window shape.
/// </summary>
public class HudLayoutTests
{
    private static readonly HudParts Parts =
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json")));

    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly HudLayout Layout = new(Parts, Font);

    private static readonly HudCanvas Design = new(854, 480);

    /// <summary>16:9, 16:10, 21:9, 32:9 and the narrow 4:3 and 5:4 (taller canvas).</summary>
    // 792: the stamina frame then starts so that a sixth item would end on it without spacing (StaminaBodyX mod 36 < 6).
    public static TheoryData<int> PictureWidths => new() { 854, 768, 1120, 1706, 640, 600, 792 };

    /// <summary>The groups of the HUD, each by the frames that make it.</summary>
    private static readonly Dictionary<string, string[]> Groups = new()
    {
        ["stamina"] = ["frame_stamina"],
        ["weapons"] = ["frame_weapon_0", "frame_weapon_1", "frame_weapon_2", "frame_weapon_3",
            "frame_weapon_0_active", "frame_weapon_1_active", "frame_weapon_2_active", "frame_weapon_3_active"],
        ["level"] = ["frame_shield", "frame_shield_low", "frame_badge", "frame_life", "life_frame_end", "frame_xp", "frame_skill_0"],
        ["boss"] = ["frame_boss"],
        ["currency"] = ["frame_currency"],
        ["rounds"] = ["frame_rounds"],
        ["toast"] = ["frame_toast"],
    };

    private static HudReadout Calm() => new(
        IsDead: false,
        Life: 1f,
        Stamina: 1f,
        Level: 3,
        Experience: 0.4f,
        PendingBoons: 0,
        Silver: 120,
        Keys: 1,
        Weapons:
        [
            new(WeaponKind.SilverBlade, null, false, false),
            new(WeaponKind.Pistol, 6, false, true, 0f, 7),
            new(null, null, false, false),
            new(null, null, false, false),
        ],
        Items: [ItemKind.IronFlask],
        Boss: null,
        ConsecratedSecondsLeft: 0f);

    /// <summary>The most rounds any magazine holds - the widest number a weapon frame must take.</summary>
    private static int MostRounds => new[] { Balance.Default.Pistol, Balance.Default.Rifle, Balance.Default.Blunderbuss }
        .Max(weapon => weapon.MagazineSize);

    /// <summary>Everything at once and at its widest: the test of room.</summary>
    private static HudReadout Busy() => Calm() with
    {
        Level = 99,
        PendingBoons = 2,
        Silver = 99999,
        Keys = 99,
        Weapons =
        [
            new(WeaponKind.Club, null, false, false),
            new(WeaponKind.Rifle, MostRounds, true, false, 0f, MostRounds),
            new(WeaponKind.Blunderbuss, MostRounds, false, true, 0f, MostRounds),
            new(WeaponKind.Pistol, MostRounds, false, false, 0f, MostRounds),
        ],
        Items = Enum.GetValues<ItemKind>().Concat(Enum.GetValues<ItemKind>()).ToList(),
        Boss = new HudBoss(Gorm.Name, 0.5f),
        ConsecratedSecondsLeft = 12.5f,
        MaxLife = Balance.Default.Boons.HealthCap, // the longest life bar the game can reach (issue #435)
        SkillPoints = 99, // issue #502: the widest placeholder text
    };

    private static HudPicture Arrange(HudReadout readout, string? toast = null, HudCanvas? canvas = null) =>
        Layout.Arrange(readout, toast, canvas ?? Design);

    private static HudPlacedPart Single(HudPicture picture, string name) => Assert.Single(picture.Parts, part => part.Name == name);

    private static string LongestToast() => PickupToast.AllTexts().MaxBy(text => Font.Width(text))!;

    [Fact]
    public void The_parts_table_names_its_picture_and_the_design_size()
    {
        Assert.Equal("hud_parts.png", Parts.Image);
        Assert.Equal(854, Parts.DesignWidth);
        Assert.Equal(480, Parts.DesignHeight);
        Assert.True(File.Exists(RepositoryFiles.Find("assets/hud/" + Parts.Image)));
    }

    [Fact]
    public void A_weapon_the_game_can_turn_gets_its_model_on_the_ground_of_its_field_instead_of_the_sign()
    {
        // Issue #838: the blade and the pistol turn, so their signs are gone; each model takes the whole ground.
        var flat = Arrange(Calm());
        var turning = Layout.Arrange(Calm(), null, Design, new HashSet<WeaponKind> { WeaponKind.SilverBlade, WeaponKind.Pistol });

        Assert.Empty(flat.Models);
        Assert.Equal([WeaponKind.SilverBlade, WeaponKind.Pistol], turning.Models.Select(model => model.Kind));
        Assert.Equal([0, 1], turning.Models.Select(model => model.Place));
        Assert.DoesNotContain(turning.Parts, part => part.Name.StartsWith("icon_blade", StringComparison.Ordinal));
        Assert.DoesNotContain(turning.Parts, part => part.Name.StartsWith("icon_pistol", StringComparison.Ordinal));
        Assert.Equal(flat.Parts.Count - 2, turning.Parts.Count);
        for (var i = 0; i < turning.Models.Count; i++)
        {
            var frame = turning.Parts.Single(part => part.Name.StartsWith($"frame_weapon_{i}", StringComparison.Ordinal));
            var ground = Layout.BodyOf(frame).Inset(HudLayout.Rim);

            Assert.Equal(ground, turning.Models[i].Area);
            Assert.Equal(new HudRect(ground.X, ground.Y, WeaponPicture.Width, WeaponPicture.Height), turning.Models[i].Area);
        }
    }

    [Fact]
    public void A_weapon_without_a_model_keeps_its_sign_between_turning_ones()
    {
        // A weapon whose model file did not load (here the rifle and the blunderbuss; issue #838, #892) keeps its flat sign, the chosen one lit.
        var all = Enum.GetValues<WeaponKind>().ToHashSet();
        all.ExceptWith([WeaponKind.Rifle, WeaponKind.Blunderbuss]);
        var picture = Layout.Arrange(Busy(), null, Design, all);

        Assert.Equal([WeaponKind.Club, WeaponKind.Pistol], picture.Models.Select(model => model.Kind));
        Assert.Equal([0, 3], picture.Models.Select(model => model.Place));
        Single(picture, HudLayout.IconOf(WeaponKind.Rifle)!);
        Single(picture, HudLayout.IconOf(WeaponKind.Blunderbuss) + "_active");
    }

    [Fact]
    public void The_sign_of_a_weapon_lies_in_the_middle_of_an_area()
    {
        var area = new HudRect(100, 50, WeaponPicture.Width, WeaponPicture.Height);
        foreach (var kind in HudLayout.WeaponsWithIcon)
        {
            var placed = Layout.IconIn(kind, area)!.Value;
            var part = Parts[placed.Name];

            Assert.Equal(HudLayout.IconOf(kind), placed.Name);
            Assert.Equal(part.Width, placed.Width);
            AssertCentredIn(area, new HudRect(placed.X, placed.Y, part.Width, part.Height));
        }
    }

    [Fact]
    public void Every_weapon_and_item_picture_the_layout_names_is_in_the_table_with_its_lit_version()
    {
        foreach (var kind in HudLayout.WeaponsWithIcon)
        {
            Assert.True(Parts.Contains(HudLayout.IconOf(kind)!), $"{kind}");
            Assert.True(Parts.Contains(HudLayout.IconOf(kind) + "_active"), $"{kind} lit");
        }

        Assert.All(HudLayout.ItemsWithIcon, kind => Assert.True(Parts.Contains(HudLayout.IconOf(kind)!), $"{kind}"));
    }

    [Fact]
    public void Every_weapon_and_item_has_a_picture_in_the_table_so_no_initial_stands_in()
    {
        // Issue #381: the initial is only a safety net for a kind added later without a picture.
        Assert.All(Enum.GetValues<WeaponKind>(), kind => Assert.True(HudLayout.IconOf(kind) is { } icon && Parts.Contains(icon),
            $"{kind} has no picture in the table"));
        Assert.All(Enum.GetValues<ItemKind>(), kind => Assert.True(HudLayout.IconOf(kind) is { } icon && Parts.Contains(icon),
            $"{kind} has no picture in the table"));

        var picture = Arrange(Busy());
        var initials = Enum.GetValues<WeaponKind>().Select(kind => Weapons.Info(kind).Name[..1])
            .Concat(Enum.GetValues<ItemKind>().Select(kind => Items.Info(kind).Name[..1]));
        Assert.DoesNotContain(picture.Texts, text => initials.Contains(text.Text));
    }

    [Fact]
    public void The_club_sits_in_the_middle_of_the_melee_frame()
    {
        var picture = Arrange(Busy());

        var club = Layout.Bounds(Single(picture, "icon_club"));
        var ground = Layout.BodyOf(Single(picture, "frame_weapon_0")).Inset(HudLayout.Rim);
        AssertCentredIn(ground, club);
        Assert.InRange((2 * club.Y) + club.Height - ((2 * ground.Y) + ground.Height), -1, 1);
        Assert.DoesNotContain(picture.Parts, part => part.Name == "icon_blade");
    }

    [Fact]
    public void The_axe_shows_its_own_sign_in_the_middle_of_the_melee_frame()
    {
        // Issue #776: no longer the club's sign, but the small rendering of the axe model, lit while it is chosen.
        var picture = Arrange(Busy() with
        {
            Weapons = [new(WeaponKind.HuntersAxe, null, false, false), .. Busy().Weapons.Skip(1)],
        });
        var lit = Arrange(Busy() with
        {
            Weapons = [new(WeaponKind.HuntersAxe, null, false, true), .. Busy().Weapons.Skip(1).Select(weapon => weapon with { IsSelected = false })],
        });

        Assert.Equal("icon_axe", HudLayout.IconOf(WeaponKind.HuntersAxe));
        var axe = Layout.Bounds(Single(picture, "icon_axe"));
        var ground = Layout.BodyOf(Single(picture, "frame_weapon_0")).Inset(HudLayout.Rim);
        AssertCentredIn(ground, axe);
        Assert.DoesNotContain(picture.Parts, part => part.Name.StartsWith("icon_club", StringComparison.Ordinal));
        Single(lit, "icon_axe_active");
    }

    [Fact]
    public void The_whip_shows_its_own_sign_in_the_middle_of_the_melee_frame()
    {
        // Issue #786: no longer the blade's sign, but the small rendering of the whip model, lit while it is chosen.
        var picture = Arrange(Busy() with
        {
            Weapons = [new(WeaponKind.Whip, null, false, false), .. Busy().Weapons.Skip(1)],
        });
        var lit = Arrange(Busy() with
        {
            Weapons = [new(WeaponKind.Whip, null, false, true), .. Busy().Weapons.Skip(1).Select(weapon => weapon with { IsSelected = false })],
        });

        Assert.Equal("icon_whip", HudLayout.IconOf(WeaponKind.Whip));
        var whip = Layout.Bounds(Single(picture, "icon_whip"));
        var ground = Layout.BodyOf(Single(picture, "frame_weapon_0")).Inset(HudLayout.Rim);
        AssertCentredIn(ground, whip);
        Assert.DoesNotContain(picture.Parts, part => part.Name.StartsWith("icon_blade", StringComparison.Ordinal));
        Single(lit, "icon_whip_active");
    }

    [Fact]
    public void The_stake_crossbow_has_its_own_small_picture_lit_while_it_is_chosen()
    {
        // Issue #793: the crossbow's own drawing, centred in its frame.
        var picture = Arrange(Busy() with
        {
            Weapons = [new(WeaponKind.StakeCrossbow, null, false, false), .. Busy().Weapons.Skip(1)],
        });
        var lit = Arrange(Busy() with
        {
            Weapons = [new(WeaponKind.StakeCrossbow, null, false, true), .. Busy().Weapons.Skip(1).Select(weapon => weapon with { IsSelected = false })],
        });

        Assert.Equal("icon_crossbow", HudLayout.IconOf(WeaponKind.StakeCrossbow));
        var ground = Layout.BodyOf(Single(picture, "frame_weapon_0")).Inset(HudLayout.Rim);
        AssertCentredIn(ground, Layout.Bounds(Single(picture, "icon_crossbow")));
        Single(lit, "icon_crossbow_active");
    }

    [Fact]
    public void The_throwing_knives_have_their_own_small_picture_lit_while_they_are_chosen()
    {
        // Issue #821: the knives' own drawing instead of the blade's, centred in its frame.
        var picture = Arrange(Busy() with
        {
            Weapons = [new(WeaponKind.ThrowingKnives, null, false, false), .. Busy().Weapons.Skip(1)],
        });
        var lit = Arrange(Busy() with
        {
            Weapons = [new(WeaponKind.ThrowingKnives, null, false, true), .. Busy().Weapons.Skip(1).Select(weapon => weapon with { IsSelected = false })],
        });

        Assert.Equal("icon_knives", HudLayout.IconOf(WeaponKind.ThrowingKnives));
        var ground = Layout.BodyOf(Single(picture, "frame_weapon_0")).Inset(HudLayout.Rim);
        AssertCentredIn(ground, Layout.Bounds(Single(picture, "icon_knives")));
        Single(lit, "icon_knives_active");
    }

    [Theory]
    [InlineData(854, 854, 480)]
    [InlineData(768, 768, 480)]
    [InlineData(1120, 1120, 480)]
    [InlineData(640, 768, 576)]
    [InlineData(600, 768, 614)]
    public void The_canvas_is_the_picture_but_never_narrower_than_16_to_10(int pictureWidth, int width, int height)
    {
        Assert.Equal(new HudCanvas(width, height), HudCanvas.For(pictureWidth));
    }

    [Fact]
    public void Every_frame_has_a_body_inside_its_ornament_and_other_parts_are_all_body()
    {
        // Issue #435: the life frame is drawn cut to the bar's length and closed by its end cap; its body runs on into
        // that cap (and no further), as the end cap's own ornament closes it.
        static int Closing(HudPart part) => part.Name == "frame_life" ? Parts["life_frame_end"].Width - part.Body.X : 0;
        Assert.All(Parts.All, part =>
        {
            Assert.True(part.Body.X >= 0 && part.Body.Y >= 0 && part.Body.Right <= part.Width + Closing(part) && part.Body.Bottom <= part.Height,
                $"{part.Name}: body {part.Body} leaves the part");
            if (part.Name.StartsWith("frame_", StringComparison.Ordinal))
            {
                Assert.True(part.Body.Width < part.Width + Closing(part) && part.Body.Height < part.Height, $"{part.Name} has no ornament around its body");
            }
            else
            {
                Assert.Equal(new HudRect(0, 0, part.Width, part.Height), part.Body);
            }
        });
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void The_bottom_frames_end_on_one_line_the_spacing_above_the_bottom_edge(int pictureWidth)
    {
        var canvas = HudCanvas.For(pictureWidth);
        var picture = Arrange(Busy(), canvas: canvas);

        var bottomFrames = picture.Parts.Where(part => part.Name.StartsWith("frame_item", StringComparison.Ordinal)
            || part.Name == "frame_stamina" || part.Name.StartsWith("frame_weapon", StringComparison.Ordinal)).ToList();

        Assert.NotEmpty(bottomFrames);
        Assert.All(bottomFrames, part => Assert.Equal(canvas.Height - HudLayout.Spacing, Layout.BodyOf(part).Bottom));
        Assert.Equal(canvas.Height - HudLayout.Spacing, MinimapLayout.Bounds(canvas).Bottom);
        Assert.Equal(480 - HudLayout.Spacing, HudLayout.BottomBaseline);
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void The_groups_keep_the_spacing_to_their_corner_or_stand_in_the_middle(int pictureWidth)
    {
        var canvas = HudCanvas.For(pictureWidth);
        var picture = Arrange(Busy(), canvas: canvas);
        var gap = HudLayout.Spacing;
        HudRect Body(string name) => Layout.BodyOf(picture.Parts.First(part => part.Name == name));

        // Left: the spacing from the left edge (and the top edge: the shield at the corner, issue #1630).
        Assert.Equal(gap, Body("frame_shield").X);
        Assert.Equal(gap, Body("frame_shield").Y);
        Assert.Equal(gap, MinimapLayout.Bounds(canvas).X);

        // Right: the spacing from the right edge.
        Assert.Equal((canvas.Width - gap, gap), (Body("frame_currency").Right, Body("frame_currency").Y));
        Assert.Equal(canvas.Width - gap, Body("frame_weapon_3").Right);

        // Middle: centred (within the half pixel of an odd difference); the boss's lance (issue #1711) as design A draws it,
        // 11 lines below the top edge, centred unless the life bar reaches that far - then the spacing right of it (issue #435).
        Assert.InRange(Body("frame_stamina").X + Body("frame_stamina").Right - canvas.Width, -1, 0);
        var lance = Lance(picture);
        Assert.Equal(Math.Max((canvas.Width - lance.Width) / 2, Body("frame_life").Right + gap), lance.X);
        Assert.Equal(11, lance.Y);
    }

    [Fact]
    public void The_gold_niche_of_the_chosen_weapon_is_drawn_over_its_neighbours_posts()
    {
        // Issue #1632: the arcade shares posts; the chosen one must be drawn last, or a neighbour cuts into its gold.
        var fields = Arrange(Busy()).Parts.Where(part => part.Name.StartsWith("frame_weapon", StringComparison.Ordinal)).ToList();

        Assert.Equal(4, fields.Count);
        var chosen = Assert.Single(fields, part => part.Name.EndsWith("_active", StringComparison.Ordinal));
        Assert.Equal(fields[^1], chosen);
        Assert.NotEqual(fields.Max(part => part.X), chosen.X);
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void Frames_in_a_row_keep_the_spacing_between_their_bodies(int pictureWidth)
    {
        // Issue #387: one rule for every gap - neighbour to neighbour as frame to edge.
        var canvas = HudCanvas.For(pictureWidth);
        var picture = Arrange(Busy(), canvas: canvas);

        List<HudRect> Row(Func<string, bool> inRow) =>
            picture.Parts.Where(part => inRow(part.Name)).Select(Layout.BodyOf).OrderBy(body => body.X).ToList();

        var rows = new Dictionary<string, List<HudRect>>
        {
            // The item row is no longer part of the HUD (issue #1463); its own spacing waits for a decision (#993).
            ["items"] = Layout.ItemRow(Busy().Items, canvas).Parts.Where(part => part.Name.StartsWith("frame_item", StringComparison.Ordinal))
                .Select(Layout.BodyOf).OrderBy(body => body.X).ToList(),
            ["weapons"] = Row(name => name.StartsWith("frame_weapon", StringComparison.Ordinal)),
        };

        Assert.True(rows["items"].Count >= 4, "Too few item frames - the case would prove little.");
        Assert.Equal(4, rows["weapons"].Count);
        foreach (var (name, row) in rows)
        {
            // Issue #1632: the weapon fields are an arcade - neighbours share a post instead of keeping the spacing.
            var between = name == "weapons" ? -HudLayout.ArcadeOverlap : HudLayout.Spacing;
            for (var i = 1; i < row.Count; i++)
            {
                Assert.True(row[i].X - row[i - 1].Right == between,
                    $"{name}: frame {i} stands {row[i].X - row[i - 1].Right} from the one before on {canvas}");
            }
        }

        // Issue #1630, design A: the lance runs out of the shield, the experience line lies under the lance and runs out of
        // the shield too, its right end in the level diamond; right of the diamond the sign of the waiting boon.
        HudRect Body(string name) => Layout.BodyOf(Single(picture, name));
        var (shield, life, xp) = (Body("frame_shield"), Body("frame_life"), Body("frame_xp"));
        var (badge, skill) = (Body("frame_badge"), Body("frame_skill_0"));
        Assert.True(shield.X < life.X && life.X < shield.Right && shield.Right < life.Right, $"lance {life} and shield {shield}");
        Assert.True(life.Y > shield.Y && life.Bottom < shield.Bottom, $"lance {life} leaves the height of the shield {shield}");
        Assert.True(life.X < xp.X && xp.X < shield.Right, $"experience line {xp} does not start under the shield {shield}");
        Assert.True(xp.Y > life.Bottom && xp.Bottom < shield.Bottom, $"experience line {xp} and lance {life}");
        // The point of the diamond may touch the lance's lower rim, never its glass.
        var glass = Layout.Bounds(Single(picture, "life_bar_empty"));
        Assert.True(badge.X < xp.Right && xp.Right < badge.Right && badge.Y >= glass.Bottom, $"diamond {badge}, line {xp}, glass {glass}");
        Assert.InRange((2 * badge.Y) + badge.Height - ((2 * xp.Y) + xp.Height), -1, 1);
        Assert.Equal(badge.Right + HudLayout.Spacing, skill.X);
        Assert.InRange((2 * skill.Y) + skill.Height - ((2 * badge.Y) + badge.Height), -1, 1);

        // Between the groups of the bottom row at least the spacing as well.
        var stamina = Body("frame_stamina");
        Assert.True(stamina.X - MinimapLayout.Bounds(canvas).Right >= HudLayout.Spacing,
            $"the minimap runs up to the stamina frame on {canvas}");
        Assert.True(rows["weapons"][0].X - stamina.Right >= HudLayout.Spacing, $"weapons run up to the stamina frame on {canvas}");
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void Inside_every_frame_the_contents_keep_equal_gaps_to_the_edge_and_to_each_other(int pictureWidth)
    {
        var canvas = HudCanvas.For(pictureWidth);
        foreach (var picture in new[] { Arrange(Busy(), LongestToast(), canvas), Arrange(Calm(), "Picked up Hunter's Eye", canvas) })
        {
            foreach (var frame in picture.Parts.Where(part => part.Name.StartsWith("frame_", StringComparison.Ordinal)))
            {
                if (frame.Name == "frame_boss")
                {
                    // Issue #1711: a setting around the glass of the boss's lance; his name stands below it, not inside.
                    AssertLanceHoldsItsGlass(picture, canvas);
                    continue;
                }

                var ground = Layout.BodyOf(frame).Inset(HudLayout.Rim);
                // The end of the lance and its rivets (issue #1630) are frame ornament, not contents.
                var contents = picture.Parts.Where(part => !part.Name.StartsWith("frame_", StringComparison.Ordinal)
                        && !part.Name.EndsWith("_full", StringComparison.Ordinal)
                        && part.Name != "life_frame_end" && !part.Name.StartsWith("life_rivet", StringComparison.Ordinal))
                    .Select(Layout.Bounds)
                    .Concat(picture.Texts.Select(Layout.Bounds))
                    .Where(rect => Contains(ground, (2 * rect.X) + rect.Width, (2 * rect.Y) + rect.Height))
                    .ToList();

                if (contents.Count == 0)
                {
                    Assert.True(frame.Name.StartsWith("frame_weapon", StringComparison.Ordinal), $"{frame.Name} is empty on {canvas}");
                    continue; // an empty weapon place
                }

                AssertSpreadEvenly(ground, Blocks(contents), $"{frame.Name} on {canvas}");
            }
        }
    }

    [Fact]
    public void A_sign_and_its_number_stand_the_sign_gap_apart()
    {
        var picture = Arrange(Busy(), "Picked up Hunter's Eye");

        var coin = Layout.Bounds(Single(picture, "icon_coin"));
        var key = Layout.Bounds(Single(picture, "icon_key"));
        var eye = Layout.Bounds(Single(picture, "icon_toast_eye"));
        Assert.Equal(coin.Right + HudLayout.SignGap, Assert.Single(picture.Texts, text => text.Text == "99999").X);
        Assert.Equal(key.Right + HudLayout.SignGap, picture.Texts.Single(text => text.Text == "99" && text.X > key.X).X);
        Assert.Equal(eye.Right + HudLayout.SignGap, Assert.Single(picture.Texts, text => text.Text == "Picked up Hunter's Eye").X);
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void Signs_and_numbers_beside_each_other_each_stand_in_the_middle_of_the_ground_from_top_to_bottom(int pictureWidth)
    {
        // A sign row (coin and silver, key and keys, eye and toast) is spread across, so each of its pieces is centred
        // up and down on its own - a sign 1 px lower than its number is off.
        var picture = Arrange(Busy(), "Picked up Hunter's Eye", HudCanvas.For(pictureWidth));
        foreach (var (frame, signs, texts) in new[]
                 {
                     ("frame_currency", new[] { "icon_coin", "icon_key" }, new[] { "99999", "99" }),
                     ("frame_toast", new[] { "icon_toast_eye" }, new[] { "Picked up Hunter's Eye" }),
                 })
        {
            var ground = Layout.BodyOf(Single(picture, frame)).Inset(HudLayout.Rim);
            var pieces = signs.Select(sign => (sign, Layout.Bounds(Single(picture, sign))))
                .Concat(picture.Texts.Where(text => texts.Contains(text.Text) && Layout.Bounds(text).Overlaps(ground))
                    .Select(text => (text.Text, Layout.Bounds(text))))
                .ToList();

            Assert.Equal(signs.Length + texts.Length, pieces.Count);
            Assert.All(pieces, piece => Assert.True(
                piece.Item2.Y == HudLayout.Spread(ground.Y, ground.Height, [piece.Item2.Height])[0],
                $"{piece.Item1} at line {piece.Item2.Y} is not in the middle of {frame} ({ground}) on {pictureWidth}"));
        }
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void What_stands_above_or_below_a_row_keeps_the_spacing_to_its_ornament(int pictureWidth)
    {
        var canvas = HudCanvas.For(pictureWidth);
        var picture = Arrange(Busy(), LongestToast(), canvas);
        var gap = HudLayout.Spacing;

        // The toast above the minimap, at the left edge like it (issue #1463).
        var toast = Layout.BodyOf(Single(picture, "frame_toast"));
        Assert.Equal((gap, MinimapLayout.Bounds(canvas).Y - gap), (toast.X, toast.Bottom));

        // The field of the rounds above the weapon frames' gables (issues #388, #1550); the consecrated time above that
        // field's ornament, ending with the weapon row.
        var consecrated = Layout.Bounds(Assert.Single(picture.Texts, text => text.Text.StartsWith("Consecrated", StringComparison.Ordinal)));
        var weaponsTop = picture.Parts.Where(part => part.Name.StartsWith("frame_weapon", StringComparison.Ordinal)).Min(part => part.Y);
        var rounds = Single(picture, "frame_rounds");
        Assert.Equal(weaponsTop - gap, Layout.BodyOf(rounds).Bottom);
        Assert.Equal((canvas.Width - gap, rounds.Y - gap), (consecrated.Right, consecrated.Bottom));
        var withoutRounds = Arrange(Busy() with { IsMeleeInUse = true }, LongestToast(), canvas);
        var alone = Layout.Bounds(Assert.Single(withoutRounds.Texts, text => text.Text.StartsWith("Consecrated", StringComparison.Ordinal)));
        Assert.Equal((canvas.Width - gap, weaponsTop - gap), (alone.Right, alone.Bottom));

        // The hint (issue #1630): the sign gap right of the skill sign, as a number right of its sign, in its middle height.
        var hint = Layout.Bounds(Assert.Single(picture.Texts, text => text.Text == HudLayout.LevelUpHint));
        var sign = Layout.BodyOf(Single(picture, "frame_skill_0"));
        Assert.Equal(sign.Right + HudLayout.SignGap, hint.X);
        Assert.InRange((2 * hint.Y) + hint.Height - ((2 * sign.Y) + sign.Height), -1, 1);
    }

    [Fact]
    public void Spread_leaves_equal_gaps_before_between_and_after_and_centres_one_alone()
    {
        Assert.Equal([13, 19], HudLayout.Spread(10, 13, [3, 1]));             // 9 free: gaps 3, 3, 3
        Assert.Equal([1, 5], HudLayout.Spread(0, 10, [3, 3]));                 // 4 free: gaps 1, 1, 2
        Assert.Equal([15], HudLayout.Spread(10, 20, [10]));                    // alone: centred
        Assert.Equal([9], HudLayout.Spread(10, 8, [10]));                      // longer than the stretch: out on both sides
        Assert.Equal([100, 110, 120], HudLayout.Spread(100, 30, [10, 10, 10])); // no room: no gaps
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void The_groups_stay_on_the_canvas_and_apart_even_with_everything_at_its_widest(int pictureWidth)
    {
        var canvas = HudCanvas.For(pictureWidth);
        var picture = Arrange(Busy(), LongestToast(), canvas);

        // The minimap stands where the items stood (issue #1463) and keeps to the same limits.
        var minimap = MinimapLayout.Bounds(canvas);
        var all = picture.Parts.Select(Layout.Bounds).Concat(picture.Texts.Select(Layout.Bounds)).Append(minimap).ToList();
        Assert.All(all, rect => Assert.True(rect.X >= 0 && rect.Y >= 0 && rect.Right <= canvas.Width && rect.Bottom <= canvas.Height,
            $"{rect} leaves the canvas {canvas}"));

        var groups = Groups.ToDictionary(group => group.Key, group => Union(picture.Parts.Where(part => group.Value.Contains(part.Name))
            .Select(Layout.Bounds)));
        groups.Add("minimap", minimap);
        Assert.All(groups, group => Assert.True(group.Value is not null, $"{group.Key} is missing"));
        foreach (var (name, rect) in groups)
        {
            foreach (var (other, otherRect) in groups.Where(group => string.CompareOrdinal(group.Key, name) > 0))
            {
                Assert.False(rect!.Value.Overlaps(otherRect!.Value), $"{name} {rect} runs into {other} {otherRect} on {canvas}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void Every_text_lies_inside_its_group_or_beside_it_without_touching_another(int pictureWidth)
    {
        var canvas = HudCanvas.For(pictureWidth);
        var picture = Arrange(Busy(), LongestToast(), canvas);
        var frames = picture.Parts.Where(part => part.Name.StartsWith("frame_", StringComparison.Ordinal)).Select(Layout.Bounds).ToList();

        foreach (var text in picture.Texts)
        {
            var rect = Layout.Bounds(text);
            bool Holds(HudRect frame) => frame.X <= rect.X && rect.Right <= frame.Right && frame.Y <= rect.Y && rect.Bottom <= frame.Bottom;
            var inside = frames.Count(Holds);
            // Issue #1630: the shield is drawn over the lance; what lies under the frame that holds a text is covered there.
            var holder = frames.FindIndex(Holds);
            var touched = frames.Where((frame, i) => i >= holder && frame.Overlaps(rect)).Count();
            Assert.True(touched == inside && touched <= 1, $"'{text.Text}' {rect} lies across a frame edge on {canvas}");
        }
    }

    [Fact]
    public void The_boss_shows_only_while_his_fight_is_on()
    {
        var calm = Arrange(Calm());
        var fight = Arrange(Calm() with { Boss = new HudBoss(Gorm.Name, 0.25f) });

        Assert.DoesNotContain(calm.Parts, part => part.Name.StartsWith("boss", StringComparison.Ordinal) || part.Name == "frame_boss");
        Assert.DoesNotContain(calm.Texts, text => text.Text == Gorm.Name);
        Assert.Single(fight.Texts, text => text.Text == Gorm.Name);
        // A quarter of the glass is lit (issue #1711: on the design canvas the lance is 338 columns wide), all in the shaft.
        Assert.Equal(338, Lance(fight).Width);
        Assert.Equal((int)MathF.Round(338 * 0.25f), Single(fight, "boss_bar_full").Width);
        Assert.DoesNotContain(fight.Parts, part => part.Name == "boss_cap_full");
    }

    [Fact]
    public void The_skill_point_and_the_yellow_hint_show_only_while_a_boon_waits()
    {
        var calm = Arrange(Calm());
        var waiting = Arrange(Calm() with { PendingBoons = 1 });

        Assert.DoesNotContain(calm.Parts, part => part.Name is "frame_skill_0" or "icon_skillpoint");
        Assert.DoesNotContain(calm.Texts, text => text.Color == HudTextColor.Hint);
        Single(waiting, "frame_skill_0");
        Single(waiting, "icon_skillpoint");

        // Issue #387: the key cap beside the star is gone; since issue #1630 the hint stands right of the star, beside the diamond.
        Assert.DoesNotContain(waiting.Parts, part => part.Name == "frame_prompt");
        var hint = Assert.Single(waiting.Texts, text => text.Color == HudTextColor.Hint);
        Assert.Equal("[X] to level up", hint.Text);
        Assert.Empty(Font.Missing(hint.Text));
        var hintRect = Layout.Bounds(hint);
        var level = Layout.Bounds(Single(waiting, "frame_badge"));
        var skill = Layout.Bounds(Single(waiting, "frame_skill_0"));
        var life = Layout.BodyOf(Single(waiting, "frame_life"));
        Assert.True(skill.X >= level.Right && hintRect.X >= skill.Right, $"The hint {hintRect} is not right of the diamond {level} and sign {skill}.");
        Assert.True(hintRect.Y >= life.Bottom, $"The hint {hintRect} is not under the life bar {life}.");
        Assert.True(skill.Y >= life.Bottom, $"The sign {skill} lies over the life bar {life}.");
    }

    [Fact]
    public void The_skill_points_show_beside_the_experience_bar_only_while_there_are_any()
    {
        // Issue #502: a placeholder text; since issue #1630 under the line of the hint right of the level diamond.
        var calm = Arrange(Calm());
        var one = Arrange(Calm() with { SkillPoints = 1 });
        var two = Arrange(Calm() with { SkillPoints = 2 });

        Assert.DoesNotContain(calm.Texts, text => text.Text.Contains("skill point", StringComparison.Ordinal));
        var placed = Assert.Single(one.Texts, text => text.Text == "1 skill point");
        Assert.Single(two.Texts, text => text.Text == "2 skill points");
        Assert.Equal(HudTextColor.Main, placed.Color);
        Assert.Empty(Font.Missing("0123456789 skill points"));

        var waiting = Arrange(Calm() with { SkillPoints = 1, PendingBoons = 1 });
        var hint = Layout.Bounds(Assert.Single(waiting.Texts, text => text.Text == HudLayout.LevelUpHint));
        var rect = Layout.Bounds(placed);
        Assert.Equal((hint.X, hint.Bottom + 1), (rect.X, rect.Y));
        Assert.Equal(rect, Layout.Bounds(Assert.Single(waiting.Texts, text => text.Text == "1 skill point")));
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void The_boss_keeps_the_spacing_right_of_the_skill_points_too(int pictureWidth)
    {
        // Issue #502: on the shortest life bar the skill points may reach further right than it - the boss frame, on the
        // line of the life frame and as deep as the experience bar, must not run into them.
        // This only states the contract: it does not guard the Math.Max line in HudLayout.ArrangeLevel. The boss frame
        // stands centred and on every canvas width of today lies right of the text anyway, so without that line it
        // would stay green as well.
        var canvas = HudCanvas.For(pictureWidth);
        var picture = Arrange(Busy() with { MaxLife = Balance.Default.Player.MaxHealth }, canvas: canvas);

        var points = Layout.Bounds(Assert.Single(picture.Texts, text => text.Text == HudLayout.SkillPointsText(99)));
        var boss = Layout.Bounds(Single(picture, "frame_boss"));
        Assert.False(points.Overlaps(boss), $"The skill points {points} run into the boss {boss} on {canvas}");
        Assert.True(Layout.BodyOf(Single(picture, "frame_boss")).X >= points.Right + HudLayout.Spacing);
    }

    [Fact]
    public void The_hint_is_the_yellow_of_the_table_and_no_other_hud_colour()
    {
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json")));
        var hint = json.RootElement.GetProperty("game").GetProperty("text").GetProperty("hint");

        Assert.Equal(new HudColor(hint[0].GetByte(), hint[1].GetByte(), hint[2].GetByte()), Parts.TextHint);
        Assert.NotEqual(Parts.TextMain, Parts.TextHint);
        Assert.NotEqual(Parts.TextSecond, Parts.TextHint);
        Assert.NotEqual(Parts.TextPickup, Parts.TextHint);
        Assert.True(Parts.TextHint.R > Parts.TextHint.B + 60 && Parts.TextHint.G > Parts.TextHint.B + 60, $"{Parts.TextHint} is not yellow");
    }

    [Fact]
    public void The_toast_shows_only_with_a_text_in_gold()
    {
        var calm = Arrange(Calm());
        var toast = Arrange(Calm(), "Picked up Hunter's Eye");

        Assert.DoesNotContain(calm.Parts, part => part.Name == "frame_toast");
        Single(toast, "frame_toast");
        Assert.Equal(HudTextColor.Pickup, Assert.Single(toast.Texts, text => text.Text == "Picked up Hunter's Eye").Color);
        Assert.All(toast.Texts.Where(text => text.Text != "Picked up Hunter's Eye"), text => Assert.NotEqual(HudTextColor.Pickup, text.Color));
    }

    [Fact]
    public void Every_toast_text_fits_its_frame_and_the_font()
    {
        foreach (var text in PickupToast.AllTexts())
        {
            var picture = Arrange(Calm(), text);
            var frame = Layout.Bounds(Single(picture, "frame_toast"));
            var placed = Layout.Bounds(Assert.Single(picture.Texts, placedText => placedText.Text == text));

            Assert.True(placed.Right <= frame.Right - 3, $"'{text}' ends at {placed.Right}, the frame at {frame.Right}");
            Assert.Empty(Font.Missing(text));
        }
    }

    [Fact]
    public void Stamina_shows_no_number_life_shows_only_its_own_and_ammo_silver_level_and_keys_do()
    {
        // Issue #991: the health carries its numbers (and only those, since issue #1630 in the shield); the stamina bar still shows none.
        var picture = Arrange(Busy());
        var stamina = Layout.Bounds(Single(picture, "frame_stamina"));
        var life = Layout.BodyOf(Single(picture, "frame_life"));
        var shield = Layout.Bounds(Assert.Single(picture.Parts, part => part.Name.StartsWith("frame_shield", StringComparison.Ordinal)));
        var (left, highest) = Numbers(picture, Busy().Life, Busy().MaxLife);

        Assert.DoesNotContain(picture.Texts, text => Layout.Bounds(text).Overlaps(stamina));
        Assert.DoesNotContain(picture.Texts, text => text != left && text != highest && Layout.Bounds(text).Overlaps(life));
        Assert.DoesNotContain(picture.Texts, text => Layout.Bounds(text).Overlaps(life) && Layout.Bounds(text).Right > shield.Right);
        var texts = picture.Texts.Select(text => text.Text).ToList();
        Assert.Contains("99", texts);    // level and keys
        Assert.Equal(2, texts.Count(text => text == "99"));
        Assert.Contains("99999", texts); // silver
        // Issue #388: only the rounds of the chosen weapon, large; the other ranged weapons show none.
        Assert.Single(texts, text => text == MostRounds.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>The highest health at the start and after some health boons, up to the cap (issue #435).</summary>
    public static TheoryData<int> MaxLives => new()
    {
        Balance.Default.Player.MaxHealth,
        Balance.Default.Player.MaxHealth + (3 * Balance.Default.Boons.Health),
        Balance.Default.Boons.HealthCap,
    };

    [Theory]
    [MemberData(nameof(MaxLives))]
    public void The_life_bar_is_as_long_as_the_formula_says_and_its_frame_ends_with_it(int maxLife)
    {
        var length = LifeBar.Length(maxLife, Parts["life_cap_empty"].Width, LifeBar.LongestLength);
        var picture = Arrange(Calm() with { MaxLife = maxLife });

        var bar = Layout.Bounds(Single(picture, "life_bar_empty"));
        var cap = Layout.Bounds(Single(picture, "life_cap_empty"));
        Assert.Equal(bar.Right, cap.X);
        Assert.Equal(length, cap.Right - bar.X);

        // The frame is cut to the bar and closed by its end cap right behind the cut; the bar fills its ground.
        var frame = Single(picture, "frame_life");
        var end = Single(picture, "life_frame_end");
        Assert.Equal((frame.X + frame.Width, frame.Y), (end.X, end.Y));
        var ground = Layout.BodyOf(frame).Inset(HudLayout.Rim);
        Assert.Equal((ground.X, ground.Right), (bar.X, cap.Right));
        Assert.Equal(Parts["frame_life"].Width + Parts["life_frame_end"].Width - (Longest - length), Layout.Bounds(end).Right - frame.X);
    }

    [Theory]
    [InlineData(1f, 100, "100/100")]
    [InlineData(0.75f, 100, "75/100")]
    [InlineData(0.5f, 235, "118/235")]
    [InlineData(0.0001f, 100, "1/100")]
    [InlineData(0.004f, 235, "1/235")]
    [InlineData(0f, 100, "0/100")]
    [InlineData(float.NaN, 100, "0/100")]
    [InlineData(2f, 100, "100/100")]
    public void The_life_text_shows_whole_numbers_and_is_never_0_while_there_is_life_issue_991(float life, int maxLife, string expected)
    {
        Assert.Equal(expected, HudLayout.LifeText(life, maxLife));
    }

    [Theory]
    [MemberData(nameof(MaxLives))]
    public void Every_health_point_reads_back_as_itself_from_the_fraction_the_hud_gets_issue_991(int maxLife)
    {
        // HudReadout holds the health as a share of the highest health; the text must give back the very number.
        for (var health = 1; health <= maxLife; health++)
        {
            var share = Math.Clamp((float)health / maxLife, 0f, 1f);
            Assert.Equal(string.Create(CultureInfo.InvariantCulture, $"{health}/{maxLife}"), HudLayout.LifeText(share, maxLife));
        }
    }

    [Fact]
    public void The_life_text_needs_only_glyphs_the_font_has_issue_991()
    {
        Assert.Empty(Font.Missing("0123456789/"));
    }

    /// <summary>The health left and the highest health as the shield shows them (issue #1630).</summary>
    private static (HudPlacedText Left, HudPlacedText Highest) Numbers(HudPicture picture, float life, int maxLife)
    {
        var parts = HudLayout.LifeText(life, maxLife).Split('/');
        var shield = Layout.BodyOf(Assert.Single(picture.Parts, part => part.Name.StartsWith("frame_shield", StringComparison.Ordinal)));
        var inShield = picture.Texts.Where(text => shield.Overlaps(Layout.Bounds(text))).OrderBy(text => text.Top).ToList();
        Assert.Equal(parts, inShield.Select(text => text.Text));
        return (inShield[0], inShield[1]);
    }

    [Theory]
    [MemberData(nameof(MaxLives))]
    public void The_health_stands_large_in_the_shield_over_the_small_highest_health_issue_991(int maxLife)
    {
        var health = Balance.Default.Player.MaxHealth - 1;
        var picture = Arrange(Calm() with { Life = (float)health / maxLife, MaxLife = maxLife });
        var (left, highest) = Numbers(picture, (float)health / maxLife, maxLife);
        var shield = Single(picture, "frame_shield");
        var ground = Layout.BodyOf(shield).Inset(HudLayout.Rim);

        Assert.Equal((HudTextColor.Main, PixelFont.NumberScale), (left.Color, left.Scale));
        Assert.Equal((HudTextColor.Second, 1), (highest.Color, highest.Scale));
        foreach (var rect in new[] { Layout.Bounds(left), Layout.Bounds(highest) })
        {
            Assert.True(rect.X >= ground.X && rect.Right <= ground.Right && rect.Y >= ground.Y && rect.Bottom <= ground.Bottom,
                $"The number {rect} leaves the shield's ground {ground}.");
        }

        // The rule line of the shield lies between them.
        Assert.True(Layout.Bounds(left).Bottom < Layout.Bounds(highest).Y - 1);
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void The_health_numbers_collide_with_no_other_hud_text_or_frame_on_any_canvas_issue_991(int pictureWidth)
    {
        var canvas = HudCanvas.For(pictureWidth);
        foreach (var maxLife in new[] { Balance.Default.Player.MaxHealth, Balance.Default.Boons.HealthCap })
        {
            var picture = Arrange(Busy() with { MaxLife = maxLife }, canvas: canvas);
            var (left, highest) = Numbers(picture, Busy().Life, maxLife);
            foreach (var text in new[] { left, highest })
            {
                var rect = Layout.Bounds(text);
                Assert.DoesNotContain(picture.Texts.Where(other => other != text), other => Layout.Bounds(other).Overlaps(rect));
                Assert.DoesNotContain(picture.Parts.Where(part => part.Name.StartsWith("frame_", StringComparison.Ordinal)
                        && !part.Name.StartsWith("frame_shield", StringComparison.Ordinal) && part.Name != "frame_life"
                        && part.Name != "frame_xp"),
                    part => Layout.Bounds(part).Overlaps(rect));
            }
        }
    }

    [Fact]
    public void The_widest_health_an_int_can_give_stays_on_the_canvas_and_over_the_shield_issue_991()
    {
        var picture = Arrange(Calm() with { MaxLife = int.MaxValue, Life = 1f });
        var (left, highest) = Numbers(picture, 1f, int.MaxValue);
        var shield = Layout.BodyOf(Single(picture, "frame_shield"));

        Assert.Equal((1, 1), (left.Scale, highest.Scale)); // too wide for the large numbers: both small
        foreach (var rect in new[] { Layout.Bounds(left), Layout.Bounds(highest) })
        {
            Assert.True(rect.X >= 0 && rect.Y >= shield.Y && rect.Bottom <= shield.Bottom, $"The number {rect} leaves the canvas.");
            Assert.InRange((2 * rect.X) + rect.Width - ((2 * shield.X) + shield.Width), -1, 1);
        }
    }

    [Theory]
    [InlineData(1f, "frame_shield")]
    [InlineData(0.25f, "frame_shield")]
    [InlineData(0.249f, "frame_shield_low")]
    [InlineData(0f, "frame_shield_low")]
    public void The_shield_turns_red_under_a_quarter_of_health_issue_1630(float life, string shield)
    {
        var picture = Arrange(Calm() with { Life = life });

        Assert.Equal(shield, Assert.Single(picture.Parts, part => part.Name.StartsWith("frame_shield", StringComparison.Ordinal)).Name);
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void The_shield_and_the_diamond_are_drawn_over_the_lance_and_the_experience_line_issue_1630(int pictureWidth)
    {
        var picture = Arrange(Busy(), canvas: HudCanvas.For(pictureWidth));
        var names = picture.Parts.Select(part => part.Name).ToList();
        var underneath = names.FindLastIndex(name => name.StartsWith("life_", StringComparison.Ordinal)
            || name.StartsWith("xp_", StringComparison.Ordinal) || name is "frame_life" or "frame_xp");

        Assert.True(underneath >= 0);
        Assert.All(new[] { "frame_shield", "frame_badge" }, name => Assert.True(names.IndexOf(name) > underneath, $"{name} lies under the bar"));
    }

    [Fact]
    public void A_higher_maximum_moves_the_end_of_the_bar_and_its_frame_by_the_growth_of_the_length()
    {
        // The counter-check to the length: same life share, two maxima - only the right end moves.
        var start = Balance.Default.Player.MaxHealth;
        var grown = start + (4 * Balance.Default.Boons.Health);
        var before = Arrange(Calm() with { MaxLife = start });
        var after = Arrange(Calm() with { MaxLife = grown });

        Assert.Equal(Single(before, "life_bar_empty").X, Single(after, "life_bar_empty").X);
        Assert.Equal(Single(before, "frame_life").X, Single(after, "frame_life").X);
        var cap = Parts["life_cap_empty"].Width;
        var growth = LifeBar.Length(grown, cap, LifeBar.LongestLength) - LifeBar.Length(start, cap, LifeBar.LongestLength);
        Assert.True(growth > 0, "The bar must grow - the case would prove nothing.");
        Assert.Equal(growth, Single(after, "life_cap_empty").X - Single(before, "life_cap_empty").X);
        Assert.Equal(growth, Single(after, "life_frame_end").X - Single(before, "life_frame_end").X);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0.5f)]
    [InlineData(0.01f)]
    public void The_fill_starts_right_of_the_shield_so_the_last_sliver_shows_issue_1630(float life)
    {
        var picture = Arrange(Calm() with { Life = life });
        var shield = Layout.Bounds(Assert.Single(picture.Parts, part => part.Name.StartsWith("frame_shield", StringComparison.Ordinal)));
        var fill = Layout.Bounds(Single(picture, "life_bar_full"));

        Assert.True(fill.Right > shield.Right, $"The fill {fill} hides under the shield {shield}.");
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0.5f)]
    [InlineData(0.01f)]
    [InlineData(0f)]
    public void The_life_bar_fills_from_the_left_and_nothing_but_its_ticks_lies_on_it(float life)
    {
        var maxLife = Balance.Default.Player.MaxHealth;
        var shape = LifeBar.Shape(maxLife, life, LifeBar.HealthPerTick, Parts["life_cap_empty"].Width, Longest);
        Assert.True(life == 0f || shape.Filled > 0, "A sliver of life must still show - the case would prove nothing.");
        var picture = Arrange(Calm() with { Life = life, MaxLife = maxLife });

        var empty = Single(picture, "life_bar_empty");
        Assert.Equal(shape.Filled, picture.Parts.SingleOrDefault(part => part.Name == "life_bar_full").Width);
        if (shape.Filled > 0)
        {
            Assert.Equal((empty.X, empty.Y), (Single(picture, "life_bar_full").X, Single(picture, "life_bar_full").Y));
        }

        Assert.Equal(life == 1f, picture.Parts.Any(part => part.Name == "life_cap_full"));

        // Issue #387: no light edge at the fill level - only the bar parts and the tick marks lie on the bar, besides the
        // shield over its left end and the point of the level diamond under it (issue #1630).
        var bar = Union([Layout.Bounds(empty), Layout.Bounds(Single(picture, "life_cap_empty"))])!.Value;
        var shield = Layout.Bounds(Assert.Single(picture.Parts, part => part.Name.StartsWith("frame_shield", StringComparison.Ordinal)));
        var right = new HudRect(shield.Right, bar.Y, bar.Right - shield.Right, bar.Height);
        Assert.All(picture.Parts.Where(part => !part.Name.StartsWith("life_", StringComparison.Ordinal) && part.Name != "frame_life"
                && !part.Name.StartsWith("frame_shield", StringComparison.Ordinal) && part.Name != "frame_badge"),
            part => Assert.False(Layout.Bounds(part).Overlaps(bar), $"{part.Name} lies on the life bar"));
        Assert.DoesNotContain(picture.Parts, part => part.Name == "frame_badge" && Layout.BodyOf(part).Overlaps(right));
        // Issue #991: the numbers of the health stand in the shield, no text on the bar right of it.
        Assert.DoesNotContain(picture.Texts, text => Layout.Bounds(text).Overlaps(right));
        Assert.DoesNotContain(picture.ReloadVeils, veil => Layout.Bounds(veil.Niche).Overlaps(bar));
    }

    [Fact]
    public void Almost_full_life_rounds_to_the_full_bar_and_not_one_pixel_short()
    {
        var maxLife = Balance.Default.Player.MaxHealth;
        var cap = Parts["life_cap_empty"].Width;
        var length = LifeBar.Length(maxLife, cap, LifeBar.LongestLength);
        var inner = length - (2 * cap);
        var life = (inner - 0.4f) / inner; // rounds to the whole bar, cutting off would leave one pixel short
        Assert.Equal(inner - 1, (int)(inner * life));

        var picture = Arrange(Calm() with { Life = life, MaxLife = maxLife });

        Assert.Equal(length - cap, Single(picture, "life_bar_full").Width);
        Single(picture, "life_cap_full");
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0.5f)]
    [InlineData(0f)]
    public void The_life_bar_has_a_tick_per_25_points_every_fourth_long_dark_over_the_fill(float life)
    {
        var maxLife = Balance.Default.Boons.HealthCap;
        var picture = Arrange(Calm() with { Life = life, MaxLife = maxLife });
        var bar = Single(picture, "life_bar_empty");
        var cap = Parts["life_cap_empty"].Width;
        var filled = picture.Parts.SingleOrDefault(part => part.Name == "life_bar_full").Width;

        var ticks = picture.Parts.Where(part => part.Name.StartsWith("life_tick", StringComparison.Ordinal)).OrderBy(part => part.X).ToList();
        Assert.Equal((maxLife - 1) / LifeBar.HealthPerTick, ticks.Count);
        for (var i = 0; i < ticks.Count; i++)
        {
            var tick = ticks[i];
            var number = i + 1;
            var isLong = number % LifeBar.LongTickEvery == 0;
            var isDark = tick.X - bar.X < filled;
            Assert.Equal(bar.X + LifeBar.TickColumn(number * LifeBar.HealthPerTick, maxLife, cap, LifeBar.Length(maxLife, cap, LifeBar.LongestLength) - (2 * cap)), tick.X);
            Assert.Equal((isLong ? "life_tick_long_" : "life_tick_") + (isDark ? "full" : "empty"), tick.Name);

            // On the bar where the table puts it (long ones reach higher), never past its edge.
            var rect = Layout.Bounds(tick);
            Assert.Equal(Parts[tick.Name].LayoutY - Parts["life_bar_empty"].LayoutY, rect.Y - bar.Y);
            Assert.True(rect.Y > bar.Y && rect.Bottom < Layout.Bounds(bar).Bottom, $"{tick.Name} at {rect} leaves the bar");
        }

        Assert.Contains(ticks, tick => tick.Name.Contains("long", StringComparison.Ordinal));
        Assert.Equal(life == 1f, ticks.All(tick => tick.Name.EndsWith("_full", StringComparison.Ordinal)));
        Assert.Equal(life == 0f, ticks.All(tick => tick.Name.EndsWith("_empty", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1_000_000)]
    public void The_boss_stays_in_the_middle_of_the_narrowest_canvas_next_to_the_longest_life_bar_issue_973(int extra)
    {
        // At the highest health a run can reach (and far beyond it, where the length is held at its longest) the life frame ends
        // a spacing left of where the centred boss starts on 16:10, so the boss is not pushed right (issue #435 pushed it by 28 pixels).
        static HudRect Body(HudPicture picture, string name) => Layout.BodyOf(Single(picture, name));
        var fight = Calm() with { Boss = new HudBoss(Gorm.Name, 0.5f), MaxLife = Balance.Default.Boons.HealthCap + extra };

        // Issue #1711: the boss is a lance as wide as the room there is, on the narrowest canvas at its least.
        var narrow = Arrange(fight, canvas: HudCanvas.For(HudCanvas.MinimumWidth));
        var lance = Lance(narrow);
        Assert.Equal(HudLayout.BossNarrowest, lance.Width);
        Assert.Equal((HudCanvas.MinimumWidth - lance.Width) / 2, lance.X);
        Assert.True(Body(narrow, "frame_life").Right + HudLayout.Spacing <= lance.X,
            $"The life frame ends at {Body(narrow, "frame_life").Right}, the boss starts at {lance.X}.");

        var wide = Arrange(fight, canvas: Design);
        Assert.Equal(RoomForTheLance(Design), Lance(wide).Width);
        Assert.Equal((Design.Width - Lance(wide).Width) / 2, Lance(wide).X);
    }

    [Fact]
    public void A_life_frame_longer_than_the_room_still_pushes_the_boss_right_instead_of_overlapping()
    {
        // The push of issue #435 stays as the safety net: a canvas narrower than the supported ones makes the life frame reach the boss.
        static HudRect Body(HudPicture picture, string name) => Layout.BodyOf(Single(picture, name));
        var fight = Calm() with { Boss = new HudBoss(Gorm.Name, 0.5f), MaxLife = Balance.Default.Boons.HealthCap };

        var tight = Arrange(fight, canvas: new HudCanvas(HudCanvas.MinimumWidth - 100, 480));

        Assert.Equal(Body(tight, "frame_life").Right + HudLayout.Spacing, Body(tight, "frame_boss").X);
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    public void The_notice_after_F9_starts_right_under_the_boss_frame_issue_1039(int windowWidth, int windowHeight)
    {
        var pictureWidth = PictureWidth.For(windowWidth, windowHeight, CameraFrame.PictureHeight);
        var canvas = HudCanvas.For(pictureWidth);
        var fight = Arrange(Calm() with { Boss = new HudBoss(Gorm.Name, 0.5f) }, canvas: canvas);
        var bossEnd = LowestOfTheBoss(fight);   // issue #1711: the name stands under the bar

        // Placed in the window as the HUD is drawn: the canvas over the letterboxed picture.
        var screen = Letterbox.Fit(pictureWidth, CameraFrame.PictureHeight, windowWidth, windowHeight);
        var zoom = screen.Width / canvas.Width;
        var frameEnd = screen.Y + (bossEnd * zoom);
        var top = ClipNoticeLayout.Top(Layout, pictureWidth, CameraFrame.PictureHeight, windowWidth, windowHeight);

        Assert.InRange((float)top, frameEnd, frameEnd + (HudLayout.Spacing * zoom) + 1f);
    }

    [Theory]
    [InlineData(1280, 720, false)]
    [InlineData(1920, 1080, false)]
    [InlineData(2560, 1440, false)]
    [InlineData(1280, 720, true)]
    [InlineData(1920, 1080, true)]
    [InlineData(2560, 1440, true)]
    public void The_name_of_the_sound_pack_covers_neither_the_boss_frame_nor_the_notice_after_F9_issue_1425(
        int windowWidth, int windowHeight, bool clipNoticeShown)
    {
        var pictureWidth = PictureWidth.For(windowWidth, windowHeight, CameraFrame.PictureHeight);
        var canvas = HudCanvas.For(pictureWidth);
        var fight = Arrange(Calm() with { Boss = new HudBoss(Gorm.Name, 0.5f) }, canvas: canvas);
        var screen = Letterbox.Fit(pictureWidth, CameraFrame.PictureHeight, windowWidth, windowHeight);
        var frameEnd = screen.Y + (LowestOfTheBoss(fight) * (screen.Width / canvas.Width));

        var top = ClipNoticeLayout.SoundPackTop(
            Layout, pictureWidth, CameraFrame.PictureHeight, windowWidth, windowHeight, clipNoticeShown);
        var clipTop = ClipNoticeLayout.Top(Layout, pictureWidth, CameraFrame.PictureHeight, windowWidth, windowHeight);

        Assert.True(top >= frameEnd, $"The name starts on line {top}, the boss frame ends on {frameEnd}.");
        if (clipNoticeShown)
        {
            Assert.True(top >= clipTop + ClipNoticeLayout.Height,
                $"The name starts on line {top}, the notice after F9 ends on {clipTop + ClipNoticeLayout.Height}.");
        }
        else
        {
            Assert.Equal(clipTop, top);
        }
    }

    [Fact]
    public void The_notice_after_F9_never_starts_above_line_48_issue_1039()
    {
        // Without a HUD there is no boss frame, and in a tiny window the frame ends above that line.
        Assert.Equal(ClipNoticeLayout.LeastTop, ClipNoticeLayout.Top(null, 854, 480, 2560, 1440));
        Assert.Equal(ClipNoticeLayout.LeastTop, ClipNoticeLayout.Top(Layout, 854, 480, 640, 360));
    }

    [Fact]
    public void The_life_bar_never_grows_past_its_longest_length_issue_973()
    {
        var picture = Arrange(Calm() with { MaxLife = 1_000_000 });
        var bar = Layout.Bounds(Single(picture, "life_bar_empty"));
        var cap = Layout.Bounds(Single(picture, "life_cap_empty"));

        Assert.Equal(LifeBar.LongestLength, cap.Right - bar.X);
        Assert.True(Balance.Default.Boons.HealthCap <= Longest, "The cap lets the life bar outgrow its parts.");
        Assert.True(LifeBar.LongestLength <= Longest, "The longest length is more than the parts can draw.");
    }

    [Theory]
    [MemberData(nameof(MaxLives))]
    public void Every_rivet_under_the_bar_has_its_twin_on_the_upper_rim_issue_1630(int maxLife)
    {
        var picture = Arrange(Calm() with { MaxLife = maxLife });
        var bar = Layout.Bounds(Single(picture, "life_bar_empty"));
        var below = picture.Parts.Where(part => part.Name == "life_rivet").Select(Layout.Bounds).OrderBy(rect => rect.X).ToList();
        var above = picture.Parts.Where(part => part.Name == "life_rivet_top").Select(Layout.Bounds).OrderBy(rect => rect.X).ToList();

        Assert.NotEmpty(below);
        Assert.Equal(below.Select(rect => rect.X), above.Select(rect => rect.X));
        Assert.All(above, rect => Assert.True(rect.Y + (rect.Height / 2) < bar.Y, $"The rivet at {rect} does not stand above the bar {bar}."));
    }

    [Theory]
    [MemberData(nameof(MaxLives))]
    public void The_rivets_stand_on_the_lower_rim_under_the_tick_half_way_between_two_long_ones_issue_1058(int maxLife)
    {
        var picture = Arrange(Calm() with { MaxLife = maxLife });
        var bar = Single(picture, "life_bar_empty");
        var frame = Layout.Bounds(Single(picture, "frame_life"));
        var ticks = picture.Parts.Where(part => part.Name.StartsWith("life_tick", StringComparison.Ordinal)).ToList();
        var rivets = picture.Parts.Where(part => part.Name == "life_rivet").OrderBy(part => part.X).ToList();

        var expected = new List<int>();
        for (var health = LifeBar.FirstRivetHealth; health < maxLife; health += LifeBar.HealthPerTick * LifeBar.LongTickEvery)
        {
            expected.Add(health);
        }

        Assert.NotEmpty(rivets);
        Assert.Equal(expected.Count, rivets.Count);
        foreach (var rivet in rivets)
        {
            var rect = Layout.Bounds(rivet);
            // Under a short tick: the rivet's middle column is the tick's column.
            Assert.Contains(ticks, tick => tick.Name.Contains("long", StringComparison.Ordinal) == false && tick.X == rect.X + (rect.Width / 2));
            // Its middle on the rim just below the bar (the relief reaches over the bar's lower edge by a pixel, as the baked ones did), inside the frame.
            Assert.True(rect.Y + (rect.Height / 2) >= Layout.Bounds(bar).Bottom, $"The rivet at {rect} stands above the rim under the bar.");
            Assert.True(rect.Bottom <= frame.Bottom && rect.X >= frame.X && rect.Right <= frame.Right, $"The rivet at {rect} leaves the frame {frame}.");
        }

        // Half way between two long ticks: one long tick lies left of it (or none at the first rivet), the next one right of it.
        var longs = ticks.Where(tick => tick.Name.Contains("long", StringComparison.Ordinal)).Select(tick => tick.X).ToList();
        foreach (var rivet in rivets.Skip(1))
        {
            Assert.Contains(longs, x => x < rivet.X + (Layout.Bounds(rivet).Width / 2));
        }
    }

    /// <summary>The longest life bar the parts can draw: the stretched bar and its end cap.</summary>
    private static int Longest => Parts["life_bar_empty"].Width + Parts["life_cap_empty"].Width;

    [Fact]
    public void The_stamina_fills_its_five_segments_one_after_the_other()
    {
        var picture = Arrange(Calm() with { Stamina = 0.5f });

        int Filled(int segment) => picture.Parts.SingleOrDefault(part => part.Name == $"stamina_{segment}_full").Width;

        Assert.Equal(Parts["stamina_0_full"].Width, Filled(0));
        Assert.Equal(Parts["stamina_1_full"].Width, Filled(1));
        Assert.Equal((int)MathF.Round(Parts["stamina_2_full"].Width * 0.5f), Filled(2));
        Assert.Equal(0, Filled(3));
        Assert.Equal(0, Filled(4));
        Assert.All(Enumerable.Range(0, 5), segment => Single(picture, $"stamina_{segment}_empty"));
    }

    [Fact]
    public void The_chosen_ranged_weapon_is_lit_and_the_melee_hand_never()
    {
        var picture = Arrange(Calm());

        Single(picture, "frame_weapon_0");
        Single(picture, "frame_weapon_1_active");
        Single(picture, "icon_pistol_active");
        Single(picture, "icon_blade");
        Assert.DoesNotContain(picture.Parts, part => part.Name is "frame_weapon_0_active" or "frame_weapon_1" or "icon_pistol");
    }

    [Fact]
    public void Rounds_while_reloading_are_in_the_quieter_colour()
    {
        // Issue #388: only the chosen weapon shows its rounds, so the two cases are two pictures.
        static HudReadout Chosen(bool reloading) => Calm() with
        {
            Keys = 0,
            Weapons =
            [
                new(WeaponKind.Club, null, false, false),
                new(WeaponKind.Rifle, 1, false, false, 0f, 4),
                new(WeaponKind.Blunderbuss, 0, reloading, true, 0f, 1),
                new(WeaponKind.Pistol, null, false, false),
            ],
        };

        Assert.Equal(HudTextColor.Second, Assert.Single(LargeOverWeapons(Arrange(Chosen(true)))).Color);
        Assert.Equal(HudTextColor.Main, Assert.Single(LargeOverWeapons(Arrange(Chosen(false)))).Color);
    }

    /// <summary>Every ranged place chosen in turn, each with rounds no other place has.</summary>
    public static TheoryData<int> RangedPlaces => new() { 1, 2, 3 };

    [Theory]
    [MemberData(nameof(RangedPlaces))]
    public void The_large_number_is_the_rounds_of_the_chosen_weapon_and_not_of_another(int chosen)
    {
        // Issue #388: rounds 3, 2 and 0 and magazines 7, 4 and 1 - each number belongs to one place only.
        int[] rounds = [3, 2, 0];
        int[] sizes = [7, 4, 1];
        WeaponKind[] kinds = [WeaponKind.Pistol, WeaponKind.Rifle, WeaponKind.Blunderbuss];
        var readout = Calm() with
        {
            Keys = 0,
            Silver = 0,
            Weapons = [new(WeaponKind.SilverBlade, null, false, false),
                .. Enumerable.Range(0, 3).Select(i => new HudWeapon(kinds[i], rounds[i], false, i + 1 == chosen, 0f, sizes[i]))],
        };

        var picture = Arrange(readout);

        var large = Assert.Single(LargeOverWeapons(picture));
        Assert.Equal(rounds[chosen - 1].ToString(CultureInfo.InvariantCulture), large.Text);
        var small = Assert.Single(picture.Texts, text => text.Text.StartsWith(HudLayout.MagazineMark, StringComparison.Ordinal));
        Assert.Equal(HudLayout.MagazineMark + sizes[chosen - 1].ToString(CultureInfo.InvariantCulture), small.Text);
        Assert.Equal(1, small.Scale);
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void The_rounds_stand_large_in_the_middle_above_the_weapon_row_with_the_magazine_small_beside_them(int pictureWidth)
    {
        var canvas = HudCanvas.For(pictureWidth);
        var picture = Arrange(Calm(), canvas: canvas);

        var large = Assert.Single(picture.Texts, text => text.Text == "6");
        var small = Assert.Single(picture.Texts, text => text.Text == "/ 7");
        Assert.Equal((PixelFont.NumberScale, 1), (large.Scale, small.Scale));
        Assert.Equal((HudTextColor.Main, HudTextColor.Second), (large.Color, small.Color)); // neutral silver, no signal colour

        var (largeRect, smallRect) = (Layout.Bounds(large), Layout.Bounds(small));
        Assert.Equal(largeRect.Right + HudLayout.SignGap, smallRect.X);
        Assert.Equal(largeRect.Bottom, smallRect.Bottom); // one base line

        var frames = picture.Parts.Where(part => part.Name.StartsWith("frame_weapon", StringComparison.Ordinal)).ToList();
        var bodies = frames.Select(Layout.BodyOf).ToList();
        var (rowLeft, rowRight) = (bodies.Min(body => body.X), bodies.Max(body => body.Right));
        var both = Union([largeRect, smallRect])!.Value;
        Assert.InRange((2 * both.X) + both.Width - (rowLeft + rowRight), -1, 1);

        // Issue #1550: they stand on a dark ground, the field's body ending the spacing above the weapon row.
        var field = Layout.BodyOf(Single(picture, "frame_rounds"));
        var ground = field.Inset(HudLayout.Rim);
        Assert.Equal(frames.Min(part => part.Y) - HudLayout.Spacing, field.Bottom);
        Assert.InRange((2 * field.X) + field.Width - (rowLeft + rowRight), -1, 1);
        Assert.True(Contains(ground, (2 * both.X) + both.Width, (2 * both.Y) + both.Height));
        Assert.True(ground.X <= both.X && both.Right <= ground.Right && ground.Y <= both.Y && both.Bottom <= ground.Bottom,
            $"{both} leaves the ground {ground}");
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void The_field_of_the_rounds_keeps_its_place_and_size_whatever_it_shows_issue_1550(int pictureWidth)
    {
        // Its rim must not move while the player shoots or reloads: the same part on the same pixel for every number.
        var canvas = HudCanvas.For(pictureWidth);
        HudPlacedPart Field(int rounds, int magazine, bool reloading) => Single(Arrange(Calm() with
        {
            Weapons = [new(WeaponKind.SilverBlade, null, false, false),
                new(WeaponKind.Pistol, rounds, reloading, true, 0f, magazine),
                new(null, null, false, false), new(null, null, false, false)],
        }, canvas: canvas), "frame_rounds");

        var full = Field(7, 7, false);
        Assert.Equal(Parts["frame_rounds"].Width, full.Width);
        Assert.All(new[] { Field(1, 1, false), Field(0, 7, true), Field(11, 99, false), Field(99, 99, false) },
            field => Assert.Equal(full, field));

        // The widest numbers still lie on its ground, clear of the pointed ends.
        var widest = Arrange(Calm() with { Weapons = [new(WeaponKind.Pistol, 99, false, true, 0f, 99)] }, canvas: canvas);
        var ground = Layout.BodyOf(Single(widest, "frame_rounds")).Inset(HudLayout.Rim);
        var texts = Union(widest.Texts.Where(text => text.Text is "99" or "/ 99").Select(Layout.Bounds))!.Value;
        var tip = Parts["frame_rounds"].Body.Height / 2 - HudLayout.Rim;
        Assert.InRange(texts.X - ground.X, tip / 2, ground.Width);
        Assert.InRange(ground.Right - texts.Right, tip / 2, ground.Width);
        Assert.InRange(texts.Y - ground.Y, 2, ground.Height);
        Assert.InRange(ground.Bottom - texts.Bottom, 2, ground.Height);
    }

    [Fact]
    public void No_field_of_the_rounds_stands_without_a_number_on_it_issue_1550()
    {
        Assert.Single(Arrange(Calm()).Parts, part => part.Name == "frame_rounds"); // the cases below would prove nothing otherwise

        foreach (var readout in new[]
                 {
                     Calm() with { IsMeleeInUse = true },
                     Calm() with { IsDead = true },
                     Calm() with { IsInventoryOpen = true },
                     Calm() with { Weapons = [new(WeaponKind.SilverBlade, null, false, true), new(WeaponKind.Pistol, 6, false, false, 0f, 7)] },
                 })
        {
            Assert.DoesNotContain(Arrange(readout).Parts, part => part.Name == "frame_rounds");
        }
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void With_a_menu_page_open_the_toast_stands_over_everything_above_the_weapons_issue_1550(int pictureWidth)
    {
        var canvas = HudCanvas.For(pictureWidth);
        var picture = Arrange(Busy() with { IsMenuPageOpen = true }, LongestToast(), canvas);

        var consecrated = Layout.Bounds(Assert.Single(picture.Texts, text => text.Text.StartsWith("Consecrated", StringComparison.Ordinal)));
        var toast = Layout.BodyOf(Single(picture, "frame_toast"));

        Assert.InRange(consecrated.Y - toast.Bottom, HudLayout.Spacing, HudLayout.Spacing + 1);
        Assert.All(picture.Parts.Where(part => part.Name == "frame_rounds"),
            part => Assert.True(toast.Bottom < Layout.Bounds(part).Y));
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void No_number_stands_beside_the_weapon_pictures_any_more(int pictureWidth)
    {
        // Issue #388: the small rounds beside each picture are gone - no text touches a weapon frame.
        var canvas = HudCanvas.For(pictureWidth);
        foreach (var picture in new[] { Arrange(Busy(), canvas: canvas), Arrange(Calm(), canvas: canvas) })
        {
            var frames = picture.Parts.Where(part => part.Name.StartsWith("frame_weapon", StringComparison.Ordinal)).Select(Layout.Bounds).ToList();
            Assert.Equal(4, frames.Count);
            Assert.All(picture.Texts, text => Assert.False(frames.Any(frame => frame.Overlaps(Layout.Bounds(text))),
                $"'{text.Text}' {Layout.Bounds(text)} lies on a weapon frame on {canvas}"));
        }
    }

    [Fact]
    public void No_rounds_show_while_the_melee_weapon_is_in_use_or_chosen()
    {
        Assert.Contains(Arrange(Calm()).Texts, text => text.Text == "6"); // the case below would prove nothing otherwise

        var inUse = Arrange(Calm() with { IsMeleeInUse = true });
        var meleeChosen = Arrange(Calm() with
        {
            Weapons = [new(WeaponKind.SilverBlade, null, false, true), new(WeaponKind.Pistol, 6, false, false, 0f, 7), new(null, null, false, false), new(null, null, false, false)],
        });

        foreach (var picture in new[] { inUse, meleeChosen })
        {
            Assert.DoesNotContain(picture.Texts, text => text.Text == "6" || text.Text.StartsWith(HudLayout.MagazineMark, StringComparison.Ordinal));
            Assert.Empty(LargeOverWeapons(picture));
        }
    }

    [Fact]
    public void With_the_large_rounds_the_hud_still_covers_less_than_a_tenth_of_the_picture()
    {
        // Issue #388: the number adds to what the HUD covers - at 854 x 480 all of it stays under 10 %.
        var canvas = HudCanvas.For(854);
        var picture = Arrange(Calm(), canvas: canvas);
        Assert.Single(LargeOverWeapons(picture)); // the number is in the count

        var covered = new bool[canvas.Width, canvas.Height];
        foreach (var rect in picture.Parts.Select(Layout.Bounds).Concat(picture.Texts.Select(Layout.Bounds)))
        {
            for (var x = Math.Max(0, rect.X); x < Math.Min(canvas.Width, rect.Right); x++)
            {
                for (var y = Math.Max(0, rect.Y); y < Math.Min(canvas.Height, rect.Bottom); y++)
                {
                    covered[x, y] = true;
                }
            }
        }

        var share = (double)covered.Cast<bool>().Count(pixel => pixel) / (canvas.Width * canvas.Height);
        Assert.True(share < 0.10, $"The HUD covers {share:P1} of the picture.");
    }

    [Fact]
    public void An_empty_magazine_shows_a_large_zero_in_the_main_colour()
    {
        var picture = Arrange(Calm() with
        {
            Weapons = [new(WeaponKind.SilverBlade, null, false, false), new(WeaponKind.Pistol, 0, false, true, 0f, 7), new(null, null, false, false), new(null, null, false, false)],
        });

        var zero = Assert.Single(LargeOverWeapons(picture));
        Assert.Equal("0", zero.Text);
        Assert.Equal((PixelFont.NumberScale, HudTextColor.Main), (zero.Scale, zero.Color));
    }

    [Fact]
    public void A_dead_player_has_no_crosshair_no_weapons_and_no_consecrated_time()
    {
        var picture = Arrange(Busy() with { IsDead = true });

        Assert.DoesNotContain(picture.Parts, part => part.Name == "crosshair" || part.Name.StartsWith("frame_weapon", StringComparison.Ordinal));
        Assert.DoesNotContain(picture.Texts, text => text.Text.StartsWith("Consecrated", StringComparison.Ordinal));
        Single(picture, "frame_stamina");
        Single(picture, "frame_life");
    }

    [Theory]
    [InlineData(854, 480)]
    [InlineData(768, 576)]
    public void The_crosshair_sits_in_the_middle_of_the_canvas(int width, int height)
    {
        var picture = Arrange(Calm(), canvas: new HudCanvas(width, height));
        var crosshair = Single(picture, "crosshair");

        Assert.Equal(width / 2, crosshair.X + (Parts["crosshair"].Width / 2));
        Assert.Equal(height / 2, crosshair.Y + (Parts["crosshair"].Height / 2));
    }

    [Fact]
    public void The_consecrated_time_counts_whole_seconds_up()
    {
        var picture = Arrange(Calm() with { ConsecratedSecondsLeft = 4.2f });

        Assert.Single(picture.Texts, text => text.Text == "Consecrated 5s");
        Assert.DoesNotContain(Arrange(Calm()).Texts, text => text.Text.StartsWith("Consecrated", StringComparison.Ordinal));
    }

    [Fact]
    public void No_item_is_hidden_the_inventory_counts_each_and_turns_to_every_kind()
    {
        // Issues #993, #1463: the items are listed in the inventory only. Twenty flasks more than one of every kind.
        var items = Enumerable.Repeat(ItemKind.IronFlask, 20).Concat(Enum.GetValues<ItemKind>()).ToList();

        var rows = InventoryItems.Rows(items);

        Assert.Equal(Enum.GetValues<ItemKind>().Order(), rows.Select(row => row.Kind).Order());
        Assert.Equal(items.Count, rows.Sum(row => row.Count));
        Assert.Single(rows, row => row.Label.EndsWith(" x21", StringComparison.Ordinal));
        var seen = Enumerable.Range(0, rows.Count)
            .SelectMany(top => Enumerable.Range(0, MenuLayout.ItemColumns * MenuLayout.ItemRowsShown)
                .Select(niche => MenuLayout.ItemIn(niche, rows.Count, top)))
            .OfType<int>().Distinct().Order();
        Assert.Equal(Enumerable.Range(0, rows.Count), seen);
    }

    [Fact]
    public void Items_that_fit_show_one_frame_each_and_none_without_items()
    {
        // The row the game no longer draws (issue #1463); it waits for a decision (#993).
        Assert.DoesNotContain(Layout.ItemRow([], Design).Parts, part => part.Name.StartsWith("frame_item", StringComparison.Ordinal));

        var picture = Layout.ItemRow([ItemKind.IronFlask, ItemKind.HuntersEye, ItemKind.Leech], Design);
        Assert.Equal(["frame_item_0", "frame_item_1", "frame_item_0"],
            picture.Parts.Where(part => part.Name.StartsWith("frame_item", StringComparison.Ordinal)).Select(part => part.Name));
        var frames = picture.Parts.Where(part => part.Name.StartsWith("frame_item", StringComparison.Ordinal)).ToList();
        var flask = Layout.Bounds(Single(picture, "icon_flask"));
        var eye = Layout.Bounds(Single(picture, "icon_eye"));
        AssertCentredIn(Layout.Bounds(frames[0]), flask);
        AssertCentredIn(Layout.Bounds(frames[1]), eye);
        Assert.InRange((2 * flask.Y) + flask.Height - ((2 * eye.Y) + eye.Height), -1, 1); // one line through both
        // Since issue #381 the leech has its picture too; before, its initial "L" stood in.
        AssertCentredIn(Layout.Bounds(frames[2]), Layout.Bounds(Single(picture, "icon_leech")));
        Assert.DoesNotContain(picture.Texts, text => text.Text == "L");
    }

    // Whether the point (given doubled, to keep half pixels) lies in the rectangle.
    private static bool Contains(HudRect rect, int doubledX, int doubledY) =>
        2 * rect.X <= doubledX && doubledX < 2 * rect.Right && 2 * rect.Y <= doubledY && doubledY < 2 * rect.Bottom;

    // The contents of a frame as the eye groups them: things side by side at most a sign gap apart (a sign and its
    // number, interlocking bar segments) make one block.
    private static List<HudRect> Blocks(IEnumerable<HudRect> contents)
    {
        var blocks = contents.ToList();
        for (var merged = true; merged;)
        {
            merged = false;
            for (var i = 0; i < blocks.Count && !merged; i++)
            {
                for (var j = i + 1; j < blocks.Count && !merged; j++)
                {
                    var (a, b) = (blocks[i], blocks[j]);
                    var sideBySide = a.Y < b.Bottom && b.Y < a.Bottom;
                    var gap = Math.Max(a.X, b.X) - Math.Min(a.Right, b.Right);
                    if (sideBySide && gap <= HudLayout.SignGap)
                    {
                        blocks[i] = Union([a, b])!.Value;
                        blocks.RemoveAt(j);
                        merged = true;
                    }
                }
            }
        }

        return blocks;
    }

    // The blocks share the ground with equal gaps (within a pixel) to its edges and to each other along one line,
    // and stand in its middle across that line; one block alone stands in the middle both ways.
    private static void AssertSpreadEvenly(HudRect ground, List<HudRect> blocks, string what)
    {
        var vertical = blocks.Count > 1 && blocks.Any(a => blocks.Any(b => a != b && a.X < b.Right && b.X < a.Right));
        var (start, length) = vertical ? (ground.Y, ground.Height) : (ground.X, ground.Width);
        var line = blocks.Select(block => vertical ? (Start: block.Y, End: block.Bottom) : (Start: block.X, End: block.Right))
            .OrderBy(span => span.Start).ToList();

        var gaps = new List<int> { line[0].Start - start };
        gaps.AddRange(line.Zip(line.Skip(1), (before, after) => after.Start - before.End));
        gaps.Add(start + length - line[^1].End);
        Assert.True(gaps.Max() - gaps.Min() <= 1, $"{what}: gaps {string.Join(", ", gaps)} along the {(vertical ? "height" : "width")}");

        foreach (var block in blocks)
        {
            var across = vertical
                ? (2 * block.X) + block.Width - ((2 * ground.X) + ground.Width)
                : (2 * block.Y) + block.Height - ((2 * ground.Y) + ground.Height);
            Assert.True(Math.Abs(across) <= 1, $"{what}: {block} is {across / 2.0} off the middle of {ground}");
        }
    }

    // The boss's lance (issue #1711), from the tip of its frame to the tip of its pointed end.
    private static HudRect Lance(HudPicture picture)
    {
        var frame = Layout.BodyOf(Single(picture, "frame_boss"));
        return new HudRect(frame.X, frame.Y, Layout.Bounds(Single(picture, "boss_end")).Right - frame.X, frame.Height);
    }

    // Issue #1711: the lance takes the canvas less the room of its neighbours on either side, within its least and most.
    private static int RoomForTheLance(HudCanvas canvas) =>
        Math.Clamp(canvas.Width - (2 * HudLayout.BossClear), HudLayout.BossNarrowest, HudLayout.BossWidest);

    // The line under everything of the boss: his lance with its frame, and his name below it.
    private static int LowestOfTheBoss(HudPicture picture) => Math.Max(
        Layout.Bounds(Single(picture, "frame_boss")).Bottom,
        Layout.Bounds(Assert.Single(picture.Texts, text => text.Text == Gorm.Name)).Bottom);

    // The glass fills the lance from tip to tip, the shaft running into the pointed cap without a gap, and the name stands
    // under the middle of the lance.
    private static void AssertLanceHoldsItsGlass(HudPicture picture, HudCanvas canvas)
    {
        var lance = Lance(picture);
        var shaft = Layout.Bounds(Single(picture, "boss_bar_empty"));
        var cap = Layout.Bounds(Single(picture, "boss_cap_empty"));
        Assert.Equal((lance.X, cap.X, lance.Right), (shaft.X, shaft.Right, cap.Right));

        var name = Layout.Bounds(Assert.Single(picture.Texts, text => text.Text == Gorm.Name));
        var across = name.X + name.Right - (lance.X + lance.Right);
        Assert.True(Math.Abs(across) <= 1, $"frame_boss on {canvas}: the name is {across / 2.0} off the middle of the lance {lance}");
        Assert.Equal(lance.Bottom + HudLayout.BossNameUnder, name.Y);
    }

    private static void AssertCentredIn(HudRect frame, HudRect icon)
    {
        Assert.True(frame.X <= icon.X && icon.Right <= frame.Right && frame.Y <= icon.Y && icon.Bottom <= frame.Bottom,
            $"The icon {icon} lies outside its frame {frame}.");
        Assert.InRange((2 * icon.X) + icon.Width - ((2 * frame.X) + frame.Width), -1, 1);
    }

    [Fact]
    public void Every_text_the_hud_can_show_is_in_the_font()
    {
        var picture = Arrange(Busy() with { Items = Enum.GetValues<ItemKind>().ToList() }, LongestToast());

        Assert.All(picture.Texts, text => Assert.Empty(Font.Missing(text.Text)));
        Assert.All(Enum.GetValues<WeaponKind>(), kind => Assert.Empty(Font.Missing(Weapons.Info(kind).Name)));
    }

    [Fact]
    public void A_weapon_not_reloading_has_no_veil()
    {
        Assert.Empty(Arrange(Calm()).ReloadVeils);
    }

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void The_reload_veil_lies_inside_the_frame_of_the_weapon_being_reloaded(int pictureWidth)
    {
        var readout = Calm() with
        {
            Weapons =
            [
                new(WeaponKind.SilverBlade, null, false, false),
                new(WeaponKind.Pistol, 0, true, true, 0f),
                new(null, null, false, false),
                new(null, null, false, false),
            ],
        };

        var picture = Arrange(readout, canvas: HudCanvas.For(pictureWidth));

        // Issues #389, #1712: at the start the veil is exactly the dark ground of the niche - not on the frame, not beyond.
        var veil = Assert.Single(picture.ReloadVeils);
        Assert.Equal(Single(picture, "frame_weapon_1_active"), veil.Niche);
        Assert.Equal(0f, veil.Progress);
        var window = new HudWindow(pictureWidth, CameraFrame.PictureHeight);
        Assert.All(NicheAtlases, atlas => Assert.All(new[] { -0.002f, 0.002f }, lean =>
        {
            var place = window.Place(atlas, veil.Niche);
            var shown = ShownGround(atlas, veil.Niche.Name, place, lean);
            var covered = Painted(HudLayout.ReloadVeil(atlas.Niches[veil.Niche.Name], veil.Progress, place), shown.Keys);
            Assert.NotEmpty(shown);
            Assert.True(shown.Keys.ToHashSet().SetEquals(covered.Keys), $"x{atlas.Scale}: {covered.Count} pixels veiled, the ground shows {shown.Count}");
        }));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.1f)]
    [InlineData(0.5f)]
    [InlineData(0.9f)]
    [InlineData(0.96f)]   // the last column of the narrower ground: the rail runs into the right end
    public void The_reload_veil_stays_inside_the_frame_ground_at_every_share(float progress)
    {
        Assert.All(NicheAtlases, atlas =>
        {
            // All four places, lit and not.
            Assert.Equal(8, atlas.Niches.Count);
            Assert.All(atlas.Niches, niche => Assert.All(HudWindows(), size =>
            {
                var (windowWidth, windowHeight) = ((int, int))(size[0], size[1]);
                var place = new HudWindow(windowWidth, windowHeight).Place(
                    atlas, new HudPlacedPart(niche.Key, 700, 440, Parts[niche.Key].Width));
                var layers = HudLayout.ReloadVeil(niche.Value, progress, place);
                Assert.NotEmpty(layers);

                // Veil, rail and its shadow: no layer leaves the columns of the window that show the niche's ground, and
                // every pixel they paint takes a pixel of the parts picture that has the ground's colour.
                var shown = ShownGround(atlas, niche.Key, place, -0.002f).Keys
                    .Union(ShownGround(atlas, niche.Key, place, 0.002f).Keys).ToList();
                Assert.All(layers, layer => Assert.True(
                    layer.From >= shown.Min(pixel => pixel.X) && layer.To <= shown.Max(pixel => pixel.X) + 1,
                    $"x{atlas.Scale} {windowWidth}x{windowHeight}: {layer} leaves the columns {shown.Min(pixel => pixel.X)}..{shown.Max(pixel => pixel.X)}"));
                Assert.All(new[] { -0.002f, 0.002f }, lean =>
                {
                    var ground = ShownGround(atlas, niche.Key, place, lean);
                    var painted = Painted(layers, ground.Keys);
                    Assert.NotEmpty(Topmost(painted, HudVeilLayer.RailLight));
                    Assert.Subset(ground.Keys.ToHashSet(), painted.Keys.ToHashSet());
                });
            }));

            // The game draws every layer through this ground: each of its pixels has the colour of the niche's ground
            // under it, none of it is missing, so no layer can reach the frame.
            Assert.All(atlas.Niches, niche =>
            {
                var part = atlas.Parts[niche.Key];
                var through = Pixels(niche.Value.InPicture(part)).Select(pixel => (pixel.X - part.X, pixel.Y - part.Y)).ToHashSet();
                Assert.Subset(atlas.GroundColoured(niche.Key), through);
                Assert.Superset(atlas.GroundColoured(niche.Key), through);
            });
        });
    }

    [Theory]
    [MemberData(nameof(HudWindows))]
    public void The_reload_veil_front_travels_from_left_to_right_as_the_reload_comes_on(int windowWidth, int windowHeight)
    {
        var window = new HudWindow(windowWidth, windowHeight);
        Assert.All(NicheAtlases, atlas => Assert.All(new[] { "frame_weapon_1", "frame_weapon_1_active" }, name =>
        {
            var niche = atlas.Niches[name];
            var ground = atlas.GroundColoured(name);
            var (left, width) = (ground.Min(pixel => pixel.X), ground.Max(pixel => pixel.X) + 1 - ground.Min(pixel => pixel.X));
            var place = window.Place(atlas, new HudPlacedPart(name, 700, 440, Parts[name].Width));

            // One window pixel at least, whole window pixels always, the same wherever the front stands.
            var step = Math.Max(1, (int)MathF.Round(place.Texel, MidpointRounding.AwayFromZero));
            Assert.All(new[] { -0.002f, 0.002f }, lean =>
            {
                var shown = ShownGround(atlas, name, place, lean);
                var end = shown.Keys.Max(pixel => pixel.X) + 1;
                var rails = new List<int>();
                for (var column = 0; column < width; column++)
                {
                    var layers = HudLayout.ReloadVeil(niche, column / (float)width, place);
                    var painted = Painted(layers, shown.Keys);
                    var light = Topmost(painted, HudVeilLayer.RailLight);
                    var says = $"x{atlas.Scale} {name} {windowWidth}x{windowHeight}, front {column} of {width}";

                    // The bright silver is never lost, never narrower or wider, and fills its columns of the ground.
                    Assert.True(light.Count > 0, says + ": no bright rail");
                    var rail = light.Min(pixel => pixel.X);
                    Assert.Equal(step, light.Select(pixel => pixel.X).Distinct().Count());
                    Assert.True(light.SetEquals(shown.Keys.Where(pixel => pixel.X >= rail && pixel.X < rail + step)), says);
                    rails.Add(rail);

                    // It stands at the front: the first window pixel past it, unless the ground ends there.
                    var edge = place.Area.X + ((left + column) * place.Texel);
                    var past = rail + 0.5f - edge;
                    Assert.True(past <= 1.02f && (past > 0f || rail + step == end), says + $": rail {rail}, front {edge}");

                    // All of the ground from the rail to the right end is covered, nothing left of it but the shadow.
                    var covered = painted.Where(pixel => pixel.Value != HudVeilLayer.RailShadow).Select(pixel => pixel.Key).ToHashSet();
                    Assert.True(covered.SetEquals(shown.Keys.Where(pixel => column == 0 || pixel.X >= rail)), says + ": veil");

                    var mid = Topmost(painted, HudVeilLayer.RailMid);
                    Assert.True(mid.SetEquals(shown.Keys.Where(pixel => pixel.X >= rail + step && pixel.X < rail + (2 * step))), says + ": mid");

                    var shadow = Topmost(painted, HudVeilLayer.RailShadow);
                    Assert.True(
                        shadow.SetEquals(shown.Keys.Where(pixel => column > 0 && pixel.X >= rail - step && pixel.X < rail)),
                        says + ": shadow");
                    // A shadow column exists exactly when the front has moved and there is ground left of the rail.
                    Assert.Equal(
                        column > 0 && shown.Keys.Any(pixel => pixel.X < rail),
                        layers.Any(layer => layer.Layer == HudVeilLayer.RailShadow && layer.To == rail));
                }

                Assert.Equal(shown.Keys.Min(pixel => pixel.X), rails[0]);
                Assert.Equal(rails.Order(), rails);
                Assert.InRange(rails[^1], end - (int)MathF.Ceiling(place.Texel) - step, end - step);
            });
            Assert.Empty(HudLayout.ReloadVeil(niche, 1f, place));
        }));
    }

    [Fact]
    public void Before_the_front_moves_the_veil_reaches_the_very_first_column_of_the_ground()
    {
        // Where the middle of a window column lies exactly on the left edge of the ground, the graphics card may show
        // either side. Twelve places next to each other put the ground on every such spot.
        Assert.All(NicheAtlases, atlas => Assert.All(HudWindows(), size =>
        {
            var (windowWidth, windowHeight) = ((int, int))(size[0], size[1]);
            var window = new HudWindow(windowWidth, windowHeight);
            Assert.All(Enumerable.Range(700, 12), x =>
            {
                var place = window.Place(atlas, new HudPlacedPart("frame_weapon_1", x, 440, Parts["frame_weapon_1"].Width));
                var layers = HudLayout.ReloadVeil(atlas.Niches["frame_weapon_1"], 0f, place);
                Assert.All(new[] { -0.002f, 0.002f }, lean =>
                {
                    var shown = ShownGround(atlas, "frame_weapon_1", place, lean);
                    Assert.True(
                        Painted(layers, shown.Keys).Keys.ToHashSet().SetEquals(shown.Keys),
                        $"x{atlas.Scale} {windowWidth}x{windowHeight} at {x}: a column of the ground stays uncovered");
                });
            });
        }));
    }

    [Fact]
    public void The_reload_veil_width_is_rounded_not_cut_off()
    {
        // The ground of the plain atlas is 32 wide; 32 * 0.3 = 9.6: rounded 10, cut off 9. The example must tell them apart.
        var atlas = NicheAtlases[0];
        var ground = atlas.GroundColoured("frame_weapon_1");
        var (left, width) = (ground.Min(pixel => pixel.X), ground.Max(pixel => pixel.X) + 1 - ground.Min(pixel => pixel.X));
        var exact = width * 0.3f;
        Assert.NotEqual((int)exact, (int)MathF.Round(exact));

        // At 1708x960 one pixel of the plain atlas is two window pixels, on the grid.
        var place = new HudWindow(1708, 960).Place(atlas, new HudPlacedPart("frame_weapon_1", 700, 440, Parts["frame_weapon_1"].Width));
        var veil = Assert.Single(HudLayout.ReloadVeil(atlas.Niches["frame_weapon_1"], 0.3f, place), layer => layer.Layer == HudVeilLayer.Veil);

        Assert.Equal(2f, place.Texel);
        Assert.Equal((int)place.Area.X + (2 * (left + (int)MathF.Round(exact))), veil.From);
    }

    [Fact]
    public void At_1708x960_the_veil_lies_on_the_columns_of_the_parts_picture()
    {
        // There one pixel of the game's picture is one window pixel: what the human approved stays as it was.
        var atlas = NicheAtlases[1];
        var niche = atlas.Niches["frame_weapon_1_active"];
        var place = new HudWindow(1708, 960).Place(atlas, new HudPlacedPart("frame_weapon_1_active", 700, 440, Parts["frame_weapon_1_active"].Width));
        Assert.Equal(1f, place.Texel);
        var at = (int)place.Area.X;
        var width = niche.Right - niche.Left;
        for (var column = 0; column < width; column++)
        {
            var front = at + niche.Left + column;
            var expected = new List<HudVeilColumns> { new(HudVeilLayer.Veil, front, at + niche.Right) };
            if (column > 0)
            {
                expected.Add(new HudVeilColumns(HudVeilLayer.RailShadow, front - 1, front));
            }

            expected.Add(new HudVeilColumns(HudVeilLayer.RailLight, front, front + 1));
            if (front + 1 < at + niche.Right)
            {
                expected.Add(new HudVeilColumns(HudVeilLayer.RailMid, front + 1, front + 2));
            }

            // The order is the order of painting: the veil below, the rail over it.
            Assert.Equal(expected, HudLayout.ReloadVeil(niche, column / (float)width, place));
        }
    }

    [Fact]
    public void Several_niches_are_veiled_at_once_each_within_its_own_at_854x480()
    {
        var readout = Calm() with
        {
            Weapons =
            [
                new(WeaponKind.SilverBlade, null, false, false),
                new(WeaponKind.Pistol, 0, true, true, 0f),
                new(WeaponKind.Rifle, 0, true, false, 0.5f),
                new(WeaponKind.StakeCrossbow, 0, true, false, 0.9f),
            ],
        };
        var canvas = HudCanvas.For(PictureWidth.For(854, 480, CameraFrame.PictureHeight));

        var picture = Arrange(readout, canvas: canvas);

        Assert.Equal(["frame_weapon_1_active", "frame_weapon_2", "frame_weapon_3"], picture.ReloadVeils.Select(veil => veil.Niche.Name));
        Assert.Equal([0f, 0.5f, 0.9f], picture.ReloadVeils.Select(veil => veil.Progress));
        var window = new HudWindow(854, 480);
        Assert.All(NicheAtlases, atlas =>
        {
            var areas = picture.ReloadVeils.Select(veil =>
            {
                var place = window.Place(atlas, veil.Niche);

                // As the game draws it: here the canvas is the window, halved picture pixels on the double atlas.
                Assert.Equal(new ScreenRect(veil.Niche.X, veil.Niche.Y, Parts[veil.Niche.Name].Width, Parts[veil.Niche.Name].Height), place.Area);
                Assert.Equal(1f / atlas.Scale, place.Texel);

                var shown = ShownGround(atlas, veil.Niche.Name, place, -0.002f);
                var painted = Painted(HudLayout.ReloadVeil(atlas.Niches[veil.Niche.Name], veil.Progress, place), shown.Keys);
                Assert.NotEmpty(Topmost(painted, HudVeilLayer.RailLight));
                Assert.All(painted.Keys, pixel => Assert.True(
                    pixel.X >= place.Area.X && pixel.X < place.Area.X + place.Area.Width && pixel.Y >= place.Area.Y
                        && pixel.Y < place.Area.Y + place.Area.Height && pixel.X < canvas.Width && pixel.Y < canvas.Height,
                    $"x{atlas.Scale}: {pixel} leaves {veil.Niche.Name} at {place.Area}"));
                return painted.Keys.ToHashSet();
            }).ToList();

            // No veil reaches into a neighbour's.
            for (var first = 0; first < areas.Count; first++)
            {
                for (var second = first + 1; second < areas.Count; second++)
                {
                    Assert.False(areas[first].Overlaps(areas[second]), $"x{atlas.Scale}: veils {first} and {second} overlap");
                }
            }
        });

        // In a larger window the niche lands where the camera puts it: offset by the letterbox, grown by the zoom.
        var large = new HudWindow(1280, 720);
        var niche = picture.ReloadVeils[0].Niche;
        var zoom = large.Screen.Width / large.Canvas.Width;
        Assert.Equal(
            new ScreenRect(
                large.Screen.X + (niche.X * zoom), large.Screen.Y + (niche.Y * zoom),
                Parts[niche.Name].Width * zoom, Parts[niche.Name].Height * zoom),
            large.Place(NicheAtlases[1], niche).Area);
        Assert.Equal(zoom / 2f, large.Place(NicheAtlases[1], niche).Texel);

        // Bars beside and above the picture move it, and the veil with it.
        var boxed = new HudAtlas(Parts, NicheAtlases[1].Parts, 2)
            .InWindow(niche, new ScreenRect(40f, 12f, large.Screen.Width, large.Screen.Height), large.Canvas.Width);
        Assert.Equal((40f + (niche.X * zoom), 12f + (niche.Y * zoom)), (boxed.Area.X, boxed.Area.Y));
    }

    [Fact]
    public void The_reload_veil_follows_the_reload_of_the_game_and_is_gone_at_its_end()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n."), 1);
        world.Player.Equip(0, WeaponKind.Pistol);
        Assert.True(world.Player.Ranged.Magazine.TryTake());
        var atlas = NicheAtlases[1];
        var niche = atlas.Niches["frame_weapon_1_active"];
        var longest = SimulationClock.SecondsToTicks(world.Balance.Pistol.ReloadTime) + 2;

        // In the window the game starts with.
        var window = new HudWindow(1280, 720);

        world.Tick(PlayerInput.None with { Reload = true });
        var rails = new List<int>();
        var veiledTicks = 0;
        var shownColumns = (First: 0, End: 0);
        var texel = 0f;
        for (var tick = 0; tick <= longest; tick++)
        {
            var veils = Arrange(HudReadout.Of(world, world.Player), canvas: window.Canvas).ReloadVeils;
            if (veils.Count == 0)
            {
                break;
            }

            var veil = Assert.Single(veils);
            var place = window.Place(atlas, veil.Niche);
            var layers = HudLayout.ReloadVeil(niche, veil.Progress, place);
            if (layers.Count > 0)
            {
                var shown = ShownGround(atlas, "frame_weapon_1_active", place, -0.002f);
                var light = Topmost(Painted(layers, shown.Keys), HudVeilLayer.RailLight);

                // Every tick of the reload shows the bright silver.
                Assert.NotEmpty(light);
                rails.Add(light.Min(pixel => pixel.X));
                (shownColumns, texel) = ((shown.Keys.Min(pixel => pixel.X), shown.Keys.Max(pixel => pixel.X) + 1), place.Texel);
                veiledTicks++;
            }

            world.Tick(PlayerInput.None);
        }

        // Tick by tick the front never goes back, it crosses the whole niche, and with the reload done nothing is left.
        Assert.InRange(veiledTicks, SimulationClock.SecondsToTicks(world.Balance.Pistol.ReloadTime) - 2, longest);
        Assert.Equal(rails.Order(), rails);
        Assert.InRange(rails[0], shownColumns.First, shownColumns.First + (int)MathF.Ceiling(2f * texel));
        Assert.InRange(rails[^1], shownColumns.End - (int)MathF.Ceiling(2f * texel) - 1, shownColumns.End - 1);
        Assert.False(world.Player.Ranged.Magazine.IsReloading);
        Assert.Empty(Arrange(HudReadout.Of(world, world.Player)).ReloadVeils);
    }

    public static TheoryData<int, int> HudWindows() => new()
    {
        { 640, 480 }, { 854, 480 }, { 1280, 720 }, { 1366, 768 }, { 1600, 900 }, { 1708, 960 }, { 1920, 1080 },
    };

    // A window as the game draws the HUD into it (HudView.Draw).
    private sealed record HudWindow(int Width, int Height)
    {
        private int Picture => PictureWidth.For(Width, Height, CameraFrame.PictureHeight);

        public HudCanvas Canvas => HudCanvas.For(Picture);

        public ScreenRect Screen => Letterbox.Fit(Picture, CameraFrame.PictureHeight, Width, Height);

        public HudWindowPart Place(NicheAtlas atlas, HudPlacedPart niche) =>
            new HudAtlas(Parts, atlas.Parts, atlas.Scale).InWindow(niche, Screen, Canvas.Width);
    }

    // The window pixels that show the ground of a niche, each with the column of the parts picture it takes: the graphics
    // card takes the pixel of the picture under the middle of the window pixel. With the middle right on an edge it may
    // take either side; `lean` says which. The game draws the veil's layers over the very same quad, through this ground.
    private static Dictionary<(int X, int Y), int> ShownGround(NicheAtlas atlas, string name, HudWindowPart place, float lean)
    {
        var ground = atlas.GroundColoured(name);
        var shown = new Dictionary<(int X, int Y), int>();
        for (var y = (int)MathF.Floor(place.Area.Y); y <= (int)MathF.Ceiling(place.Area.Y + place.Area.Height); y++)
        {
            for (var x = (int)MathF.Floor(place.Area.X); x <= (int)MathF.Ceiling(place.Area.X + place.Area.Width); x++)
            {
                var column = (int)MathF.Floor(((x + 0.5f - place.Area.X) / place.Texel) + lean);
                var row = (int)MathF.Floor(((y + 0.5f - place.Area.Y) / place.Texel) + lean);
                if (ground.Contains((column, row)))
                {
                    shown.Add((x, y), column);
                }
            }
        }

        return shown;
    }

    // Paints the layers over the shown ground in the order given, as the game does: what lies on top of each pixel.
    private static Dictionary<(int X, int Y), HudVeilLayer> Painted(IReadOnlyList<HudVeilColumns> layers, IEnumerable<(int X, int Y)> shown)
    {
        var painted = new Dictionary<(int X, int Y), HudVeilLayer>();
        var pixels = shown.ToList();
        foreach (var layer in layers)
        {
            foreach (var pixel in pixels.Where(pixel => pixel.X >= layer.From && pixel.X < layer.To))
            {
                painted[pixel] = layer.Layer;
            }
        }

        return painted;
    }

    private static HashSet<(int X, int Y)> Topmost(Dictionary<(int X, int Y), HudVeilLayer> painted, HudVeilLayer layer) =>
        painted.Where(pixel => pixel.Value == layer).Select(pixel => pixel.Key).ToHashSet();

    // A picture of the parts the game draws from, with the niches read from it.
    private sealed record NicheAtlas(HudParts Parts, int Scale, int ImageWidth, byte[] Rgba)
    {
        public IReadOnlyDictionary<string, HudNiche> Niches { get; } = HudNiche.ReadAll(Rgba, ImageWidth, Parts);

        public static NicheAtlas Load(string table, int scale)
        {
            var parts = HudParts.Parse(File.ReadAllText(RepositoryFiles.Find($"assets/hud/{table}.json")));
            var (width, _, rgba) = TestPng.Read(RepositoryFiles.Find("assets/hud/" + parts.Image));
            return new NicheAtlas(parts, scale, width, rgba);
        }

        // Counted straight from the picture, without the game's reading of it: the pixels of the part that have the colour
        // in the middle of its body.
        public HashSet<(int X, int Y)> GroundColoured(string name)
        {
            var part = Parts[name];
            int ColourAt(int x, int y) => BitConverter.ToInt32(Rgba, 4 * (((part.Y + y) * ImageWidth) + part.X + x));
            var middle = ColourAt(part.Body.X + (part.Body.Width / 2), part.Body.Y + (part.Body.Height / 2));
            return (from y in Enumerable.Range(0, part.Height)
                    from x in Enumerable.Range(0, part.Width)
                    where ColourAt(x, y) == middle
                    select (x, y)).ToHashSet();
        }
    }

    private static readonly NicheAtlas[] NicheAtlases = [NicheAtlas.Load("hud_parts", 1), NicheAtlas.Load("hud_parts_x2", 2)];

    private static HashSet<(int X, int Y)> Pixels(IEnumerable<HudRect> areas) =>
        areas.SelectMany(area => from y in Enumerable.Range(area.Y, area.Height)
                                 from x in Enumerable.Range(area.X, area.Width)
                                 select (x, y)).ToHashSet();

    [Fact]
    public void The_reload_veil_takes_its_look_from_the_table()
    {
        using var json = System.Text.Json.JsonDocument.Parse(
            File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json")));
        var veil = json.RootElement.GetProperty("game").GetProperty("reloadVeil");

        Assert.Equal(veil.GetProperty("alpha").GetSingle(), Parts.ReloadVeilAlpha);
        Assert.Equal(veil.GetProperty("edgeAlpha").GetSingle(), Parts.ReloadVeilEdgeAlpha);
        Assert.Equal(veil.GetProperty("color")[0].GetInt32(), Parts.ReloadVeil.R);
        Assert.Equal(veil.GetProperty("edgeColor")[0].GetInt32(), Parts.ReloadVeilEdge.R);
        Assert.InRange(Parts.ReloadVeilAlpha, 0.01f, 1f);
        Assert.InRange(Parts.ReloadVeilEdgeAlpha, 0.01f, 1f);
        Assert.NotEqual(Parts.ReloadVeil, Parts.ReloadVeilEdge);
    }

    private static HudRect? Union(IEnumerable<HudRect> rects)
    {
        HudRect? union = null;
        foreach (var rect in rects)
        {
            union = union is not { } u
                ? rect
                : new HudRect(Math.Min(u.X, rect.X), Math.Min(u.Y, rect.Y),
                    Math.Max(u.Right, rect.Right) - Math.Min(u.X, rect.X), Math.Max(u.Bottom, rect.Bottom) - Math.Min(u.Y, rect.Y));
        }

        return union;
    }

    /// <summary>The large texts standing over the weapon row (issue #388): the rounds number, or none.</summary>
    private static List<HudPlacedText> LargeOverWeapons(HudPicture picture)
    {
        var frames = picture.Parts.Where(part => part.Name.StartsWith("frame_weapon", StringComparison.Ordinal)).Select(Layout.Bounds).ToList();
        var (left, right, top) = (frames.Min(frame => frame.X), frames.Max(frame => frame.Right), frames.Min(frame => frame.Y));
        return picture.Texts.Where(text => text.Scale == PixelFont.NumberScale && Layout.Bounds(text) is var rect
            && rect.X >= left && rect.Right <= right && rect.Bottom <= top && rect.Y > top / 2).ToList();
    }
}
