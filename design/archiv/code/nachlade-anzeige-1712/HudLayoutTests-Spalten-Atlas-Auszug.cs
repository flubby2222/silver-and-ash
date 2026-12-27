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
        Assert.All(NicheAtlases, atlas =>
        {
            var ground = atlas.GroundColoured(veil.Niche.Name);
            var covered = Covered(HudLayout.ReloadVeil(atlas.Niches[veil.Niche.Name], veil.Progress), HudVeilLayer.Veil);
            Assert.True(ground.SetEquals(covered), $"x{atlas.Scale}: {covered.Count} pixels veiled, the ground has {ground.Count}");
        });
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
            Assert.All(atlas.Niches, niche =>
            {
                var runs = HudLayout.ReloadVeil(niche.Value, progress);

                // Veil, rail and its shadow: every pixel of them has the colour of the niche's ground under it.
                Assert.NotEmpty(runs);
                Assert.Subset(atlas.GroundColoured(niche.Key), Pixels(runs.Select(run => run.Area)));
            });
        });
    }

    [Fact]
    public void The_reload_veil_front_travels_from_left_to_right_as_the_reload_comes_on()
    {
        Assert.All(NicheAtlases, atlas =>
        {
            var niche = atlas.Niches["frame_weapon_1"];
            var ground = atlas.GroundColoured("frame_weapon_1");
            var (left, width) = (ground.Min(pixel => pixel.X), ground.Max(pixel => pixel.X) + 1 - ground.Min(pixel => pixel.X));
            var fronts = new List<int>();
            foreach (var progress in new[] { 0f, 0.5f, 0.9f })
            {
                var runs = HudLayout.ReloadVeil(niche, progress);
                var veiled = Covered(runs, HudVeilLayer.Veil);
                var front = veiled.Min(pixel => pixel.X);
                fronts.Add(front);

                // All of the ground from the front to the right end is veiled, nothing left of it.
                Assert.True(veiled.SetEquals(ground.Where(pixel => pixel.X >= front)));

                // The silver rail runs along the front, its shadow one column left of it.
                var light = Covered(runs, HudVeilLayer.RailLight);
                Assert.NotEmpty(light);
                Assert.All(light, pixel => Assert.Equal(front, pixel.X));
                Assert.All(Covered(runs, HudVeilLayer.RailMid), pixel => Assert.Equal(front + 1, pixel.X));
                Assert.All(Covered(runs, HudVeilLayer.RailShadow), pixel => Assert.Equal(front - 1, pixel.X));
                Assert.Equal(front > left, Covered(runs, HudVeilLayer.RailShadow).Count > 0);

                // Each step of the rail fills its column of the ground from top to bottom.
                Assert.True(light.SetEquals(ground.Where(pixel => pixel.X == front)));
                Assert.True(Covered(runs, HudVeilLayer.RailMid).SetEquals(ground.Where(pixel => pixel.X == front + 1)));
            }

            Assert.Equal(left, fronts[0]);
            Assert.True(fronts[0] < fronts[1] && fronts[1] < fronts[2], $"front at {fronts[0]}, {fronts[1]}, {fronts[2]}");
            Assert.InRange(fronts[1], left + (width / 2), left + ((width + 1) / 2));
            Assert.Empty(HudLayout.ReloadVeil(niche, 1f));
        });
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

        var veiled = Covered(HudLayout.ReloadVeil(atlas.Niches["frame_weapon_1"], 0.3f), HudVeilLayer.Veil);

        Assert.Equal(left + (int)MathF.Round(exact), veiled.Min(pixel => pixel.X));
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
        Assert.All(NicheAtlases, atlas =>
        {
            var drawn = new HudAtlas(Parts, atlas.Parts, atlas.Scale);
            var areas = picture.ReloadVeils.Select(veil =>
            {
                var target = drawn.Piece(veil.Niche).Target;
                var runs = HudLayout.ReloadVeil(atlas.Niches[veil.Niche.Name], veil.Progress)
                    .Select(run => drawn.Within(veil.Niche, run.Area)).ToList();

                // As the game draws it: picture pixels from the niche's corner, halved on the double atlas.
                Assert.Equal(
                    new MenuRect(veil.Niche.X + (10f / atlas.Scale), veil.Niche.Y + (20f / atlas.Scale), 4f / atlas.Scale, 2f / atlas.Scale),
                    drawn.Within(veil.Niche, new HudRect(10, 20, 4, 2)));
                Assert.NotEmpty(runs);
                Assert.All(runs, run => Assert.True(
                    run.X >= target.X && run.Right <= target.Right && run.Y >= target.Y && run.Bottom <= target.Bottom
                        && run.Right <= canvas.Width && run.Bottom <= canvas.Height,
                    $"x{atlas.Scale}: {run} leaves {veil.Niche.Name} at {target}"));
                return runs;
            }).ToList();

            // No veil reaches into a neighbour's.
            for (var first = 0; first < areas.Count; first++)
            {
                for (var second = first + 1; second < areas.Count; second++)
                {
                    Assert.All(areas[first], one => Assert.All(areas[second], other => Assert.False(
                        one.X < other.Right && other.X < one.Right && one.Y < other.Bottom && other.Y < one.Bottom,
                        $"x{atlas.Scale}: {one} and {other} overlap")));
                }
            }
        });
    }

    [Fact]
    public void The_reload_veil_follows_the_reload_of_the_game_and_is_gone_at_its_end()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n."), 1);
        world.Player.Equip(0, WeaponKind.Pistol);
        Assert.True(world.Player.Ranged.Magazine.TryTake());
        var niche = NicheAtlases[0].Niches["frame_weapon_1_active"];
        var longest = SimulationClock.SecondsToTicks(world.Balance.Pistol.ReloadTime) + 2;

        world.Tick(PlayerInput.None with { Reload = true });
        var fronts = new List<int>();
        for (var tick = 0; tick <= longest; tick++)
        {
            var veils = Arrange(HudReadout.Of(world, world.Player)).ReloadVeils;
            if (veils.Count == 0)
            {
                break;
            }

            var runs = HudLayout.ReloadVeil(niche, Assert.Single(veils).Progress);
            if (runs.Count > 0)
            {
                fronts.Add(Covered(runs, HudVeilLayer.Veil).Min(pixel => pixel.X));
            }

            world.Tick(PlayerInput.None);
        }

        // Tick by tick the front never goes back, it crosses the whole niche, and with the reload done nothing is left.
        Assert.Equal(fronts.Order(), fronts);
        Assert.InRange(fronts[0], niche.Left, niche.Left + 1);
        Assert.InRange(fronts[^1], niche.Right - 2, niche.Right - 1);
        Assert.False(world.Player.Ranged.Magazine.IsReloading);
        Assert.Empty(Arrange(HudReadout.Of(world, world.Player)).ReloadVeils);
    }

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

    private static HashSet<(int X, int Y)> Covered(IEnumerable<HudVeilRun> runs, HudVeilLayer layer) =>
        Pixels(runs.Where(run => run.Layer == layer).Select(run => run.Area));
