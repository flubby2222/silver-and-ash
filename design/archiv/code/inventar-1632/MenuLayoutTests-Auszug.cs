// Auszug aus tests/SilverAndAsh.Core.Tests/Presentation/MenuLayoutTests.cs (archiviert mit #1632). Wird nicht kompiliert.

    [Fact]
    public void An_empty_place_shows_a_dash()
    {
        var texts = Layout.Box(new MenuRect(0, 0, MenuLayout.BoxWidth, MenuLayout.BoxHeight), "2", null, null);

        Assert.Equal("-", texts.Name.Text);
        Assert.Null(texts.Kind);
    }

    [Fact]
    public void A_kind_line_too_wide_beside_the_tile_keeps_only_its_tier()
    {
        // Issue #1305: "Ranged - Legendary" is wider than the room left of the picture; "Ranged - Vampiric" fits.
        var box = new MenuRect(0, 0, MenuLayout.BoxWidth, MenuLayout.BoxHeight);

        var wide = Layout.WeaponBox(box, "1", "Pistol", "Ranged - Legendary");
        var fitting = Layout.WeaponBox(box, "1", "Pistol", "Ranged - Vampiric");

        Assert.Equal("Legendary", wide.Kind.Text);
        Assert.Equal("Ranged - Vampiric", fitting.Kind.Text);
        Assert.True(Layout.Bounds(wide.Kind).Right <= wide.Tile.X - MenuLayout.TileGap);
    }

    [Fact]
    public void A_kind_line_too_wide_that_starts_with_its_dash_keeps_what_follows()
    {
        // Issue #1305, Stryker: a dash at the very start still counts - the line is cut to what follows it, so neither a
        // dangling " - " nor a line wider than its room is drawn.
        var box = new MenuRect(0, 0, MenuLayout.BoxWidth, MenuLayout.BoxHeight);

        var texts = Layout.WeaponBox(box, "1", "Pistol", " - Ranged Legendary");

        Assert.Equal("Ranged Legendary", texts.Kind.Text);
        Assert.True(Layout.Bounds(texts.Kind).Right <= texts.Tile.X - MenuLayout.TileGap);
    }
