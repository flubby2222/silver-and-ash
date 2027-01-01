using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1585: what stands solid in Gorm's hall holds up nobody - no player, not Gorm, whether he walks or charges, and
/// no ghoul. Measured in the hall as the game builds it, tick by tick.
/// </summary>
public class RoomFittingsWaysTests
{
    private const int Second = SimulationClock.TicksPerSecond;
    private const float Beside = 0.02f;

    /// <summary>A player who outlives any fight: what counts is who reaches them.</summary>
    private static readonly Balance Tough = Balance.Default with
    {
        Player = Balance.Default.Player with { MaxHealth = 1_000_000 },
    };

    private static readonly RoomTemplate Hall =
        RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")).Single(template => template.Kind == RoomKind.Boss && template.Fittings is not null);

    // As it is drawn, and mirrored and turned: no way may depend on the direction the ticks are reckoned in.
    private static readonly Lazy<GeneratedLevel[]> Halls = new(() =>
        [new RoomPreview(Hall).Build(1, Balance.Default), new RoomPreview(Hall.Mirrored().Rotated(1)).Build(2, Balance.Default)]);

    public static TheoryData<string, int> EnemiesInHalls => new()
    {
        { "Gorm", 0 }, { "Gorm", 1 }, { "ghoul", 0 }, { "ghoul", 1 },
    };

    [Fact]
    public void Coffins_barrels_rubble_and_consoles_are_solid_and_small_things_are_not()
    {
        // The barrels are no models since issue #1855 but props that break: round and in the way all the same.
        string[] solid = ["sarg", "truemmer_wand", "truemmer_ecke", "schalen_konsole"];
        var models = Halls.Value[0].Fittings.Models;
        var barrels = Halls.Value[0].Level.Props.Where(prop => prop.Kind == PropLibrary.Barrel).ToList();

        Assert.Equal(2, barrels.Count);
        Assert.All(barrels, barrel => Assert.True(barrel.Kind.BlocksWay));

        Assert.Equal(solid.Order(), models.Where(model => model.Body is not null).Select(model => model.Model).Distinct().Order());
        Assert.All(models, model => Assert.Equal(solid.Contains(model.Model), model.Body is not null));
    }

    [Theory]
    [MemberData(nameof(EnemiesInHalls))]
    public void An_enemy_comes_to_a_player_who_stands_at_any_solid_piece(string enemy, int hall)
    {
        var generated = Halls.Value[hall];
        var spots = Spots(generated.Level);
        Assert.True(spots.Count > 30, $"Only {spots.Count} spots - the test would prove nothing.");
        var gorm = generated.Level.BossPositions.Single();

        foreach (var spot in spots)
        {
            var world = Fight(generated, spot, enemy, gorm, Tough with { Gorm = Tough.Gorm with { NearRange = 0f, FarRange = 0f } });
            var health = world.Player.Health;

            var arrived = RunUntil(world, PlayerInput.None, 25 * Second, w => enemy == "Gorm"
                ? FlatDistance(Feet(w), w.Player.Position) <= w.Balance.Gorm.StopDistance + 0.1f
                : w.Player.Health < health);

            Assert.True(arrived, $"The {enemy} is stuck at {Feet(world)}, the player stands at {spot}.");
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Gorm_gets_free_again_after_he_charged_at_a_player_before_a_solid_piece(int hall)
    {
        var generated = Halls.Value[hall];
        var charges = 0;
        foreach (var spot in Spots(generated.Level))
        {
            var world = Fight(generated, spot, "Gorm", generated.Level.BossPositions.Single(), Tough);
            var gorm = Assert.IsType<Gorm>(Assert.Single(world.Enemies));
            gorm.BeginPhase2([]);
            var hits = 0;
            for (var tick = 0; tick < 30 * Second; tick++)
            {
                // Pushed away or not: the player goes back to the piece, so he comes to it again and again.
                if (tick % (5 * Second) == 0)
                {
                    world.Player.PlaceAt(spot);
                }

                var health = world.Player.Health;
                world.Tick(PlayerInput.None);
                charges += world.Events.OfType<GormChargeStarted>().Count();
                hits += world.Player.Health < health && tick > 15 * Second ? 1 : 0;
                Assert.False(CharacterCollision.Overlaps(world.Level, gorm.Position, BodySizes.Gorm.Radius), $"Gorm stands in something at {gorm.Position}.");
            }

            Assert.True(hits > 0, $"Gorm no longer reaches the player at {spot}: he stands at {gorm.Position}.");
        }

        Assert.True(charges > 20, $"Only {charges} charges - the test would prove nothing.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void No_place_of_the_hall_is_cut_off_by_its_fittings(int hall)
    {
        var level = Halls.Value[hall].Level;
        foreach (var radius in (float[])[BodySizes.Player.Radius, BodySizes.Gorm.Radius])
        {
            const float Step = 0.1f;
            var open = new HashSet<(int X, int Z)>();
            for (var x = 0; x * Step < level.Width * Level.CellSize; x++)
            {
                for (var z = 0; z * Step < level.Depth * Level.CellSize; z++)
                {
                    if (!CharacterCollision.Overlaps(level, new Vector3(x * Step, 0f, z * Step), radius))
                    {
                        open.Add((x, z));
                    }
                }
            }

            var gorm = level.BossPositions.Single();
            var start = ((int)MathF.Round(gorm.X / Step), (int)MathF.Round(gorm.Z / Step));
            var reached = new HashSet<(int X, int Z)> { start };
            var queue = new Queue<(int X, int Z)>([start]);
            while (queue.TryDequeue(out var at))
            {
                foreach (var next in ((int X, int Z)[])[(at.X + 1, at.Z), (at.X - 1, at.Z), (at.X, at.Z + 1), (at.X, at.Z - 1)])
                {
                    if (open.Contains(next) && reached.Add(next))
                    {
                        queue.Enqueue(next);
                    }
                }
            }

            Assert.True(open.Count > 40_000, "Hardly any open floor - the test would prove nothing.");
            Assert.Empty(open.Except(reached).Select(at => $"{at.X * Step}/{at.Z * Step} for radius {radius}"));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Nowhere_in_the_hall_does_a_player_get_ducked_under_something_too_low_to_stand(int hall)
    {
        // Issue #1758: ducked under the consoles of the bowls, Gorm's chain and hook went over a player's head. So in the room
        // of a boss a ducked body gets nowhere where it cannot stand up - on the floor and on whatever it can stand on.
        const float Step = 0.1f;
        const float Radius = BodySizes.Player.Radius;
        var level = Halls.Value[hall].Level;
        var (onTheFloor, higher, tooLow) = (0, 0, new List<Vector3>());
        for (var x = 0; x * Step < level.Width * Level.CellSize; x++)
        {
            for (var z = 0; z * Step < level.Depth * Level.CellSize; z++)
            {
                var place = new Vector3(x * Step, 0f, z * Step);
                if (level.CellAt(place).IsSolid)
                {
                    continue;
                }

                foreach (var feet in level.Solids.Select(solid => solid.TopUnder(place with { Y = level.CellAt(place).CeilingHeight }, Radius, 0f))
                    .Where(float.IsFinite).Append(0f).Distinct())
                {
                    var stands = place with { Y = feet };
                    if (CharacterCollision.Overlaps(level, stands, Radius, BodySizes.Player.DodgeHeight))
                    {
                        continue;
                    }

                    onTheFloor += feet == 0f ? 1 : 0;
                    higher += feet > 0f ? 1 : 0;
                    if (!CharacterCollision.HasRoomToStandUp(level, stands, Radius, BodySizes.Player.DodgeHeight, BodySizes.Player.Height))
                    {
                        tooLow.Add(stands);
                    }
                }
            }
        }

        Assert.True(onTheFloor > 40_000 && higher > 100, $"{onTheFloor} places on the floor, {higher} above - the test would prove nothing.");
        Assert.True(tooLow.Count == 0, $"{tooLow.Count} places a player gets to ducked only, for example {string.Join(", ", tooLow.Take(5))}");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void A_player_walks_away_from_every_solid_piece(int hall)
    {
        var generated = Halls.Value[hall];
        var middle = Middle(generated.Level);
        foreach (var spot in Spots(generated.Level))
        {
            var world = Fight(generated, spot, null, middle, Tough);
            Assert.False(CharacterCollision.Overlaps(world.Level, spot, BodySizes.Player.Radius));

            var free = false;
            foreach (var way in (Vector2[])[Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY])
            {
                world.Player.PlaceAt(spot);
                RunTicks(world, PlayerInput.None with { Move = way }, Second);
                free |= FlatDistance(world.Player.Position, spot) > 2f;
            }

            Assert.True(free, $"No way leads away from {spot}.");
        }
    }

    [Fact]
    public void An_enemy_goes_round_solid_pieces_in_the_middle_of_a_room_as_round_props()
    {
        // Three slabs as high as a man in a U between the ghoul and the player, once of the fittings and once as props.
        const string Room = "####+####\n#.......#\n#.......#\n#.......#\n#.......#\n#.......#\n#..GG...#\n#.......#\n#########";
        const string Pieces = "body slab box -1.9 -0.4 1.9 0.4 0 1.9\nmodel slab 9 0 9 0\nmodel slab 7 0 7 90\nmodel slab 11 0 7 90";
        var template = RoomTemplateParser.Parse(Room, RoomKind.Combat, "combat/test.txt");
        var bare = new RoomPreview(template).Build(1, Balance.Default);
        var fitted = new RoomPreview(template.WithFittings(RoomFittingsParser.Parse(Pieces, "combat/test.fittings", template, _ => true)))
            .Build(1, Balance.Default);
        var solids = fitted.Level.Solids.OfType<FittingSolid>().Select(solid => solid.Shape).ToList();
        Assert.Equal(3, solids.Count);

        var player = new Vector3(11f, 0f, 14.5f);
        var ghoul = new Vector3(11f, 0f, 7f);
        var byFittings = Fight(fitted, player, "ghoul", ghoul, Tough);
        var byProps = Fight(bare with { Level = bare.Level.WithProps(solids) }, player, "ghoul", ghoul, Tough);
        var health = byFittings.Player.Health;
        for (var tick = 0; tick < 15 * Second; tick++)
        {
            byFittings.Tick(PlayerInput.None);
            byProps.Tick(PlayerInput.None);
            Assert.True(Vector3.Distance(Feet(byProps), Feet(byFittings)) < 0.001f, $"Tick {tick}: {Feet(byProps)} round props, {Feet(byFittings)} round fittings.");
        }

        Assert.True(byFittings.Player.Health < health, $"The ghoul is stuck at {Feet(byFittings)}.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Wherever_gorm_falls_in_the_hall_his_loot_lies_in_no_solid_piece(int hall)
    {
        const int Facings = 8;
        var generated = Halls.Value[hall];
        var level = generated.Level;
        var cells = generated.Rooms.Single(room => room.Kind == RoomKind.Boss).FloorCells.ToHashSet();
        var solids = level.Solids.OfType<FittingSolid>().Select(solid => solid.Shape).Concat(level.Props).ToList();
        var atAPiece = 0;
        for (var x = 1f; x < level.Width * Level.CellSize; x++)
        {
            for (var z = 1f; z < level.Depth * Level.CellSize; z++)
            {
                var gorm = new Vector3(x, 0f, z);
                if (!cells.Contains(Level.ToGrid(x, z)) || CharacterCollision.Overlaps(level, gorm, BodySizes.Gorm.Radius))
                {
                    continue;
                }

                atAPiece += solids.Any(solid => Gap(solid.Ground, gorm) < BossLootPlacement.ToHisSide) ? Facings : 0;
                for (var step = 0; step < Facings; step++)
                {
                    var turn = step * MathF.Tau / Facings;
                    var facing = new Vector3(MathF.Sin(turn), 0f, MathF.Cos(turn));
                    var places = BossLootPlacement.Places(level, cells, gorm, facing, Balance.Default.Gorm.VialDistance);
                    foreach (var (place, halfWidth) in ((Vector3, float)[])
                        [(places.Equipment, EquipmentDrop.BoxRadius), (places.SecondEquipment, EquipmentDrop.BoxRadius),
                            (places.Vial, BodySizes.Pickup.Radius), (places.Silver, BodySizes.Pickup.Radius)])
                    {
                        Assert.All(solids, solid => Assert.False(
                            LiesIn(solid, place, halfWidth - 0.001f), $"Gorm at {gorm} facing {facing}: a piece at {place} lies in the {solid.Kind.Name} at {solid.Ground}."));
                    }
                }
            }
        }

        Assert.True(atAPiece > 500, $"Only {atAPiece} cases at a solid piece - the test would prove nothing.");
    }

    // ---- Helpers ------------------------------------------------------------------------------------------------------

    /// <summary>Where a player can stand right at a solid piece: at the middle of its sides and at its corners.</summary>
    private static List<Vector3> Spots(Level level)
    {
        var reach = BodySizes.Player.Radius + Beside;
        var spots = new List<Vector3>();
        foreach (var ground in level.Solids.OfType<FittingSolid>().Select(solid => solid.Shape).Concat(level.Props).Select(solid => solid.Ground))
        {
            var middle = (ground.Min + ground.Max) / 2f;
            foreach (var x in (float[])[ground.Min.X - reach, middle.X, ground.Max.X + reach])
            {
                foreach (var z in (float[])[ground.Min.Y - reach, middle.Y, ground.Max.Y + reach])
                {
                    var spot = new Vector3(x, 0f, z);
                    if (!CharacterCollision.Overlaps(level, spot, BodySizes.Player.Radius))
                    {
                        spots.Add(spot);
                    }
                }
            }
        }

        return spots;
    }

    private static GameWorld Fight(GeneratedLevel generated, Vector3 player, string? enemy, Vector3 at, Balance balance)
    {
        (int X, int Z)[] start = [Level.ToGrid(at.X, at.Z)];
        (int X, int Z)[] none = [];
        var level = generated.Level.WithEnemies(
            enemy == "ghoul" ? start : none, none, enemy == "Gorm" ? start : none, none);
        var world = new GameWorld(level, balance: balance);
        world.Player.PlaceAt(player);
        if (enemy is not null)
        {
            Assert.Single(world.Enemies).TakeDamage(1, []);
        }

        return world;
    }

    // Whether the square of a piece reaches into a solid: a box, or the circle within its ground.
    private static bool LiesIn(Prop solid, Vector3 place, float halfWidth)
    {
        if (!solid.Kind.Body.IsRound)
        {
            return Gap(solid.Ground, place) < halfWidth;
        }

        var middle = (solid.Ground.Min + solid.Ground.Max) / 2f;
        var piece = new Vector2(place.X, place.Z);
        var nearest = Vector2.Clamp(middle, piece - new Vector2(halfWidth), piece + new Vector2(halfWidth));
        return Vector2.Distance(nearest, middle) < (solid.Ground.Max.X - solid.Ground.Min.X) / 2f;
    }

    // How far a point lies outside a rectangle, along the axis it lies farther outside on.
    private static float Gap(GroundBox ground, Vector3 at) => MathF.Max(
        MathF.Max(ground.Min.X - at.X, at.X - ground.Max.X), MathF.Max(ground.Min.Y - at.Z, at.Z - ground.Max.Y));

    private static Vector3 Feet(GameWorld world) => Assert.Single(world.Enemies).ShownPosition;

    private static Vector3 Middle(Level level) => new(level.Width * Level.CellSize / 2f, 0f, level.Depth * Level.CellSize / 2f);
}
