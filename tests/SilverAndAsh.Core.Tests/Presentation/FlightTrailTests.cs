using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #831: the trail behind flying things, and the way a flying knife is drawn on. The tests with a world drive
/// the game tick by tick and feed the trails as the view does - every event of the tick, then the things in flight -,
/// with the game's own speed and range. Where a way is built for a certain number of ricochets, the test sets that
/// number itself.
/// </summary>
public class FlightTrailTests
{
    private static readonly ThrownBalance Flight = Balance.Default.KnifeFlight;

    /// <summary>Metres a knife flies in one tick.</summary>
    private static readonly float Step = Flight.Speed * SimulationClock.SecondsPerTick;

    /// <summary>A hall of 10 x 10 m, the player in its middle, looking along +Z.</summary>
    private const string Hall = ".....\n.....\n..P..\n.....\n.....";

    private const float Near = 0.001f;

    private static readonly float[] Alphas = [0f, 0.25f, 0.5f, 0.75f, 1f];

    /// <summary>A look without a hand and without a clear start: the drawn way is the real one.</summary>
    private static readonly TrailLook Plain = new(
        Length: 3f, Width: 0.1f, Behind: 0f, Clear: 0f, Hand: Vector2.Zero, Converge: 0f, Red: 1, Green: 2, Blue: 3, Opacity: [200, 100, 50]);

    private static GameWorld World(string map, int ricochets)
    {
        var balance = Balance.Default with { KnifeFlight = Flight with { Ricochets = ricochets } };
        var world = new GameWorld(LevelParser.Parse(map), 1, balance);
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        return world;
    }

    private static void AimAt(GameWorld world, Vector3 point)
    {
        var player = world.Player;
        var direction = Vector3.Normalize(point - player.EyePosition);
        var pixels = new Vector2(
            -(MathF.Atan2(direction.X, direction.Z) - player.View.YawRadians) / ControlSettings.MouseSensitivity,
            -(MathF.Asin(direction.Y) - player.View.PitchRadians) / ControlSettings.MouseSensitivity);
        player.Look(PlayerInput.None with { Look = pixels });
    }

    /// <summary>One tick of the world and of the trails, in the order of the game: the events, then the knives in flight.</summary>
    private static List<GameEvent> Tick(GameWorld world, FlightTrails trails, bool shoot = false)
    {
        world.Tick(PlayerInput.None with { Shoot = shoot });
        foreach (var gameEvent in world.Events)
        {
            trails.OnEvent(gameEvent);
        }

        trails.Step(world.FlyingKnives);
        return [.. world.Events];
    }

    private static float DistanceToStretch(Vector3 point, Vector3 from, Vector3 to)
    {
        var along = to - from;
        var t = Math.Clamp(Vector3.Dot(point - from, along) / along.LengthSquared(), 0f, 1f);
        return Vector3.Distance(point, from + (along * t));
    }

    private static float DistanceToWay(Vector3 point, IReadOnlyList<Vector3> way) =>
        Enumerable.Range(1, way.Count - 1).Min(i => DistanceToStretch(point, way[i - 1], way[i]));

    // ---- the pure sums ---------------------------------------------------------------------------------------------

    [Fact]
    public void A_point_on_a_way_goes_over_every_corner_and_never_across_one()
    {
        Vector3[] way = [Vector3.Zero, new(0f, 0f, 2f), new(3f, 0f, 2f)];

        Assert.Equal(5f, FlightTrail.LengthOf(way), 4);
        Assert.Equal(new Vector3(0f, 0f, 1.5f), FlightTrail.PointAt(way, 1.5f));
        Assert.Equal(new Vector3(0f, 0f, 2f), FlightTrail.PointAt(way, 2f));
        Assert.Equal(new Vector3(1f, 0f, 2f), FlightTrail.PointAt(way, 3f));
        Assert.Equal(way[0], FlightTrail.PointAt(way, -1f));
        Assert.Equal(way[2], FlightTrail.PointAt(way, 9f));

        Assert.Equal(Vector3.UnitZ, FlightTrail.DirectionAt(way, 1.5f));
        Assert.Equal(Vector3.UnitZ, FlightTrail.DirectionAt(way, 2f));
        Assert.Equal(Vector3.UnitX, FlightTrail.DirectionAt(way, 2.5f));
        Assert.Equal(Vector3.UnitX, FlightTrail.DirectionAt(way, 9f));
        Assert.Null(FlightTrail.DirectionAt([Vector3.One], 0f));
    }

    [Fact]
    public void A_trail_is_a_row_of_pieces_in_fixed_steps_of_opacity_and_bends_where_the_way_does()
    {
        Vector3[] way = [Vector3.Zero, new(0f, 0f, 2f), new(3f, 0f, 2f)];

        // The thing is 1.5 m past the corner: the first piece (1 m) lies after it, the second across it, the third before it.
        var pieces = FlightTrail.Pieces(way, 3.5f, Plain);

        Assert.Equal(
            [
                new TrailPiece(new Vector3(0.5f, 0f, 2f), new Vector3(1.5f, 0f, 2f), 200),
                new TrailPiece(new Vector3(0f, 0f, 1.5f), new Vector3(0f, 0f, 2f), 100),
                new TrailPiece(new Vector3(0f, 0f, 2f), new Vector3(0.5f, 0f, 2f), 100),
                new TrailPiece(new Vector3(0f, 0f, 0.5f), new Vector3(0f, 0f, 1.5f), 50),
            ],
            pieces);
        Assert.Equal(Plain.Length, pieces.Sum(piece => Vector3.Distance(piece.From, piece.To)), 4);
    }

    [Fact]
    public void A_trail_leaves_the_thing_and_the_start_of_the_way_free_and_ends_where_the_way_does()
    {
        Vector3[] way = [Vector3.Zero, new(0f, 0f, 4f)];
        var look = Plain with { Behind = 0.5f, Clear = 1f };

        // In flight: from 0.5 m behind the thing back, but not onto the first metre.
        var flying = FlightTrail.Pieces(way, 3f, look);
        Assert.Equal(2.5f, flying.Max(piece => piece.To.Z), 4);
        Assert.Equal(1f, flying.Min(piece => piece.From.Z), 4);

        // The thing is gone and the head has run on beyond the end: the trail goes into the end and gets shorter.
        var ending = FlightTrail.Pieces(way, 5.5f, look);
        Assert.Equal(4f, ending.Max(piece => piece.To.Z), 4);
        Assert.Equal(2f, ending.Min(piece => piece.From.Z), 4);
        Assert.Empty(FlightTrail.Pieces(way, 4f + look.Behind + look.Length, look));
        Assert.Empty(FlightTrail.Pieces(way, 0.2f, look));
    }

    [Fact]
    public void The_looks_are_bands_with_a_few_hard_steps_each_fainter_than_the_one_before()
    {
        foreach (var look in (TrailLook[])[FlightTrail.Knife, FlightTrail.BloodBolt])
        {
            Assert.InRange(look.Opacity.Count, 2, 4);
            Assert.All(look.Opacity, opacity => Assert.InRange(opacity, (byte)1, (byte)254));
            Assert.True(look.Opacity.Zip(look.Opacity.Skip(1)).All(pair => pair.First > pair.Second), string.Join(" ", look.Opacity));
            Assert.InRange(look.Width, 0.01f, 0.08f);
            Assert.True(look.Length > 10f * look.Width);
        }

        // The knife's trail is pale, nearly white.
        Assert.True(Math.Min(FlightTrail.Knife.Red, Math.Min(FlightTrail.Knife.Green, FlightTrail.Knife.Blue)) > 200);
    }

    [Fact]
    public void The_box_of_a_piece_lies_along_it_with_its_middle_in_the_middle()
    {
        foreach (var to in (Vector3[])[new(1f, 2f, 3f), new(0f, 5f, 0f), new(0f, -5f, 0f), new(-2f, 0f, 0f)])
        {
            var piece = new TrailPiece(new Vector3(0.5f, 1f, -1f), to, 100);
            var box = FlightTrail.Box(piece);
            var half = Vector3.Distance(piece.From, piece.To) / 2f;

            Assert.True(Vector3.Distance(piece.From, Vector3.Transform(new Vector3(0f, 0f, -half), box)) < Near);
            Assert.True(Vector3.Distance(piece.To, Vector3.Transform(new Vector3(0f, 0f, half), box)) < Near);

            // No stretching and no shearing: the band keeps its width.
            var x = Vector3.TransformNormal(Vector3.UnitX, box);
            var y = Vector3.TransformNormal(Vector3.UnitY, box);
            var z = Vector3.TransformNormal(Vector3.UnitZ, box);
            Assert.Equal(1f, x.Length(), 4);
            Assert.Equal(1f, y.Length(), 4);
            Assert.Equal(0f, Vector3.Dot(x, y), 4);
            Assert.Equal(0f, Vector3.Dot(x, z), 4);
            Assert.Equal(0f, Vector3.Dot(y, z), 4);
        }
    }

    [Fact]
    public void Out_of_the_hand_the_drawn_way_begins_beside_and_below_the_real_one_and_meets_it()
    {
        var look = FlightTrail.Knife;
        var direction = Vector3.Normalize(new Vector3(0.4f, 0f, 1f));

        var start = FlightTrail.FromHand(look, direction, 0f);
        Assert.Equal(0f, Vector3.Dot(start, direction), 4);
        Assert.Equal(-look.Hand.Y, start.Y, 4);
        Assert.Equal(look.Hand.X, (start with { Y = 0f }).Length(), 4);

        Assert.True(Vector3.Distance(start / 2f, FlightTrail.FromHand(look, direction, look.Converge / 2f)) < Near);
        Assert.Equal(Vector3.Zero, FlightTrail.FromHand(look, direction, look.Converge));
        Assert.Equal(Vector3.Zero, FlightTrail.FromHand(look, direction, look.Converge + 3f));
        Assert.Equal(Vector3.Zero, FlightTrail.FromHand(FlightTrail.BloodBolt, direction, 0f));

        // Straight up there is no "beside" to take from the ground: still a finite offset across the throw.
        var up = FlightTrail.FromHand(look, Vector3.UnitY, 0f);
        Assert.True(float.IsFinite(up.Length()));
        Assert.Equal(0f, Vector3.Dot(up, Vector3.UnitY), 4);
    }

    // ---- tick by tick in the game ----------------------------------------------------------------------------------

    [Fact]
    public void In_the_tick_of_a_ricochet_the_knife_is_drawn_over_the_point_it_glanced_off_not_across_the_corner()
    {
        // The knife is thrown down a long corridor at the floor so that it meets it in the middle of a tick, half a
        // step beyond where its drawn way has come from the hand onto the real one.
        var world = World("P\n.\n.\n.\n.\n.\n.\n.\n.\n.", ricochets: 1);
        var eye = world.Player.EyePosition;
        var leg = (MathF.Ceiling(FlightTrail.Knife.Converge / Step) + 0.5f) * Step;
        var ahead = MathF.Sqrt((leg * leg) - (eye.Y * eye.Y));
        AimAt(world, new Vector3(eye.X, 0f, eye.Z + ahead));
        var thrown = world.Player.View.Forward;
        var trails = new FlightTrails(FlightTrail.Knife, FlightTrail.OfKnife);

        KnifeRicocheted? glanced = null;
        var before = Vector3.Zero;
        for (var tick = 0; tick < 40 && glanced is null; tick++)
        {
            before = world.FlyingKnives.Count == 1 ? trails.Head(world.FlyingKnives[0].Id, 1f)!.Value.Point : before;
            glanced = Tick(world, trails, shoot: tick == 0).OfType<KnifeRicocheted>().SingleOrDefault();
        }

        Assert.NotNull(glanced);
        var knife = Assert.Single(world.FlyingKnives);
        var corner = glanced.Point;

        // The straight line between the two ticks misses the corner by centimetres: the picture this issue is about.
        Assert.True(DistanceToStretch(corner, knife.PreviousPosition, knife.Position) > 0.03f);
        Assert.True(Vector3.Distance(before, knife.PreviousPosition) < Near);
        Assert.True(Vector3.Distance(knife.PreviousPosition, knife.Position) < Step - 0.01f);

        // The drawn knife stays on the two stretches of the way, and is at the corner when it has flown that far.
        Vector3[] way = [before, corner, knife.Position];
        foreach (var alpha in Alphas)
        {
            var head = trails.Head(knife.Id, alpha)!.Value;
            Assert.True(DistanceToWay(head.Point, way) < Near, $"alpha {alpha}: {head.Point} is off the way");
            Assert.True(head.Point.Y > -Near, $"alpha {alpha}: the knife is drawn under the floor");
        }

        var whole = FlightTrail.LengthOf(way);
        var atCorner = trails.Head(knife.Id, Vector3.Distance(before, corner) / whole)!.Value;
        Assert.True(Vector3.Distance(corner, atCorner.Point) < Near);
        Assert.True(Vector3.Distance(trails.Head(knife.Id, 0f)!.Value.Point, before) < Near);
        Assert.True(Vector3.Distance(trails.Head(knife.Id, 1f)!.Value.Point, knife.Position) < Near);

        // It points down before the corner and along its new flight after it.
        var into = trails.Head(knife.Id, 0.01f)!.Value.Direction;
        Assert.True(thrown.Y < -0.1f && Vector3.Distance(thrown, into) < 0.02f, $"thrown along {thrown}, drawn along {into}");
        var after = trails.Head(knife.Id, 0.99f)!.Value.Direction;
        Assert.True(Vector3.Distance(knife.Direction, after) < 0.02f, $"flies along {knife.Direction}, drawn along {after}");

        // What it still has to fly in this tick is counted along the way - so it turns with the way, not with the
        // shorter straight line.
        Assert.Equal(whole, trails.Head(knife.Id, 0f)!.Value.StillToFly, 3);
        Assert.Equal(Vector3.Distance(corner, knife.Position), atCorner.StillToFly, 3);
        Assert.Equal(0f, trails.Head(knife.Id, 1f)!.Value.StillToFly, 3);
        Assert.True(whole > Vector3.Distance(knife.PreviousPosition, knife.Position) + 0.01f);
    }

    [Fact]
    public void After_a_ricochet_the_trail_bends_at_the_point_the_knife_glanced_off()
    {
        var world = World(Hall, ricochets: 1);
        var eye = world.Player.EyePosition;
        AimAt(world, new Vector3(eye.X, 0f, eye.Z + 2.5f));
        var trails = new FlightTrails(FlightTrail.Knife, FlightTrail.OfKnife);

        KnifeRicocheted? glanced = null;
        for (var tick = 0; tick < 20 && glanced is null; tick++)
        {
            glanced = Tick(world, trails, shoot: tick == 0).OfType<KnifeRicocheted>().SingleOrDefault();
        }

        Assert.NotNull(glanced);
        Tick(world, trails);
        var knife = Assert.Single(world.FlyingKnives);
        var pieces = trails.Pieces(1f);

        // Pieces on both sides of the corner, meeting in it; before it they come down, after it they go up.
        var into = pieces.Where(piece => Vector3.Distance(piece.To, glanced.Point) < Near).ToList();
        var outOf = pieces.Where(piece => Vector3.Distance(piece.From, glanced.Point) < Near).ToList();
        Assert.Single(into);
        Assert.Single(outOf);
        Assert.True(into[0].From.Y > into[0].To.Y + 0.01f);
        Assert.True(outOf[0].To.Y > outOf[0].From.Y + 0.01f);
        Assert.All(pieces, piece => Assert.True(piece.From.Y > -Near && piece.To.Y > -Near));

        // After the corner the trail lies on the knife's real flight, and ends behind the knife.
        var lead = pieces.MinBy(piece => Vector3.Distance(piece.To, knife.Position));
        Assert.True(DistanceToStretch(lead.To, glanced.Point, knife.Position) < Near);
        Assert.Equal(FlightTrail.Knife.Behind, Vector3.Distance(lead.To, knife.Position), 3);
    }

    [Fact]
    public void A_straight_throw_comes_out_of_the_hand_meets_the_real_flight_and_its_trail_runs_out_in_the_real_point()
    {
        // Thrown level along +Z at the wall of the hall; this knife sticks in the first stone.
        var world = World(Hall, ricochets: 0);
        var eye = world.Player.EyePosition;
        var direction = world.Player.View.Forward;
        var look = FlightTrail.Knife;
        var trails = new FlightTrails(look, FlightTrail.OfKnife);

        KnifeStuck? stuck = null;
        var first = true;
        var longest = 0f;
        for (var tick = 0; tick < 60 && stuck is null; tick++)
        {
            stuck = Tick(world, trails, shoot: tick == 0).OfType<KnifeStuck>().SingleOrDefault();
            if (stuck is not null || world.FlyingKnives.Count == 0 || trails.Head(world.FlyingKnives[0].Id, 1f) is null)
            {
                continue;
            }

            var knife = world.FlyingKnives[0];
            if (first)
            {
                // The way begins in the hand: beside and below the eye, not before it.
                Assert.True(Vector3.Distance(eye + FlightTrail.FromHand(look, direction, 0f), trails.Head(knife.Id, 0f)!.Value.Point) < Near);
                first = false;
            }

            var flown = Vector3.Distance(eye, knife.Position);
            var head = trails.Head(knife.Id, 1f)!.Value;
            Assert.True(Vector3.Distance(knife.Position + FlightTrail.FromHand(look, direction, flown), head.Point) < Near);
            Assert.Equal(flown >= look.Converge, Vector3.Distance(knife.Position, head.Point) < 1e-5f);

            // Nothing of the trail on the first stretch before the thrower's eyes, and never more than its length.
            var pieces = trails.Pieces(1f);
            Assert.All(pieces, piece => Assert.True(Vector3.Dot(piece.From - eye, direction) > look.Clear - 0.05f));
            longest = MathF.Max(longest, pieces.Sum(piece => Vector3.Distance(piece.From, piece.To)));
            Assert.All(pieces, piece => Assert.Contains(piece.Opacity, look.Opacity));
        }

        Assert.NotNull(stuck);
        Assert.False(first);
        Assert.Equal(look.Length, longest, 2);
        Assert.Empty(world.FlyingKnives);
        Assert.Null(trails.Head(stuck.KnifeId, 1f));
        Assert.Equal(1, trails.Count);

        // The trail runs on into the point where the knife really sticks, gets shorter and is gone.
        Tick(world, trails);
        var left = trails.Pieces(1f).Sum(piece => Vector3.Distance(piece.From, piece.To));
        Assert.True(trails.Pieces(1f).Min(piece => Vector3.Distance(piece.To, stuck.Point)) < Near);
        Assert.InRange(left, 0.1f, look.Length - 0.1f);

        var ticks = 0;
        while (trails.Count > 0 && ticks < 60)
        {
            Tick(world, trails);
            var now = trails.Pieces(1f).Sum(piece => Vector3.Distance(piece.From, piece.To));
            Assert.True(now <= left + Near);
            left = now;
            ticks++;
        }

        Assert.Equal(0, trails.Count);
        Assert.InRange(ticks, 1, (int)MathF.Ceiling(look.Length / Step) + 1);
        Assert.Empty(trails.Pieces(0.5f));
    }

    [Fact]
    public void A_blood_bolt_draws_its_trail_straight_behind_it_into_the_wall()
    {
        // Wall cell from x = 6 m. Fired along +X, away from the player.
        var bolt = Balance.Default.BloodBolt;
        var world = new GameWorld(LevelParser.Parse("P..#"));
        var origin = new Vector3(1.5f, 1.2f, 1f);
        var fired = world.Fire(origin, Vector3.UnitX, bolt.Speed, bolt.Damage, bolt.Radius, bolt.LifeTime);
        var look = FlightTrail.BloodBolt;
        var trails = new FlightTrails(look, FlightTrail.OfBloodBolt);

        ProjectileImpact? impact = null;
        for (var tick = 0; tick < 120 && impact is null; tick++)
        {
            world.Tick(PlayerInput.None);
            foreach (var gameEvent in world.Events)
            {
                trails.OnEvent(gameEvent);
            }

            trails.Step(world.Projectiles);
            impact = world.Events.OfType<ProjectileImpact>().SingleOrDefault();
            if (impact is null)
            {
                // No hand: the bolt is drawn where it is, the trail behind it on its line.
                Assert.True(Vector3.Distance(fired.Position, trails.Head(fired.Id, 1f)!.Value.Point) < Near);
                Assert.All(trails.Pieces(1f), piece =>
                {
                    Assert.True(DistanceToStretch(piece.From, origin, fired.Position) < Near);
                    Assert.True(piece.To.X <= fired.Position.X - look.Behind + Near);
                });
            }
        }

        Assert.NotNull(impact);
        Assert.Null(trails.Head(fired.Id, 1f));
        Assert.Equal(1, trails.Count);

        // A tick later the trail has run on into the point of the impact.
        world.Tick(PlayerInput.None);
        trails.Step(world.Projectiles);
        Assert.Equal(impact.Point.X, trails.Pieces(1f).Max(piece => piece.To.X), 3);
    }

    // ---- the ways, fed by hand -------------------------------------------------------------------------------------

    [Fact]
    public void A_thing_that_is_gone_without_an_event_ends_where_it_was_and_only_its_own_events_bend_its_way()
    {
        var trails = new FlightTrails(Plain, FlightTrail.OfBloodBolt);
        trails.Step([(7, Vector3.Zero, new Vector3(0f, 0f, 1f))]);

        // An event of another bolt changes nothing for this one.
        trails.OnEvent(new ProjectileImpact(8, new Vector3(9f, 9f, 9f)));
        trails.Step([(7, new Vector3(0f, 0f, 1f), new Vector3(0f, 0f, 2f))]);
        Assert.Equal(new Vector3(0f, 0f, 2f), trails.Head(7, 1f)!.Value.Point);
        Assert.Equal(new Vector3(0f, 0f, 1.5f), trails.Head(7, 0.5f)!.Value.Point);

        trails.Step(Array.Empty<(int, Vector3, Vector3)>());
        Assert.Null(trails.Head(7, 1f));
        Assert.Equal(2f, trails.Pieces(1f).Max(piece => piece.To.Z), 4);

        // Each of the three kinds of end names the point.
        Assert.Equal(new TrailTurn(1, Vector3.One), FlightTrail.OfBloodBolt(new ProjectileImpact(1, Vector3.One)));
        Assert.Equal(new TrailTurn(2, Vector3.One), FlightTrail.OfBloodBolt(new ProjectileHitPlayer(2, 0, Vector3.One)));
        Assert.Equal(new TrailTurn(3, Vector3.One), FlightTrail.OfBloodBolt(new ProjectileParried(3, 0, Vector3.One)));
        Assert.Null(FlightTrail.OfBloodBolt(new KnifeStuck(1, 0, WeaponKind.ThrowingKnives, Vector3.One, Vector3.UnitZ)));
        Assert.Null(FlightTrail.OfKnife(new ProjectileImpact(1, Vector3.One)));
    }

    [Fact]
    public void A_new_thing_with_the_number_of_an_old_one_begins_its_own_way()
    {
        // A new world counts its things from 0 again: the knife of the next run is not the knife of the last one.
        var trails = new FlightTrails(Plain, FlightTrail.OfBloodBolt);
        trails.Step([(0, Vector3.Zero, new Vector3(0f, 0f, 1f))]);
        trails.Step([(0, new Vector3(0f, 0f, 1f), new Vector3(0f, 0f, 2f))]);

        var elsewhere = new Vector3(20f, 0f, 0f);
        trails.Step([(0, elsewhere, elsewhere + Vector3.UnitX)]);

        Assert.Equal(2, trails.Count);
        var head = trails.Head(0, 0f)!.Value;
        Assert.Equal(elsewhere, head.Point);
        Assert.Equal(Vector3.UnitX, head.Direction);
        Assert.DoesNotContain(trails.Pieces(1f), piece => piece.From.Z > Near && piece.To.X > 1f);
    }

    [Fact]
    public void Bolts_that_are_gone_but_still_listed_fly_no_further()
    {
        var bolt = Balance.Default.BloodBolt;
        var world = new GameWorld(LevelParser.Parse("P..#"));
        var fired = world.Fire(new Vector3(1.5f, 1.2f, 1f), Vector3.UnitX, bolt.Speed, bolt.Damage, bolt.Radius, bolt.LifeTime);
        var trails = new FlightTrails(FlightTrail.BloodBolt, FlightTrail.OfBloodBolt);
        world.Tick(PlayerInput.None);
        trails.Step(world.Projectiles);
        Assert.NotNull(trails.Head(fired.Id, 1f));

        fired.IsGone = true;
        trails.Step([fired]);

        Assert.Null(trails.Head(fired.Id, 1f));
    }
}
