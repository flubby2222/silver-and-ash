// Auszug aus tests/SilverAndAsh.Core.Tests/Presentation/HudLayoutTests.cs, Stand e1ae2c9f3 (archiviert mit #1651). Wird nicht kompiliert.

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
