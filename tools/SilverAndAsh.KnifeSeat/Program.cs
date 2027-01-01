// How far from the drawn figure a throwing knife sticks (issue #1875): before - on the round body of the rules - and now.
// A developer tool, not part of the game: it throws at every enemy in real worlds of SilverAndAsh.Core and draws them without
// a window, as the views do (EnemiesAsDrawn). Both columns come from the same throws.
//
//   dotnet run -c Release --project tools/SilverAndAsh.KnifeSeat -- [--hits 150] [--error 2.5] [--distances 6,10] [--seed 1] [--enemy ghoul]
//
// The gap is the shortest way from the blade (base to tip) to the drawn skin, 0 if it goes through it; "later" is its largest
// value in the 30 ticks after the hit, while the enemy reacts and moves. "Handle" is how many handles the thrower can see.
// "Shift" is how far beside its real line the knife ends, "step" the largest part of it that falls into one tick - with the
// bend over the last metres (FlightTrails.BendMetres) and, in brackets, without it.
//
// With --trails it counts something else: the knee at the end of the trail, which is how far that end is beside the way the knife
// was last drawn on in flight. For hits the enemy survives and for deadly ones (with the health of the game), one and two
// ticks per picture; "plain" is a knife that stays on its line to the end, as before issue #1875. Here --distances does not count.
using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Presentation;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var hitsWanted = int.Parse(Option("--hits") ?? "150");
var error = float.Parse(Option("--error") ?? "2.5") * MathF.PI / 180f;
var distances = (Option("--distances") ?? "6,10").Split(',').Select(int.Parse).ToList();
var seed = int.Parse(Option("--seed") ?? "1");
var models = Option("--models") ?? Path.Combine("assets", "models");
var only = Option("--enemy");

if (args.Contains("--trails"))
{
    Trails();
    return;
}

const int DrawTicks = 90;
const int FlightTicks = 60;
const int LaterTicks = 30;
const float HandleLength = 0.146f;

Console.WriteLine($"Up to {hitsWanted} hits per enemy and state, error {error * 180f / MathF.PI:0.0} degrees, seed {seed}; centimetres, before -> now\n");
Console.WriteLine("| Enemy | State | Hit | Knives | Gap, median | Gap, largest | Gap later, largest | Handle seen | Shift, median / largest | Step, largest |");
Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|");
foreach (var enemy in KnifeThrows.Enemies.Where(enemy => only is null || enemy == only))
{
    foreach (var awake in enemy == "dummy" ? [false] : new[] { false, true })
    {
        var all = Throw(enemy, awake);
        foreach (var grazed in new[] { false, true })
        {
            var hits = all.Where(hit => hit.Grazed == grazed).ToList();
            if (hits.Count == 0)
            {
                Console.WriteLine($"| {enemy} | {(awake ? "awake" : "at rest")} | {(grazed ? "grazed" : "exact")} | 0 | | | | | | |");
                continue;
            }

            Console.WriteLine(
                $"| {enemy} | {(awake ? "awake" : "at rest")} | {(grazed ? "grazed" : "exact")} | {hits.Count} "
                + $"| {Median(hits, hit => hit.Before.Gap)} -> {Median(hits, hit => hit.Now.Gap)} "
                + $"| {Largest(hits, hit => hit.Before.Gap)} -> {Largest(hits, hit => hit.Now.Gap)} "
                + $"| {Largest(hits, hit => hit.Before.Later)} -> {Largest(hits, hit => hit.Now.Later)} "
                + $"| {Share(hits, hit => hit.Before.Handle)} -> {Share(hits, hit => hit.Now.Handle)} "
                + $"| {Median(hits, hit => hit.Shift)} / {Largest(hits, hit => hit.Shift)} | {Largest(hits, hit => hit.Step)} ({Largest(hits, hit => hit.Shift)}) |");
        }
    }
}

return;

void Trails()
{
    Console.WriteLine($"Up to {hitsWanted} hits per row, error {error * 180f / MathF.PI:0.0} degrees, seed {seed}; centimetres\n");
    Console.WriteLine("| Enemy | State | Hit | Ticks per picture | Knives | Knee, median | Knee, 90 % | Knee, largest | Plain, 90 % | Plain, largest | Trail to seat, largest |");
    Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|");
    foreach (var (enemy, awake, deadly, ticks) in
        from enemy in KnifeThrows.Enemies
        where only is null || enemy == only
        from awake in enemy == "dummy" ? [false] : new[] { false, true }
        from deadly in new[] { true, false }
        from ticks in new[] { 1, 2 }
        select (enemy, awake, deadly, ticks))
    {
        var ends = KnifeTrailEnds.Of(enemy, awake, deadly, ticks, hitsWanted, seed, error, file => Path.Combine(models, file)).ToList();
        var row = $"| {enemy} | {(awake ? "awake" : "at rest")} | {(deadly ? "deadly" : "survived")} | {ticks} | {ends.Count} |";
        Console.WriteLine(ends.Count == 0
            ? row + " | | | | | |"
            : row + $" {At(0.5f, end => end.Knee)} | {At(0.9f, end => end.Knee)} | {At(1f, end => end.Knee)} | {At(0.9f, end => end.PlainKnee)} | {At(1f, end => end.PlainKnee)} "
                + (deadly ? "| |" : $"| {At(1f, end => end.Seat is { } seat ? Vector3.Distance(seat, end.End) : float.NaN)} |"));

        string At(float share, Func<KnifeTrailEnds.Ending, float> value) =>
            $"{100f * ends.Select(value).Order().ElementAt(Math.Min((int)(ends.Count * share), ends.Count - 1)):0.0}";
    }
}

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

static string Median(List<Hit> hits, Func<Hit, float> value) => $"{100f * hits.Select(value).Order().ElementAt(hits.Count / 2):0.0}";

static string Largest(List<Hit> hits, Func<Hit, float> value) => $"{100f * hits.Max(value):0.0}";

static string Share(List<Hit> hits, Func<Hit, bool> value) => $"{100.0 * hits.Count(value) / hits.Count:0} %";

List<Hit> Throw(string enemy, bool awake)
{
    var random = new Random(seed);
    var hits = new List<Hit>();
    for (var shot = 0; shot < hitsWanted * 4 && hits.Count < hitsWanted; shot++)
    {
        var world = KnifeThrows.World(enemy, awake, distances[shot % distances.Count], seed + shot);
        var drawn = new EnemiesAsDrawn(world, file => Path.Combine(models, file));
        var knives = new KnivesAsDrawn(drawn.Figures);
        var straight = new KnivesAsDrawn(drawn.Figures, bends: false);
        var slot = KnifeThrows.Take(world);
        var wait = DrawTicks + random.Next(120);
        for (var tick = 0; tick < wait; tick++)
        {
            Tick(world, drawn, knives, straight, PlayerInput.None with { SelectSlot = tick == 0 ? slot : null });
            Finish(drawn, knives, straight);
        }

        if (!KnifeThrows.Aim(world, random, error))
        {
            continue;
        }

        if (One(world, drawn, knives, straight) is { } hit)
        {
            hits.Add(hit);
        }
    }

    return hits;
}

// One throw: how its knife sticks, or null if it hits nobody (or the one it hits is gone before LaterTicks).
Hit? One(GameWorld world, EnemiesAsDrawn drawn, KnivesAsDrawn knives, KnivesAsDrawn straight)
{
    var beside = new List<Vector3> { Vector3.Zero };
    for (var tick = 0; tick < FlightTicks; tick++)
    {
        Tick(world, drawn, knives, straight, PlayerInput.None with { Shoot = tick == 0 });
        foreach (var flying in world.FlyingKnives)
        {
            knives.Flying(flying);
            beside.Add(knives.Trails.Head(flying.Id, 1f) is { } bent && straight.Trails.Head(flying.Id, 1f) is { } plain ? bent.Point - plain.Point : Vector3.Zero);
        }

        if (world.StuckKnives.FirstOrDefault(knife => knife.TargetId is not null) is not { } held)
        {
            Finish(drawn, knives, straight);
            continue;
        }

        // From so near that it never was in flight: there is no way to measure.
        if (straight.Trails.HitOf(held.Id, held.Direction) is not { Point: var onLine }
            || knives.Seat(held) is not { } seat || drawn.Figures.InThisPicture(held.TargetId!.Value) is not { } figure)
        {
            return null;
        }

        var target = world.Targets.First(target => target.Id == held.TargetId);
        var grazed = !target.ShotBodies.Any(body => Raycast.AgainstCylinder(onLine - held.Direction, held.Direction, body) is not null);
        beside.Add(seat.Point - onLine);
        var step = Enumerable.Range(1, beside.Count - 1).Max(i => Across(beside[i] - beside[i - 1], held.Direction));
        var eye = world.Player.EyePosition;
        var now = new Stuck(Gap(figure, knives.Stuck(held)!.Value), 0f, HandleSeen(figure, knives.Stuck(held)!.Value, eye));
        var before = new Stuck(Gap(figure, Old(held, drawn)), 0f, HandleSeen(figure, Old(held, drawn), eye));
        var (laterNow, laterBefore) = (now.Gap, before.Gap);
        for (var later = 0; later < LaterTicks; later++)
        {
            Finish(drawn, knives, straight);
            Tick(world, drawn, knives, straight, PlayerInput.None);
            if (!world.StuckKnives.Contains(held) || knives.Stuck(held) is not { } pose)
            {
                break;
            }

            figure = drawn.Figures.InThisPicture(held.TargetId!.Value)!;
            laterNow = MathF.Max(laterNow, Gap(figure, pose));
            laterBefore = MathF.Max(laterBefore, Gap(figure, Old(held, drawn)));
        }

        return new Hit(grazed, before with { Later = laterBefore }, now with { Later = laterNow }, Across(seat.Point - onLine, held.Direction), step);
    }

    return null;
}

static void Tick(GameWorld world, EnemiesAsDrawn drawn, KnivesAsDrawn knives, KnivesAsDrawn straight, PlayerInput input)
{
    world.Tick(input);
    drawn.Tick();
    knives.Tick(world);
    straight.Tick(world);
    drawn.Draw();
}

// The end of a picture.
static void Finish(EnemiesAsDrawn drawn, KnivesAsDrawn knives, KnivesAsDrawn straight)
{
    knives.Shown();
    straight.Shown();
    drawn.Figures.Finish();
}

// Where the knife was drawn before: on the round body, moved by the tremble alone.
static Matrix4x4 Old(StuckKnife held, EnemiesAsDrawn drawn) =>
    ThrowingKnivesPose.Stuck(TrembleOverlays.Shift(held, held.Point, drawn.OffsetOf), held.Direction, held.Id);

static Vector3 At(Matrix4x4 pose, float metres) => Vector3.Transform(new Vector3(0f, 0f, metres * ThrowingKnivesPose.FileScale / ThrowingKnivesPose.ThrownScale), pose);

static float Gap(DrawnFigure figure, Matrix4x4 pose)
{
    var (from, to) = (At(pose, 0f), At(pose, ThrowingKnivesPose.ThrownBladeLength));
    return figure.Skin!.Crossed(figure.Frames, from, to) is not null ? 0f : figure.Skin.Nearest(figure.Frames, from, to)!.Value.Beside;
}

static bool HandleSeen(DrawnFigure figure, Matrix4x4 pose, Vector3 eye) =>
    new[] { 0.3f, 0.65f, 1f }.Count(share => figure.Skin!.Crossed(figure.Frames, eye, At(pose, -HandleLength * share)) is null) >= 2;

static float Across(Vector3 way, Vector3 direction) => (way - (direction * Vector3.Dot(way, direction))).Length();

internal readonly record struct Stuck(float Gap, float Later, bool Handle);

internal readonly record struct Hit(bool Grazed, Stuck Before, Stuck Now, float Shift, float Step);
