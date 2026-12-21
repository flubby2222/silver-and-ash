using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The small turning picture of a weapon in the HUD and the inventory (issue #838): which weapons have a model, how
/// each place turns and lights up tick by tick, and that every model of the game stays inside its tile on the whole turn.
/// </summary>
public class WeaponPictureTests
{
    // Two whole turns, tick by tick, as the game runs them.
    private static readonly int Ticks = SimulationClock.SecondsToTicks(2f * LootShimmer.TurnPeriod);

    private static double Seconds(int tick) => tick * (double)SimulationClock.SecondsPerTick;

    private static IEnumerable<int> EveryTick => Enumerable.Range(0, Ticks);

    private static IEnumerable<int> EveryPlace => Enumerable.Range(0, WeaponPicture.InventoryPlaces);

    public static TheoryData<WeaponKind> WithModel => [.. WeaponPicture.WithModel];

    // The corners of the boxes round the shown parts of the weapon's real file, in the file's own space.
    private static List<Vector3> CornersOf(WeaponPictureModel model)
    {
        var parts = GlbScene.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/" + model.File)));
        var corners = new List<Vector3>();
        foreach (var name in model.Parts.Select(part => part.Name).Except(model.Hidden))
        {
            var part = Assert.Single(parts, part => part.Name == name);
            for (var corner = 0; corner < 8; corner++)
            {
                corners.Add(part.Pivot + new Vector3(
                    (corner & 1) == 0 ? part.PositionMin.X : part.PositionMax.X,
                    (corner & 2) == 0 ? part.PositionMin.Y : part.PositionMax.Y,
                    (corner & 4) == 0 ? part.PositionMin.Z : part.PositionMax.Z));
            }
        }

        return corners;
    }

    // ---------------------------------------------------------------- weapon -> picture

    [Fact]
    public void Every_weapon_has_a_model_or_a_flat_sign()
    {
        Assert.All(Enum.GetValues<WeaponKind>(), kind =>
            Assert.True(WeaponPicture.ModelOf(kind) is not null || HudLayout.IconOf(kind) is not null, $"{kind} has no picture"));
    }

    [Fact]
    public void Every_weapon_has_a_model_for_its_picture()
    {
        Assert.Equal(Enum.GetValues<WeaponKind>().Order(), WeaponPicture.WithModel.Order());
    }

    [Fact]
    public void The_rifle_and_the_blunderbuss_show_the_models_of_their_hands()
    {
        foreach (var kind in new[] { WeaponKind.Rifle, WeaponKind.Blunderbuss })
        {
            var model = WeaponPicture.ModelOf(kind)!;

            Assert.Equal(LongWeaponPose.Hold(kind)!.File, model.File);
            Assert.Equal(LongWeaponPose.Parts, model.Parts);
            Assert.Empty(model.Hidden);
        }
    }

    [Theory]
    [MemberData(nameof(WithModel))]
    public void The_file_of_a_model_has_every_part_the_table_names(WeaponKind kind)
    {
        var model = WeaponPicture.ModelOf(kind)!;
        var parts = GlbScene.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/" + model.File)));

        Assert.All(model.Parts, part => Assert.Contains(parts, inFile => inFile.Name == part.Name));
        Assert.All(model.Hidden, hidden => Assert.Contains(model.Parts, part => part.Name == hidden));
        Assert.NotEmpty(model.Copies);
    }

    [Fact]
    public void The_throwing_knives_are_three_knives_standing_upright()
    {
        var model = WeaponPicture.ModelOf(WeaponKind.ThrowingKnives)!;

        Assert.Equal(ThrowingKnivesPose.Count, model.Copies.Count);
        Assert.Equal(0f, model.TiltDegrees);
        for (var index = 0; index < model.Copies.Count; index++)
        {
            Assert.Equal(LootShimmer.KnifeInPiece(index), model.Copies[index]);
        }
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.Pistol)]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.HuntersAxe)]
    [InlineData(WeaponKind.Whip)]
    [InlineData(WeaponKind.StakeCrossbow)]
    [InlineData(WeaponKind.Rifle)]
    [InlineData(WeaponKind.Blunderbuss)]
    public void A_weapon_points_to_the_right_with_its_tip_lifted(WeaponKind kind)
    {
        var model = WeaponPicture.ModelOf(kind)!;
        var (sinTilt, cosTilt) = MathF.SinCos(WeaponPicture.TiltDegrees * MathF.PI / 180f);
        var (sinPitch, cosPitch) = MathF.SinCos(WeaponPicture.ViewPitchDegrees * MathF.PI / 180f);

        // The file's front (+z) before the piece has turned: to the right and up, seen a little from above.
        var front = Vector3.TransformNormal(Vector3.UnitZ, WeaponPicture.Frame(model, new WeaponPictureFit(Vector3.Zero, 1f), 0, 0f));

        Assert.Equal(WeaponPicture.TiltDegrees, model.TiltDegrees);
        Assert.Equal(cosTilt, front.X, 4);
        Assert.Equal(sinTilt * cosPitch, front.Y, 4);
        Assert.Equal(sinTilt * sinPitch, front.Z, 4);
        Assert.True(front.Y > 0.5f, "the tip is lifted, not lowered");
    }

    // ---------------------------------------------------------------- turn and flash, tick by tick

    [Fact]
    public void Every_place_turns_evenly_once_in_the_period_of_loot()
    {
        var perTick = MathF.Tau * SimulationClock.SecondsPerTick / LootShimmer.TurnPeriod;
        foreach (var place in EveryPlace)
        {
            var whole = 0f;
            foreach (var tick in EveryTick)
            {
                var step = WeaponPicture.TurnOf(Seconds(tick + 1), place) - WeaponPicture.TurnOf(Seconds(tick), place);
                step = step < 0f ? step + MathF.Tau : step;

                Assert.Equal(perTick, step, 3);
                whole += step;
            }

            Assert.Equal(2f * MathF.Tau, whole, 2);
        }
    }

    [Fact]
    public void A_picture_turns_and_flashes_like_a_piece_of_loot_with_the_id_of_its_place()
    {
        foreach (var place in EveryPlace)
        {
            foreach (var tick in EveryTick)
            {
                var id = WeaponPicture.PhaseId(place);
                Assert.Equal(LootShimmer.TurnOf(Seconds(tick), id), WeaponPicture.TurnOf(Seconds(tick), place));
                Assert.Equal(
                    LootShimmer.PictureFlashAmount(LootShimmer.FlashLevel(Seconds(tick), id)), WeaponPicture.FlashOf(Seconds(tick), place));
            }
        }
    }

    [Fact]
    public void Neighbouring_places_do_not_turn_in_step()
    {
        // A tenth of a turn (36 degrees) at least between two fields side by side, at every tick.
        foreach (var place in EveryPlace.SkipLast(1))
        {
            foreach (var tick in EveryTick)
            {
                var apart = MathF.Abs(WeaponPicture.TurnOf(Seconds(tick), place + 1) - WeaponPicture.TurnOf(Seconds(tick), place));
                apart = MathF.Min(apart, MathF.Tau - apart);

                Assert.True(apart >= MathF.Tau / 10f, $"places {place} and {place + 1} are only {apart} apart at tick {tick}");
            }
        }

        Assert.Equal(WeaponPicture.InventoryPlaces, EveryPlace.Select(WeaponPicture.PhaseId).Distinct().Count());
    }

    [Fact]
    public void The_flash_of_a_picture_stays_weaker_than_the_flash_of_loot()
    {
        foreach (var place in EveryPlace)
        {
            var amounts = EveryTick.Select(tick => WeaponPicture.FlashOf(Seconds(tick), place)).ToList();

            Assert.Equal(LootShimmer.PictureFlashLow, amounts.Min(), 4);
            Assert.Equal(LootShimmer.PictureFlashHigh, amounts.Max(), 4);
            Assert.True(amounts.Distinct().Count() <= LootShimmer.FlashSteps, "the flash goes in the steps of loot");
        }

        // Weaker at every step: at the full strength of loot the small picture is almost one colour.
        for (var step = 0; step < LootShimmer.FlashSteps; step++)
        {
            var level = step / (LootShimmer.FlashSteps - 1f);
            Assert.True(LootShimmer.PictureFlashAmount(level) < LootShimmer.FlashAmount(level), $"step {step}");
        }

        Assert.True(LootShimmer.PictureFlashHigh <= 0.5f, "at the brightest step the weapon's own colours still outweigh the tier's");
        Assert.True(LootShimmer.PictureFlashLow > 0f, "the tier shows at the darkest step too");
    }

    // ---------------------------------------------------------------- the model in its tile

    [Theory]
    [MemberData(nameof(WithModel))]
    public void A_model_stays_inside_its_tile_on_the_whole_turn_and_fills_it(WeaponKind kind)
    {
        var model = WeaponPicture.ModelOf(kind)!;
        var corners = CornersOf(model);
        var fit = WeaponPicture.Fit(model, corners);
        var widest = 0f;
        var highest = 0f;
        foreach (var tick in EveryTick)
        {
            var turn = WeaponPicture.TurnOf(Seconds(tick), place: 0);
            for (var copy = 0; copy < model.Copies.Count; copy++)
            {
                var frame = WeaponPicture.Frame(model, fit, copy, turn);
                foreach (var corner in corners)
                {
                    var point = Vector3.Transform(corner, frame);
                    widest = MathF.Max(widest, MathF.Abs(point.X));
                    highest = MathF.Max(highest, MathF.Abs(point.Y));
                }
            }
        }

        var roomWide = WeaponPicture.Fill * WeaponPicture.HalfWidth;
        var roomHigh = WeaponPicture.Fill * WeaponPicture.HalfHeight;
        Assert.True(widest <= roomWide + 1e-4f, $"{kind} reaches {widest} to the side, the tile has {roomWide}");
        Assert.True(highest <= roomHigh + 1e-4f, $"{kind} reaches {highest} up, the tile has {roomHigh}");

        // It uses the room: one of the two reaches its limit (to within what one tick of turning makes).
        Assert.True(widest >= roomWide * 0.99f || highest >= roomHigh * 0.99f,
            $"{kind} stays small: {widest} of {roomWide} wide, {highest} of {roomHigh} high");
    }

    [Fact]
    public void The_turning_model_leaves_a_rim_of_the_tile_free()
    {
        // The test above measures against Fill itself; this one holds Fill to the tile: at least half a pixel of the
        // picture stays free above and below the piece, and it does not shrink to a speck either.
        var rimInPixels = (1f - WeaponPicture.Fill) * WeaponPicture.Height / 2f;

        Assert.True(rimInPixels >= 0.5f, $"Only {rimInPixels} pixels of rim: the piece touches the edge of its tile.");
        Assert.True(WeaponPicture.Fill >= 0.85f, $"The piece fills only {WeaponPicture.Fill} of its tile.");
    }

    [Theory]
    [MemberData(nameof(WithModel))]
    public void A_model_is_centred_on_the_upright_it_turns_round(WeaponKind kind)
    {
        var model = WeaponPicture.ModelOf(kind)!;
        var corners = CornersOf(model);
        var fit = WeaponPicture.Fit(model, corners);

        var laid = model.Copies.SelectMany(copy => corners.Select(corner => Vector3.Transform(corner, copy))).ToList();
        var middle = (laid.Aggregate(Vector3.Min) + laid.Aggregate(Vector3.Max)) / 2f;

        Assert.Equal(middle.X, fit.Centre.X, 5);
        Assert.Equal(middle.Y, fit.Centre.Y, 5);
        Assert.Equal(middle.Z, fit.Centre.Z, 5);
        Assert.True(fit.Scale > 0f && float.IsFinite(fit.Scale));
    }

    [Fact]
    public void The_tile_has_the_shape_of_the_picture()
    {
        Assert.Equal(WeaponPicture.HalfWidth * WeaponPicture.Height / WeaponPicture.Width, WeaponPicture.HalfHeight);
        Assert.Equal(4, WeaponPicture.HudPlaces);
        Assert.Equal(WeaponPicture.HudPlaces + Player.InventorySlotCount, WeaponPicture.InventoryPlaces);
        Assert.InRange(WeaponPicture.CoveredToSet, 1, WeaponPicture.FineSteps * WeaponPicture.FineSteps);
    }

    [Fact]
    public void A_fit_needs_corners()
    {
        var model = WeaponPicture.ModelOf(WeaponKind.Club)!;

        Assert.Throws<ArgumentException>(() => WeaponPicture.Fit(model, []));
    }

    // Issue #841: the picture shows the straight file; the hand keeps the file with the kink of the approved grip.
    [Fact]
    public void The_silver_blades_picture_reads_the_straight_file_the_hand_keeps_its_own()
    {
        var picture = WeaponPicture.ModelOf(WeaponKind.SilverBlade);

        Assert.NotNull(picture);
        Assert.Equal("blade_whole.glb", picture.File);
        Assert.Equal([WeaponPose.Sword, WeaponPose.Hilt], picture.Parts.Select(part => part.Name));
        Assert.Empty(picture.Hidden);
        Assert.Single(picture.Copies);

        var file = GlbScene.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/" + picture.File)));
        Assert.Equal(["hilt", "sword"], file.Select(part => part.Name).Order());
        Assert.All(file, part => Assert.Equal(Vector3.Zero, part.Pivot));

        var hand = WeaponPose.MeleeModel(WeaponKind.SilverBlade);
        Assert.NotNull(hand);
        Assert.Equal("blade_fist.glb", hand.Weapon);
        Assert.Equal("blade_fist_hand.glb", hand.Hand);
    }
}
