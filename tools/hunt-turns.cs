// How enemies turn to and fro while they hunt a player round a teleporter (issue #1785): how long, how far, how near to him, and by
// which rule of EnemySteering. A developer tool, not part of the game: it plays the runs of `BotRun hunt` and looks closer.
//
//   dotnet run -c Release tools/hunt-turns.cs -- [--seeds 1..200] [--tries 3] [--site BossGate] [--hunters ghoul,strong]
//                                                [--repo .] [--balance FILE] [--from 5] [--each] [--looks] [--trace SEED/TRY/HUNTER/standing|walking]
//   dotnet run -c Release tools/hunt-turns.cs -- --fight [--seeds 1..40] [--weapons blade,pistol] [--repo .] [--balance FILE] [--each]
//
// --balance another balance.json than that of --repo, to play the same runs with other values (attackTurns.waitSlack)
// --from    from so many turns on a run is listed (the bot calls more than 4 a finding)
// --each    a row for every listed run
// --looks   the player turns to the hunter once he stands; else he looks where he walked last, as in the bot
// --trace   every tick of this one run instead, from the tick on in which the player stands, until the first hit
//
// Same levels, starts and seeds as `hunt`: HuntMode draws them, only what plays a run is exchanged (HuntMode.Chaser). Every run is
// also played without the teleporter. Counted from the tick in which the player stands until the first hit:
//
//   turns      as the bot counts them: one step against the one before by more than 120 degrees
//   wobble     seconds from the first of these turns to the last one
//   went       metres it walked in that time, and how far the two farthest places of it lay apart
//   player     its distance to the player meanwhile, middle to middle, least and most
//   hit after  seconds until the first hit, and without the teleporter
//   off view   degrees between where the player looks and the hunter, least and most; the picture shows 51 to either side (16:9)
//   rules      what moved it during the wobble, in ticks: see RuleOf below
//
// --fight plays whole levels up to Gorm instead, with the bot of `BotRun fight` and a player who cannot die, and counts how often a
// ghoul trembles while it chases: three such turns within a second, and then none for a second before the next one counts. In view:
// less than 51 degrees off where the player looks. By the teleporter: less than 4 m from its middle.
//
// The assembly carries the name of the test project so that it sees the internals of Core and of the bot (InternalsVisibleTo).
#:project SilverAndAsh.BotRun/SilverAndAsh.BotRun.csproj
#:property PublishAot=false
#:property AssemblyName=SilverAndAsh.Core.Tests

using System.Globalization;
using System.Numerics;
using System.Reflection;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const int Second = SimulationClock.TicksPerSecond;
var repo = Option("--repo") ?? ".";
var range = (Option("--seeds") ?? "1..200").Split("..").Select(int.Parse).ToArray();
var tries = int.Parse(Option("--tries") ?? "3");
var site = Enum.Parse<TeleporterSite>(Option("--site") ?? "BossGate", ignoreCase: true);
var hunters = (Option("--hunters") ?? "ghoul,strong").Split(',').Select(name => name == "strong" ? "strong ghoul" : name).ToList();
var from = int.Parse(Option("--from") ?? "5");
var each = args.Contains("--each");
var trace = Option("--trace")?.Split('/');

var loaded = BalanceFile.Load(Option("--balance") ?? Path.Combine(repo, "assets", "balance.json"));
foreach (var warning in loaded.Warnings)
{
    Console.Error.WriteLine(warning);
}

Play.Use(loaded.Balance);
var zero = new LevelZero(RoomTemplateParser.LoadAll(Path.Combine(repo, "assets", "rooms")));
if (trace is not null)
{
    (range, tries) = ([int.Parse(trace[0])], int.Parse(trace[1]) + 1);
    hunters = [trace[2] == "strong" ? "strong ghoul" : trace[2]];
}

if (args.Contains("--fight"))
{
    Fight();
    return;
}

var looks = args.Contains("--looks");
var runs = new System.Collections.Concurrent.ConcurrentDictionary<string, Run>();
Parallel.For(range[0], range[^1] + 1, new ParallelOptions { MaxDegreeOfParallelism = 3 }, seed =>
{
    var level = zero.Build(seed, Play.Balance);
    if (level.Teleporters?.FirstOrDefault(plan => plan.Site == site) is not { } plan)
    {
        return;
    }

    var middle = level.Level.CellCenter(plan.X, plan.Z);
    var mode = new HuntMode
    {
        Tries = tries,
        Site = site,
        Chaser = (world, start, report, context) =>
        {
            // "seed 92 hunt strong ghoul standing try 1[ without teleporter]"
            var skip = !hunters.Any(name => context.Contains($" hunt {name} ", StringComparison.Ordinal));
            if (skip)
            {
                return new HuntMode.Outcome(0, 0, start.Enemy);
            }

            var steps = Chase(world, start, report, context, looks);
            runs[context] = new Run(seed, context, start, middle, steps);
            return new HuntMode.Outcome(null, 0, start.Enemy);   // looks wrong to the mode, so it always plays the control too
        },
    };
    mode.InLevel(level, seed, new Report(holdLines: true));
});

if (trace is not null)
{
    PrintTrace(runs.Values.Single(run => run.Context.EndsWith($"{trace[3]} try {trace[1]}", StringComparison.Ordinal)));
    return;
}

const string Without = " without teleporter";
var played = runs.Values.Where(run => !run.Context.EndsWith(Without, StringComparison.Ordinal)).OrderBy(run => run.Seed).ThenBy(run => run.Context, StringComparer.Ordinal).ToList();
Console.WriteLine($"site {site}, seeds {range[0]}..{range[^1]}, {tries} tries, {string.Join(" and ", hunters)}: {played.Count} runs");
Console.WriteLine();
Console.WriteLine("| turns | runs | wobble s, mean / longest | hit later than without the teleporter s, mean / most | never hit |");
Console.WriteLine("|---|---|---|---|---|");
foreach (var (least, most) in new[] { (0, 0), (1, 1), (2, 2), (3, 4), (5, 8), (9, int.MaxValue) })
{
    var some = played.Where(run => run.Turns.Count >= least && run.Turns.Count <= most).ToList();
    var late = some.Where(run => run.Hit && Control(run).Hit).Select(run => run.Seconds - Control(run).Seconds).ToList();
    Console.WriteLine($"| {(least == most ? $"{least}" : most == int.MaxValue ? $"{least}+" : $"{least}-{most}")} | {some.Count} | "
        + $"{Mean(some.Select(run => run.Wobble))} / {Most(some.Select(run => run.Wobble))} | {Mean(late)} / {Most(late)} | {some.Count(run => !run.Hit)} |");
}

Console.WriteLine();
var listed = played.Where(run => run.Turns.Count >= from).ToList();
Console.WriteLine($"{listed.Count} run(s) with {from} turns or more, {listed.Count(run => Control(run).Turns.Count >= from)} of them also without the teleporter");
if (each)
{
    Console.WriteLine();
    Console.WriteLine("| run | turns | wobble s | went m / apart m | player m | off view deg | hit after s / without | rules in the wobble |");
    Console.WriteLine("|---|---|---|---|---|---|---|---|");
    foreach (var run in listed)
    {
        var some = run.InWobble;
        var far = some.Max(a => some.Max(b => Play.Distance(a.At, b.At)));
        var went = some.Zip(some.Skip(1), (a, b) => Play.Distance(a.At, b.At)).Sum();
        var rules = some.GroupBy(step => step.Rule).OrderByDescending(group => group.Count()).Select(group => $"{group.Key} {group.Count()}");
        var gap = some.Select(step => Play.Distance(step.At, step.Player)).ToList();
        Console.WriteLine($"| {run.Context} | {run.Turns.Count} | {run.Wobble:0.00} | {went:0.00} / {far:0.00} | {gap.Min():0.00}-{gap.Max():0.00} | {some.Min(step => step.OffView):0}-{some.Max(step => step.OffView):0} | "
            + $"{(run.Hit ? $"{run.Seconds:0.0}" : "never")} / {(Control(run).Hit ? $"{Control(run).Seconds:0.0}" : "never")} | {string.Join(", ", rules)} |");
    }
}

Run Control(Run run) => runs[run.Context + Without];

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

static string Mean(IEnumerable<float> values) => values.Any() ? $"{values.Average():0.00}" : "-";

static string Most(IEnumerable<float> values) => values.Any() ? $"{values.Max():0.00}" : "-";

// As HuntMode.Chase, but every tick is kept from the one on in which the player stands.
static List<Step> Chase(GameWorld world, HuntMode.Start start, Report report, string context, bool looks)
{
    var walk = new Random(start.WalkSeed);
    var stroll = start.Walking ? HuntMode.Stroll : 0;
    var play = new Play(world, report, context);
    CoreInternals.PlaceAt(world.Player, start.Player);
    var enemy = world.Targets.Single();
    Play.PlaceEnemyAt(enemy, start.Enemy);
    enemy.TakeDamage(1, []);
    var steps = new List<Step>();
    for (var tick = 0; tick < HuntMode.Seconds * Second; tick++)
    {
        var input = tick >= stroll ? PlayerInput.None
            : Play.Forward with { Look = tick % 20 == 0 ? new Vector2((float)walk.NextDouble() * 3000f, 0f) : Vector2.Zero };
        var health = world.Player.Health;
        if (looks && tick >= stroll)
        {
            play.Face(enemy.Body.Position);
        }

        play.Tick(input);
        var hit = tick >= stroll && world.Player.Health < health;
        if (tick >= stroll - 1)
        {
            var (rule, next) = RuleOf(enemy);
            steps.Add(new Step(tick, enemy.Body.Position, world.Player.Position, StateOf(enemy), rule, next, OffView(world.Player, enemy), hit));
        }

        if (hit)
        {
            break;
        }
    }

    return steps;
}

static float OffView(Player player, ITarget enemy)
{
    var way = (enemy.Body.Position - player.Position) with { Y = 0f };
    return way.Length() < 0.01f ? 0f : MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(way), player.View.FlatForward), -1f, 1f)) * 180f / MathF.PI;
}

// Whole levels with the fighting bot: how often a ghoul trembles, where, and whether the player could see it.
void Fight()
{
    const int Limit = 60 * 60 * 20;
    const int StuckAfter = 60 * 45;
    if (!FightWeapons.TryParse(Option("--weapons") ?? "blade,pistol", out var weapons))
    {
        Console.Error.WriteLine($"Unknown weapon. Valid: all, {FightWeapons.Known}.");
        Environment.ExitCode = 2;
        return;
    }

    var levels = Enumerable.Range(range[0], range[^1] - range[0] + 1).SelectMany(seed => weapons.Select(weapon => (seed, weapon))).ToList();
    var found = new System.Collections.Concurrent.ConcurrentBag<Tremble>();
    long chased = 0, chasedBy = 0;
    var won = 0;
    Parallel.ForEach(levels, new ParallelOptions { MaxDegreeOfParallelism = 3 }, level =>
    {
        var world = zero.NewRun(level.seed, Play.Balance);
        FightMode.GiveStartWeapon(world, level.weapon);
        var play = new Play(world, new Report(holdLines: true), $"seed {level.seed} fight {level.weapon}");
        var bot = new FightBot(play, level.weapon, Play.Balance);
        var ghouls = new Dictionary<int, (TurnCounter Counter, Queue<long> Turns, long Quiet)>();
        var (done, changed) = (0, 0L);
        while (!world.IsWon && !world.Player.IsDead && world.Ticks < Limit && world.Ticks - changed < StuckAfter)
        {
            play.Tick(bot.Next());
            var now = world.Rooms.Count(room => room.IsCleared) + world.Statistics.DamageDealt;
            (done, changed) = now == done ? (done, changed) : (now, world.Ticks);
            foreach (var ghoul in world.Targets.OfType<Ghoul>())
            {
                if (ghoul.State != GhoulState.Chasing || !ghoul.IsHittable)   // a dead one keeps its state
                {
                    ghouls.Remove(ghoul.Id);
                    continue;
                }

                if (!ghouls.TryGetValue(ghoul.Id, out var seen))
                {
                    seen = (new TurnCounter(ghoul.Body.Position), new Queue<long>(), 0);
                }

                var by = world.Teleporters.Any(teleporter => Play.Distance(teleporter.Position, ghoul.Body.Position) < 4f);
                Interlocked.Increment(ref chased);
                Interlocked.Add(ref chasedBy, by ? 1 : 0);
                var before = seen.Counter.Turns;
                seen.Counter.Step(ghoul.Body.Position);
                if (seen.Counter.Turns > before)
                {
                    seen.Turns.Enqueue(world.Ticks);
                }

                while (seen.Turns.Count > 0 && seen.Turns.Peek() <= world.Ticks - Second)
                {
                    seen.Turns.Dequeue();
                }

                if (seen.Turns.Count >= 3)
                {
                    if (world.Ticks >= seen.Quiet)
                    {
                        var others = world.Targets.Count(other => other.Id != ghoul.Id && other.IsHittable && Play.Distance(other.Body.Position, ghoul.Body.Position) < 3f);
                        found.Add(new Tremble(play.Context, world.Ticks, by, OffView(world.Player, ghoul),
                            Play.Distance(ghoul.Body.Position, world.Player.Position), others, RuleOf(ghoul).Rule));
                    }

                    seen.Quiet = world.Ticks + Second;
                }

                ghouls[ghoul.Id] = seen;
            }
        }

        Interlocked.Add(ref won, world.IsWon ? 1 : 0);
    });

    var all = found.OrderBy(one => one.Run, StringComparer.Ordinal).ThenBy(one => one.Tick).ToList();
    Console.WriteLine($"fight, seeds {range[0]}..{range[^1]}, {string.Join(" and ", weapons)}: {levels.Count} runs, {won} up to the end");
    Console.WriteLine();
    Console.WriteLine("| ghouls | chased for min | trembles | in view | alone, nobody within 3 m | alone and in view |");
    Console.WriteLine("|---|---|---|---|---|---|");
    foreach (var (name, ticks, some) in new[] { ("everywhere", chased, all), ("by the teleporter", chasedBy, all.Where(one => one.ByTeleporter).ToList()) })
    {
        Console.WriteLine($"| {name} | {ticks / (60f * Second):0.0} | {some.Count} | {some.Count(one => one.OffView < 51f)} | {some.Count(one => one.Others == 0)} | "
            + $"{some.Count(one => one.Others == 0 && one.OffView < 51f)} |");
    }

    if (each)
    {
        Console.WriteLine();
        Console.WriteLine("| run | tick | by the teleporter | off view deg | player m | others within 3 m | rule |");
        Console.WriteLine("|---|---|---|---|---|---|---|");
        foreach (var one in all)
        {
            Console.WriteLine($"| {one.Run} | {one.Tick} | {(one.ByTeleporter ? "yes" : "")} | {one.OffView:0} | {one.Distance:0.00} | {one.Others} | {one.Rule} |");
        }
    }
}

static string StateOf(ITarget enemy) => enemy.GetType().GetProperty("State")?.GetValue(enemy)?.ToString() ?? "-";

// What moved it in this tick, read from private fields. It waits for its turn to attack, or one of the rules of EnemySteering leads it:
//   waits      AttackTurns did not let it attack: it prowls round the player (Prowling)
//   round      RoundWalk, round a column or the staircase
//   mirrors    straight on past the mirrors of the teleporter (HeadsStraightByTheMirrors)
//   straight   straight on, nothing between on the map of the ways
//   fitted     a way that fits the body past props (FittedWay)
//   grid       the next waypoint of the grid search
static (string Rule, Vector3? Next) RuleOf(ITarget enemy)
{
    const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
    if (enemy.GetType().GetField("_steering", Hidden)?.GetValue(enemy) is not EnemySteering steering)
    {
        return ("-", null);
    }

    if (IsWaiting(enemy))
    {
        return ("waits", null);
    }

    // A rule an older state of the game does not have yet: never.
    object? Of(string field) => typeof(EnemySteering).GetField(field, Hidden)?.GetValue(steering);
    Vector3? next = steering.Waypoints.Count > 0 ? steering.Waypoints[0] : null;
    return (Of("_goesRound") is true ? "round" : next is null ? Of("_mirrorTicksLeft") is > 0 ? "mirrors" : "straight"
        : Of("_followsFittedWay") is true ? "fitted" : "grid", next);
}

// True if it asked AttackTurns in this tick and was sent to wait.
static bool IsWaiting(ITarget enemy)
{
    const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    if (enemy.GetType().GetField("_turns", Any)?.GetValue(enemy) is not AttackTurns turns)
    {
        return false;
    }

    var waits = (System.Collections.IDictionary)typeof(AttackTurns).GetField("_waits", Any)!.GetValue(turns)!;
    var now = typeof(AttackTurns).GetField("_now", Any)!.GetValue(turns);
    return waits[enemy.Id] is { } wait && Equals(wait.GetType().GetProperty("AskedAt", Any)!.GetValue(wait), now);
}

// One line for every run of ticks that go the same way: ticks since the player stands, places from the teleporter's middle.
static void PrintTrace(Run run)
{
    Console.WriteLine($"{run.Context}; places in metres from the teleporter's middle; the player stands at {Flat(run.Steps[^1].Player - run.Middle)}");
    Console.WriteLine(FormattableString.Invariant($"start: {run.Start}"));
    Console.WriteLine($"{run.Turns.Count} turns, {run.Wobble:0.00} s from the first to the last, {(run.Hit ? $"hit after {run.Seconds:0.00} s" : "never hit")}");
    Console.WriteLine();
    Console.WriteLine("| tick | place | heading deg | step cm | to the player m | off view deg | state | rule | next waypoint | |");
    Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|");
    var first = run.Steps[0].Tick;
    var told = (Heading: float.NaN, Rule: "", State: "");
    for (var i = 1; i < run.Steps.Count; i++)
    {
        var (step, before) = (run.Steps[i], run.Steps[i - 1]);
        var way = (step.At - before.At) with { Y = 0f };
        var heading = way.Length() > 0.001f ? MathF.Atan2(way.X, way.Z) * 180f / MathF.PI : float.NaN;
        var turned = run.Turns.Contains(i);
        if (turned || step.Hit || step.Rule != told.Rule || step.State != told.State || !(MathF.Abs(MathF.IEEERemainder(heading - told.Heading, 360f)) < 15f || float.IsNaN(heading)))
        {
            Console.WriteLine($"| {step.Tick - first} | {Flat(step.At - run.Middle)} | {heading:0} | {way.Length() * 100f:0.0} | {Play.Distance(step.At, step.Player):0.00} | {step.OffView:0} | {step.State} | {step.Rule} | "
                + $"{(step.Next is { } next ? Flat(next - run.Middle) : "")} | {(turned ? "TURN" : "")}{(step.Hit ? "HIT" : "")} |");
            told = (heading, step.Rule, step.State);
        }
    }
}

static string Flat(Vector3 place) => $"({place.X:0.00}, {place.Z:0.00})";

internal sealed record Step(int Tick, Vector3 At, Vector3 Player, string State, string Rule, Vector3? Next, float OffView, bool Hit);

internal sealed record Tremble(string Run, long Tick, bool ByTeleporter, float OffView, float Distance, int Others, string Rule);

internal sealed class Run
{
    public Run(int seed, string context, HuntMode.Start start, Vector3 middle, List<Step> steps)
    {
        (Seed, Context, Start, Middle, Steps) = (seed, context, start, middle, steps);

        // The bot's own counter, asked after every step.
        var counter = new TurnCounter(steps[0].At);
        for (var i = 1; i < steps.Count; i++)
        {
            var before = counter.Turns;
            counter.Step(steps[i].At);
            if (counter.Turns > before)
            {
                Turns.Add(i);
            }
        }
    }

    public int Seed { get; }

    public string Context { get; }

    public HuntMode.Start Start { get; }

    public Vector3 Middle { get; }

    /// <summary>Every tick from the last one before the player stands.</summary>
    public List<Step> Steps { get; }

    /// <summary>The steps (places in <see cref="Steps"/>) at which it turned.</summary>
    public List<int> Turns { get; } = [];

    public bool Hit => Steps[^1].Hit;

    public float Seconds => (Steps.Count - 1) / (float)SimulationClock.TicksPerSecond;

    public float Wobble => Turns.Count < 2 ? 0f : (Turns[^1] - Turns[0]) / (float)SimulationClock.TicksPerSecond;

    public List<Step> InWobble => Turns.Count == 0 ? [] : Steps.GetRange(Turns[0], Turns[^1] - Turns[0] + 1);
}
