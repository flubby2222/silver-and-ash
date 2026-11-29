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

    /// <summary>A corridor 2 m wide and 20 m long, the player at its near end, looking along +Z: the side walls are 1 m away.</summary>
    private const string Corridor = "P\n.\n.\n.\n.\n.\n.\n.\n.\n.";

    /// <summary>The corridor with a training dummy 4 m ahead of the player.</summary>
    private const string DummyAhead = "P\n.\nD\n.\n.\n.\n.\n.\n.\n.";

    /// <summary>The game's speed and two the balancing might choose: slower and faster.</summary>
    public static TheoryData<float> Speeds() => [Flight.Speed, 21f, 45f];

    private static GameWorld World(string map, int ricochets, float? speed = null)
    {
        var balance = Balance.Default with { KnifeFlight = Flight with { Ricochets = ricochets, Speed = speed ?? Flight.Speed } };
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

        trails.Step(world.FlyingKnives, world.Level, world.Targets);
        return [.. world.Events];
    }

    /// <summary>
    /// Where a knife thrown from <paramref name="eye"/> along <paramref name="direction"/> is drawn when it really is
    /// <paramref name="metres"/> along that line, if its run out of the hand ends after <paramref name="run"/> metres:
    /// beside the line by what is left of the hand's offset, on it from the end of the run on.
    /// </summary>
    private static Vector3 DrawnAt(Vector3 eye, Vector3 direction, float metres, float run) =>
        eye + (direction * metres) + (FlightTrail.FromHand(FlightTrail.Knife, direction) * MathF.Max(0f, 1f - (metres / run)));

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
    public void Out_of_the_hand_a_thing_begins_beside_and_below_its_real_way()
    {
        var look = FlightTrail.Knife;
        var direction = Vector3.Normalize(new Vector3(0.4f, 0f, 1f));

        var start = FlightTrail.FromHand(look, direction);
        Assert.Equal(0f, Vector3.Dot(start, direction), 4);
        Assert.Equal(-look.Hand.Y, start.Y, 4);
        Assert.Equal(look.Hand.X, (start with { Y = 0f }).Length(), 4);

        Assert.Equal(Vector3.Zero, FlightTrail.FromHand(FlightTrail.BloodBolt, direction));

        // Straight up there is no "beside" to take from the ground: still a finite offset across the throw.
        var up = FlightTrail.FromHand(look, Vector3.UnitY);
        Assert.True(float.IsFinite(up.Length()));
        Assert.Equal(0f, Vector3.Dot(up, Vector3.UnitY), 4);
    }

    // ---- tick by tick in the game ----------------------------------------------------------------------------------

    [Fact]
    public void In_the_tick_of_a_ricochet_the_knife_is_drawn_over_the_point_it_glanced_off_not_across_the_corner()
    {
        // The knife is thrown down a long corridor at the floor so that it meets it in the middle of a tick, a good
        // 6 m away.
        var world = World(Corridor, ricochets: 1);
        var eye = world.Player.EyePosition;
        var leg = (MathF.Ceiling(6f / Step) + 0.5f) * Step;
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

    [Theory]
    [MemberData(nameof(Speeds))]
    public void After_a_ricochet_the_trail_bends_at_the_point_the_knife_glanced_off(float speed)
    {
        var world = World(Hall, ricochets: 1, speed);
        var eye = world.Player.EyePosition;
        AimAt(world, new Vector3(eye.X, 0f, eye.Z + 2.5f));
        var thrown = world.Player.View.Forward;
        var look = FlightTrail.Knife;
        var trails = new FlightTrails(look, FlightTrail.OfKnife);

        KnifeRicocheted? glanced = null;
        for (var tick = 0; tick < 20 && glanced is null; tick++)
        {
            glanced = Tick(world, trails, shoot: tick == 0).OfType<KnifeRicocheted>().SingleOrDefault();
        }

        Assert.NotNull(glanced);

        // On until the trail lies across the corner: its front is past it, its end still before it. How many ticks
        // that takes depends on the speed - the knife may be anywhere on its step when it glances off.
        var knife = Assert.Single(world.FlyingKnives);
        var past = Vector3.Distance(glanced.Point, knife.Position);
        for (var tick = 0; tick < 20 && past < look.Behind + 0.05f; tick++)
        {
            Tick(world, trails);
            knife = Assert.Single(world.FlyingKnives);
            past = Vector3.Distance(glanced.Point, knife.Position);
        }

        Assert.InRange(past, look.Behind + 0.05f, look.Behind + look.Length - 0.05f);
        var pieces = trails.Pieces(1f);

        // Pieces on both sides of the corner, meeting in it; before it they come down, after it they go up.
        var into = pieces.Where(piece => Vector3.Distance(piece.To, glanced.Point) < Near).ToList();
        var outOf = pieces.Where(piece => Vector3.Distance(piece.From, glanced.Point) < Near).ToList();
        Assert.Single(into);
        Assert.Single(outOf);
        // Wherever in a piece the corner lies: the trail comes into it along the knife's run out of the hand - the
        // floor is nearer than that run is long, so it ends in the corner - and leaves it along the new flight.
        Assert.True(Vector3.Distance(eye, glanced.Point) < look.Converge);
        var run = Vector3.Normalize(glanced.Point - (eye + FlightTrail.FromHand(look, thrown)));
        var down = Vector3.Normalize(into[0].To - into[0].From);
        var up = Vector3.Normalize(outOf[0].To - outOf[0].From);
        Assert.True(thrown.Y < -0.1f && run.Y < -0.1f && Vector3.Distance(run, down) < 0.02f, $"thrown along {thrown}, out of the hand along {run}, the trail comes in along {down}");
        Assert.True(knife.Direction.Y > 0.1f && Vector3.Distance(knife.Direction, up) < 0.02f, $"flies along {knife.Direction}, the trail goes out along {up}");
        Assert.All(pieces, piece => Assert.True(piece.From.Y > -Near && piece.To.Y > -Near));

        // After the corner the trail lies on the knife's real flight, and ends behind the knife.
        var lead = pieces.MinBy(piece => Vector3.Distance(piece.To, knife.Position));
        Assert.True(DistanceToStretch(lead.To, glanced.Point, knife.Position) < Near);
        Assert.Equal(FlightTrail.Knife.Behind, Vector3.Distance(lead.To, knife.Position), 3);
    }

    [Theory]
    [InlineData(Hall, false)]
    [InlineData(DummyAhead, true)]
    public void A_straight_throw_is_drawn_in_one_line_from_the_hand_into_the_point_where_it_really_sticks(string map, bool inDummy)
    {
        // Thrown level at the wall of the hall, or at the dummy in the corridor; this knife sticks in the first stone.
        var world = World(map, ricochets: 0);
        if (inDummy)
        {
            AimAt(world, world.Dummies.Single().Body.Position + new Vector3(0f, 1f, 0f));
        }

        var eye = world.Player.EyePosition;
        var direction = world.Player.View.Forward;
        var look = FlightTrail.Knife;
        var hand = FlightTrail.FromHand(look, direction);
        Assert.True(hand.Length() > 0.1f);
        var trails = new FlightTrails(look, FlightTrail.OfKnife);

        KnifeStuck? stuck = null;
        var drawn = new List<(float Metres, Vector3 Point, Vector3 Direction)>();
        var trail = new List<TrailPiece>();
        var longest = 0f;
        for (var tick = 0; tick < 60 && stuck is null; tick++)
        {
            stuck = Tick(world, trails, shoot: tick == 0).OfType<KnifeStuck>().SingleOrDefault();
            if (stuck is not null || world.FlyingKnives.Count == 0 || trails.Head(world.FlyingKnives[0].Id, 1f) is null)
            {
                continue;
            }

            // Where the knife really is all the way between two ticks, and where it is drawn then.
            var knife = world.FlyingKnives[0];
            foreach (var alpha in Alphas)
            {
                var head = trails.Head(knife.Id, alpha)!.Value;
                drawn.Add((Vector3.Distance(eye, Vector3.Lerp(knife.PreviousPosition, knife.Position, alpha)), head.Point, head.Direction));
            }

            // Nothing of the trail on the first stretch before the thrower's eyes, and never more than its length.
            var pieces = trails.Pieces(1f);
            Assert.All(pieces, piece => Assert.True(Vector3.Dot(piece.From - eye, direction) > look.Clear - Near));
            trail.AddRange(pieces);
            longest = MathF.Max(longest, pieces.Sum(piece => Vector3.Distance(piece.From, piece.To)));
            Assert.All(pieces, piece => Assert.Contains(piece.Opacity, look.Opacity));
        }

        Assert.NotNull(stuck);
        Assert.Equal(inDummy, stuck.TargetId is not null);

        // It sticks nearer than the run out of the hand is long at most, after several ticks of flight.
        var whole = Vector3.Distance(eye, stuck.Point);
        Assert.InRange(whole, 2f * Step, look.Converge - Step);
        Assert.True(drawn.Count >= 2 * Alphas.Length);

        // The knife begins in the hand - beside and below the eye, not before it - and is drawn on one straight line
        // from there into the point where it really sticks, pointing along that line: no bend, no step to the side.
        Assert.True(Vector3.Distance(eye + hand, drawn[0].Point) < Near);
        var along = Vector3.Normalize(stuck.Point - (eye + hand));
        Assert.All(drawn, at =>
        {
            Assert.True(Vector3.Distance(DrawnAt(eye, direction, at.Metres, whole), at.Point) < Near, $"{at.Metres} m: drawn at {at.Point}");
            Assert.True(Vector3.Distance(along, at.Direction) < Near, $"{at.Metres} m: drawn along {at.Direction}, not {along}");
        });

        // So is its trail.
        Assert.NotEmpty(trail);
        Assert.All(trail, piece => Assert.True(
            DistanceToStretch(piece.From, eye + hand, stuck.Point) < Near && DistanceToStretch(piece.To, eye + hand, stuck.Point) < Near));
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

    [Theory]
    [MemberData(nameof(Speeds))]
    public void However_near_the_stone_is_the_knife_arrives_at_the_real_point_without_a_step_to_the_side(float speed)
    {
        // Review of PR #835: a drawn way that comes back from the hand over a fixed 6 m jumps to the side when the
        // knife hits before that - 0.195 m at a wall 1 m away. Now the run out of the hand ends where the knife will
        // hit. Here the side wall of the corridor is 1 m beside the thrower; thrown at it more or less along the
        // corridor the knife meets it after 1 m to 8 m - nearer than that run is long at most and farther -, in steps
        // of 5 cm, so at every place within a tick. With no ricochet it sticks there, with one it glances off.
        var look = FlightTrail.Knife;
        var step = speed * SimulationClock.SecondsPerTick;
        Assert.True(step < 1f, "The nearest stone must lie beyond the first tick of the flight.");
        Assert.InRange(look.Converge, 1f + step, 8f - step);

        // The largest distance between where the knife was drawn and its straight run into the real point.
        var largest = 0f;
        foreach (var ricochets in (int[])[0, 1])
        {
            for (var metres = 1f; metres <= 8f; metres += 0.05f)
            {
                var world = World(Corridor, ricochets, speed);
                var eye = world.Player.EyePosition;
                AimAt(world, eye + new Vector3(1f, 0f, MathF.Sqrt((metres * metres) - 1f)));
                var direction = world.Player.View.Forward;
                var hand = FlightTrail.FromHand(look, direction);
                var trails = new FlightTrails(look, FlightTrail.OfKnife);

                // Until the knife meets the stone: where it was and where it was drawn at the end of every tick.
                Vector3? point = null;
                var ends = new List<(Vector3 Real, Vector3 Drawn)>();
                for (var tick = 0; tick < 60 && point is null; tick++)
                {
                    var events = Tick(world, trails, shoot: tick == 0);
                    point = events.OfType<KnifeStuck>().SingleOrDefault()?.Point ?? events.OfType<KnifeRicocheted>().SingleOrDefault()?.Point;
                    if (point is null && world.FlyingKnives.Count == 1 && trails.Head(world.FlyingKnives[0].Id, 1f) is { } head)
                    {
                        if (ends.Count == 0)
                        {
                            // The throw does come out of the hand: at the start of its first tick the knife is drawn there.
                            Assert.True(Vector3.Distance(eye + hand, trails.Head(world.FlyingKnives[0].Id, 0f)!.Value.Point) < Near);
                        }

                        ends.Add((world.FlyingKnives[0].Position, head.Point));
                    }
                }

                Assert.NotNull(point);
                Assert.True(ends.Count > 0, $"{metres} m: the knife met the stone in its first tick.");
                var whole = Vector3.Distance(eye, point.Value);
                Assert.InRange(whole, metres - 0.1f, metres + 0.1f);

                // Tick after tick the knife was drawn on the one straight run from the hand into the point where it
                // then really hit - or, if that is farther than the run is long, onto the real line and along it.
                var run = MathF.Min(whole, look.Converge);
                foreach (var (real, drawn) in ends)
                {
                    var off = Vector3.Distance(DrawnAt(eye, direction, Vector3.Distance(eye, real), run), drawn);
                    largest = MathF.Max(largest, off);
                    Assert.True(off < Near, $"{metres} m, {ricochets} ricochets: drawn {off} m off the run into {point}.");
                }

                Vector3[] line = whole > look.Converge + Near ? [eye + hand, eye + (direction * run), point.Value] : [eye + hand, point.Value];
                var (before, _) = ends[^1];
                if (ricochets == 1)
                {
                    // Glanced off: in that tick the knife is drawn on along its run into the real point, is there when
                    // it has flown that far, and flies out of it on its real way.
                    var knife = Assert.Single(world.FlyingKnives);
                    // (A knife that glances off with the very end of its step has no second stretch yet.)
                    Vector3[] way = Vector3.Distance(point.Value, knife.Position) > Near ? [before, point.Value, knife.Position] : [before, point.Value];
                    var flown = FlightTrail.LengthOf(way);
                    var toPoint = Vector3.Distance(before, point.Value);
                    foreach (var alpha in Alphas.Append(toPoint / flown))
                    {
                        var real = FlightTrail.PointAt(way, alpha * flown);
                        var expected = alpha * flown <= toPoint ? DrawnAt(eye, direction, Vector3.Distance(eye, real), run) : real;
                        var off = Vector3.Distance(expected, trails.Head(knife.Id, alpha)!.Value.Point);
                        largest = MathF.Max(largest, off);
                        Assert.True(off < Near, $"{metres} m, alpha {alpha}: drawn {off} m off the way into {point} and out of it.");
                    }

                    Assert.True(Vector3.Distance(point.Value, trails.Head(knife.Id, toPoint / flown)!.Value.Point) < Near);
                    continue;
                }

                // Stuck: a tick later the trail has run into the stone. Its brightest piece ends in the real point, and
                // every piece lies on the run from the hand into it - none comes in from the side.
                Tick(world, trails);
                var pieces = trails.Pieces(1f);
                Assert.Contains(pieces, piece => piece.Opacity == look.Opacity[0] && Vector3.Distance(piece.To, point.Value) < Near);
                Assert.All(pieces, piece =>
                {
                    Assert.True(DistanceToWay(piece.From, line) < Near, $"{metres} m: a piece begins at {piece.From}.");
                    Assert.True(DistanceToWay(piece.To, line) < Near, $"{metres} m: a piece ends at {piece.To}.");
                });
            }
        }

        Assert.True(largest < Near);
    }

    [Fact]
    public void If_something_stops_a_knife_sooner_than_foreseen_it_still_comes_into_the_real_point_within_that_tick()
    {
        // The run out of the hand is planned when the knife is thrown: into what is on its line then. A target that
        // steps into the line afterwards stops the knife sooner - with the run not at its end. Then the knife comes in
        // from where it was drawn over the stretch of that tick: no jump when the tick begins, and in the real point
        // when it has flown that far. Fed by hand: nothing foreseen at all (the run has its full length), and stone
        // foreseen 4 m away.
        var look = FlightTrail.Knife;
        var hand = FlightTrail.FromHand(look, Vector3.UnitZ);
        foreach (var foreseen in (float?[])[null, 4f])
        {
            var trails = new FlightTrails(look, FlightTrail.OfKnife);
            Func<Vector3, Vector3, float?>? free = foreseen is { } metres ? (_, _) => metres : null;
            var run = foreseen ?? look.Converge;
            trails.Step([(3, Vector3.Zero, new Vector3(0f, 0f, 0.5f))], free);
            trails.Step([(3, new Vector3(0f, 0f, 0.5f), new Vector3(0f, 0f, 1f))], free);
            var before = trails.Head(3, 1f)!.Value.Point;
            Assert.True(Vector3.Distance(DrawnAt(Vector3.Zero, Vector3.UnitZ, 1f, run), before) < Near);
            Assert.True(Vector3.Distance(new Vector3(0f, 0f, 1f), before) > 0.1f);

            // It glances off 0.2 m on and flies the other 0.3 m of the tick to the right.
            var point = new Vector3(0f, 0f, 1.2f);
            var now = new Vector3(0.3f, 0f, 1.2f);
            trails.OnEvent(new KnifeRicocheted(3, 0, WeaponKind.ThrowingKnives, point, -Vector3.UnitZ, Vector3.UnitX, 1));
            trails.Step([(3, new Vector3(0f, 0f, 1f), now)], free);

            Vector3[] way = [before, point, now];
            Assert.True(Vector3.Distance(before, trails.Head(3, 0f)!.Value.Point) < Near);
            Assert.True(Vector3.Distance(point, trails.Head(3, 0.4f)!.Value.Point) < Near);
            Assert.True(Vector3.Distance(now, trails.Head(3, 1f)!.Value.Point) < Near);
            Assert.All(Alphas, alpha => Assert.True(DistanceToWay(trails.Head(3, alpha)!.Value.Point, way) < Near));
            Assert.True(Vector3.Distance(Vector3.Normalize(point - before), trails.Head(3, 0.2f)!.Value.Direction) < Near);
            Assert.Equal(Vector3.UnitX, trails.Head(3, 0.9f)!.Value.Direction);

            // The trail follows the same line: out of the hand as planned, then into the point, then on the real way.
            var next = now + new Vector3(0.5f, 0f, 0f);
            trails.Step([(3, now, next)], free);
            Vector3[] drawn = [hand, before, point, next];
            var pieces = trails.Pieces(1f);
            Assert.Contains(pieces, piece => Vector3.Distance(piece.To, before) < Near);
            Assert.Contains(pieces, piece => Vector3.Distance(piece.From, before) < Near && Vector3.Distance(piece.To, point) < Near);
            Assert.All(pieces, piece => Assert.True(DistanceToWay(piece.From, drawn) < Near && DistanceToWay(piece.To, drawn) < Near));
        }
    }

    [Fact]
    public void If_nothing_stops_a_knife_where_it_was_foreseen_it_flies_on_drawn_where_it_is()
    {
        // The other way round: a target 0.75 m ahead when the knife was thrown is gone when the knife gets there.
        var look = FlightTrail.Knife;
        var trails = new FlightTrails(look, FlightTrail.OfKnife);
        Func<Vector3, Vector3, float?> free = (_, _) => 0.75f;
        trails.Step([(3, Vector3.Zero, new Vector3(0f, 0f, 0.5f))], free);
        Assert.True(Vector3.Distance(DrawnAt(Vector3.Zero, Vector3.UnitZ, 0.5f, 0.75f), trails.Head(3, 1f)!.Value.Point) < Near);

        trails.Step([(3, new Vector3(0f, 0f, 0.5f), new Vector3(0f, 0f, 1f))], free);
        Assert.True(Vector3.Distance(DrawnAt(Vector3.Zero, Vector3.UnitZ, 0.625f, 0.75f), trails.Head(3, 0.25f)!.Value.Point) < Near);
        Assert.True(Vector3.Distance(new Vector3(0f, 0f, 0.75f), trails.Head(3, 0.5f)!.Value.Point) < Near);
        Assert.True(Vector3.Distance(new Vector3(0f, 0f, 0.875f), trails.Head(3, 0.75f)!.Value.Point) < Near);
        Assert.Equal(Vector3.UnitZ, trails.Head(3, 0.75f)!.Value.Direction);
        Assert.True(Vector3.Distance(new Vector3(0f, 0f, 1f), trails.Head(3, 1f)!.Value.Point) < Near);
    }

    [Fact]
    public void While_the_world_is_paused_a_knife_in_the_air_keeps_its_way_and_flies_on_along_it_afterwards()
    {
        // Review of PR #835: in a paused tick the knife stands where it stood. That is no new knife: no new way out of
        // the hand, no trail torn off. Paused right after the first tick of the flight and again later.
        var world = World(Corridor, ricochets: 0);
        var eye = world.Player.EyePosition;
        var direction = world.Player.View.Forward;
        var look = FlightTrail.Knife;
        var trails = new FlightTrails(look, FlightTrail.OfKnife);
        Tick(world, trails, shoot: true);
        Tick(world, trails);
        var knife = Assert.Single(world.FlyingKnives);

        // Nothing in the corridor stops the knife within its run out of the hand: that run has its full length, and
        // the knife and its trail are drawn on it and then on the real line.
        Vector3 Drawn(Vector3 real) => DrawnAt(eye, direction, Vector3.Distance(eye, real), look.Converge);
        Vector3[] line = [Drawn(eye), eye + (direction * look.Converge), eye + (direction * 3f * look.Converge)];

        // Paused after the second tick of the flight, and again when the knife has flown the whole length of its trail
        // (4 ticks are flown around the pauses anyway).
        var whole = (int)MathF.Ceiling((look.Clear + look.Behind + look.Length) / Step);
        foreach (var flown in (int[])[0, Math.Max(whole - 4, 0)])
        {
            for (var tick = 0; tick < flown; tick++)
            {
                Tick(world, trails);
            }

            var before = knife.Position;
            var head = trails.Head(knife.Id, 1f)!.Value;
            var pieces = trails.Pieces(1f);
            Assert.True(Vector3.Distance(Drawn(before), head.Point) < Near);

            for (var paused = 0; paused < 5; paused++)
            {
                world.Tick(PlayerInput.None with { Paused = true });
                Assert.Empty(world.Events);
                trails.Step(world.FlyingKnives, world.Level, world.Targets);

                Assert.Equal(before, knife.Position);
                Assert.Equal(1, trails.Count);
                Assert.All(Alphas, alpha => Assert.Equal(head, trails.Head(knife.Id, alpha)));
                Assert.Equal(pieces, trails.Pieces(1f));
                Assert.Equal(pieces, trails.Pieces(0.5f));
            }

            // And on: from where it stood, one step along the same line, the trail whole behind it.
            Tick(world, trails);
            Assert.Equal(1, trails.Count);
            Assert.True(Vector3.Distance(Drawn(before), trails.Head(knife.Id, 0f)!.Value.Point) < Near);
            Assert.True(Vector3.Distance(Drawn(knife.Position), trails.Head(knife.Id, 1f)!.Value.Point) < Near);
            Assert.Equal(Step, Vector3.Distance(before, knife.Position), 3);
            Assert.All(trails.Pieces(1f), piece => Assert.True(DistanceToWay(piece.From, line) < Near && DistanceToWay(piece.To, line) < Near));
        }

        // After these ticks of flight the trail has its full length - it never began anew: it covers that many metres
        // of the real line behind the knife. (Where it still is on the run out of the hand, the drawn line is a little
        // longer than the real one.)
        var to = Vector3.Distance(eye, knife.Position) - look.Behind;
        var from = to - look.Length;
        Assert.True(from >= look.Clear - Near);
        float OnTheRun(float metres) => MathF.Min(metres, look.Converge);
        Assert.Equal(
            Vector3.Distance(DrawnAt(eye, direction, OnTheRun(from), look.Converge), DrawnAt(eye, direction, OnTheRun(to), look.Converge))
                + (to - OnTheRun(to)) - (from - OnTheRun(from)),
            trails.Pieces(1f).Sum(piece => Vector3.Distance(piece.From, piece.To)),
            3);
    }

    [Fact]
    public void While_the_world_is_paused_a_blood_bolt_in_the_air_keeps_its_way_and_flies_on_along_it_afterwards()
    {
        var bolt = Balance.Default.BloodBolt;
        var world = new GameWorld(LevelParser.Parse("P....#"));
        var origin = new Vector3(1.5f, 1.2f, 1f);
        var fired = world.Fire(origin, Vector3.UnitX, bolt.Speed, bolt.Damage, bolt.Radius, bolt.LifeTime);
        var look = FlightTrail.BloodBolt;
        var trails = new FlightTrails(look, FlightTrail.OfBloodBolt);

        void Fly(bool paused)
        {
            world.Tick(PlayerInput.None with { Paused = paused });
            foreach (var gameEvent in world.Events)
            {
                trails.OnEvent(gameEvent);
            }

            trails.Step(world.Projectiles);
        }

        var step = bolt.Speed * SimulationClock.SecondsPerTick;
        var ticks = (int)MathF.Ceiling((look.Behind + look.Length) / step) + 1;
        for (var tick = 0; tick < ticks; tick++)
        {
            Fly(paused: false);
        }

        var before = fired.Position;
        var head = trails.Head(fired.Id, 1f)!.Value;
        var pieces = trails.Pieces(1f);
        Assert.Equal(look.Length, pieces.Sum(piece => Vector3.Distance(piece.From, piece.To)), 3);

        for (var paused = 0; paused < 5; paused++)
        {
            Fly(paused: true);

            Assert.Equal(before, fired.Position);
            Assert.Equal(1, trails.Count);
            Assert.All(Alphas, alpha => Assert.Equal(head, trails.Head(fired.Id, alpha)));
            Assert.Equal(pieces, trails.Pieces(1f));
        }

        Fly(paused: false);
        Assert.Equal(1, trails.Count);
        Assert.Equal(before, trails.Head(fired.Id, 0f)!.Value.Point);
        Assert.Equal(fired.Position, trails.Head(fired.Id, 1f)!.Value.Point);
        Assert.Equal(step, fired.Position.X - before.X, 3);
        Assert.Equal(look.Length, trails.Pieces(1f).Sum(piece => Vector3.Distance(piece.From, piece.To)), 3);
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
