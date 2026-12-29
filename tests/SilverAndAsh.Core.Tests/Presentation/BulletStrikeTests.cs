using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #858: the spark strike of a bullet in stone. The tests run the real motion scenes tick by tick (a shot from 0.35 m at
/// the wall, at an angle, into a corner, at the floor and the ceiling), take the real <see cref="BulletImpact"/> events and
/// follow the strike tick by tick as the game does (events read, then one step per tick).
/// </summary>
public class BulletStrikeTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));
    private static readonly string[] StrikeScenes = ["strike-wall-close", "strike-oblique", "strike-corner", "strike-floor", "strike-ceiling"];

    // Runs a scene as the game does: every tick the events go to the strikes first, then the frame's time passes.
    // The callback sees the world after every tick.
    private static BulletStrikes Run(string scene, Action<GameWorld, BulletStrikes, int>? afterTick = null)
    {
        var setup = MotionScenes.Find(scene)!.Build(new PhotoStudio(Templates, Balance.Default));
        var strikes = new BulletStrikes();
        var tick = 0;
        setup.Run(afterTick: () =>
        {
            foreach (var gameEvent in setup.World.Events)
            {
                strikes.OnEvent(gameEvent);
            }

            strikes.Step(SimulationClock.SecondsPerTick);
            afterTick?.Invoke(setup.World, strikes, tick++);
        });
        return strikes;
    }

    private static BulletImpact ImpactOf(string scene)
    {
        BulletImpact? impact = null;
        var setup = MotionScenes.Find(scene)!.Build(new PhotoStudio(Templates, Balance.Default));
        setup.Run(afterTick: () => impact ??= setup.World.Events.OfType<BulletImpact>().FirstOrDefault());
        return impact ?? throw new Xunit.Sdk.XunitException($"scene {scene} makes no bullet impact");
    }

    [Theory]
    [MemberData(nameof(Scenes))]
    public void A_real_shot_in_stone_makes_exactly_one_strike_at_the_place_of_the_hit(string scene)
    {
        var impact = ImpactOf(scene);
        var strikes = Run(scene);

        var strike = Assert.Single(strikes.Strikes);
        Assert.Equal(impact.Point, strike.Point);
        Assert.InRange(strike.Normal.Length(), 0.999f, 1.001f);
        Assert.True(Vector3.Dot(strike.Normal, impact.Normal) > 0.999f, "the strike stands on the surface the bullet hit");
    }

    // Issue #1443: the prop breaks, so a hole would hang in the air; the place is null, so a stake or a knife leaves none either.
    [Fact]
    public void A_shot_at_a_prop_makes_no_strike_and_leaves_no_mark()
    {
        var impact = ImpactOf(StrikeScenes[0]);
        var strikes = new BulletStrikes();

        Assert.Null(strikes.OnEvent(impact with { PropId = 3 }, [], static _ => new DrawnSurface()));
        Assert.Empty(strikes.Strikes);

        Assert.NotNull(strikes.OnEvent(impact, [], static _ => new DrawnSurface()));
        Assert.Single(strikes.Strikes);
    }

    public static TheoryData<string> Scenes() => [.. StrikeScenes];

    [Theory]
    [MemberData(nameof(Scenes))]
    public void Hole_and_flash_lie_on_the_surface_the_bullet_hit_for_wall_floor_and_ceiling(string scene)
    {
        var impact = ImpactOf(scene);
        var strike = new BulletStrike(impact.Point, impact.Normal, 1u);
        Span<StrikeSquare> hole = stackalloc StrikeSquare[BulletStrike.HoleSquareCount];
        Span<Vector3> corners = stackalloc Vector3[4];

        // Tick 1 shows the hole and (in tick 0) the flash.
        Assert.NotNull(strike.FlashLayer(0, impact.Point + (impact.Normal * 3f), corners));
        foreach (var corner in corners)
        {
            Assert.Equal(BulletStrike.FlashLift, Vector3.Dot(corner - impact.Point, impact.Normal), 1e-4f);
            // With plain numbers, not the constant: in front of the surface (a few millimetres to centimetres), never behind it.
            Assert.InRange(Vector3.Dot(corner - impact.Point, impact.Normal), 0.01f, 0.03f);
        }

        strike.Step(0f);
        strike.Step(SimulationClock.SecondsPerTick);
        Assert.Equal(BulletStrike.HoleSquareCount, strike.HoleSquares(hole));
        foreach (var square in hole)
        {
            var lift = Vector3.Dot(square.Centre - impact.Point, impact.Normal);
            Assert.InRange(lift, 0.007f, 0.014f);
            Assert.InRange(Math.Abs(Vector3.Dot(strike.Across, impact.Normal)), 0f, 1e-3f);
        }

        // The two axes on the surface stand across the normal and across each other.
        Assert.InRange(Math.Abs(Vector3.Dot(strike.Up, strike.Normal)), 0f, 1e-3f);
        Assert.InRange(Math.Abs(Vector3.Dot(strike.Up, strike.Across)), 0f, 1e-3f);
    }

    [Fact]
    public void The_scenes_hit_the_surfaces_they_are_named_for()
    {
        Assert.True(Math.Abs(ImpactOf("strike-wall-close").Normal.Y) < 0.01f, "straight at the wall: a wall");
        Assert.True(Math.Abs(ImpactOf("strike-oblique").Normal.Y) < 0.01f, "oblique: a wall");
        Assert.True(ImpactOf("strike-floor").Normal.Y > 0.99f, "down: the floor faces up");
        Assert.True(ImpactOf("strike-ceiling").Normal.Y < -0.99f, "up: the ceiling faces down");

        var oblique = ImpactOf("strike-oblique");
        var shot = MotionScenes.Find("strike-oblique")!.Build(new PhotoStudio(Templates, Balance.Default));
        ShotFired? fired = null;
        shot.Run(afterTick: () => fired ??= shot.World.Events.OfType<ShotFired>().FirstOrDefault());
        var cosine = Math.Abs(Vector3.Dot(Vector3.Normalize(fired!.Direction), oblique.Normal));
        Assert.InRange(cosine, 0.6f, 0.8f);   // 45 degrees: neither straight (1) nor grazing (0)
    }

    [Fact]
    public void The_strike_stays_where_it_was_made_whatever_the_player_does_afterwards()
    {
        // The real run: the oblique shot at the side wall (tick 30), then forty ticks of walking and sidestepping. The strike's place
        // does not depend on the player.
        var scene = MotionScenes.Find("strike-oblique")!.Build(new PhotoStudio(Templates, Balance.Default));
        var original = scene.Input!;
        var setup = scene with
        {
            Ticks = scene.Ticks + 40,
            Input = tick => original(tick) with { Move = tick > 31 ? new Vector2(1f, 1f) : Vector2.Zero },
        };
        var strikes = new BulletStrikes();
        var places = new List<(Vector3 Point, Vector3 Eye)>();
        setup.Run(afterTick: () =>
        {
            foreach (var gameEvent in setup.World.Events)
            {
                strikes.OnEvent(gameEvent);
            }

            strikes.Step(SimulationClock.SecondsPerTick);
            if (strikes.Strikes.Count == 1)
            {
                places.Add((strikes.Strikes[0].Point, setup.World.Player.Position));
            }
        });

        Assert.True(places.Count > 40);
        Assert.All(places, place => Assert.Equal(places[0].Point, place.Point));
        Assert.True(Vector3.Distance(places[0].Eye, places[^1].Eye) > 1f, "the player really walked");

        // The eyes of the same tick elsewhere give the same centres.
        var strike2 = new BulletStrike(new Vector3(3f, 1.5f, 2f), -Vector3.UnitX, 5u);
        strike2.Step(0f);
        for (var step = 0; step < 6; step++)
        {
            strike2.Step(SimulationClock.SecondsPerTick);
        }

        Span<StrikeSquare> near = stackalloc StrikeSquare[BulletStrike.ParticleCount];
        Span<StrikeSquare> far = stackalloc StrikeSquare[BulletStrike.ParticleCount];
        var nearCount = strike2.Squares(new Vector3(2.9f, 1.5f, 2f), near);
        var farCount = strike2.Squares(new Vector3(-9f, 1.5f, 12f), far);
        Assert.Equal(nearCount, farCount);
        Assert.True(nearCount > 5);
        for (var index = 0; index < nearCount; index++)
        {
            Assert.Equal(near[index].Centre, far[index].Centre);
        }
    }

    [Fact]
    public void The_time_curve_runs_tick_by_tick_flash_two_ticks_light_four_hole_until_719()
    {
        var strike = new BulletStrike(new Vector3(1f, 1f, 1f), -Vector3.UnitX, 7u);
        Span<Vector3> corners = stackalloc Vector3[4];
        Span<StrikeSquare> hole = stackalloc StrikeSquare[BulletStrike.HoleSquareCount];
        var eye = new Vector3(4f, 1f, 1f);
        float[] light = [0.75f, 0.45f, 0.20f, 0.07f];

        // The frame in which the strike is made is its tick 0: the first step does not count.
        strike.Step(SimulationClock.SecondsPerTick);
        Assert.Equal(0, strike.Tick);

        for (var tick = 0; tick <= BulletStrike.HoleLastTick + 1; tick++)
        {
            Assert.Equal(tick, strike.Tick);
            var expectedLight = tick < light.Length ? light[tick] : 0f;
            Assert.Equal(expectedLight, strike.LightStrength, 1e-6f);
            Assert.Equal(tick < BulletStrike.FlashTicks, strike.FlashLayer(0, eye, corners) is not null);
            Assert.Equal(tick == 0, strike.FlashLayer(1, eye, corners) is not null);
            Assert.Equal(tick >= BulletStrike.HoleFirstTick && tick <= BulletStrike.HoleLastTick, strike.HoleSquares(hole) > 0);
            Assert.Equal(tick <= BulletStrike.EffectLastTick, strike.IsActive);
            Assert.Equal(tick <= BulletStrike.HoleLastTick, strike.IsAlive);
            strike.Step(SimulationClock.SecondsPerTick);
        }
    }

    [Fact]
    public void The_hole_stays_twelve_seconds_and_is_then_taken_out_of_the_list()
    {
        var strikes = new BulletStrikes();
        strikes.OnEvent(new BulletImpact(new Vector3(1f, 1f, 1f), Vector3.UnitX));
        strikes.Step(SimulationClock.SecondsPerTick);   // tick 0
        for (var tick = 1; tick <= BulletStrike.HoleLastTick; tick++)
        {
            strikes.Step(SimulationClock.SecondsPerTick);
            Assert.Single(strikes.Strikes);
            Assert.True(strikes.Strikes[0].HasHole, $"the hole is there in tick {tick}");
        }

        strikes.Step(SimulationClock.SecondsPerTick);   // tick 720
        Assert.Empty(strikes.Strikes);
        Assert.Equal(720, SimulationClock.SecondsToTicks(12f));
    }

    [Fact]
    public void At_most_twenty_four_strikes_stand_and_the_oldest_makes_room()
    {
        var strikes = new BulletStrikes();
        for (var index = 0; index < BulletStrikes.MaxStrikes + 6; index++)
        {
            strikes.OnEvent(new BulletImpact(new Vector3(index, 1f, 0f), Vector3.UnitZ));
            Assert.True(strikes.Strikes.Count <= BulletStrikes.MaxStrikes);
        }

        Assert.Equal(BulletStrikes.MaxStrikes, strikes.Strikes.Count);
        Assert.Equal(6f, strikes.Strikes[0].Point.X);   // the first six are gone, the oldest left is number 7
        Assert.Equal(BulletStrikes.MaxStrikes + 5f, strikes.Strikes[^1].Point.X);
        Assert.Equal(24, BulletStrikes.MaxStrikes);
    }

    [Fact]
    public void The_real_pistol_in_a_long_run_never_holds_more_than_the_cap()
    {
        // A burst at the wall from the real scene, repeated by hand: events of the same real shot, many times.
        var impact = ImpactOf("strike-wall-close");
        var strikes = new BulletStrikes();
        for (var shot = 0; shot < 60; shot++)
        {
            strikes.OnEvent(impact);
            strikes.Step(SimulationClock.SecondsPerTick);
            Assert.InRange(strikes.Strikes.Count, 1, BulletStrikes.MaxStrikes);
        }
    }

    [Fact]
    public void A_stake_and_a_throwing_knife_make_no_strike_but_a_pistol_bullet_does()
    {
        Assert.False(BulletStrikes.Makes(WeaponKind.StakeCrossbow));
        Assert.False(BulletStrikes.Makes(WeaponKind.ThrowingKnives));
        Assert.True(BulletStrikes.Makes(WeaponKind.Pistol));

        var strikes = new BulletStrikes();
        strikes.OnEvent(new BulletImpact(Vector3.One, Vector3.UnitX, WeaponKind.StakeCrossbow));
        strikes.OnEvent(new BulletImpact(Vector3.One, Vector3.UnitX, WeaponKind.ThrowingKnives));
        Assert.Empty(strikes.Strikes);
        strikes.OnEvent(new BulletImpact(Vector3.One, Vector3.UnitX, WeaponKind.Pistol));
        Assert.Single(strikes.Strikes);
    }

    [Fact]
    public void Other_events_are_ignored()
    {
        var strikes = new BulletStrikes();
        strikes.OnEvent(new ShotFired(0, Vector3.Zero, Vector3.UnitZ, false, WeaponKind.Pistol));
        Assert.Empty(strikes.Strikes);
        Assert.Equal(0f, strikes.Light().Strength);
    }

    [Fact]
    public void A_normal_of_length_zero_falls_back_to_up_instead_of_breaking_the_strike()
    {
        var strike = new BulletStrike(Vector3.One, Vector3.Zero, 3u);
        Assert.Equal(Vector3.UnitY, strike.Normal);
        Assert.False(float.IsNaN(strike.Up.X) || float.IsNaN(strike.Across.X));
    }

    [Fact]
    public void A_strike_that_is_over_or_not_yet_there_gives_no_squares()
    {
        var strike = new BulletStrike(Vector3.One, Vector3.UnitX, 3u);
        Span<StrikeSquare> squares = stackalloc StrikeSquare[BulletStrike.ParticleCount];
        Span<StrikeSquare> hole = stackalloc StrikeSquare[BulletStrike.HoleSquareCount];
        Span<Vector3> corners = stackalloc Vector3[4];

        Assert.Equal(0, strike.HoleSquares(hole));                 // not yet: the hole comes in tick 1
        Assert.Null(strike.FlashLayer(2, Vector3.Zero, corners));  // there is no third layer
        Assert.Null(strike.FlashLayer(-1, Vector3.Zero, corners));

        for (var step = 0; step < 40; step++)
        {
            strike.Step(SimulationClock.SecondsPerTick);
        }

        Assert.Equal(0, strike.Squares(Vector3.Zero, squares));    // the sparks are gone after 30 ticks
        Assert.Null(strike.FlashLayer(0, Vector3.Zero, corners));
        Assert.True(strike.HasHole);                               // the hole stays
    }

    [Fact]
    public void The_same_seed_gives_the_same_strike_and_another_seed_another_one()
    {
        Span<StrikeSquare> first = stackalloc StrikeSquare[BulletStrike.ParticleCount];
        Span<StrikeSquare> second = stackalloc StrikeSquare[BulletStrike.ParticleCount];
        Span<StrikeSquare> other = stackalloc StrikeSquare[BulletStrike.ParticleCount];
        var eye = new Vector3(5f, 1f, 0f);
        static BulletStrike Make(uint seed)
        {
            var strike = new BulletStrike(new Vector3(1f, 1f, 0f), Vector3.UnitX, seed);
            strike.Step(0f);
            for (var step = 0; step < 5; step++)
            {
                strike.Step(SimulationClock.SecondsPerTick);
            }

            return strike;
        }

        var count = Make(9u).Squares(eye, first);
        Assert.Equal(count, Make(9u).Squares(eye, second));
        Assert.True(first[..count].SequenceEqual(second[..count]));
        Make(10u).Squares(eye, other);
        Assert.False(first[..count].SequenceEqual(other[..count]));

        Assert.Equal(BulletStrikes.SeedFor(Vector3.One, 4u), BulletStrikes.SeedFor(Vector3.One, 4u));
        Assert.NotEqual(BulletStrikes.SeedFor(Vector3.One, 4u), BulletStrikes.SeedFor(Vector3.One, 5u));
        Assert.NotEqual(BulletStrikes.SeedFor(Vector3.One, 4u), BulletStrikes.SeedFor(Vector3.UnitX, 4u));
    }

    [Fact]
    public void Sparks_dust_and_splinters_stay_above_the_surface_and_do_not_outlive_thirty_ticks()
    {
        Span<StrikeSquare> squares = stackalloc StrikeSquare[BulletStrike.ParticleCount];
        foreach (var normal in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.Normalize(new Vector3(1f, 0.2f, 0.4f)) })
        {
            var point = new Vector3(2f, 1.5f, 3f);
            var strike = new BulletStrike(point, normal, 11u);
            strike.Step(0f);
            var most = 0;
            for (var tick = 0; tick <= BulletStrike.EffectLastTick + 1; tick++)
            {
                var count = strike.Squares(point + (normal * 4f), squares);
                most = Math.Max(most, count);
                Assert.True(tick <= BulletStrike.EffectLastTick || count == 0, "nothing moves after the last tick");
                for (var index = 0; index < count; index++)
                {
                    Assert.True(Vector3.Dot(squares[index].Centre - point, normal) >= BulletStrike.SurfaceGap - 1e-4f, "a square sank into the stone");
                }

                strike.Step(SimulationClock.SecondsPerTick);
            }

            Assert.Equal(BulletStrike.ParticleCount, most);   // 9 sparks, 4 dust, 2 splinters, all there at the same time
        }
    }

    [Fact]
    public void The_light_dies_away_in_eighths_at_one_and_a_half_metres()
    {
        Assert.Equal(1f, BulletStrike.LightFall(0f));
        Assert.Equal(0.25f, BulletStrike.LightFall(0.75f));   // half of 1.5 m: (1 - 0.5)^2 = 0.25 = 2/8
        Assert.Equal(0f, BulletStrike.LightFall(1.5f));
        Assert.Equal(1.5f, BulletStrike.LightReach);
        Assert.Equal(0f, BulletStrike.LightFall(5f));
        Assert.Equal(1f, BulletStrike.LightFall(-1f));                               // nothing beyond 1
        for (var step = 0; step <= 30; step++)
        {
            var fall = BulletStrike.LightFall(step * BulletStrike.LightReach / 30f);
            Assert.Equal(fall, MathF.Round(fall * 8f) / 8f, 1e-6f);                   // always a whole number of eighths
        }

        Assert.Equal(0f, BulletStrike.LightStrengthAt(-1));
        Assert.Equal(0f, BulletStrike.LightStrengthAt(4));
    }

    [Fact]
    public void The_strongest_light_wins_and_it_stands_a_little_in_front_of_the_hit()
    {
        var strikes = new BulletStrikes();
        strikes.OnEvent(new BulletImpact(new Vector3(1f, 1f, 1f), Vector3.UnitX));
        strikes.Step(SimulationClock.SecondsPerTick);   // tick 0 of the first: 0.75
        strikes.Step(SimulationClock.SecondsPerTick);   // tick 1 of the first: 0.45
        strikes.OnEvent(new BulletImpact(new Vector3(9f, 1f, 1f), Vector3.UnitX));
        strikes.Step(SimulationClock.SecondsPerTick);   // the second is fresh (0.75), the first has tick 2 (0.20)

        var (position, strength) = strikes.Light();
        Assert.Equal(0.75f, strength, 1e-6f);
        Assert.Equal(new Vector3(9f + BulletStrike.LightLift, 1f, 1f), position);

        for (var step = 0; step < 4; step++)
        {
            strikes.Step(SimulationClock.SecondsPerTick);
        }

        Assert.Equal(0f, strikes.Light().Strength);
    }

    [Fact]
    public void Close_to_the_wall_the_squares_and_the_flash_are_held_back_so_that_no_block_grows()
    {
        // From 4 m nothing changes: the sizes of the probe stand.
        Assert.Equal(0.05f, BulletStrike.SquareSide(0.05f, 4f));
        Assert.Equal(1f, BulletStrike.FlashReduction(4f, 0.22f));

        // From 0.35 m a square is at most 3.5 % of the distance (12 pixels at 480 lines), the flash 11 %.
        Assert.Equal(0.35f * BulletStrike.MaxSquareShare, BulletStrike.SquareSide(0.16f, 0.35f), 1e-6f);
        Assert.Equal(0.35f * BulletStrike.MaxFlashShare, 0.22f * BulletStrike.FlashReduction(0.35f, 0.22f), 1e-6f);
        Assert.Equal(1f, BulletStrike.FlashReduction(1f, 0f));   // a flash of no width has nothing to reduce
    }

    [Fact]
    public void A_shot_from_035_metres_leaves_no_square_of_one_colour_in_the_real_scene()
    {
        // The real run of the scene. At the eye of the player the flash is a rhombus no wider than 11 % of 0.35 m and the hole
        // has several colours: the biggest square of one shade is the core, 0.03 m, a quarter of the plain mark's 0.12 m.
        BulletStrike? strike = null;
        var biggest = 0f;
        var widest = 0f;
        Run("strike-wall-close", (world, strikes, _) =>
        {
            if (strikes.Strikes.Count != 1)
            {
                return;
            }

            strike = strikes.Strikes[0];
            Span<StrikeSquare> hole = stackalloc StrikeSquare[BulletStrike.HoleSquareCount];
            var holeCount = strike.HoleSquares(hole);
            for (var index = 0; index < holeCount; index++)
            {
                biggest = Math.Max(biggest, hole[index].Size);
            }

            Span<Vector3> corners = stackalloc Vector3[4];
            for (var layer = 0; layer < 2; layer++)
            {
                if (strike.FlashLayer(layer, world.Player.EyePosition, corners) is not null)
                {
                    widest = Math.Max(widest, Vector3.Distance(corners[0], corners[2]));
                }
            }
        });

        Assert.NotNull(strike);
        Assert.Equal(0.030f, biggest, 1e-6f);
        Assert.True(biggest < 0.12f / 3f, "the hole's biggest square is far smaller than the old mark");
        Assert.InRange(widest, 0.01f, 2f * BulletStrike.MaxFlashShare * 0.6f);   // the eye is nearer than 0.6 m
    }

    [Fact]
    public void A_shot_from_035_metres_has_sparks_dust_and_splinters_no_bigger_than_a_fixed_size_in_every_tick()
    {
        // Fixed numbers, not the constant: the cap of the moving squares (3.5 % of the eye distance) is what keeps four dust
        // squares from standing before the eye as one block of the old mark's size (0.12 m).
        var biggest = 0f;
        var ticksWithSquares = 0;
        Run("strike-wall-close", (world, strikes, _) =>
        {
            if (strikes.Strikes.Count != 1)
            {
                return;
            }

            Span<StrikeSquare> squares = stackalloc StrikeSquare[BulletStrike.ParticleCount];
            var count = strikes.Strikes[0].Squares(world.Player.EyePosition, squares);
            ticksWithSquares += count > 0 ? 1 : 0;
            for (var index = 0; index < count; index++)
            {
                biggest = Math.Max(biggest, squares[index].Size);
                var distance = Vector3.Distance(world.Player.EyePosition, squares[index].Centre);
                Assert.True(squares[index].Size <= (0.036f * distance) + 1e-6f || squares[index].Size <= 0.0501f && distance > 1.4f,
                    $"a square of {squares[index].Size} m at {distance} m from the eye");
            }
        });

        Assert.True(ticksWithSquares >= 25, $"the squares were seen in {ticksWithSquares} ticks");
        Assert.InRange(biggest, 0.03f, 0.046f);   // measured in the run: 0.0440 m (a spark of 0.05 m held back at 1.26 m from the eye)
    }

    [Fact]
    public void The_hole_has_several_shades_and_is_turned_by_a_quarter_turn_from_the_seed()
    {
        Span<StrikeSquare> hole = stackalloc StrikeSquare[BulletStrike.HoleSquareCount];
        var shades = new HashSet<StrikeShade>();
        var turns = new HashSet<int>();
        for (uint seed = 0; seed < 40; seed++)
        {
            var strike = new BulletStrike(Vector3.Zero, Vector3.UnitZ, seed);
            strike.Step(0f);
            strike.Step(SimulationClock.SecondsPerTick);
            strike.HoleSquares(hole);
            foreach (var square in hole)
            {
                shades.Add(square.Shade);
            }

            turns.Add(strike.HoleTurn);
            Assert.InRange(strike.HoleTurn, 0, 3);
        }

        Assert.Equal(4, shades.Count);   // core, crack, edge, fleck
        Assert.Equal(4, turns.Count);
    }

    [Fact]
    public void Every_colour_of_the_strike_is_in_the_effect_colour_list_and_the_order_fits_the_enum()
    {
        Assert.Equal(Enum.GetValues<StrikeShade>().Length, BulletStrike.Colours.Count);
        foreach (var colour in BulletStrike.Colours)
        {
            Assert.Contains(EffectColours.All, entry => entry.Name == colour.Name && entry.Colour == colour.Colour);
        }

        Assert.Equal((238, 228, 160), BulletStrike.Colour(StrikeShade.SparkWhite));
        Assert.Equal((16, 11, 20), BulletStrike.Colour(StrikeShade.HoleCore));
    }

    [Fact]
    public void The_shader_has_the_strike_light_with_the_same_formula_in_both_branches()
    {
        var compact = string.Concat(File.ReadAllText(RepositoryFiles.Find("assets/shaders/level.fs")).Where(c => !char.IsWhiteSpace(c)));
        Assert.Contains("uniformvec4strikeLight;", compact, StringComparison.Ordinal);
        Assert.Contains("uniformfloatstrikeReach;", compact, StringComparison.Ordinal);
        Assert.Contains("floatfall=floor(left*left*8.0+0.5)/8.0;", compact, StringComparison.Ordinal);
        Assert.Contains("finalColor.rgb+=strikeGlow(surface*colDiffuse.rgb)*(1.0-fog);", compact, StringComparison.Ordinal);
        Assert.Contains("color+=strikeGlow(surface*colDiffuse.rgb)*(1.0-fog);", compact, StringComparison.Ordinal);
    }
}
