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
using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Presentation;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var hitsWanted = int.Parse(Option("--hits") ?? "150");
var error = float.Parse(Option("--error") ?? "2.5") * MathF.PI / 180f;
var distances = (Option("--distances") ?? "6,10").Split(',').Select(int.Parse).ToList();
var seed = int.Parse(Option("--seed") ?? "1");
var models = Option("--models") ?? Path.Combine("assets", "models");
var only = Option("--enemy");

const int DrawTicks = 90;
const int FlightTicks = 60;
const int LaterTicks = 30;
const float HandleLength = 0.146f;

string[] enemies = ["ghoul", "strong-ghoul", "bat", "skeleton", "warden", "gorm", "dummy"];
Console.WriteLine($"Up to {hitsWanted} hits per enemy and state, error {error * 180f / MathF.PI:0.0} degrees, seed {seed}; centimetres, before -> now\n");
Console.WriteLine("| Enemy | State | Hit | Knives | Gap, median | Gap, largest | Gap later, largest | Handle seen | Shift, median / largest | Step, largest |");
Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|");
foreach (var enemy in enemies.Where(enemy => only is null || enemy == only))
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
        var world = World(enemy, awake, distances[shot % distances.Count], seed + shot);
        var drawn = new EnemiesAsDrawn(world, file => Path.Combine(models, file));
        var knives = new KnivesAsDrawn(drawn.Figures);
        var straight = new KnivesAsDrawn(drawn.Figures, bends: false);
        world.Give(world.Player, GiveOptions.Find("throwingknives"));
        var slot = Enumerable.Range(0, world.Player.RangedSlots.Count).First(index => world.Player.RangedSlots[index]?.Kind == WeaponKind.ThrowingKnives);
        var off = new Vector2(Normal(random), Normal(random)) * error;
        var wait = DrawTicks + random.Next(120);
        for (var tick = 0; tick < wait; tick++)
        {
            Tick(world, drawn, knives, straight, PlayerInput.None with { SelectSlot = tick == 0 ? slot : null });
            drawn.Figures.Finish();
        }

        if (world.Targets.FirstOrDefault(target => target.IsHittable) is not { } target)
        {
            continue;
        }

        var bodies = target.ShotBodies;
        var body = bodies[random.Next(bodies.Count)];
        var to = body.Position + new Vector3(0f, body.Height * random.NextSingle(), 0f) - world.Player.EyePosition;
        var (yaw, pitch) = (MathF.Atan2(to.X, to.Z) + off.X, MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length()) + off.Y);
        PhotoStudio.Face(
            world.Player, world.Player.EyePosition + new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch)));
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
            drawn.Figures.Finish();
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
            drawn.Figures.Finish();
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

static float Normal(Random random) =>
    MathF.Sqrt(-2f * MathF.Log(1f - random.NextSingle())) * MathF.Cos(MathF.Tau * random.NextSingle());

static GameWorld World(string enemy, bool awake, int distance, int seed)
{
    var balance = Balance.Default;
    var slow = awake ? 1f : 0f;
    var strong = enemy == "strong-ghoul" ? 1f : 0f;
    balance = balance with
    {
        Player = balance.Player with { MaxHealth = 1_000_000 },
        Ghoul = balance.Ghoul with { Speed = balance.Ghoul.Speed * slow, MaxHealth = 1_000_000 },
        GhoulLeap = awake ? balance.GhoulLeap : balance.GhoulLeap with { MinDistance = 1000f, MaxDistance = 1000f },
        Variants = balance.Variants with { Ghoul = balance.Variants.Ghoul with { MinDistance = 0, Chance = strong, ChancePerStep = 0f, MaxChance = strong } },
        Dummy = balance.Dummy with { MaxHealth = 1_000_000 },
        Bat = balance.Bat with
        {
            CircleSpeed = awake ? balance.Bat.CircleSpeed : 0.001f, FlySpeed = awake ? balance.Bat.FlySpeed : 0.001f, SightRange = awake ? balance.Bat.SightRange : 0f,
            MaxHealth = 1_000_000,
        },
        CrossbowSkeleton = balance.CrossbowSkeleton with { WalkSpeed = balance.CrossbowSkeleton.WalkSpeed * slow, EvadeSpeed = balance.CrossbowSkeleton.EvadeSpeed * slow, MaxHealth = 1_000_000 },
        CryptWarden = balance.CryptWarden with { Speed = balance.CryptWarden.Speed * slow, MaxHealth = 1_000_000 },
        Gorm = balance.Gorm with { Speed = balance.Gorm.Speed * slow, MaxHealth = 1_000_000 },
    };

    // A hall 7 cells wide, the player in the third row; the enemy `distance` metres before them by whole cells of 2 m.
    var row = 2 + (distance / 2);
    char? symbol = enemy switch { "ghoul" or "strong-ghoul" => 'G', "bat" => 'B', "gorm" => 'T', "dummy" => 'D', _ => null };
    var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, row + 6).Select(z => string.Concat(Enumerable.Range(0, 7).Select(
        x => (x, z) == (3, 2) ? 'P' : (x, z) == (3, row) && symbol is { } there ? there : '.')))));
    (int, int)[] cell = [(3, row)];
    level = enemy switch
    {
        "skeleton" => level.WithEnemies([], [], skeletonCells: cell),
        "warden" => level.WithEnemies([], [], wardenCells: cell),
        _ => level,
    };
    return new GameWorld(level, seed, balance);
}

internal readonly record struct Stuck(float Gap, float Later, bool Handle);

internal readonly record struct Hit(bool Grazed, Stuck Before, Stuck Now, float Shift, float Step);
