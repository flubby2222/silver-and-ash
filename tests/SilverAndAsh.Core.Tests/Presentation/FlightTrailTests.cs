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
    public void The_blood_bolt_trail_keeps_its_look_when_the_knife_trail_changes()
    {
        // Issue #844: only the knife's trail got longer. The blood bolt's is as it was in #831 - the numbers stand
        // here on purpose, as a record of what the knife's length must not drag along.
        var look = FlightTrail.BloodBolt;
        Assert.Equal(0.9f, look.Length);
        Assert.Equal(0.05f, look.Width);
        Assert.Equal(0.1f, look.Behind);
        Assert.Equal(0f, look.Clear);
        Assert.Equal(Vector2.Zero, look.Hand);
        Assert.Equal(0f, look.Converge);
        Assert.Equal((190, 24, 30), (look.Red, look.Green, look.Blue));
        Assert.Equal<byte>([150, 95, 50], look.Opacity);

        // And drawn, it is as long as it says - no matter how long the knife's is.
        Vector3[] way = [Vector3.Zero, new(0f, 0f, 20f)];
        Assert.Equal(look.Length, FlightTrail.Pieces(way, 10f, look).Sum(piece => Vector3.Distance(piece.From, piece.To)), 4);
        Assert.True(FlightTrail.Knife.Length > look.Length);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(2.5f)]
    [InlineData(7f)]
    public void The_length_of_a_trail_comes_from_its_look_alone(float length)
    {
        // Issue #844: the knife's length stands in one place, the look; nothing else caps or sets it. So the look as it
        // is and any other length are drawn as long as they say, far from the start and the end of a long way.
        Vector3[] way = [Vector3.Zero, new(0f, 0f, 30f)];
        foreach (var look in (TrailLook[])[FlightTrail.Knife, FlightTrail.Knife with { Length = length }])
        {
            var drawn = FlightTrail.Pieces(way, 15f, look).Sum(piece => Vector3.Distance(piece.From, piece.To));
            Assert.Equal(look.Length, drawn, 4);
        }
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
        // The trail is as long as the look says, or - when the flight before the stick is too short for that: nothing
        // of it on the first stretch, and its end stays behind the knife - as long as that flight lets it be.
        var farthest = drawn.Max(at => at.Metres);
        Assert.Equal(MathF.Min(look.Length, farthest - look.Behind - look.Clear), longest, 2);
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
        // The run out of the hand goes into what is foreseen on the knife's line. Something nobody foresaw to the end
        // stops the knife sooner - with the run not at its end. Then the knife comes in from where it was drawn over
        // the stretch of that tick: no jump when the tick begins, and in the real point when it has flown that far.
        // Fed by hand: nothing foreseen at all (the run has its full length), and stone foreseen 4 m from the throw -
        // asked every tick, from where the knife is then (issue #842).
        var look = FlightTrail.Knife;
        var hand = FlightTrail.FromHand(look, Vector3.UnitZ);
        foreach (var foreseen in (float?[])[null, 4f])
        {
            var trails = new FlightTrails(look, FlightTrail.OfKnife);
            Func<Vector3, Vector3, float, float?>? free = foreseen is { } metres ? (from, _, _) => metres - from.Z : null;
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
        // The other way round: a target foreseen 0.75 m from the throw is gone when the knife gets there. (Foreseen from
        // where the knife is, as it is asked since issue #842: 0.75 m from the throw is 0.25 m from the first tick's end.)
        var look = FlightTrail.Knife;
        var trails = new FlightTrails(look, FlightTrail.OfKnife);
        Func<Vector3, Vector3, float, float?> free = (from, _, _) => 0.75f - from.Z;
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

    // ---- issue #842: the run out of the hand follows what is foreseen, tick by tick ----------------------------------

    /// <summary>A hall of 18 x 18 m: the player in its lower half, a ghoul 8 m ahead of them along -Z.</summary>
    private const string GhoulAhead = ".........\n.........\n.........\n....G....\n.........\n.........\n.........\n....P....\n.........";

    /// <summary>
    /// How much of a straight run from the hand into the real point a single tick may take, against an even share: the
    /// ghoul does not walk quite evenly (it turns, it stops to strike), so what is foreseen is a little off.
    /// </summary>
    private const float Uneven = 1.25f;

    /// <summary>Something that walks and can be hit, 0.8 m across and 2 m high - whatever height a knife flies at.</summary>
    private sealed class Walker(Vector3 start) : ITarget
    {
        public Vector3 Position { get; set; } = start;

        public int Id => 7;

        public bool IsHittable => true;

        public CylinderBody Body => new(Position, 0.4f, 2f);

        public HitZone ZoneAt(Vector3 point) => HitZone.Body;

        public int TakeDamage(int damage, ICollection<GameEvent> events, bool critical = false, DamageKind kind = DamageKind.Strike) => 0;
    }

    /// <summary>How far the drawn knife moved against the real one in each tick: from one offset to the next.</summary>
    private static List<float> Swings(IReadOnlyList<Vector3> beside) => [.. beside.Zip(beside.Skip(1), Vector3.Distance)];

    /// <summary>
    /// A knife thrown level along +Z through the open hall, with the game's own flight (<see cref="ThrownKnives"/>),
    /// and a walker who crosses its line at a ghoul's pace so that the knife meets them about
    /// <paramref name="metres"/> on - when it was thrown the line was free. The trails are fed every tick, also before
    /// the throw, as the view feeds them; <paramref name="foresee"/> false feeds them without anything foreseen: then
    /// the run has its full length, as it had when it was planned once at the throw into a free line. Returns the offset
    /// of the drawn knife from the real one at the throw and after every tick, the metres to the hit, and what
    /// <see cref="ThrownKnives.FreeAhead"/> foresaw for the whole flight after each tick.
    /// </summary>
    private static (List<Vector3> Beside, float Real, List<float> Foreseen) ThrowAtSomeoneCrossing(float speed, float metres, bool foresee)
    {
        var look = FlightTrail.Knife;
        var level = LevelParser.Parse(Hall);
        var thrower = World(Hall, ricochets: 0).Player;
        var step = speed * SimulationClock.SecondsPerTick;
        var pace = new Vector3(-Balance.Default.Ghoul.Speed * SimulationClock.SecondsPerTick, 0f, 0f);
        var origin = new Vector3(5f, 1.6f, 1f);
        const int Before = 3;

        // In the tick in which the knife gets `metres` far the walker is 0.35 m beside its line: inside it, but still
        // outside when the knife is thrown at least two ticks earlier.
        var flightTicks = (int)MathF.Ceiling(metres / step);
        var walker = new Walker(origin + new Vector3(0.35f, -1.6f, metres + 0.4f) - (pace * (Before + flightTicks)));
        ITarget[] targets = [walker];
        var knives = new ThrownKnives();
        var trails = new FlightTrails(look, FlightTrail.OfKnife);
        var events = new List<GameEvent>();
        var beside = new List<Vector3> { FlightTrail.FromHand(look, Vector3.UnitZ) };
        var foreseen = new List<float>();
        float? real = null;
        for (var tick = -Before; tick < 60 && real is null; tick++)
        {
            walker.Position += pace;
            if (tick == 0)
            {
                Assert.Equal(look.Converge, ThrownKnives.FreeAhead(level, targets, origin, Vector3.UnitZ, look.Converge, step, _ => Vector3.Zero));
                knives.Throw(thrower, WeaponKind.ThrowingKnives, origin, Vector3.UnitZ, Flight with { Ricochets = 0, Speed = speed }, 2f * look.Converge);
            }

            events.Clear();
            knives.Move(level, targets, (_, _, _) => true, events);
            events.ForEach(trails.OnEvent);
            if (foresee)
            {
                trails.Step(knives.Flying, level, targets);
            }
            else
            {
                trails.Step(knives.Flying.Select(knife => (knife.Id, knife.PreviousPosition, knife.Position)));
            }

            if (events.OfType<KnifeStuck>().SingleOrDefault() is { } stuck)
            {
                Assert.Equal(walker.Id, stuck.TargetId);
                real = Vector3.Distance(origin, stuck.Point);
            }
            else if (knives.Flying.Count == 1)
            {
                var knife = knives.Flying[0];
                beside.Add(trails.Head(knife.Id, 1f)!.Value.Point - knife.Position);
                foreseen.Add(Vector3.Distance(origin, knife.Position)
                    + ThrownKnives.FreeAhead(level, targets, knife.Position, Vector3.UnitZ, look.Converge, step, _ => pace));
            }
        }

        Assert.NotNull(real);
        beside.Add(Vector3.Zero);
        return (beside, real.Value, foreseen);
    }

    [Theory]
    [MemberData(nameof(Speeds))]
    public void A_ghoul_that_runs_into_the_line_does_not_make_the_knife_swing_in_its_last_tick(float speed)
    {
        // The real flow: a ghoul runs at the player, the player throws past it - to the side and down, at many angles
        // and moments. Where the ghoul gets into the line it stops the knife sooner than the floor behind it would
        // have. The run out of the hand follows that tick by tick: in no tick the drawn knife moves much more against
        // the real one than its even share of a straight run from the hand into the point where it really sticks.
        // (Planned once at the throw - as before #842 - it took up to 3.5 times that in its last tick.)
        var look = FlightTrail.Knife;
        var step = speed * SimulationClock.SecondsPerTick;
        var caught = 0;
        var worst = 0f;
        foreach (var pitch in (float[])[-0.35f, -0.55f])
        {
            foreach (var degrees in (float[])[6f, 10f, 15f, 25f])
            {
                for (var throwAt = 20; throwAt < 90; throwAt += 2)
                {
                    var world = World(GhoulAhead, ricochets: 0, speed);
                    var trails = new FlightTrails(look, FlightTrail.OfKnife);
                    var ghoul = Assert.Single(world.Targets);
                    var angle = degrees * MathF.PI / 180f;
                    AimAt(world, world.Player.EyePosition + new Vector3(MathF.Sin(angle), pitch, -MathF.Cos(angle)));
                    var beside = new List<Vector3> { FlightTrail.FromHand(look, world.Player.View.Forward) };
                    var stood = ghoul.Body.Position;
                    var eye = world.Player.EyePosition;
                    KnifeStuck? stuck = null;
                    for (var tick = 0; tick < throwAt + 40 && stuck is null; tick++)
                    {
                        if (tick == throwAt)
                        {
                            (stood, eye) = (ghoul.Body.Position, world.Player.EyePosition);
                        }

                        stuck = Tick(world, trails, shoot: tick == throwAt).OfType<KnifeStuck>().SingleOrDefault();
                        if (stuck is null && world.FlyingKnives.Count == 1)
                        {
                            var knife = world.FlyingKnives[0];
                            beside.Add(trails.Head(knife.Id, 1f)!.Value.Point - knife.Position);
                        }
                    }

                    // Only the throws the ghoul ran into: it stopped the knife, and it moved while the knife flew.
                    if (stuck?.TargetId != ghoul.Id || Vector3.Distance(stood, ghoul.Body.Position) < Near)
                    {
                        continue;
                    }

                    caught++;
                    beside.Add(Vector3.Zero);
                    var even = look.Hand.Length() * step / Vector3.Distance(eye, stuck.Point);
                    foreach (var swing in Swings(beside))
                    {
                        worst = MathF.Max(worst, swing / even);
                        Assert.True(
                            swing <= (even * Uneven) + Near,
                            $"Pitch {pitch}, {degrees} degrees, thrown in tick {throwAt}: the drawn knife swings {swing} m in one tick, {swing / even} times its even share.");
                    }
                }
            }
        }

        Assert.True(caught >= 20, $"Only {caught} throws were caught by the running ghoul.");
        Assert.True(worst > 0.5f, "The knife was never drawn out of the hand at all.");
    }

    [Theory]
    [MemberData(nameof(Speeds))]
    public void Someone_who_walks_into_a_free_line_is_foreseen_and_the_knife_comes_in_evenly(float speed)
    {
        // The case of issue #842: at the throw the line is free, so the run out of the hand is planned over its full
        // 6 m - and then someone walks into it 1 m, 2 m or 3 m on.
        var look = FlightTrail.Knife;
        var step = speed * SimulationClock.SecondsPerTick;
        foreach (var metres in (float[])[1f, 2f, 3f])
        {
            // Without anything foreseen the knife has most of its offset left when it is stopped, and loses it in
            // that one tick: the swing the issue is about.
            var (blind, _, _) = ThrowAtSomeoneCrossing(speed, metres, foresee: false);
            Assert.True(Swings(blind)[^1] > 0.1f, $"{metres} m: nothing to mend, the last tick takes only {Swings(blind)[^1]} m.");

            // Foreseen every tick, with the walker going on as they went: from the first tick on the run goes into
            // the point where the knife then really is stopped - every tick takes its even share of it.
            var (beside, real, foreseen) = ThrowAtSomeoneCrossing(speed, metres, foresee: true);
            Assert.InRange(real, metres - step, metres + step);
            Assert.All(foreseen, whole => Assert.Equal(real, whole, 3));
            var even = look.Hand.Length() * step / real;
            Assert.All(Swings(beside), swing => Assert.True(swing <= even + Near, $"{metres} m: {swing} m in one tick, even would be {even} m."));
        }
    }

    [Fact]
    public void A_knife_that_glances_off_just_as_a_tick_begins_comes_in_over_that_tick_and_does_not_jump()
    {
        // The edge of issue #842: the event lies no more than 0.1 mm behind the start of the tick, so there is no
        // stretch before it to come in on. The knife flies on in that tick, though - it comes in over that stretch.
        var look = FlightTrail.Knife;
        var trails = new FlightTrails(look, FlightTrail.OfKnife);
        var start = new Vector3(0f, 0f, 1f);
        trails.Step([(3, Vector3.Zero, new Vector3(0f, 0f, 0.5f))]);
        trails.Step([(3, new Vector3(0f, 0f, 0.5f), start)]);
        var before = trails.Head(3, 1f)!.Value.Point;
        var left = before - start;
        Assert.True(left.Length() > 0.1f);

        var point = new Vector3(0f, 0f, 1.00005f);
        var now = point + new Vector3(0.5f, 0f, 0f);
        trails.OnEvent(new KnifeRicocheted(3, 0, WeaponKind.ThrowingKnives, point, -Vector3.UnitZ, Vector3.UnitX, 1));
        trails.Step([(3, start, now)]);

        // Where it was drawn when the tick began, on its real place when it ends, and evenly in between.
        Assert.True(Vector3.Distance(before, trails.Head(3, 0f)!.Value.Point) < Near);
        Assert.True(Vector3.Distance(now, trails.Head(3, 1f)!.Value.Point) < Near);
        Assert.All(Alphas, alpha =>
        {
            var expected = Vector3.Lerp(point, now, alpha) + (left * (1f - alpha));
            Assert.True(Vector3.Distance(expected, trails.Head(3, alpha)!.Value.Point) < Near, $"Alpha {alpha}.");
        });

        // From then on it is drawn where it is.
        var next = now + new Vector3(0.5f, 0f, 0f);
        trails.Step([(3, now, next)]);
        Assert.All(Alphas, alpha => Assert.True(Vector3.Distance(Vector3.Lerp(now, next, alpha), trails.Head(3, alpha)!.Value.Point) < Near));
    }

    [Fact]
    public void A_knife_that_sticks_just_as_a_tick_begins_leaves_its_trail_in_one_line_from_the_hand_into_the_point()
    {
        // The same edge, but the knife ends there: it has no stretch left to come in on. Then at least its trail runs
        // straight from the hand into the point where it sticks - it does not end beside the stuck knife.
        var look = FlightTrail.Knife;
        var trails = new FlightTrails(look, FlightTrail.OfKnife);
        var hand = FlightTrail.FromHand(look, Vector3.UnitZ);
        trails.Step([(3, Vector3.Zero, new Vector3(0f, 0f, 0.5f))]);
        trails.Step([(3, new Vector3(0f, 0f, 0.5f), new Vector3(0f, 0f, 1f))]);

        var point = new Vector3(0f, 0f, 1.00005f);
        trails.OnEvent(new KnifeStuck(3, 0, WeaponKind.ThrowingKnives, point, Vector3.UnitZ));
        trails.Step(Array.Empty<(int, Vector3, Vector3)>());
        Assert.Null(trails.Head(3, 1f));

        trails.Step(Array.Empty<(int, Vector3, Vector3)>());
        var pieces = trails.Pieces(1f);
        Assert.Contains(pieces, piece => piece.Opacity == look.Opacity[0] && Vector3.Distance(piece.To, point) < Near);
        Assert.All(pieces, piece => Assert.True(DistanceToWay(piece.From, [hand, point]) < Near && DistanceToWay(piece.To, [hand, point]) < Near));
    }

    [Fact]
    public void When_what_is_foreseen_changes_the_run_bends_towards_the_new_end_from_where_the_tick_began()
    {
        // Something 2 m from the throw is foreseen for two ticks; then it is gone and the line is free far beyond
        // the 6 m the run is long at most.
        var look = FlightTrail.Knife;
        var hand = FlightTrail.FromHand(look, Vector3.UnitZ);
        var trails = new FlightTrails(look, FlightTrail.OfKnife);
        Func<Vector3, Vector3, float, float?> free = (from, _, _) => from.Z < 1.2f ? 2f - from.Z : 100f;
        static Vector3 At(float metres) => new(0f, 0f, metres);

        trails.Step([(3, At(0f), At(0.5f))], free);
        trails.Step([(3, At(0.5f), At(1f))], free);
        var before = trails.Head(3, 1f)!.Value.Point;
        Assert.True(Vector3.Distance(DrawnAt(Vector3.Zero, Vector3.UnitZ, 1f, 2f), before) < Near);

        // The tick in which it changes: no jump at its start, and already on the new run - from half the offset at
        // 1 m straight to nothing at 6 m.
        trails.Step([(3, At(1f), At(1.5f))], free);
        Assert.True(Vector3.Distance(before, trails.Head(3, 0f)!.Value.Point) < Near);
        for (var metres = 1.5f; metres <= 7f; metres += 0.5f)
        {
            var share = 0.5f * MathF.Max(0f, look.Converge - metres) / (look.Converge - 1f);
            Assert.True(Vector3.Distance(At(metres) + (hand * share), trails.Head(3, 1f)!.Value.Point) < Near, $"At {metres} m.");
            trails.Step([(3, At(metres), At(metres + 0.5f))], free);
        }

        // The trail shows the same line: out of the hand towards 2 m, from 1 m on towards 6 m, then the real way.
        Vector3[] drawn = [hand, before, At(look.Converge), At(7.5f)];
        Assert.All(trails.Pieces(1f), piece => Assert.True(DistanceToWay(piece.From, drawn) < Near && DistanceToWay(piece.To, drawn) < Near));
    }

    [Fact]
    public void What_is_foreseen_may_be_unknown_or_behind_the_knife_and_a_look_may_have_no_run_at_all()
    {
        var look = FlightTrail.Knife;
        var hand = FlightTrail.FromHand(look, Vector3.UnitZ);
        var end = new Vector3(0f, 0f, 0.5f);

        // Not known: the run stays as long as it is.
        var unknown = new FlightTrails(look, FlightTrail.OfKnife);
        unknown.Step([(3, Vector3.Zero, end)], (_, _, _) => null);
        Assert.True(Vector3.Distance(DrawnAt(Vector3.Zero, Vector3.UnitZ, 0.5f, look.Converge), unknown.Head(3, 1f)!.Value.Point) < Near);

        // Behind the knife: nothing is free, the run ends where the knife is - reached evenly over this tick.
        var behind = new FlightTrails(look, FlightTrail.OfKnife);
        behind.Step([(3, Vector3.Zero, end)], (_, _, _) => -1f);
        Assert.True(Vector3.Distance((end / 2f) + (hand / 2f), behind.Head(3, 0.5f)!.Value.Point) < Near);
        Assert.True(Vector3.Distance(end, behind.Head(3, 1f)!.Value.Point) < Near);

        // A hand, but no metres to come in over: drawn on the real way from the start, along it.
        var none = new FlightTrails(look with { Converge = 0f }, FlightTrail.OfKnife);
        none.Step([(3, Vector3.Zero, end)]);
        Assert.Equal(new TrailHead(Vector3.Zero, Vector3.UnitZ, 0.5f), none.Head(3, 0f)!.Value);
        Assert.Equal(end, none.Head(3, 1f)!.Value.Point);
    }

    [Fact]
    public void For_a_knife_that_does_not_move_only_what_stands_in_its_line_now_is_foreseen()
    {
        // A knife that flies no stretch in a tick never gets to where a walker will be: what counts is its line now.
        var level = LevelParser.Parse(Hall);
        var origin = new Vector3(5f, 1.6f, 1f);
        var pace = new Vector3(-Balance.Default.Ghoul.Speed * SimulationClock.SecondsPerTick, 0f, 0f);
        var most = FlightTrail.Knife.Converge;

        // In the line, 2 m on, and walking out of it: met at the edge of the body, 0.4 m before its middle.
        ITarget[] inLine = [new Walker(new Vector3(5f, 0f, 3f))];
        Assert.Equal(1.6f, ThrownKnives.FreeAhead(level, inLine, origin, Vector3.UnitZ, most, perTick: 0f, _ => pace), 3);

        // Beside the line and walking into it: not met. A knife that flies meets that walker a tick later.
        ITarget[] beside = [new Walker(new Vector3(5.4f, 0f, 3f) - pace)];
        Assert.Equal(most, ThrownKnives.FreeAhead(level, beside, origin, Vector3.UnitZ, most, perTick: 0f, _ => pace));
        Assert.True(ThrownKnives.FreeAhead(level, beside, origin, Vector3.UnitZ, most, Step, _ => pace) < most);
    }
}
