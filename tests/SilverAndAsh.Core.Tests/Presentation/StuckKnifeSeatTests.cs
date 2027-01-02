using System.Collections.Concurrent;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1875: a throwing knife that hits somebody sits in the figure as it is drawn, not in the air beside it. Thrown in
/// real worlds at every enemy, with the real models; the distances are counted here anew, without <see cref="FigureSkin"/>.
/// </summary>
public class StuckKnifeSeatTests
{
    private const int Throws = 10;
    private const float Error = 2.5f * MathF.PI / 180f;

    // The throws at every enemy are measured once, for the three tests about them.
    private static readonly ConcurrentDictionary<(string, bool), Lazy<List<Measured>>> All = new();

    public static TheoryData<string, bool> Everybody
    {
        get
        {
            var all = new TheoryData<string, bool>();
            foreach (var enemy in KnifeThrows.Enemies)
            {
                all.Add(enemy, false);
                if (enemy != "dummy")
                {
                    all.Add(enemy, true);
                }
            }

            return all;
        }
    }

    [Theory]
    [MemberData(nameof(Everybody))]
    public void EveryKnifeSitsInTheDrawnFigureAndStaysThereWhileItMoves(string enemy, bool awake)
    {
        var gaps = MeasuredAt(enemy, awake).SelectMany(knife => knife.Gaps).ToList();
        Assert.True(gaps.Count >= Throws * 4, $"only {gaps.Count} pictures of knives in a {enemy}");
        Assert.True(gaps.Max() <= 0.03f, $"a knife sticks {gaps.Max() * 100f:0.0} cm beside the {enemy}");
    }

    [Theory]
    [MemberData(nameof(Everybody))]
    public void TheHandleStaysOutsideTheFigure(string enemy, bool awake)
    {
        var knives = MeasuredAt(enemy, awake);
        var hidden = knives.Count(knife => knife.HandleInside);
        Assert.True(hidden <= knives.Count / 10, $"the handles of {hidden} of {knives.Count} knives are in the {enemy}");
    }

    [Theory]
    [MemberData(nameof(Everybody))]
    public void NoKnifeJumpsWhenItHitsHoweverSlowlyTheTicksAreShown(string enemy, bool awake)
    {
        // Ten pictures per tick, in flight and while it arrives: its tip goes about as far from each to the next. A jump
        // would be up to ten times as far as the others of its tick.
        var jumps = MeasuredAt(enemy, awake).Where(knife => knife.Flew).Select(knife => knife.LargestJump).ToList();
        Assert.NotEmpty(jumps);
        Assert.True(jumps.Max() < 2f, $"{enemy}: one step is {jumps.Max():0.0} times as far as the others of its tick");
    }

    [Fact]
    public void AKnifeThatOnlyGrazedSomebodySitsInTheSkinNearestToIt()
    {
        // 10 cm beside a box 40 cm wide.
        var figures = new DrawnFigures();
        figures.Of(7).Show(Box, [Matrix4x4.Identity]);
        var seat = KnifeSeat.Find(figures.Of(7), new Vector3(0.3f, 1f, 0f), -Vector3.UnitZ);
        Assert.NotNull(seat);
        Assert.Equal(0.2f, seat.Value.Point.X, 4);
        Assert.Equal(-1f, seat.Value.Inward.X, 4);

        // The blade goes in, it does not lie on it.
        var pose = seat.Value.PoseIn(figures.Of(7), -Vector3.UnitZ, 0);
        Assert.True(Vector3.Dot(Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, pose)), seat.Value.Inward) > MathF.Cos(51f * MathF.PI / 180f));
    }

    [Fact]
    public void OnItsLastMetresAKnifeBendsToItsSeat()
    {
        // The figure is drawn half a metre beside the round body: the side of its box is 30 cm from the line of the knife.
        var world = KnifeThrows.World("dummy", false, 10, 1);
        var (figures, dummy) = (new DrawnFigures(), world.Dummies.Single());
        var (bent, straight) = (new KnivesAsDrawn(figures), new KnivesAsDrawn(figures, bends: false));
        var slot = KnifeThrows.Take(world);
        var beside = new List<float> { 0f };
        for (var tick = 0; tick < 160 && world.StuckKnives.Count == 0; tick++)
        {
            Assert.True(tick != 90 || KnifeThrows.Aim(world, new Random(1), 0f));
            world.Tick(PlayerInput.None with { SelectSlot = tick == 0 ? slot : null, Shoot = tick == 90 });
            bent.Tick(world);
            straight.Tick(world);
            figures.Of(dummy.Id).Show(Box, [Matrix4x4.CreateTranslation(dummy.Position + new Vector3(0.5f, 0f, 0f))]);
            foreach (var knife in world.FlyingKnives)
            {
                beside.Add(bent.Trails.Head(knife.Id, 1f)!.Value.Point.X - straight.Trails.Head(knife.Id, 1f)!.Value.Point.X);
            }

            figures.Finish();
        }

        figures.Of(dummy.Id).Show(Box, [Matrix4x4.CreateTranslation(dummy.Position + new Vector3(0.5f, 0f, 0f))]);
        beside.Add(bent.Seat(Assert.Single(world.StuckKnives))!.Value.Point.X - dummy.Position.X);
        Assert.InRange(beside[^1], 0.28f, 0.32f);
        Assert.Equal(0f, beside[beside.Count / 2], 4);
        Assert.All(Enumerable.Range(1, beside.Count - 1), i => Assert.InRange(beside[i] - beside[i - 1], -0.001f, 0.08f));
    }

    [Fact]
    public void AKnifeHasArrivedWithTheEndOfTheTickItHitInHoweverThePicturesFall()
    {
        // One picture per tick, always two fifths into it: none of them ever shows the very end of a tick.
        const float Alpha = 0.4f;
        var world = KnifeThrows.World("dummy", false, 10, 1);
        var (figures, dummy) = (new DrawnFigures(), world.Dummies.Single());
        var knives = new KnivesAsDrawn(figures);
        var slot = KnifeThrows.Take(world);
        var ticksStuck = 0;
        for (var tick = 0; tick < 200 && ticksStuck < 4; tick++)
        {
            Assert.True(tick != 90 || KnifeThrows.Aim(world, new Random(1), 0f));
            world.Tick(PlayerInput.None with { SelectSlot = tick == 0 ? slot : null, Shoot = tick == 90 });
            knives.Tick(world);
            figures.Of(dummy.Id).Show(Box, [Matrix4x4.CreateTranslation(dummy.Position)]);
            foreach (var knife in world.FlyingKnives)
            {
                knives.Flying(knife, Alpha);
            }

            foreach (var held in world.StuckKnives)
            {
                var (drawn, seat) = (knives.Stuck(held, Alpha)!.Value.Translation, knives.Seat(held)!.Value.Pose.Translation);
                ticksStuck++;
                Assert.True(ticksStuck == 1 ? Vector3.Distance(drawn, seat) > 0.01f : drawn == seat, $"{Vector3.Distance(drawn, seat) * 100f:0.0} cm before its seat, {ticksStuck} ticks after the hit");
            }

            knives.Shown();
            figures.Finish();
        }

        Assert.Equal(4, ticksStuck);
    }

    [Fact]
    public void AHandleThatWouldHangInAnotherPartOfTheFigureHangsElsewhere()
    {
        var (figures, way) = (new DrawnFigures(), -Vector3.UnitZ);
        var seat = new KnifeSeat(0, new Vector3(0f, 1f, 0.2f), way);
        figures.Of(7).Show(Box, [Matrix4x4.Identity]);
        var free = Handle(seat.PoseIn(figures.Of(7), way, 0));

        // The same figure, with a hand of 4 cm just where the handle hangs.
        var withHand = FigureSkin.OfBoxes([(new Vector3(0.4f, 2f, 0.4f), new Vector3(0f, 1f, 0f)), (new Vector3(0.04f), (free.From + free.To) / 2f)]);
        figures.Of(7).Show(withHand, [Matrix4x4.Identity]);
        var frames = figures.Of(7).Frames;
        Assert.NotNull(withHand.Crossed(frames, free.From, free.To));
        var other = Handle(seat.PoseIn(figures.Of(7), way, 0));
        Assert.Null(withHand.Crossed(frames, other.From, other.To));

        static (Vector3 From, Vector3 To) Handle(Matrix4x4 pose) =>
            (Vector3.Transform(new Vector3(0f, 0f, -0.02f), pose), Vector3.Transform(new Vector3(0f, 0f, -0.17f), pose));
    }

    [Theory]
    [InlineData(0.05f, 0.05f)]   // drawn a little beside its line: where it was seen to go
    [InlineData(2f, 0f)]         // drawn towards a limb far from its line: on the line of the rules after all
    public void AKnifeSitsOnTheWayItWasDrawnOnUnlessThatLeadsFarOffItsLine(float drawnAt, float sitsAt)
    {
        var figures = new DrawnFigures();
        figures.Of(7).Show(FigureSkin.OfBoxes([(new Vector3(0.4f, 2f, 0.4f), new Vector3(0f, 1f, 0f)), (new Vector3(0.4f, 2f, 0.4f), new Vector3(2f, 1f, 0f))]), [Matrix4x4.Identity]);
        var hit = new KnifeHit(new Vector3(0f, 1f, 0.3f), -Vector3.UnitZ, 1f, new Vector3(drawnAt, 1f, 0.3f), -Vector3.UnitZ);
        Assert.Equal(sitsAt, KnifeSeat.Find(figures.Of(7), hit)!.Value.Point.X, 4);
    }

    [Fact]
    public void AKnifeGoesWithThePartItHit()
    {
        var figures = new DrawnFigures();
        var seats = new StuckKnifeSeats(figures);
        var skin = new FigureSkin([Block(Vector3.Zero), Block(new Vector3(2f, 0f, 0f))]);
        figures.Of(7).Show(skin, [Matrix4x4.Identity, Matrix4x4.Identity]);
        var held = new StuckKnife(3, WeaponKind.ThrowingKnives, Target(7), new Vector3(2f, 1f, 0.5f), -Vector3.UnitZ);
        var first = seats.Of(held)!.Value;
        figures.Finish();

        var moved = Matrix4x4.CreateRotationY(0.7f) * Matrix4x4.CreateTranslation(0.3f, 0.2f, -1f);
        figures.Of(7).Show(skin, [Matrix4x4.CreateTranslation(0f, 5f, 0f), moved]);
        var then = seats.Of(held)!.Value;
        Assert.True(Vector3.Distance(Vector3.Transform(first.Point, moved), then.Point) < 1e-4f);
        Assert.True(Vector3.Distance(Vector3.Transform(first.Pose.Translation, moved), then.Pose.Translation) < 1e-4f);

        // Out of sight there is no seat; the one it has is not lost by that.
        figures.Finish();
        Assert.Null(seats.Of(held));
        figures.Of(7).Show(skin, [Matrix4x4.Identity, moved]);
        Assert.Equal(then, seats.Of(held));

        // Gone from the world it is forgotten: a knife with that number gets a seat of its own.
        // The other part now stands where the one it was in stood, and that one is far away.
        seats.Keep([]);
        figures.Of(7).Show(skin, [Matrix4x4.CreateTranslation(2f, 0f, 0f), Matrix4x4.CreateTranslation(0f, 0f, 10f)]);
        Assert.True(Vector3.Distance(first.Point, seats.Of(held)!.Value.Point) < 1e-4f);
    }

    [Fact]
    public void DrawingAKnifeThatSticksMakesNoNewMemory()
    {
        var thrown = Hits("ghoul", awake: false).First();
        var figure = thrown.Figure!;
        var frames = figure.Frames.ToArray();
        for (var i = 0; i < 200; i++)
        {
            figure.Show(figure.Skin!, frames);
            thrown.Pose(1f);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            figure.Show(figure.Skin!, frames);
            thrown.Pose(1f);
            KnifeSeat.Find(figure, thrown.Held.Point, thrown.Held.Direction);
        }

        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1_024);
    }

    [Theory]
    [InlineData("ghoul")]
    [InlineData("bat")]
    public void TheWorldGoesOnAsWithoutThePicture(string enemy)
    {
        var (seen, unseen) = (KnifeThrows.World(enemy, true, 6, 5), KnifeThrows.World(enemy, true, 6, 5));
        var (randomSeen, randomUnseen, hits) = (new Random(1), new Random(1), 0);
        var picture = new Thrown(seen);
        var slot = KnifeThrows.Take(seen);
        Assert.Equal(slot, KnifeThrows.Take(unseen));
        for (var tick = 0; tick < 420; tick++)
        {
            // Every second a knife: the bat flies, not every one hits it.
            var throws = tick >= 60 && tick % 60 == 0;
            if (throws)
            {
                Assert.Equal(KnifeThrows.Aim(unseen, randomUnseen, 0f), KnifeThrows.Aim(seen, randomSeen, 0f));
            }

            var input = PlayerInput.None with { SelectSlot = tick == 0 ? slot : null, Shoot = throws };
            picture.Tick(input);
            picture.Show();
            picture.Finish();
            unseen.Tick(input);
            hits += seen.StuckKnives.Count(knife => knife.TargetId is not null);
            Assert.Equal(unseen.Events, seen.Events);
            Assert.Equal(unseen.StuckKnives.Select(knife => (knife.Id, knife.Point, knife.Direction, knife.TargetId)), seen.StuckKnives.Select(knife => (knife.Id, knife.Point, knife.Direction, knife.TargetId)));
            Assert.Equal(unseen.Targets.Select(target => (target.Id, target.Body)), seen.Targets.Select(target => (target.Id, target.Body)));
        }

        Assert.True(hits > 0, "no knife ever stuck in somebody");
    }

    private static readonly FigureSkin Box = FigureSkin.OfBoxes([(new Vector3(0.4f, 2f, 0.4f), new Vector3(0f, 1f, 0f))]);

    private static (IReadOnlyList<Vector3>, IReadOnlyList<ushort>) Block(Vector3 at)
    {
        Vector3[] corners = [.. Enumerable.Range(0, 8).Select(bits => at + new Vector3((bits & 1) - 0.5f, bits & 2, ((bits & 4) / 4f) - 0.5f))];
        return (corners, [0, 2, 6, 0, 6, 4, 1, 3, 7, 1, 7, 5, 0, 1, 5, 0, 5, 4, 2, 3, 7, 2, 7, 6, 0, 1, 3, 0, 3, 2, 4, 5, 7, 4, 7, 6]);
    }

    private static ITarget Target(int id) => new TrainingDummy(id, Vector3.Zero);

    private static List<Measured> MeasuredAt(string enemy, bool awake) =>
        All.GetOrAdd((enemy, awake), _ => new Lazy<List<Measured>>(() => [.. Hits(enemy, awake).Select(Measure)])).Value;

    private static Measured Measure(Thrown thrown)
    {
        // Along the handle, from just behind the skin to its end.
        var pose = thrown.Pose(1f);
        var (from, to) = (Vector3.Transform(new Vector3(0f, 0f, -0.02f), pose), Vector3.Transform(new Vector3(0f, 0f, -0.17f), pose));
        var inside = thrown.Triangles.Any(corner => Goes(from, to, corner));
        var (flew, jump) = (thrown.Flew, thrown.LargestJump);

        // The half second after the hit: it reacts, trembles, strikes and walks on.
        var gaps = new List<float>();
        for (var tick = 0; tick <= 30 && thrown.World.StuckKnives.Contains(thrown.Held); tick++)
        {
            if (tick % 5 == 0 && thrown.Figure is not null)
            {
                gaps.Add(Gap(thrown.Triangles, thrown.Pose(1f)));
            }

            thrown.Finish();
            thrown.Tick();
        }

        return new Measured(gaps, inside, flew, jump);
    }

    private sealed record Measured(List<float> Gaps, bool HandleInside, bool Flew, float LargestJump);

    // Knives that have just hit `enemy`, each in a world of its own; the same ones every time.
    private static IEnumerable<Thrown> Hits(string enemy, bool awake)
    {
        var random = new Random(11);
        var found = 0;
        for (var shot = 0; shot < Throws * 4 && found < Throws; shot++)
        {
            var thrown = new Thrown(KnifeThrows.World(enemy, awake, shot % 2 == 0 ? 6 : 10, shot));
            var slot = KnifeThrows.Take(thrown.World);
            var wait = 90 + random.Next(120);
            for (var tick = 0; tick < wait; tick++)
            {
                thrown.Tick(PlayerInput.None with { SelectSlot = tick == 0 ? slot : null });
                thrown.Finish();
            }

            if (!KnifeThrows.Aim(thrown.World, random, Error))
            {
                continue;
            }

            for (var tick = 0; tick < 60; tick++)
            {
                thrown.Tick(PlayerInput.None with { Shoot = tick == 0 });
                thrown.Show();
                if (thrown.Held is not null)
                {
                    found++;
                    yield return thrown;
                    break;
                }

                thrown.Finish();
            }
        }
    }

    // How far the blade is from the nearest triangle: many points on it, the nearest point of each triangle.
    private static float Gap(IEnumerable<(Vector3 A, Vector3 B, Vector3 C)> triangles, Matrix4x4 pose)
    {
        var length = ThrowingKnivesPose.ThrownBladeLength * ThrowingKnivesPose.FileScale / ThrowingKnivesPose.ThrownScale;
        var blade = Enumerable.Range(0, 21).Select(i => Vector3.Transform(new Vector3(0f, 0f, length * i / 20f), pose)).ToList();
        var nearest = float.PositiveInfinity;
        foreach (var corner in triangles)
        {
            // Too far away to be nearer than what was found, by the circle around its first corner and half the blade.
            var reach = MathF.Max(Vector3.Distance(corner.A, corner.B), Vector3.Distance(corner.A, corner.C)) + (Vector3.Distance(blade[0], blade[^1]) / 2f);
            if (Vector3.Distance(corner.A, blade[10]) - reach < nearest)
            {
                nearest = MathF.Min(nearest, blade.Min(point => Vector3.Distance(point, OnTriangle(point, corner))));
            }
        }

        return nearest;
    }

    // Ericson, "Real-Time Collision Detection", 5.1.5.
    private static Vector3 OnTriangle(Vector3 p, (Vector3 A, Vector3 B, Vector3 C) corner)
    {
        var (a, b, c) = corner;
        var (ab, ac, ap) = (b - a, c - a, p - a);
        var (d1, d2) = (Vector3.Dot(ab, ap), Vector3.Dot(ac, ap));
        if (d1 <= 0f && d2 <= 0f)
        {
            return a;
        }

        var (d3, d4) = (Vector3.Dot(ab, p - b), Vector3.Dot(ac, p - b));
        if (d3 >= 0f && d4 <= d3)
        {
            return b;
        }

        var vc = (d1 * d4) - (d3 * d2);
        if (vc <= 0f && d1 >= 0f && d3 <= 0f)
        {
            return a + (ab * (d1 / (d1 - d3)));
        }

        var (d5, d6) = (Vector3.Dot(ab, p - c), Vector3.Dot(ac, p - c));
        if (d6 >= 0f && d5 <= d6)
        {
            return c;
        }

        var vb = (d5 * d2) - (d1 * d6);
        if (vb <= 0f && d2 >= 0f && d6 <= 0f)
        {
            return a + (ac * (d2 / (d2 - d6)));
        }

        var va = (d3 * d6) - (d5 * d4);
        if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f)
        {
            return b + ((c - b) * ((d4 - d3) / (d4 - d3 + d5 - d6)));
        }

        return a + (ab * (vb / (va + vb + vc))) + (ac * (vc / (va + vb + vc)));
    }

    // Whether the line goes through the triangle: its ends on both sides, and the three edges seen from it turn the same way.
    private static bool Goes(Vector3 from, Vector3 to, (Vector3 A, Vector3 B, Vector3 C) corner)
    {
        static float Volume(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => Vector3.Dot(Vector3.Cross(b - a, c - a), d - a);
        var (a, b, c) = corner;
        var (one, two, three) = (Volume(from, to, a, b), Volume(from, to, b, c), Volume(from, to, c, a));
        return Volume(a, b, c, from) * Volume(a, b, c, to) < 0f && ((one > 0f && two > 0f && three > 0f) || (one < 0f && two < 0f && three < 0f));
    }

    // A world with its picture, tick by tick.
    private sealed class Thrown
    {
        private readonly EnemiesAsDrawn _enemies;
        private readonly KnivesAsDrawn _knives;
        private Vector3? _tip;
        private Vector3? _heading;

        public Thrown(GameWorld world)
        {
            World = world;
            _enemies = new EnemiesAsDrawn(world, file => RepositoryFiles.Find($"assets/models/{file}"));
            _knives = new KnivesAsDrawn(_enemies.Figures);
        }

        public GameWorld World { get; }

        public StuckKnife Held { get; private set; } = null!;

        /// <summary>It was seen in flight before it hit.</summary>
        public bool Flew { get; private set; }

        /// <summary>The farthest its tip went from one picture to the next, as a multiple of the mean of that tick (<see cref="Show"/>).</summary>
        public float LargestJump { get; private set; }

        public DrawnFigure? Figure => _enemies.Figures.InThisPicture(Held.TargetId!.Value);

        public IEnumerable<(Vector3 A, Vector3 B, Vector3 C)> Triangles => _enemies.TrianglesOf(Held.TargetId!.Value);

        public Matrix4x4 Pose(float alpha) => _knives.Stuck(Held, alpha) ?? throw new InvalidOperationException("no seat");

        /// <summary>Ten pictures of the knife in this tick, in flight or arriving in the figure it hit.</summary>
        public void Show()
        {
            Held = World.StuckKnives.FirstOrDefault(knife => knife.TargetId is not null)!;

            // Off a wall a knife turns round at once, somewhere within the tick: that is no jump, the tick does not count.
            var heading = Held?.Direction ?? World.FlyingKnives.FirstOrDefault()?.Direction;
            var turned = _heading is { } before && heading is { } now && Vector3.Dot(before, now) < 0.99f;
            _heading = heading;
            var (largest, whole, steps) = (0f, 0f, 0);
            for (var picture = 1; picture <= 10; picture++)
            {
                if (Held is null && World.FlyingKnives.Count == 0)
                {
                    return;
                }

                Flew |= Held is null;
                var pose = Held is null ? _knives.Flying(World.FlyingKnives[0], picture / 10f) : Pose(picture / 10f);
                var tip = Vector3.Transform(new Vector3(0f, 0f, 0.2f), pose);
                if (_tip is { } last)
                {
                    var step = Vector3.Distance(last, tip);
                    (largest, whole, steps) = (MathF.Max(largest, step), whole + step, steps + 1);
                }

                _tip = tip;
            }

            if (steps == 10 && !turned)
            {
                LargestJump = MathF.Max(LargestJump, largest * steps / whole);
            }
        }

        public void Tick(PlayerInput input = default)
        {
            World.Tick(input);
            _enemies.Tick();
            _knives.Tick(World);
            _enemies.Draw();
        }

        public void Finish()
        {
            _knives.Shown();
            _enemies.Figures.Finish();
        }
    }
}
