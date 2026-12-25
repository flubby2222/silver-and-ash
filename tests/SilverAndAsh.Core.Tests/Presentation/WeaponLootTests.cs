using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The weapons that lie on the floor as their own model (issue #841): which they are, how long the silver blade lies
/// and that it stays clear of the floor tick by tick - measured on the real corners of the game's file.
/// </summary>
public class WeaponLootTests
{
    // Two whole turns, tick by tick, as the game runs them.
    private static readonly int Ticks = SimulationClock.SecondsToTicks(2f * LootShimmer.TurnPeriod);

    public static TheoryData<WeaponKind> WithModel => [.. WeaponLoot.WithModel];

    // The weapons with a loot file of their own (issue #999); every other one takes the model of its picture.
    private static readonly WeaponKind[] OwnFile =
        [WeaponKind.Club, WeaponKind.HuntersAxe, WeaponKind.Whip, WeaponKind.Pistol, WeaponKind.StakeCrossbow];

    // Every corner of the shown parts of the weapon's real file, in the file's own space.
    private static List<Vector3> CornersOf(WeaponKind kind)
    {
        var model = WeaponLoot.ModelOf(kind)!;
        var file = File.ReadAllBytes(RepositoryFiles.Find("assets/models/" + model.File));
        var pivots = GlbScene.Read(file).ToDictionary(part => part.Name, part => part.Pivot);
        var vertices = GlbVertices.Read(file);
        return [.. model.Parts.Select(part => part.Name).Except(model.Hidden).SelectMany(name => vertices[name].Select(corner => corner + pivots[name]))];
    }

    // The corners of the lying silver blade in the piece's space, before it turns and bobs.
    private static List<Vector3> LyingBlade()
    {
        var corners = CornersOf(WeaponKind.SilverBlade);
        var frame = Assert.Single(WeaponLoot.Frames(WeaponKind.SilverBlade, corners));
        return [.. corners.Select(corner => Vector3.Transform(corner, frame))];
    }

    [Theory]
    [MemberData(nameof(WithModel))]
    public void A_weapon_lying_as_its_model_has_a_model_and_one_frame_per_copy(WeaponKind kind)
    {
        var model = WeaponLoot.ModelOf(kind);

        Assert.NotNull(model);
        Assert.Equal(OwnFile.Contains(kind), !ReferenceEquals(WeaponPicture.ModelOf(kind), model));
        Assert.NotNull(WeaponLoot.LieOf(kind));
        Assert.Equal(model.Copies.Count, WeaponLoot.Frames(kind, CornersOf(kind)).Count);
    }

    [Fact]
    public void Every_weapon_lies_as_its_own_model_and_none_as_a_bar()
    {
        // A new weapon without a loot model fails here until it gets one.
        Assert.Equal(Enum.GetValues<WeaponKind>(), WeaponLoot.WithModel.Order());
        Assert.Equal(WeaponLoot.WithModel.Count(), WeaponLoot.WithModel.Select(kind => WeaponLoot.ModelOf(kind)!.File).Distinct().Count());

        // What has no entry (no weapon today) has no model and nothing to lay.
        var unknown = (WeaponKind)(Enum.GetValues<WeaponKind>().Length + 1);
        Assert.Null(WeaponLoot.ModelOf(unknown));
        Assert.Null(WeaponLoot.LieOf(unknown));
        Assert.Throws<ArgumentOutOfRangeException>(() => WeaponLoot.Frames(unknown, [Vector3.Zero, Vector3.One]));
    }

    [Fact]
    public void The_lying_silver_blade_is_as_long_as_the_bar_it_replaces()
    {
        var blade = LyingBlade();

        // From the end of the pommel to the tip: the two corners farthest apart.
        var longest = blade.Max(a => blade.Max(b => Vector3.Distance(a, b)));

        Assert.Equal(WeaponLoot.MeleeLength, WeaponLoot.LieOf(WeaponKind.SilverBlade)!.Value.Length);
        Assert.Equal(WeaponLoot.MeleeLength, longest, 0.01f);
    }

    [Fact]
    public void The_lying_silver_blade_stays_clear_of_the_floor_at_every_tick()
    {
        var blade = LyingBlade();
        var lowestEver = float.PositiveInfinity;
        var highestEver = float.NegativeInfinity;
        foreach (var id in (int[])[0, 1, 7, 12])
        {
            for (var tick = 0; tick < Ticks; tick++)
            {
                // As PickupView places it: turned round the upright, then lifted by the bobbing above the floor (y = 0).
                var seconds = tick * (double)SimulationClock.SecondsPerTick;
                var place = Matrix4x4.CreateRotationY(LootShimmer.TurnOf(seconds, id))
                    * Matrix4x4.CreateTranslation(0f, LootShimmer.BobOf(seconds, id), 0f);
                var heights = blade.Select(corner => Vector3.Transform(corner, place).Y).ToList();
                lowestEver = MathF.Min(lowestEver, heights.Min());
                highestEver = MathF.Max(highestEver, heights.Max());
            }
        }

        // Its lowest corner rests at Lowest and swings by the bobbing round it - never down to the floor or its glow.
        Assert.Equal(WeaponLoot.Lowest - LootShimmer.Bob, lowestEver, 0.002f);
        Assert.True(lowestEver > LootShimmer.GlowLiftOf(LootShimmer.GlowLiftSteps - 1), $"the blade dips to {lowestEver} m, into the glow on the floor");
        Assert.True(highestEver < 0.75f, $"the blade reaches {highestEver} m up - it floats, it does not stand");
    }

    // The corners of a lying weapon in the piece's space, before it turns and bobs.
    private static List<Vector3> Lying(WeaponKind kind)
    {
        var corners = CornersOf(kind);
        var frame = Assert.Single(WeaponLoot.Frames(kind, corners));
        return [.. corners.Select(corner => Vector3.Transform(corner, frame))];
    }

    [Theory]
    [InlineData(WeaponKind.Rifle, WeaponLoot.RifleLength)]
    [InlineData(WeaponKind.Blunderbuss, WeaponLoot.BlunderbussLength)]
    [InlineData(WeaponKind.Club, WeaponLoot.MeleeLength)]
    [InlineData(WeaponKind.HuntersAxe, WeaponLoot.MeleeLength)]
    [InlineData(WeaponKind.Whip, WeaponLoot.MeleeLength)]
    [InlineData(WeaponKind.Pistol, WeaponLoot.PistolLength)]
    [InlineData(WeaponKind.StakeCrossbow, WeaponLoot.CrossbowLength)]
    public void A_lying_weapon_has_its_length_and_stays_clear_of_the_floor_at_every_tick(WeaponKind kind, float length)
    {
        var piece = Lying(kind);
        // The length is the longest side of the box round the laid piece before its tip is lifted (a bulky gun's
        // corners are not on its axis, so the distance of the farthest two is longer).
        var upright = piece.Select(corner => Vector3.Transform(corner, Matrix4x4.CreateRotationZ(WeaponLoot.TipDownDegrees * MathF.PI / 180f))).ToList();
        var size = upright.Aggregate(Vector3.Max) - upright.Aggregate(Vector3.Min);
        var longest = MathF.Max(size.X, MathF.Max(size.Y, size.Z));
        var lowestEver = float.PositiveInfinity;
        foreach (var id in (int[])[0, 1, 7, 12])
        {
            for (var tick = 0; tick < Ticks; tick++)
            {
                var seconds = tick * (double)SimulationClock.SecondsPerTick;
                var place = Matrix4x4.CreateRotationY(LootShimmer.TurnOf(seconds, id))
                    * Matrix4x4.CreateTranslation(0f, LootShimmer.BobOf(seconds, id), 0f);
                lowestEver = MathF.Min(lowestEver, piece.Min(corner => Vector3.Transform(corner, place).Y));
            }
        }

        Assert.Equal(length, WeaponLoot.LieOf(kind)!.Value.Length);
        Assert.Equal(length, longest, 0.01f);
        Assert.Equal(WeaponLoot.Lowest - LootShimmer.Bob, lowestEver, 0.002f);
        Assert.True(lowestEver > LootShimmer.GlowLiftOf(LootShimmer.GlowLiftSteps - 1), $"{kind} dips to {lowestEver} m, into the glow on the floor");
    }

    [Theory]
    [InlineData(WeaponKind.Club, "club_drop.glb", "club_drop")]
    [InlineData(WeaponKind.HuntersAxe, "axe_drop.glb", "axe_drop")]
    [InlineData(WeaponKind.Whip, "whip_drop.glb", "whip_drop_b")]
    [InlineData(WeaponKind.Pistol, "pistol_drop.glb", "pistol_drop")]
    [InlineData(WeaponKind.StakeCrossbow, "crossbow_drop.glb", "crossbow_drop")]
    public void A_weapon_with_a_loot_file_lies_as_it_with_the_tip_down_round_its_middle(WeaponKind kind, string file, string part)
    {
        var model = WeaponLoot.ModelOf(kind)!;
        var parts = GlbScene.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/" + file))).Select(found => found.Name);
        var corners = CornersOf(kind);
        var frame = Assert.Single(WeaponLoot.Frames(kind, corners));
        var copy = Assert.Single(model.Copies);
        var turned = corners.Select(corner => Vector3.Transform(corner, copy)).ToList();

        // The middle of the box round the turned file - the point the piece turns round, lifted by the tilt after.
        Assert.True(Matrix4x4.Invert(copy, out var back));
        var middle = Vector3.Transform(Vector3.Transform((turned.Aggregate(Vector3.Min) + turned.Aggregate(Vector3.Max)) / 2f, back), frame);

        // The file's axis (+z, grip to tip) in the piece: to the side and down by the one angle of the loot, not rolled.
        var axis = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, frame));
        var up = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitY, frame));
        var (sin, cos) = MathF.SinCos(WeaponLoot.TipDownDegrees * MathF.PI / 180f);

        Assert.Equal(file, model.File);
        Assert.Equal([part], model.Parts.Select(shown => shown.Name));
        Assert.Empty(model.Hidden);
        Assert.Contains(part, parts);
        Assert.Equal(cos, axis.X, 4);
        Assert.Equal(-sin, axis.Y, 4);
        Assert.Equal(sin, up.X, 4);
        Assert.Equal(cos, up.Y, 4);
        Assert.Equal(0f, middle.X, 4);
        Assert.Equal(0f, middle.Z, 4);
    }

    // The picture inside a glb file: from the PNG signature to the end of its last chunk.
    private static byte[] PictureIn(byte[] file)
    {
        var start = file.AsSpan().IndexOf((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]);
        var end = file.AsSpan(start).IndexOf("IEND"u8) + start + 8;
        return file[start..end];
    }

    // The pistol and the crossbow are the pieces in the hand (tools/models/drop_waffen.py): every triangle and the same
    // picture. A new model in the hand fails here until its loot file is built again.
    [Theory]
    [InlineData("pistol_drop.glb", "pistol.glb")]
    [InlineData("crossbow_drop.glb", "stake_crossbow_loaded.glb")]
    public void A_loot_file_taken_from_the_hand_has_its_triangles_and_its_picture(string loot, string hand)
    {
        var lying = File.ReadAllBytes(RepositoryFiles.Find("assets/models/" + loot));
        var held = File.ReadAllBytes(RepositoryFiles.Find("assets/models/" + hand));

        Assert.Equal(GlbVertices.Triangles(held).Count, GlbVertices.Triangles(lying).Count);
        Assert.Equal(PictureIn(held), PictureIn(lying));
    }

    [Fact]
    public void The_rifle_lies_longer_than_the_blunderbuss_and_both_turn_round_their_middle_with_the_muzzle_down()
    {
        Assert.True(WeaponLoot.RifleLength > WeaponLoot.BlunderbussLength);
        foreach (var kind in new[] { WeaponKind.Rifle, WeaponKind.Blunderbuss })
        {
            var corners = CornersOf(kind);
            var frame = Assert.Single(WeaponLoot.Frames(kind, corners));
            var axis = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, frame));
            var (sin, cos) = MathF.SinCos(WeaponLoot.TipDownDegrees * MathF.PI / 180f);
            var piece = Lying(kind);
            var min = piece.Aggregate(Vector3.Min);
            var max = piece.Aggregate(Vector3.Max);

            Assert.Equal(cos, axis.X, 4);
            Assert.Equal(-sin, axis.Y, 4);
            Assert.Equal(0f, axis.Z, 4);
            Assert.Equal(-min.X, max.X, 0.03f);
            Assert.Equal(-min.Z, max.Z, 0.03f);
        }
    }

    [Fact]
    public void The_lying_silver_blade_turns_round_its_middle_with_the_tip_down()
    {
        var corners = CornersOf(WeaponKind.SilverBlade);
        var frame = Assert.Single(WeaponLoot.Frames(WeaponKind.SilverBlade, corners));
        var blade = LyingBlade();
        var min = blade.Aggregate(Vector3.Min);
        var max = blade.Aggregate(Vector3.Max);

        // The file's axis (+z, pommel to tip) in the piece: to the side and down by the one angle of the loot.
        var axis = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, frame));
        var (sin, cos) = MathF.SinCos(WeaponLoot.TipDownDegrees * MathF.PI / 180f);

        Assert.Equal(cos, axis.X, 4);
        Assert.Equal(-sin, axis.Y, 4);
        Assert.Equal(0f, axis.Z, 4);
        Assert.Equal(WeaponLoot.Lowest, min.Y, 4);

        // The upright it turns round goes through its middle: it reaches as far to one side as to the other.
        Assert.Equal(-min.X, max.X, 0.03f);
        Assert.Equal(-min.Z, max.Z, 0.01f);
    }

    [Fact]
    public void The_throwing_knives_lean_out_until_their_tips_point_down_like_every_weapon()
    {
        var frames = WeaponLoot.Frames(WeaponKind.ThrowingKnives, CornersOf(WeaponKind.ThrowingKnives));

        Assert.Null(WeaponLoot.LieOf(WeaponKind.ThrowingKnives)!.Value.Length);
        Assert.Equal(ThrowingKnivesPose.Count, frames.Count);
        for (var index = 0; index < frames.Count; index++)
        {
            // The same knife at the same size and turn round the upright, leaning out so far that its tip is down by the
            // one angle, and raised off the floor.
            var leaning = LootShimmer.KnifeLeaning(index, 90f - WeaponLoot.TipDownDegrees);
            var raise = frames[index].Translation.Y - leaning.Translation.Y;
            Assert.Equal(leaning * Matrix4x4.CreateTranslation(0f, raise, 0f), frames[index]);
            Assert.True(raise > LootShimmer.Bob, $"knife {index} is raised by only {raise} m");
        }
    }

    // The rule of the art bible (issue #999): every weapon floats with its front down by the same angle.
    private const float FrontDown = 35f;

    [Theory]
    [MemberData(nameof(WithModel))]
    public void Every_weapon_lies_with_its_front_below_its_back_at_the_one_angle(WeaponKind kind)
    {
        // The front of every weapon file is +z: muzzle, blade, head, tip. Its two ends: the corners of the foremost and
        // of the hindmost tenth of the file.
        var corners = CornersOf(kind);
        var (from, to) = (corners.Min(corner => corner.Z), corners.Max(corner => corner.Z));
        var front = corners.Where(corner => corner.Z >= to - ((to - from) / 10f)).ToList();
        var back = corners.Where(corner => corner.Z <= from + ((to - from) / 10f)).ToList();

        foreach (var frame in WeaponLoot.Frames(kind, corners))
        {
            var axis = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, frame));
            Assert.Equal(-FrontDown, MathF.Asin(axis.Y) * 180f / MathF.PI, 0.01f);

            var frontHeight = front.Average(corner => Vector3.Transform(corner, frame).Y);
            var backHeight = back.Average(corner => Vector3.Transform(corner, frame).Y);
            Assert.True(frontHeight < backHeight - 0.03f, $"{kind}: the front lies {frontHeight} m up, the back {backHeight} m");
        }
    }

    [Theory]
    [MemberData(nameof(WithModel))]
    public void No_weapon_ever_dips_into_the_floor_or_its_glow(WeaponKind kind)
    {
        var corners = CornersOf(kind);
        var piece = WeaponLoot.Frames(kind, corners).SelectMany(frame => corners.Select(corner => Vector3.Transform(corner, frame))).ToList();
        var lowestEver = float.PositiveInfinity;
        foreach (var id in (int[])[0, 1, 7, 12])
        {
            for (var tick = 0; tick < Ticks; tick++)
            {
                // As PickupView places it: turned round the upright, then lifted by the bobbing above the floor (y = 0).
                var seconds = tick * (double)SimulationClock.SecondsPerTick;
                var place = Matrix4x4.CreateRotationY(LootShimmer.TurnOf(seconds, id))
                    * Matrix4x4.CreateTranslation(0f, LootShimmer.BobOf(seconds, id), 0f);
                lowestEver = MathF.Min(lowestEver, piece.Min(corner => Vector3.Transform(corner, place).Y));
            }
        }

        Assert.Equal(WeaponLoot.LieOf(kind)!.Value.Lowest - LootShimmer.Bob, lowestEver, 0.002f);
        Assert.True(lowestEver > LootShimmer.GlowLiftOf(LootShimmer.GlowLiftSteps - 1), $"{kind} dips to {lowestEver} m, into the glow on the floor");
    }

    [Fact]
    public void A_model_with_a_length_needs_corners_that_are_apart()
    {
        Assert.Throws<ArgumentException>(() => WeaponLoot.Frames(WeaponKind.SilverBlade, []));
        Assert.Throws<ArgumentException>(() => WeaponLoot.Frames(WeaponKind.SilverBlade, [Vector3.One, Vector3.One]));
        Assert.Throws<ArgumentNullException>(() => WeaponLoot.Frames(WeaponKind.SilverBlade, null!));
    }
}
