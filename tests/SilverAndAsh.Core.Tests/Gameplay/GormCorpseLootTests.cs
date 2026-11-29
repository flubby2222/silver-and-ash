using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #833: Gorm falls onto his back and stays there, so his loot must not lie where his body comes to lie. The
/// body is measured here as his views draw it: his standing cylinder, tipped back and lifted (<see cref="GormCorpse"/>).
/// </summary>
public class GormCorpseLootTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly PlayerInput Forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };
    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };

    /// <summary>Nothing else drops, and a player Gorm cannot kill: the fight lasts as long as the test says.</summary>
    private static readonly Balance Tough = Balance.Default with
    {
        Drops = Balance.Default.Drops with { GhoulChance = 0f, BatChance = 0f },
        Silver = Balance.Default.Silver with { GhoulChance = 0f, BatChance = 0f },
        Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 0f },
        Player = Balance.Default.Player with { MaxHealth = 1_000_000 },
    };

    private sealed record Piece(string Name, Vector3 Position, float HalfWidth);

    /// <summary>
    /// The real course of a fight: a player walks into the hall and to a corner or along a wall, Gorm comes after them
    /// and strikes for some seconds, then he dies wherever that took him. His piece, his vial and his silver all lie
    /// clear of his fallen body, on the hall's own floor at his height, outside the staircase - and the player walks up
    /// to the piece, looks at it and takes it with F.
    /// </summary>
    [Theory]
    [InlineData(1, 3, 3, 0)]
    [InlineData(2, 3, 3, 4)]
    [InlineData(3, 1, 2, 8)]
    [InlineData(4, 5, 2, 12)]
    [InlineData(5, 1, 11, 20)]
    [InlineData(6, 5, 11, 25)]
    [InlineData(7, 3, 8, 15)]
    [InlineData(8, 1, 6, 10)]
    public void After_a_fight_gorm_s_loot_lies_clear_of_his_body_on_open_floor_and_his_piece_can_be_taken(
        int seed, int playerColumn, int playerRow, int fightSeconds)
    {
        var world = GormHallWorld(seed: seed, balance: Tough);
        var gorm = world.Gorm!;
        EnterGormHall(world);
        WalkTo(world, world.Level.CellCenter(playerColumn, playerRow));
        Run(world, PlayerInput.None, fightSeconds * Second);
        Assert.False(gorm.IsDead, "Gorm died by himself - the test would prove nothing.");

        gorm.TakeDamage(gorm.Health, []);
        var events = Run(world, PlayerInput.None, 2);
        var (at, facing) = (gorm.Position, gorm.Facing);

        var drop = AssertLootLiesFree(world, events, at, facing);

        // He has fallen; the player looks at the piece from where they stand, steps up to it and takes it.
        Run(world, PlayerInput.None, SimulationClock.SecondsToTicks(GormCorpse.FallSeconds) + 1);
        var outwards = (drop.Position - at) with { Y = 0f };
        WalkTo(world, drop.Position + (Vector3.Normalize(outwards) * 0.9f));
        LookAt(world.Player, drop.Position + new Vector3(0f, EquipmentDrop.BoxHeight / 2f, 0f));
        Assert.Same(drop, world.InteractionTarget(world.Player));
        var taken = Assert.Single(Run(world, PressF, 1).OfType<EquipmentTaken>());
        Assert.Equal(drop.Id, taken.DropId);
    }

    /// <summary>
    /// Review of PR #837: the staircase rises in the middle of the hall, and that is where Gorm walks to and often
    /// stays when the player stands at the far end. He dies there, next to the staircase or on its cell - the real
    /// course of both fights the review found: with the player at (5|5) he stands beside the staircase and looks at it
    /// after 5 s (his piece moved out of the staircase's box and under his feet), with the player at (9|6) he stays on
    /// the staircase's cell (his piece and his silver lay on the same spot). His loot lies as free as anywhere else.
    /// </summary>
    [Theory]
    [InlineData(5f, 5f, 300)]
    [InlineData(9f, 6f, 600)]
    [InlineData(9f, 6f, 1800)]
    [InlineData(9f, 6f, 3000)]
    public void When_gorm_dies_next_to_the_staircase_his_loot_lies_clear_of_his_body_the_stairs_and_each_other(
        float playerX, float playerZ, int killTick)
    {
        var world = GormHallWorld(seed: 1, balance: Tough);
        var gorm = world.Gorm!;
        EnterGormHall(world);
        var spot = new Vector3(playerX, 0f, playerZ);
        for (var tick = 0; tick <= killTick; tick++)
        {
            var player = world.Player;
            var there = new Vector2(spot.X - player.Position.X, spot.Z - player.Position.Z).Length() <= 0.15f;
            if (!there)
            {
                LookAt(player, spot with { Y = player.EyePosition.Y });
            }

            world.Tick(there ? PlayerInput.None : Forward);
        }

        Assert.False(gorm.IsDead, "Gorm died by himself - the test would prove nothing.");
        var stairs = world.Level.CellCenter(3, 6);
        var fromTheStairs = Vector3.Distance(gorm.Position, stairs);
        Assert.True(
            fromTheStairs < Stairs.Radius + BodySizes.Gorm.Radius + EquipmentDrop.BoxRadius,
            $"Gorm stands {fromTheStairs} m from the staircase's middle, not next to it - the test would prove nothing.");

        gorm.TakeDamage(gorm.Health, []);
        var events = Run(world, PlayerInput.None, 2);

        AssertLootLiesFree(world, events, gorm.Position, gorm.Facing);
    }

    /// <summary>
    /// The gap a piece keeps from the staircase's box (<see cref="BossLootPlacement.StairsClearance"/>) holds from
    /// below too: a place with nine tenths of the gap is not free - the piece moves out to the full gap - and a place
    /// with just the full gap stays. (The rule allows for a rounding error of a thousandth of the gap, no more.)
    /// </summary>
    [Theory]
    [InlineData(EquipmentDrop.BoxRadius)]
    [InlineData(BodySizes.Pickup.Radius)]
    public void A_place_closer_to_the_staircase_than_its_gap_is_not_free_and_one_just_at_the_gap_is(float halfWidth)
    {
        var world = GormHallWorld(seed: 1, balance: Tough);
        var (at, facing) = (world.Gorm!.Position, world.Gorm.Facing);
        var cells = world.Rooms[1].Cells;
        var stairs = world.Level.CellCenter(3, 6);
        Assert.Equal((3, 6), Stairs.CellIn(cells));
        float Gap(Vector3 place) =>
            MathF.Max(MathF.Abs(place.X - stairs.X), MathF.Abs(place.Z - stairs.Z)) - Stairs.Radius - halfWidth;

        // On his side of the staircase, far before his feet: nothing but the staircase is near.
        var tooClose = stairs + new Vector3(0f, 0f, Stairs.Radius + halfWidth + (BossLootPlacement.StairsClearance * 0.9f));
        var atTheGap = stairs + new Vector3(0f, 0f, Stairs.Radius + halfWidth + (BossLootPlacement.StairsClearance * 1.01f));
        Assert.False(GormCorpse.Covers(at, facing, tooClose, halfWidth * MathF.Sqrt(2f)), "The place is under his body - the test would prove nothing.");

        var moved = BossLootPlacement.FreePlace(world.Level, cells, tooClose, halfWidth, halfWidth, at, facing);

        Assert.NotEqual(tooClose, moved);
        Assert.Equal(BossLootPlacement.StairsClearance, Gap(moved), 0.001f);
        Assert.Equal(atTheGap, BossLootPlacement.FreePlace(world.Level, cells, atTheGap, halfWidth, halfWidth, at, facing));
    }

    /// <summary>
    /// A place is free for a piece only if no piece lies there already: the next piece keeps
    /// <see cref="BossLootPlacement.PieceClearance"/> from it and turns round Gorm to the next place. Alone, it stays.
    /// </summary>
    [Fact]
    public void A_place_another_piece_lies_on_is_not_free_and_the_next_piece_turns_on_round_him()
    {
        var world = GormHallWorld(seed: 1, balance: Tough);
        var (at, facing) = (world.Gorm!.Position, world.Gorm.Facing);
        var cells = world.Rooms[1].Cells;
        var wanted = BossLootPlacement.BesideHisFeet(at, facing, -1f);
        var radius = BodySizes.Pickup.Radius;
        BossLootPlacement.LyingPiece[] lying = [new(wanted + new Vector3(0.1f, 0f, 0f), EquipmentDrop.BoxRadius)];

        var place = BossLootPlacement.FreePlace(world.Level, cells, wanted, radius, radius, at, facing, lying);

        Assert.Equal(wanted, BossLootPlacement.FreePlace(world.Level, cells, wanted, radius, radius, at, facing));
        Assert.NotEqual(wanted, place);
        Assert.True(
            Vector3.Distance(place, lying[0].Position) >= radius + EquipmentDrop.BoxRadius + BossLootPlacement.PieceClearance - 0.001f,
            $"The pile at {place} lies on the piece at {lying[0].Position}.");
        Assert.Equal(Vector3.Distance(at, wanted), Vector3.Distance(at, place), 0.001f);
        Assert.False(GormCorpse.Covers(at, facing, place, radius));
    }

    /// <summary>
    /// Where the search round him finds nothing near, it goes farther out instead of giving up: Gorm in a corridor one
    /// cell wide, a wall right before his feet, the corridor behind him. Round him at the vial's distance is stone to
    /// all sides and his own body behind - so the vial lies farther out, beyond his head, on the corridor's floor.
    /// </summary>
    [Fact]
    public void With_stone_before_him_and_to_both_sides_gorm_s_vial_lies_farther_out_beyond_his_head()
    {
        // The player's start lies behind four rows of stone: farther than the search goes.
        string[] rows = ["#####", "##P##", "#####", "#####", "#####", "#####", "##T##", "##.##", "##.##", "##.##", "##.##", "#####"];
        var world = new GameWorld(LevelParser.Parse(string.Join('\n', rows)), 3, Tough);
        var gorm = world.Gorm!;
        var (at, facing) = (gorm.Position, gorm.Facing);
        Assert.Equal(-Vector3.UnitZ, facing);
        var radius = BodySizes.Pickup.Radius;
        var round = BossLootPlacement.Candidates(world.Level, null, at + (facing * Tough.Gorm.VialDistance), radius, at).Take(16);
        Assert.All(round, place => Assert.True(
            GormCorpse.Covers(at, facing, place, radius) || world.Level.CellAt(place + (Vector3.Normalize(place - at) * radius)).IsSolid,
            $"The place {place} round him is free - the test would prove nothing."));

        gorm.TakeDamage(gorm.Health, []);
        var events = Run(world, PlayerInput.None, 2);

        var vial = new Piece("vial", Assert.Single(events.OfType<PickupDropped>()).Position, radius);
        AssertClearOfHisBody(at, facing, vial);
        Assert.True(
            Vector3.Dot(vial.Position - at, -facing) > GormCorpse.Behind,
            $"The vial at {vial.Position} does not lie beyond his head.");
        foreach (var (dx, dz) in new[] { (-1f, -1f), (-1f, 1f), (1f, -1f), (1f, 1f) })
        {
            var (x, z) = Level.ToGrid(vial.Position.X + (dx * radius), vial.Position.Z + (dz * radius));
            Assert.False(world.Level[x, z].IsSolid, $"A corner of the vial at {vial.Position} lies in the wall.");
        }
    }

    /// <summary>
    /// The order of the search: the wanted place, round Gorm at its distance, then round him again and again, each
    /// time <see cref="BossLootPlacement.RingStep"/> farther out - never nearer to him than wanted.
    /// </summary>
    [Fact]
    public void The_search_for_a_free_place_starts_where_the_piece_is_wanted_and_goes_round_gorm_in_widening_rings()
    {
        string[] rows = ["...P...", ".......", ".......", "...T...", ".......", ".......", "......."];
        var world = new GameWorld(LevelParser.Parse(string.Join('\n', rows)), 3, Tough);
        var (at, facing) = (world.Gorm!.Position, world.Gorm.Facing);
        var wanted = BossLootPlacement.BesideHisFeet(at, facing, 1f);
        var distance = Vector3.Distance(at, wanted);

        var places = BossLootPlacement.Candidates(world.Level, null, wanted, EquipmentDrop.BoxRadius, at).ToList();

        Assert.Equal(wanted, places[0]);
        Assert.Equal(16 * (BossLootPlacement.FartherRings + 1), places.Count);
        Assert.Equal(places.Count, places.Distinct().Count());
        for (var index = 0; index < places.Count; index++)
        {
            Assert.Equal(distance + (index / 16 * BossLootPlacement.RingStep), Vector3.Distance(at, places[index]), 0.001f);
            Assert.Equal(at.Y, places[index].Y);
        }
    }

    // The three pieces of the events lie clear of his fallen body, on the hall's own floor at his height, outside the
    // staircase's box and apart from each other. Returns the piece of equipment as it lies in the world.
    private static EquipmentDrop AssertLootLiesFree(GameWorld world, IReadOnlyList<GameEvent> events, Vector3 at, Vector3 facing)
    {
        var drop = Assert.Single(world.EquipmentDrops);
        Piece[] pieces =
        [
            new("piece", Assert.Single(events.OfType<EquipmentDropped>()).Position, EquipmentDrop.BoxRadius),
            new("vial", Assert.Single(events.OfType<PickupDropped>()).Position, BodySizes.Pickup.Radius),
            new("silver", Assert.Single(events.OfType<SilverDropped>()).Position, BodySizes.Pickup.Radius),
        ];
        Assert.Equal(pieces[0].Position, drop.Position);
        var stairs = world.Level.CellCenter(3, 6);
        Assert.Equal((3, 6), Stairs.CellIn(world.Rooms[1].Cells));
        foreach (var piece in pieces)
        {
            AssertClearOfHisBody(at, facing, piece);
            var apart = MathF.Max(MathF.Abs(piece.Position.X - stairs.X), MathF.Abs(piece.Position.Z - stairs.Z));
            Assert.True(apart >= Stairs.Radius + piece.HalfWidth, $"The {piece.Name} at {piece.Position} reaches into the staircase's box.");
            foreach (var (dx, dz) in new[] { (-1f, -1f), (-1f, 1f), (1f, -1f), (1f, 1f) })
            {
                var corner = Level.ToGrid(piece.Position.X + (dx * piece.HalfWidth), piece.Position.Z + (dz * piece.HalfWidth));
                Assert.Contains(corner, world.Rooms[1].Cells);
                Assert.False(world.Level[corner.X, corner.Z].IsSolid, $"A corner of the {piece.Name} at {piece.Position} lies in a wall.");
                Assert.Equal(at.Y, world.Level[corner.X, corner.Z].FloorHeight, 0.01f);
            }
        }

        AssertApart(pieces);
        return drop;
    }

    // Pieces apart from each other: none hides the next.
    private static void AssertApart(Piece[] pieces)
    {
        for (var first = 0; first < pieces.Length; first++)
        {
            for (var second = first + 1; second < pieces.Length; second++)
            {
                var between = Vector3.Distance(pieces[first].Position, pieces[second].Position);
                Assert.True(
                    between >= pieces[first].HalfWidth + pieces[second].HalfWidth,
                    $"The {pieces[first].Name} and the {pieces[second].Name} lie in each other ({between} m apart).");
            }
        }
    }

    /// <summary>
    /// The test above would prove nothing if the measured body were not where he lies: straight behind where he stood,
    /// inside his radius - where his piece lay before issue #833 - the body is above the piece; before his feet it is not.
    /// </summary>
    [Fact]
    public void The_measured_body_covers_the_floor_behind_where_he_stood_and_not_the_floor_before_his_feet()
    {
        var (at, facing) = (new Vector3(7f, 0f, 21f), -Vector3.UnitZ);
        var behind = new Piece("piece behind him", at - (facing * BossLootPlacement.UnderGormDistance), EquipmentDrop.BoxRadius);
        var before = new Piece("piece before his feet", BossLootPlacement.BesideHisFeet(at, facing, 1f), EquipmentDrop.BoxRadius);

        Assert.True(BodyIsAbove(at, facing, behind));
        Assert.False(BodyIsAbove(at, facing, before));
        Assert.True(GormCorpse.Covers(at, facing, behind.Position, BossLootPlacement.EquipmentReach));
        Assert.False(GormCorpse.Covers(at, facing, before.Position, BossLootPlacement.EquipmentReach));
    }

    /// <summary>
    /// The floor his body covers, edge by edge and for every way he may face: his whole length behind him, his radius
    /// to each side, his soles in front - and a piece counts as far as it reaches. A body without a direction covers nothing.
    /// </summary>
    [Theory]
    [InlineData(0f)]
    [InlineData(40f)]
    [InlineData(135f)]
    [InlineData(270f)]
    public void Gorm_s_body_covers_the_floor_from_his_soles_to_his_head_as_wide_as_he_is(float degrees)
    {
        var turn = degrees * MathF.PI / 180f;
        var facing = new Vector3(MathF.Sin(turn), 0f, MathF.Cos(turn));
        var right = new Vector3(-facing.Z, 0f, facing.X);
        var at = new Vector3(12f, 0.5f, 9f);
        const float reach = 0.25f;
        const float step = 0.05f;

        Assert.True(GormCorpse.Behind > BodySizes.Gorm.Height * 0.9f, "Lying, he is about as long as he was tall.");
        Assert.True(GormCorpse.InFront < BodySizes.Gorm.Radius, "Lying, less of him points forward than standing.");
        Assert.True(GormCorpse.Covers(at, facing, at, reach));
        Assert.True(GormCorpse.Covers(at, facing, at - (facing * GormCorpse.Behind / 2f), reach));
        Assert.True(GormCorpse.Covers(at, facing, at - (facing * (GormCorpse.Behind + reach - step)), reach));
        Assert.False(GormCorpse.Covers(at, facing, at - (facing * (GormCorpse.Behind + reach + step)), reach));
        Assert.True(GormCorpse.Covers(at, facing, at + (facing * (GormCorpse.InFront + reach - step)), reach));
        Assert.False(GormCorpse.Covers(at, facing, at + (facing * (GormCorpse.InFront + reach + step)), reach));
        foreach (var side in new[] { -1f, 1f })
        {
            var beside = at - (facing * 1.5f);
            Assert.True(GormCorpse.Covers(at, facing, beside + (right * (side * (GormCorpse.HalfWidth + reach - step))), reach));
            Assert.False(GormCorpse.Covers(at, facing, beside + (right * (side * (GormCorpse.HalfWidth + reach + step))), reach));
        }

        Assert.False(GormCorpse.Covers(at, Vector3.Zero, at, reach));
    }

    /// <summary>
    /// Gorm dies with his face to a wall, a metre before him: the row before his feet is in the stone. Every piece turns
    /// round him - and none of them under his body, though that floor is open: to his sides.
    /// </summary>
    [Fact]
    public void With_a_wall_before_his_feet_gorm_s_loot_turns_to_his_sides_and_never_under_his_body()
    {
        string[] rows = ["...P...", ".......", "...#...", "...T...", ".......", ".......", "......."];
        var world = new GameWorld(LevelParser.Parse(string.Join('\n', rows)), 3, Tough);
        var gorm = world.Gorm!;
        var (at, facing) = (gorm.Position, gorm.Facing);
        Assert.Equal(-Vector3.UnitZ, facing);
        foreach (var side in new[] { -1f, 1f })
        {
            var before = BossLootPlacement.BesideHisFeet(at, facing, side);
            Assert.True(
                world.Level.CellAt(before + (facing * EquipmentDrop.BoxRadius)).IsSolid,
                "The row before his feet does not reach the wall - the test would prove nothing.");
        }

        gorm.TakeDamage(gorm.Health, []);
        var events = Run(world, PlayerInput.None, 2);

        Piece[] pieces =
        [
            new("piece", Assert.Single(events.OfType<EquipmentDropped>()).Position, EquipmentDrop.BoxRadius),
            new("vial", Assert.Single(events.OfType<PickupDropped>()).Position, BodySizes.Pickup.Radius),
            new("silver", Assert.Single(events.OfType<SilverDropped>()).Position, BodySizes.Pickup.Radius),
        ];
        foreach (var piece in pieces)
        {
            AssertClearOfHisBody(at, facing, piece);
            foreach (var (dx, dz) in new[] { (-1f, -1f), (-1f, 1f), (1f, -1f), (1f, 1f) })
            {
                var (x, z) = Level.ToGrid(piece.Position.X + (dx * piece.HalfWidth), piece.Position.Z + (dz * piece.HalfWidth));
                Assert.False(world.Level[x, z].IsSolid, $"A corner of the {piece.Name} at {piece.Position} lies in the wall.");
            }
        }

        // The piece to his right, the silver to his left - as before his feet.
        var right = new Vector3(-facing.Z, 0f, facing.X);
        Assert.True(Vector3.Dot(pieces[0].Position - at, right) > BodySizes.Gorm.Radius);
        Assert.True(Vector3.Dot(pieces[2].Position - at, right) < -BodySizes.Gorm.Radius);
    }

    /// <summary>
    /// The branch of <see cref="BossLootPlacement.FreePlace"/> the levels above never reach: a place on open floor, clear
    /// of every wall, but under his back. It is not free - the piece turns round him, as far from him as it was, to the
    /// first place his body does not cover. A place next to him stays as it is.
    /// </summary>
    [Theory]
    [InlineData(EquipmentDrop.BoxRadius)]
    [InlineData(BodySizes.Pickup.Radius)]
    public void A_place_on_open_floor_under_gorm_s_body_is_not_free_and_the_piece_turns_out_from_under_him(float halfWidth)
    {
        string[] rows = ["...P...", ".......", ".......", "...T...", ".......", ".......", "......."];
        var world = new GameWorld(LevelParser.Parse(string.Join('\n', rows)), 3, Tough);
        var (at, facing) = (world.Gorm!.Position, world.Gorm.Facing);
        var reach = halfWidth * MathF.Sqrt(2f);
        var under = at - (facing * (BodySizes.Gorm.Height / 2f));
        var beside = BossLootPlacement.BesideHisFeet(at, facing, 1f);
        Assert.True(GormCorpse.Covers(at, facing, under, reach), "The place is not under his body - the test would prove nothing.");

        var turned = BossLootPlacement.FreePlace(world.Level, null, under, halfWidth, reach, at, facing);

        Assert.False(GormCorpse.Covers(at, facing, turned, reach), $"The piece stayed under his body at {turned}.");
        Assert.Equal(Vector3.Distance(at, under), Vector3.Distance(at, turned), 0.001f);
        Assert.False(world.Level.CellAt(turned).IsSolid);
        Assert.Equal(beside, BossLootPlacement.FreePlace(world.Level, null, beside, halfWidth, reach, at, facing));
    }

    /// <summary>
    /// The last resorts: a boss room of a single cell, where the staircase rises too - no place round him is free. The
    /// silver lies where he stood, the piece just behind that, inside his radius: on floor, never in a wall.
    /// </summary>
    [Fact]
    public void With_no_free_place_round_him_gorm_s_silver_lies_where_he_stood_and_his_piece_just_behind()
    {
        // The hall of GormHallMap, with Gorm in row 6 instead of row 10.
        var rows = GormHallMap.Replace('T', '.').Split('\n');
        rows[6] = "#..T..#";
        var level = LevelParser.Parse(string.Join('\n', rows));
        var world = GormHallWorld(level, 5, Tough, inHall: cell => cell == (3, 6));
        var gorm = world.Gorm!;
        Assert.Equal(world.Level.CellCenter(3, 6), gorm.Position);
        Assert.Equal((3, 6), Stairs.CellIn(world.Rooms[1].Cells));

        gorm.TakeDamage(gorm.Health, []);
        var events = Run(world, PlayerInput.None, 2);

        Assert.Equal(gorm.Position, Assert.Single(events.OfType<SilverDropped>()).Position);
        var piece = Assert.Single(events.OfType<EquipmentDropped>()).Position;
        Assert.Equal(gorm.Position - (gorm.Facing * BossLootPlacement.UnderGormDistance), piece);

        // The vial as far before where he stood (review of PR #837: it used to stay in the wall before him).
        var vial = Assert.Single(events.OfType<PickupDropped>()).Position;
        Assert.Equal(gorm.Position + (gorm.Facing * BossLootPlacement.UnderGormDistance), vial);
        Assert.False(world.Level.CellAt(vial + (gorm.Facing * BodySizes.Pickup.Radius)).IsSolid);
        Assert.True(BossLootPlacement.UnderGormDistance < BodySizes.Gorm.Radius, "Only within his body's radius is the floor sure to be free of walls.");
    }

    // Fails if any part of Gorm's fallen body is above the piece's box.
    private static void AssertClearOfHisBody(Vector3 at, Vector3 facing, Piece piece) =>
        Assert.False(
            BodyIsAbove(at, facing, piece),
            $"Gorm's body (fell at {at}, facing {facing}) lies over the {piece.Name} at {piece.Position}.");

    // His standing cylinder, tipped back and lifted as his views draw him dead, sampled every 5 cm of height and every
    // 10° round: true if a sample is above the square of the piece.
    private static bool BodyIsAbove(Vector3 at, Vector3 facing, Piece piece)
    {
        var lying =
            Matrix4x4.CreateRotationX(-GormCorpse.FallAngle) *
            Matrix4x4.CreateTranslation(0f, GormCorpse.Lift, 0f) *
            Matrix4x4.CreateRotationY(MathF.Atan2(facing.X, facing.Z)) *
            Matrix4x4.CreateTranslation(at);
        for (var height = 0f; height <= BodySizes.Gorm.Height + 0.001f; height += 0.05f)
        {
            for (var degrees = 0; degrees < 360; degrees += 10)
            {
                var turn = degrees * MathF.PI / 180f;
                var standing = new Vector3(MathF.Sin(turn) * BodySizes.Gorm.Radius, height, MathF.Cos(turn) * BodySizes.Gorm.Radius);
                var point = Vector3.Transform(standing, lying);
                if (MathF.Abs(point.X - piece.Position.X) < piece.HalfWidth && MathF.Abs(point.Z - piece.Position.Z) < piece.HalfWidth)
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Turns the player's view (through the mouse, as in the game) to look at point.
    private static void LookAt(Player player, Vector3 point)
    {
        var to = point - player.EyePosition;
        var yaw = MathF.Atan2(to.X, to.Z);
        var pitch = MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length());
        var turn = MathF.IEEERemainder(player.View.YawRadians - yaw, MathF.Tau);
        player.Look(PlayerInput.None with
        {
            Look = new Vector2(turn, player.View.PitchRadians - pitch) / ControlSettings.MouseSensitivity,
        });
    }

    // Walks the player (turning towards it each tick) until they stand on spot, then lets them stop.
    private static void WalkTo(GameWorld world, Vector3 spot)
    {
        var player = world.Player;
        for (var tick = 0; new Vector2(spot.X - player.Position.X, spot.Z - player.Position.Z).Length() > 0.15f; tick++)
        {
            Assert.True(tick < 15 * Second, $"The player never got to {spot} (stuck at {player.Position}).");
            LookAt(player, spot with { Y = player.EyePosition.Y });
            world.Tick(Forward);
        }

        Run(world, PlayerInput.None, Second / 2);
    }
}
