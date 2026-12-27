using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>
/// Mode "hunt" (issue #1509): a hunt round a solid body - the teleporter of a generated level, with its chests. One
/// enemy starts a few metres from it, the player close to it, once standing and once walking off first. It is a finding
/// if the enemy does not hit him although it does in the same level without the teleporter, or if it keeps turning back
/// and forth once he stands. A bat plays on after its first hit (issue #1694): it must also bite, not only spit, and must not
/// hang still in the air. The seeds are only collected while the run goes; <see cref="PlayAndPrint"/> plays them.
/// </summary>
internal sealed class HuntMode
{
    /// <summary>How long an enemy has to hit the player, counted from the start (the walk included).</summary>
    public const int Seconds = 90;

    /// <summary>The walking player walks this long, to a new side every <see cref="TurnEvery"/> ticks, then stands.</summary>
    public const int Stroll = 240;

    private const int TurnEvery = 20;

    /// <summary>A bat that hangs still for longer than this is a finding (seconds), if it does not bite either: more than three times what lies between two dives.</summary>
    public const int StillSeconds = 20;

    /// <summary>From this many levels on, a hunter that was never checked makes the run a finding.</summary>
    private const int EnoughLevels = 6;

    /// <summary>The player starts this close to the teleporter's middle at most, the enemy between the two others (m).</summary>
    private const float ByTheBody = 1.6f;

    private const float NearestStart = 2f;

    private const float FarthestStart = 4.5f;

    /// <summary>Both start this far from the middle of a chest, plus their radius (m).</summary>
    private const float ByTheChest = 0.75f;

    private readonly List<int> _seeds = [];
    private IReadOnlyList<RoomTemplate>? _templates;

    public int Tries { get; set; } = 3;

    public TeleporterSite Site { get; set; } = TeleporterSite.Midway;

    public int Parallel { get; set; } = 1;

    /// <summary>The level of a seed, instead of one built from the templates (a test puts in its own).</summary>
    internal Func<int, GeneratedLevel>? Levels { get; init; }

    /// <summary>What plays one run: <see cref="Chase"/> (a test answers for itself).</summary>
    internal Func<GameWorld, Start, Report, string, Outcome> Chaser { get; init; } = Chase;

    /// <summary>One kind of hunter: its body, how it gets into the level, and the balancing that makes it what it is.</summary>
    internal sealed record Hunter(
        string Name, float Radius, Func<Level, (int X, int Z), Level> Enter, Func<Balance, Balance> Balanced);

    // A new kind of hunter is one more line here (a test is red as long as an enemy of the game has none). Gorm is left
    // out: he does not fit beside a teleporter everywhere.
    internal static readonly Hunter[] Hunters =
    [
        new("ghoul", BodySizes.Ghoul.Radius, (level, at) => level.WithEnemies([at], []), balance => Ghouls(balance, strong: false)),
        new("strong ghoul", BodySizes.Ghoul.Radius, (level, at) => level.WithEnemies([at], []), balance => Ghouls(balance, strong: true)),
        new("warden", BodySizes.CryptWarden.Radius, (level, at) => level.WithEnemies([], [], null, [at]), balance => balance),
        new("skeleton", BodySizes.CrossbowSkeleton.Radius, (level, at) => level.WithEnemies([], [], null, null, [at]), balance => balance),
        new("bat", BodySizes.Bat.Radius, (level, at) => level.WithEnemies([], [at]), balance => balance),
    ];

    private static Balance Ghouls(Balance balance, bool strong) => balance with
    {
        Variants = balance.Variants with { Ghoul = balance.Variants.Ghoul with { MinDistance = strong ? 0 : 99, Chance = 1f, MaxChance = 1f } },
    };

    /// <summary>One start: where the player and the enemy stand, and whether the player walks off first.</summary>
    internal readonly record struct Start(Vector3 Player, Vector3 Enemy, bool Walking, int WalkSeed);

    /// <summary>
    /// How one run ended: the tick of the hit (or null), the turns after the walk, where the enemy stood. For a bat also the
    /// ticks it hung still without a bite at a stretch at most, and whether it never bit (its spit alone is a hit, too); for a
    /// crossbow skeleton whether it stood there with its back to the wall (<see cref="FurnishedMode.StandsAtBay"/>).
    /// </summary>
    internal readonly record struct Outcome(int? HitAt, int Turns, Vector3 Enemy, int Still = 0, bool NeverBit = false, bool AtBay = false);

    public void Run(LevelZero zero, int seed, Report report) => _seeds.Add(seed);

    /// <summary>The rooms the levels are built from (assets/rooms of the repository).</summary>
    public void Load(IReadOnlyList<RoomTemplate> templates) => _templates = templates;

    /// <summary>After the last seed: hunts in every level and reports in the order of the seeds.</summary>
    public void PlayAndPrint(Report report)
    {
        var build = Levels ?? FromTemplates(new LevelZero(_templates ?? throw new InvalidOperationException("The hunt has no room templates.")));
        var own = _seeds.Select(_ => new Report(holdLines: true)).ToList();
        System.Threading.Tasks.Parallel.For(0, _seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = Parallel }, i =>
        {
            own[i].Section("hunt");
            own[i].Try($"seed {_seeds[i]} hunt", () => InLevel(build(_seeds[i]), _seeds[i], own[i]));
        });
        own.ForEach(report.Absorb);
        foreach (var hunter in Hunters)
        {
            var judged = new[] { "standing", "walking" }.Sum(how =>
                report.Counted($"{hunter.Name} {how}: hit the player") + report.Counted($"{hunter.Name} {how}: finding"));
            report.Check(judged == 0 && _seeds.Count >= EnoughLevels, $"hunt: the {hunter.Name} was checked in none of {_seeds.Count} levels - the mode checks nothing for it");
        }
    }

    private static Func<int, GeneratedLevel> FromTemplates(LevelZero zero) => seed => zero.Build(seed, Play.Balance);

    /// <summary>Every try of every kind of hunter in <paramref name="level"/>, standing and walking.</summary>
    internal void InLevel(GeneratedLevel level, int seed, Report report)
    {
        if (level.Teleporters?.FirstOrDefault(plan => plan.Site == Site) is not { } plan)
        {
            report.Count($"no {Site} teleporter (skipped)");
            report.Note($"seed {seed}: no {Site} teleporter (skipped)");
            return;
        }

        var middle = level.Level.CellCenter(plan.X, plan.Z);
        var random = new Random((seed * 7919) + 13);
        for (var attempt = 0; attempt < Tries; attempt++)
        {
            foreach (var hunter in Hunters)
            {
                var world = World(level, plan, hunter, seed, teleporter: true);
                if (FreeSpot(level, world, random, middle, 0f, ByTheBody, BodySizes.Player.Radius) is not { } player
                    || FreeSpot(level, world, random, middle, NearestStart, FarthestStart, hunter.Radius) is not { } enemy)
                {
                    report.Count($"{hunter.Name}: no free place (skipped)");
                    report.Note($"seed {seed} try {attempt}: no free place for the {hunter.Name} (skipped)");
                    continue;
                }

                var walkSeed = random.Next();
                foreach (var walking in new[] { false, true })
                {
                    var start = new Start(player, enemy, walking, walkSeed);
                    Try(level, plan, hunter, seed, start, attempt, report);
                }
            }
        }
    }

    private void Try(GeneratedLevel level, TeleporterPlan plan, Hunter hunter, int seed, Start start, int attempt, Report report)
    {
        var how = start.Walking ? "walking" : "standing";
        var context = $"seed {seed} hunt {hunter.Name} {how} try {attempt}";
        var outcome = Chaser(World(level, plan, hunter, seed, teleporter: true), start, report, context);
        var (skipped, what) = Verdict(
            outcome, countsTurns: hunter.Name != "bat",
            () => Chaser(World(level, plan, hunter, seed, teleporter: false), start, report, $"{context} without teleporter"));
        if (what is null)
        {
            var end = skipped ? "fails without the teleporter too (skipped)" : outcome.AtBay ? "stands at bay" : "hit the player";
            report.Count($"{hunter.Name} {how}: {end}");
            if (skipped)
            {
                report.Note($"{context}: fails without the teleporter too (skipped)");
            }

            return;
        }

        var middle = level.Level.CellCenter(plan.X, plan.Z);
        report.Count($"{hunter.Name} {how}: finding");
        report.Finding(string.Create(CultureInfo.InvariantCulture,
            $"{context}: the {hunter.Name} {what}; from the teleporter's middle the player started at ({start.Player.X - middle.X:0.000}, {start.Player.Z - middle.Z:0.000}), the enemy at ({start.Enemy.X - middle.X:0.000}, {start.Enemy.Z - middle.Z:0.000}) and ends at ({outcome.Enemy.X - middle.X:0.00}, {outcome.Enemy.Z - middle.Z:0.00}); replay: hunt --seeds {seed} --tries {attempt + 1}{(Site == TeleporterSite.Midway ? "" : $" --site {Site}")}"));
    }

    /// <summary>
    /// What a run comes to: the finding, or null. <paramref name="control"/> plays the same start without the teleporter
    /// and is only asked when something looks wrong: what fails without it too is not its doing (skipped). A crossbow
    /// skeleton at bay does not shoot and is no finding, unless it turned back and forth before.
    /// </summary>
    internal static (bool Skipped, string? Finding) Verdict(Outcome outcome, bool countsTurns, Func<Outcome> control)
    {
        if (Flaw(outcome, countsTurns) is not { } flaw)
        {
            return (false, null);
        }

        var without = control();
        if (without.HitAt is null || flaw.Is(without))
        {
            return (true, null);
        }

        return (false, flaw.Says(outcome, without));
    }

    /// <summary>One thing that can be wrong with a run: whether it is, and how it reads next to the run without the teleporter.</summary>
    private sealed record FlawKind(Func<Outcome, bool> Is, Func<Outcome, Outcome, string> Says);

    private static readonly FlawKind NeverHits = new(
        outcome => outcome.HitAt is null && !outcome.AtBay,
        (_, without) => $"never hits the player in {Seconds} s, without the teleporter after {without.HitAt} ticks");

    private static readonly FlawKind Turning = new(
        outcome => outcome.Turns > FurnishedMode.MostTurns,
        (outcome, _) => $"turned back and forth {outcome.Turns} times");

    private static readonly FlawKind HangsStill = new(
        outcome => outcome.Still > StillSeconds * SimulationClock.TicksPerSecond,
        (outcome, without) => $"hangs still for {outcome.Still} ticks, without the teleporter for {without.Still} at most");

    private static readonly FlawKind NeverBites = new(
        outcome => outcome.NeverBit,
        (_, _) => $"never bites the player in {Seconds} s, without the teleporter it does");

    private static FlawKind? Flaw(Outcome outcome, bool countsTurns) =>
        new[] { NeverHits, Turning, HangsStill, NeverBites }.FirstOrDefault(flaw => flaw.Is(outcome) && (countsTurns || flaw != Turning));

    // Level with one hunter at the teleporter's cell, to be put where it starts.
    private static GameWorld World(GeneratedLevel level, TeleporterPlan plan, Hunter hunter, int seed, bool teleporter) => new(
        hunter.Enter(level.Level, (plan.X, plan.Z)), seed, hunter.Balanced(Play.Balance), chests: level.Chests,
        teleporters: teleporter ? [plan] : []);

    /// <summary>Plays one run until the enemy hits the player after his walk, or the time is up. A bat plays until the time is up.</summary>
    internal static Outcome Chase(GameWorld world, Start start, Report report, string context)
    {
        var walk = new Random(start.WalkSeed);
        var stroll = start.Walking ? Stroll : 0;
        var play = new Play(world, report, context);
        CoreInternals.PlaceAt(world.Player, start.Player);
        var enemy = world.Targets.Single();
        Play.PlaceEnemyAt(enemy, start.Enemy);
        enemy.TakeDamage(1, []);
        var turns = new TurnCounter(enemy.Body.Position);
        var still = new StillCounter(enemy.Body.Position);
        int? hitAt = null;
        var bitten = false;
        for (var tick = 0; tick < Seconds * SimulationClock.TicksPerSecond; tick++)
        {
            var input = tick >= stroll ? PlayerInput.None
                : Play.Forward with { Look = tick % TurnEvery == 0 ? new Vector2((float)walk.NextDouble() * 3000f, 0f) : Vector2.Zero };
            var health = world.Player.Health;
            play.Tick(input);
            if (tick < stroll)
            {
                // Turns count once the player stands: before that the enemy turns after him.
                turns = new TurnCounter(enemy.Body.Position);
                still = new StillCounter(enemy.Body.Position);
                continue;
            }

            turns.Step(enemy.Body.Position);
            var bit = world.Events.OfType<BatBit>().Any();
            still.Step(enemy.Body.Position, bit);
            bitten |= bit;
            hitAt ??= world.Player.Health < health ? tick : null;
            if (hitAt is not null && enemy is not Bat)
            {
                break;
            }
        }

        return new Outcome(
            hitAt, turns.Turns, enemy.Body.Position, enemy is Bat ? still.Longest : 0, NeverBit: enemy is Bat && !bitten,
            AtBay: FurnishedMode.StandsAtBay(world));
    }

    // A spot at floor height of the teleporter, from least to most metres from its middle, free of walls and chests and
    // not behind a wall (that would be the room next door, where the teleporter plays no part).
    private static Vector3? FreeSpot(
        GeneratedLevel level, GameWorld world, Random random, Vector3 middle, float least, float most, float radius)
    {
        for (var i = 0; i < 60; i++)
        {
            var angle = (float)random.NextDouble() * MathF.Tau;
            var far = least + ((float)random.NextDouble() * (most - least));
            var spot = middle + new Vector3(MathF.Sin(angle) * far, 0f, MathF.Cos(angle) * far);
            var cell = world.Level.CellAt(spot);
            if (!cell.IsSolid && MathF.Abs(cell.FloorHeight - middle.Y) <= 0.01f
                && !CharacterCollision.Overlaps(world.Level, spot, radius) && !BehindAWall(world.Level, middle, spot)
                && !(level.Chests ?? []).Any(chest => Play.Distance(level.Level.CellCenter(chest.X, chest.Z), spot) < radius + ByTheChest))
            {
                return spot;
            }
        }

        return null;
    }

    /// <summary>True if the straight line on the ground between the two runs through a wall cell.</summary>
    internal static bool BehindAWall(Level level, Vector3 from, Vector3 to)
    {
        var samples = (int)MathF.Ceiling(Play.Distance(from, to) / 0.1f);
        for (var i = 1; i <= samples; i++)
        {
            if (level.CellAt(Vector3.Lerp(from, to, (float)i / samples)).IsSolid)
            {
                return true;
            }
        }

        return false;
    }
}
