using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The stronger ghoul is bigger in the game, not only in the picture (issue #851): its walking body, its shot bodies
/// (torso, head) and its reach grow with the picture. Everything runs tick by tick with <see cref="Balance.Default"/>.
/// </summary>
public class GhoulVariantBodyTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };
    private static readonly PlayerInput Back = PlayerInput.None with { Move = new Vector2(0f, -1f) };

    private static VariantBalance Standard => Balance.Default.Variants.Ghoul;

    /// <summary>Every ghoul is a variant, wherever it stands.</summary>
    private static readonly Balance AllVariants = Balance.Default with
    {
        Variants = new VariantsBalance { Ghoul = Standard with { MinDistance = 0, Chance = 1f, MaxChance = 1f } },
    };

    // From 16 m away the ray runs almost flat over the ghoul, so it passes close to the aimed point (as in GameWorldGhoulTests).
    private const string LongCorridor = "P\n.\n.\n.\n.\n.\n.\n.\nG";

    private static Ghoul OneGhoul(Balance balance) => new GameWorld(LevelParser.Parse("P\nG"), 1, balance).Ghouls[0];

    // ---- The numbers --------------------------------------------------------------------------------------------------

    [Fact]
    public void The_variants_bodies_are_the_body_factor_times_those_of_the_ordinary_ghoul()
    {
        var ordinary = OneGhoul(Balance.Default);
        var variant = OneGhoul(AllVariants);
        var factor = Standard.BodyFactor;

        Assert.Equal(ordinary.Body.Radius * factor, variant.Body.Radius, 5);
        Assert.Equal(ordinary.Body.Height * factor, variant.Body.Height, 5);
        for (var index = 0; index < 2; index++)
        {
            Assert.Equal(ordinary.ShotBodies[index].Radius * factor, variant.ShotBodies[index].Radius, 5);
            Assert.Equal(ordinary.ShotBodies[index].Height * factor, variant.ShotBodies[index].Height, 5);
            Assert.Equal((ordinary.ShotBodies[index].Position.Y - ordinary.Position.Y) * factor, variant.ShotBodies[index].Position.Y - variant.Position.Y, 5);
            Assert.Equal(
                FlatDistance(ordinary.ShotBodies[index].Position, ordinary.Position) * factor,
                FlatDistance(variant.ShotBodies[index].Position, variant.Position),
                5);
        }
    }

    [Fact]
    public void The_bodies_grow_with_the_picture_and_stay_slimmer_than_the_widest_figure()
    {
        // Picture and hit bodies are meant to fit: the standard values grow both the same. Gorm stays the widest figure,
        // so every gap that lets him through (BodySizes.WidestFigureDiameter) lets the variant through as well.
        var variant = OneGhoul(AllVariants);

        Assert.Equal(Standard.SizeFactor, Standard.BodyFactor);
        Assert.Equal(Standard.SizeFactor, variant.SizeScale);
        Assert.InRange(Standard.BodyFactor, 1.1f, 2f);
        Assert.True(2f * variant.Body.Radius < BodySizes.WidestFigureDiameter);
        Assert.True(variant.Body.Radius < BodySizes.Gorm.Radius);
    }

    [Fact]
    public void The_variants_reach_is_the_reach_factor_times_the_ordinary_ones()
    {
        // The reach has no property of its own: it shows in where a blow starts and where it still lands (tests below).
        Assert.InRange(Standard.ReachFactor, 1.1f, 2f);
        Assert.Equal(Standard.BodyFactor, Standard.ReachFactor);
    }

    // ---- Shots hit the bigger body ---------------------------------------------------------------------------------------

    [Fact]
    public void A_shot_just_beside_the_shoulder_misses_the_ordinary_ghoul_and_hits_the_variant()
    {
        var ordinary = new GameWorld(LevelParser.Parse(LongCorridor), 1, Balance.Default);
        var variant = new GameWorld(LevelParser.Parse(LongCorridor), 1, AllVariants);

        // The same point relative to each ghoul: just outside the ordinary torso (radius + 3 cm), at shoulder height.
        ShootAt(ordinary, OnGhoul(ordinary.Ghouls[0], BodySizes.Ghoul.TorsoForward, BodySizes.Ghoul.TorsoHeight - 0.1f, BodySizes.Ghoul.TorsoRadius + 0.03f));
        ShootAt(variant, OnGhoul(variant.Ghouls[0], BodySizes.Ghoul.TorsoForward, BodySizes.Ghoul.TorsoHeight - 0.1f, BodySizes.Ghoul.TorsoRadius + 0.03f));

        Assert.DoesNotContain(ordinary.Events, e => e is GhoulHit);
        Assert.Contains(variant.Events, e => e is GhoulHit { Critical: false });
        Assert.True(variant.Ghouls[0].Health < variant.Ghouls[0].MaxHealth);
    }

    [Fact]
    public void A_shot_just_above_the_ordinary_head_misses_it_but_is_a_headshot_on_the_variant()
    {
        var ordinary = new GameWorld(LevelParser.Parse(LongCorridor), 1, Balance.Default);
        var variant = new GameWorld(LevelParser.Parse(LongCorridor), 1, AllVariants);

        ShootAt(ordinary, OnGhoul(ordinary.Ghouls[0], BodySizes.Ghoul.HeadForward, BodySizes.Ghoul.HeadTop + 0.03f, 0f));
        ShootAt(variant, OnGhoul(variant.Ghouls[0], BodySizes.Ghoul.HeadForward, BodySizes.Ghoul.HeadTop + 0.03f, 0f));

        Assert.DoesNotContain(ordinary.Events, e => e is GhoulHit);
        Assert.Contains(variant.Events, e => e is GhoulHit { Critical: true });
    }

    [Fact]
    public void A_shot_just_above_the_variants_bigger_head_still_misses()
    {
        var variant = new GameWorld(LevelParser.Parse(LongCorridor), 1, AllVariants);
        var ghoul = variant.Ghouls[0];

        ShootAt(variant, OnGhoul(ghoul, BodySizes.Ghoul.HeadForward * Standard.BodyFactor, (BodySizes.Ghoul.HeadTop * Standard.BodyFactor) + 0.03f, 0f));

        Assert.DoesNotContain(variant.Events, e => e is GhoulHit);
        Assert.Equal(ghoul.MaxHealth, ghoul.Health);
    }

    [Fact]
    public void A_shot_at_the_variants_hump_hits_it_though_the_ordinary_ghoul_has_nothing_there()
    {
        var ordinary = new GameWorld(LevelParser.Parse(LongCorridor), 1, Balance.Default);
        var variant = new GameWorld(LevelParser.Parse(LongCorridor), 1, AllVariants);
        var middle = (BodySizes.Ghoul.TorsoHeight + BodySizes.Ghoul.HumpTop) / 2f;

        // Between the top of the torso and the top of the hump, beside the crest (outside the head's width), as far above the ordinary torso as the hump stands.
        ShootAt(ordinary, OnGhoul(ordinary.Ghouls[0], BodySizes.Ghoul.HumpForward, middle, 0.18f));
        ShootAt(variant, OnGhoul(variant.Ghouls[0], BodySizes.Ghoul.HumpForward * Standard.BodyFactor, middle * Standard.BodyFactor, 0.18f * Standard.BodyFactor));

        Assert.DoesNotContain(ordinary.Events, e => e is GhoulHit);
        Assert.Contains(variant.Events, e => e is GhoulHit { Critical: false });
    }

    [Fact]
    public void A_shot_above_the_variants_hump_misses_and_the_head_stays_its_highest_shot_body()
    {
        var variant = new GameWorld(LevelParser.Parse(LongCorridor), 1, AllVariants);
        var ghoul = variant.Ghouls[0];

        ShootAt(variant, OnGhoul(ghoul, BodySizes.Ghoul.HumpForward * Standard.BodyFactor, (BodySizes.Ghoul.HumpTop * Standard.BodyFactor) + 0.03f, 0f));

        Assert.DoesNotContain(variant.Events, e => e is GhoulHit);
        Assert.Equal(3, ghoul.ShotBodies.Count);
        var highest = ghoul.ShotBodies.MaxBy(body => body.Position.Y + body.Height)!;
        Assert.Equal(ghoul.ShotBodies[1], highest);
    }

    [Fact]
    public void The_head_zone_of_the_variant_sits_higher_and_further_forward_than_the_ordinary_ones()
    {
        var ordinary = new Ghoul(1, Vector3.Zero, Vector3.UnitX);
        var variant = new Ghoul(2, Vector3.Zero, Vector3.UnitX, Balance.Default, isVariant: true);
        var front = BodySizes.Ghoul.HeadForward * Standard.BodyFactor;
        var topHeight = BodySizes.Ghoul.HeadTop - BodySizes.Ghoul.HeadHeight;

        // Between the two lower edges of the head: already head on the ordinary ghoul, still body on the variant.
        var between = topHeight + (0.5f * (topHeight * (Standard.BodyFactor - 1f)));
        Assert.Equal(HitZone.Head, ordinary.ZoneAt(new Vector3(front, between, 0f)));
        Assert.Equal(HitZone.Body, variant.ZoneAt(new Vector3(front, between, 0f)));

        // Between the two half widths: body on the ordinary ghoul, head on the variant.
        var high = topHeight * Standard.BodyFactor;
        var narrow = BodySizes.Ghoul.HeadWidth / 2f;
        var wide = narrow * Standard.BodyFactor;
        var side = (narrow + wide) / 2f;
        Assert.Equal(HitZone.Body, ordinary.ZoneAt(new Vector3(front, high, side)));
        Assert.Equal(HitZone.Head, variant.ZoneAt(new Vector3(front, high, side)));
        Assert.Equal(HitZone.Body, variant.ZoneAt(new Vector3(front, high, wide + 0.02f)));
    }

    // ---- Emerging --------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_hidden_variant_sinks_by_its_whole_height()
    {
        var level = LevelParser.Parse("P\nG");
        var ordinary = OneGhoul(Balance.Default);
        var variant = OneGhoul(AllVariants);

        ((IEnemy)ordinary).HideAt(level, Vector3.Zero);
        ((IEnemy)variant).HideAt(level, Vector3.Zero);

        Assert.Equal(-ordinary.Body.Height, ordinary.ShownPosition.Y, 5);
        Assert.Equal(-variant.Body.Height, variant.ShownPosition.Y, 5);
        Assert.True(variant.ShownPosition.Y < ordinary.ShownPosition.Y);
    }

    // ---- Reach: the blow starts earlier and lands farther ------------------------------------------------------------------

    // The player stands in the second cell from the end of a long corridor, the ghoul in the last one: 2 m apart, which is
    // outside the ordinary ghoul's reach for a blow (1.6 m) but inside the variant's.
    private const string Hall = ".\n.\n.\n.\n.\nP\nG";

    [Fact]
    public void The_variant_draws_back_from_farther_away_than_the_ordinary_ghoul()
    {
        var ordinary = new GameWorld(LevelParser.Parse(Hall), 1, Balance.Default);
        var variant = new GameWorld(LevelParser.Parse(Hall), 1, AllVariants);
        ordinary.Ghouls[0].TakeDamage(1, []);
        variant.Ghouls[0].TakeDamage(1, []);
        var startDistance = FlatDistance(variant.Player.Position, variant.Ghouls[0].Position);
        Assert.InRange(startDistance, Balance.Default.Ghoul.AttackReach + 0.05f, Balance.Default.Ghoul.AttackReach * Standard.ReachFactor);

        var ordinaryDistance = DistanceAtWindUp(ordinary);
        var variantDistance = DistanceAtWindUp(variant);

        Assert.Equal(startDistance, variantDistance, 3);   // it did not have to move: it draws back at once
        Assert.True(ordinaryDistance <= Balance.Default.Ghoul.AttackReach + 0.001f);
        Assert.True(variantDistance > ordinaryDistance);
    }

    [Fact]
    public void A_blow_of_the_variant_lands_on_a_player_the_ordinary_ghoul_cannot_reach()
    {
        // The same walk away from the ghoul in both worlds, started the moment its blow begins; the blow lands when the
        // wind-up is over. Some walk ends between the two reaches.
        var found = new List<(int Ticks, float Ordinary, float Variant)>();
        for (var ticks = 0; ticks <= SimulationClock.SecondsToTicks(Balance.Default.Ghoul.WindUpTime); ticks++)
        {
            var (ordinaryHit, ordinaryDistance) = BlowAfterWalkingAway(Balance.Default, ticks);
            var (variantHit, variantDistance) = BlowAfterWalkingAway(AllVariants, ticks);
            if (variantHit && !ordinaryHit && variantDistance > Balance.Default.Ghoul.HitReach && ordinaryDistance > Balance.Default.Ghoul.HitReach)
            {
                found.Add((ticks, ordinaryDistance, variantDistance));
            }
        }

        Assert.NotEmpty(found);
    }

    [Fact]
    public void A_player_beyond_the_variants_longer_reach_is_not_hit_either()
    {
        var variantReach = Balance.Default.Ghoul.HitReach * Standard.ReachFactor;
        var maximum = SimulationClock.SecondsToTicks(Balance.Default.Ghoul.WindUpTime);

        var (hit, distance) = BlowAfterWalkingAway(AllVariants, maximum);

        Assert.True(distance > variantReach, $"The player has not got away far enough: {distance} m.");
        Assert.False(hit);
    }

    // ---- Narrow ways -------------------------------------------------------------------------------------------------------

    // A snake of one-cell paths (2 m wide, the width of every doorway and corridor), five turns to the player.
    private const string Snake = "P.###\n#.###\n#...#\n###.#\n###.G";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_ghoul_crawls_round_every_turn_of_a_narrow_way_and_draws_back_in_front_of_the_player(bool variant)
    {
        var world = new GameWorld(LevelParser.Parse(Snake), 1, variant ? AllVariants : Balance.Default);
        var ghoul = world.Ghouls[0];
        ghoul.TakeDamage(1, []);   // it never saw the player round the turns; being hit wakes it up
        Assert.Equal(variant, ghoul.IsVariant);

        var arrived = RunUntil(world, PlayerInput.None, 20 * Second, w => w.Events.Any(e => e is GhoulWindUp));

        Assert.True(arrived, "The ghoul got stuck on its way.");
        var reach = Balance.Default.Ghoul.AttackReach * (variant ? Standard.ReachFactor : 1f);
        Assert.True(FlatDistance(ghoul.Position, world.Player.Position) <= reach + 0.001f);
    }

    // The walking body (what the walls, columns and doorposts stop) is the one the shot bodies and the picture are built on:
    // a variant that walked with the ordinary radius would stick 12 cm into every wall it passes.

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_ghoul_never_comes_closer_to_a_wall_than_its_own_radius_on_its_way_round_the_turns(bool variant)
    {
        var level = LevelParser.Parse(Snake);
        var world = new GameWorld(level, 1, variant ? AllVariants : Balance.Default);
        var ghoul = world.Ghouls[0];
        ghoul.TakeDamage(1, []);
        Assert.Equal(variant, ghoul.IsVariant);

        var closest = float.MaxValue;
        for (var tick = 0; tick < 20 * Second && !world.Events.Any(e => e is GhoulWindUp); tick++)
        {
            world.Tick(PlayerInput.None);
            closest = MathF.Min(closest, ClearanceToWalls(level, ghoul.Position));
        }

        Assert.True(world.Events.Any(e => e is GhoulWindUp), "The ghoul never arrived.");
        Assert.True(closest >= ghoul.Body.Radius - 0.001f, $"The ghoul came {closest:0.000} m close to a wall; its radius is {ghoul.Body.Radius:0.000} m.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_gap_the_ordinary_ghoul_fits_under_stops_the_taller_variant(bool variant)
    {
        // One cell with a ceiling 1.15 m above the floor between the ghoul and the player: no real level has one, but it shows
        // that the body's height counts. 1.0 m (ordinary) fits under it, 1.3 m (variant) does not.
        var level = LevelParser.Parse("P.G").WithCells([(1, 0, new Cell(false, 0f, 1.15f))]);
        var world = new GameWorld(level, 1, variant ? AllVariants : Balance.Default);
        var ghoul = world.Ghouls[0];
        ghoul.TakeDamage(1, []);
        const float gapEnd = 2f * Level.CellSize;   // the gap is the middle cell, x from 2 m to 4 m; the ghoul starts east of it

        for (var tick = 0; tick < 6 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        if (variant)
        {
            Assert.True(ghoul.Position.X >= gapEnd + ghoul.Body.Radius - 0.001f, $"The variant is at x = {ghoul.Position.X:0.00} m: it went into the gap.");
        }
        else
        {
            Assert.True(ghoul.Position.X < gapEnd, $"The ordinary ghoul stayed at x = {ghoul.Position.X:0.00} m: it did not go into the gap.");
        }
    }

    // ---- The ordinary ghoul stays as it is -----------------------------------------------------------------------------------

    [Fact]
    public void The_ordinary_ghoul_keeps_every_size_it_had()
    {
        var ghoul = new Ghoul(1, new Vector3(2f, 0.5f, 3f), Vector3.UnitX);

        Assert.Equal(BodySizes.Ghoul.Radius, ghoul.Body.Radius);
        Assert.Equal(BodySizes.Ghoul.Height, ghoul.Body.Height);
        Assert.Equal(new Vector3(2f + BodySizes.Ghoul.TorsoForward, 0.5f, 3f), ghoul.ShotBodies[0].Position);
        Assert.Equal(BodySizes.Ghoul.TorsoRadius, ghoul.ShotBodies[0].Radius);
        Assert.Equal(BodySizes.Ghoul.TorsoHeight, ghoul.ShotBodies[0].Height);
        Assert.Equal(new Vector3(2f + BodySizes.Ghoul.HeadForward, 0.5f + (BodySizes.Ghoul.HeadTop - BodySizes.Ghoul.HeadHeight), 3f), ghoul.ShotBodies[1].Position);
        Assert.Equal(BodySizes.Ghoul.HeadRadius, ghoul.ShotBodies[1].Radius);
        Assert.Equal(BodySizes.Ghoul.HeadHeight, ghoul.ShotBodies[1].Height);
        Assert.Equal(1f, ghoul.SizeScale);
    }

    // ---- Helpers -------------------------------------------------------------------------------------------------------------

    /// <summary>Ticks until the ghoul draws back; returns how far from the player it stands then.</summary>
    private static float DistanceAtWindUp(GameWorld world)
    {
        Assert.True(RunUntil(world, PlayerInput.None, 5 * Second, w => w.Events.Any(e => e is GhoulWindUp)), "It never drew back.");
        return FlatDistance(world.Player.Position, world.Ghouls[0].Position);
    }

    /// <summary>
    /// The ghoul is hit once (so it wakes), draws back, the player walks away for <paramref name="ticks"/> ticks of the
    /// wind-up, then the blow comes. Returns whether it landed, and the distance between them when it came.
    /// </summary>
    private static (bool Hit, float Distance) BlowAfterWalkingAway(Balance balance, int ticks)
    {
        var world = new GameWorld(LevelParser.Parse(Hall), 1, balance);
        var ghoul = world.Ghouls[0];
        ghoul.TakeDamage(1, []);
        Assert.True(RunUntil(world, PlayerInput.None, 5 * Second, w => w.Events.Any(e => e is GhoulWindUp)), "It never drew back.");

        for (var tick = 0; tick < SimulationClock.SecondsToTicks(Balance.Default.Ghoul.WindUpTime) + 5; tick++)
        {
            world.Tick(tick < ticks ? Back : PlayerInput.None);
            if (world.Events.OfType<GhoulStruck>().FirstOrDefault() is { } blow)
            {
                return (blow.Hit, FlatDistance(world.Player.Position, ghoul.Position));
            }
        }

        throw new InvalidOperationException("The blow never came.");
    }

    /// <summary>The distance on the ground plane from <paramref name="point"/> to the nearest wall cell (outside the map counts as wall).</summary>
    private static float ClearanceToWalls(Level level, Vector3 point)
    {
        var (cellX, cellZ) = Level.ToGrid(point.X, point.Z);
        var closest = float.MaxValue;
        for (var x = cellX - 2; x <= cellX + 2; x++)
        {
            for (var z = cellZ - 2; z <= cellZ + 2; z++)
            {
                if (!level[x, z].IsSolid)
                {
                    continue;
                }

                var nearX = Math.Clamp(point.X, x * Level.CellSize, (x + 1) * Level.CellSize);
                var nearZ = Math.Clamp(point.Z, z * Level.CellSize, (z + 1) * Level.CellSize);
                closest = MathF.Min(closest, new Vector2(point.X - nearX, point.Z - nearZ).Length());
            }
        }

        return closest;
    }

    private static Vector3 OnGhoul(Ghoul ghoul, float forward, float up, float side) =>
        ghoul.Position + (ghoul.Facing * forward) + new Vector3(0f, up, 0f)
        + (new Vector3(ghoul.Facing.Z, 0f, -ghoul.Facing.X) * side);

    private static void ShootAt(GameWorld world, Vector3 point)
    {
        AimAt(world.Player, point);
        world.Tick(Shoot);
    }

    private static void AimAt(Player player, Vector3 point)
    {
        var direction = Vector3.Normalize(point - player.EyePosition);
        var pixels = new Vector2(
            -(MathF.Atan2(direction.X, direction.Z) - player.View.YawRadians) / ControlSettings.MouseSensitivity,
            -(MathF.Asin(direction.Y) - player.View.PitchRadians) / ControlSettings.MouseSensitivity);
        player.Look(PlayerInput.None with { Look = pixels });
    }
}
