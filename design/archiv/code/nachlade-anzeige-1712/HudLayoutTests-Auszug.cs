// Auszug aus tests/SilverAndAsh.Core.Tests/Presentation/HudLayoutTests.cs, Stand 9a773b97 (vor #1712): die Schleier-Tests vor der Nischenform. Wird nicht kompiliert.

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

        // Issue #389: at the start the veil is exactly the dark ground inside the silver rim - not on the rim, not beyond.
        var veil = Assert.Single(picture.ReloadVeils);
        var ground = Layout.BodyOf(picture.Parts.Single(part => part.Name == "frame_weapon_1_active")).Inset(HudLayout.Rim);
        Assert.Equal(ground, veil);
    }

    [Theory]
    [InlineData(0.1f)]
    [InlineData(0.5f)]
    [InlineData(0.9f)]
    public void The_reload_veil_stays_inside_the_frame_ground_at_every_share(float progress)
    {
        var ground = new HudRect(731, 447, 32, 24);

        var veil = HudLayout.ReloadVeil(ground, progress)!.Value;

        Assert.True(veil.X >= ground.X && veil.Right <= ground.Right, $"veil {veil.X}..{veil.Right}, ground {ground.X}..{ground.Right}");
        Assert.Equal(ground.Y, veil.Y);
        Assert.Equal(ground.Height, veil.Height);
    }

    [Fact]
    public void The_reload_veil_front_travels_from_left_to_right_as_the_reload_comes_on()
    {
        var ground = new HudRect(731, 447, 32, 24);
        var start = HudLayout.ReloadVeil(ground, 0f)!.Value;
        var half = HudLayout.ReloadVeil(ground, 0.5f)!.Value;
        var nearlyDone = HudLayout.ReloadVeil(ground, 0.9f)!.Value;

        // The left edge (the light front) moves right; the right end stays at the rim.
        Assert.Equal(ground.X, start.X);
        Assert.True(start.X < half.X && half.X < nearlyDone.X, $"front at {start.X}, {half.X}, {nearlyDone.X}");
        Assert.All([start, half, nearlyDone], veil => Assert.Equal(ground.Right, veil.Right));
        Assert.Equal(ground.Width / 2, half.Width);
        Assert.Null(HudLayout.ReloadVeil(ground, 1f));
    }

    [Fact]
    public void The_reload_veil_width_is_rounded_not_cut_off()
    {
        // 32 * 0.8 = 25.6: rounded 26, cut off 25. The example must tell the two apart.
        var ground = new HudRect(731, 447, 32, 24);
        var exact = ground.Width * 0.8f;
        Assert.NotEqual((int)exact, (int)MathF.Round(exact));

        var veil = HudLayout.ReloadVeil(ground, 0.2f);

        Assert.Equal((int)MathF.Round(exact), veil!.Value.Width);
    }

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


// Aus der Probe zur Ausdauerleiste (Zeile im Test):
        Assert.DoesNotContain(picture.ReloadVeils, veil => veil.Overlaps(bar));
