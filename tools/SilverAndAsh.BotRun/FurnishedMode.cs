using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>
/// Mode "furnished" (issue #1509): halls with random props (<see cref="FurnishedHalls"/>, one per seed), each with one
/// enemy of every kind on its own and a player who stands still. A hit wakes the enemy. It is a finding if it never gets
/// to the player although there is a way for its body (<see cref="FurnishedWay"/>), or if it keeps turning back and
/// forth on the way. A hall where its body has no way is counted, not reported. The seeds are only collected while the
/// run goes; <see cref="PlayAndPrint"/> plays them, side by side if asked. One instance is one run (no static state).
/// </summary>
internal sealed class FurnishedMode
{
    /// <summary>How long an enemy has to reach the player. The slowest needs under 25 s in the widest hall.</summary>
    public const int Seconds = 40;

    /// <summary>More turns (a step against the last one) than this on the way is a finding. Bats circle and do not count.</summary>
    public const int MostTurns = 4;

    /// <summary>From this many halls on, a kind that never had a way makes the run a finding: it would check nothing.</summary>
    private const int EnoughHalls = 6;

    /// <summary>So long a crossbow skeleton stands with its back to the wall until that counts as its end, in ticks.</summary>
    private const int AtBay = 3 * SimulationClock.TicksPerSecond;

    private readonly List<int> _seeds = [];

    public double? Density { get; set; }

    public int Parallel { get; set; } = 1;

    /// <summary>--hall: the one hall to play instead of the random ones, or null.</summary>
    public string? Hall { get; private set; }

    /// <summary>The kinds played: <see cref="Kinds"/> (a test puts in its own).</summary>
    internal Kind[] Played { get; init; } = Kinds;

    /// <summary>More turns than this are a finding: <see cref="MostTurns"/> (a test lowers it).</summary>
    internal int AllowedTurns { get; init; } = MostTurns;

    /// <summary>
    /// One kind of enemy: its body, how it gets into the hall at its mark, how close a way must lead to the player, and
    /// when it has got to him.
    /// </summary>
    internal sealed record Kind(
        string Name, float Radius, float Height, bool CountsTurns, Func<Level, (int X, int Z)[], Level> Enter,
        Func<Balance, float> Reach, Func<GameWorld, int, bool> HasArrived);

    // A new kind of enemy is one more line here (a test is red as long as an enemy of the game has none).
    internal static readonly Kind[] Kinds =
    [
        new("ghoul", BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, true, (level, at) => level.WithEnemies(at, []),
            Close(BodySizes.Ghoul.Radius), Hit),
        new("bat", BodySizes.Bat.Radius, BodySizes.Bat.Height, false, (level, at) => level.WithEnemies([], at),
            Close(BodySizes.Bat.Radius), Hit),
        new("warden", BodySizes.CryptWarden.Radius, BodySizes.CryptWarden.Height, true, (level, at) => level.WithEnemies([], [], null, at),
            Close(BodySizes.CryptWarden.Radius), Hit),
        new("skeleton", BodySizes.CrossbowSkeleton.Radius, BodySizes.CrossbowSkeleton.Height, true, (level, at) => level.WithEnemies([], [], null, null, at),
            balance => balance.CrossbowSkeleton.StandRange, (world, healthBefore) => Hit(world, healthBefore) || StandsAtBay(world)),
        new("Gorm", BodySizes.Gorm.Radius, BodySizes.Gorm.Height, true, (level, at) => level.WithEnemies([], [], at),
            balance => balance.Gorm.StopDistance - 0.1f,
            (world, _) => Play.Distance(world.Gorm!.Position, world.Player.Position) <= world.Balance.Gorm.StopDistance + 0.1f),
    ];

    private static Func<Balance, float> Close(float radius) => _ => BodySizes.Player.Radius + radius + 0.3f;

    private static bool Hit(GameWorld world, int healthBefore) => world.Player.Health < healthBefore;

    // A crossbow skeleton (issue #334) shoots from afar. With the player too near and no way out it stands with its back to the
    // wall and does not shoot: that is its end of the way as well.
    internal static bool StandsAtBay(GameWorld world) =>
        world.CrossbowSkeletons is [{ State: CrossbowSkeletonState.Cornered } skeleton] && skeleton.StateTicks >= AtBay;

    /// <summary>Reads the level text of <paramref name="path"/> for --hall: a 'P', and the enemy at 'E', 'G' or 'T'.</summary>
    public string? LoadHall(string path)
    {
        if (!File.Exists(path))
        {
            return $"--hall: there is no file '{path}'.";
        }

        var text = File.ReadAllText(path).ReplaceLineEndings("\n").TrimEnd('\n');
        if (text.Count(IsEnemy) != 1 || text.Count(sign => sign == 'P') != 1)
        {
            return $"--hall: '{path}' must have one player 'P' and one enemy ('E', 'G' or 'T').";
        }

        try
        {
            LevelParser.Parse(WithoutEnemy(text));
        }
        catch (LevelFormatException e)
        {
            return $"--hall: {e.Message}";
        }

        Hall = text;
        return null;
    }

    private static bool IsEnemy(char sign) => sign is 'E' or 'G' or 'T';

    private static string WithoutEnemy(string text) => string.Concat(text.Select(sign => IsEnemy(sign) ? '.' : sign));

    public void Run(LevelZero zero, int seed, Report report) => _seeds.Add(seed);

    /// <summary>After the last seed: plays every hall with every kind and reports in the order of the seeds.</summary>
    public void PlayAndPrint(Report report)
    {
        var halls = Hall is null
            ? _seeds.Select(seed => (Seed: seed, Text: FurnishedHalls.Hall(seed, Density))).ToList()
            : [(Seed: _seeds[0], Text: Hall)];
        var jobs = (from hall in halls from kind in Played select (hall.Seed, hall.Text, kind)).ToList();
        var own = jobs.Select(_ => new Report(holdLines: true)).ToList();
        var lines = new string?[jobs.Count];
        var had = new bool[jobs.Count];
        System.Threading.Tasks.Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Parallel }, i =>
        {
            var (seed, text, kind) = jobs[i];
            own[i].Section("furnished");
            own[i].Try($"seed {seed} furnished {kind.Name}", () => had[i] = Check(seed, text, kind, own[i], out lines[i]));
        });

        for (var i = 0; i < jobs.Count; i++)
        {
            report.Absorb(own[i]);
            if (lines[i] is { } line)
            {
                report.Finding(line);
            }
        }

        foreach (var kind in Played)
        {
            var watched = jobs.Where((job, i) => job.kind == kind && had[i]).Any();
            report.Check(!watched && halls.Count >= EnoughHalls, $"furnished: the {kind.Name} had a way in none of {halls.Count} halls - the mode checks nothing for it");
        }
    }

    /// <summary>
    /// Plays <paramref name="kind"/> in the hall <paramref name="text"/>. Returns whether it had a way (else only counted),
    /// and in <paramref name="finding"/> what is wrong, or null.
    /// </summary>
    internal bool Check(int seed, string text, Kind kind, Report report, out string? finding)
    {
        finding = null;
        var world = World(text, kind);
        var enemy = world.Targets.Single();
        var player = world.Player.Position;
        if (!FurnishedWay.Exists(world.Level, enemy.Body.Position, kind.Radius, kind.Height, player, kind.Reach(world.Balance)))
        {
            report.Count($"{kind.Name}: no way (skipped)");
            report.Note($"seed {seed}: no way for the {kind.Name} (skipped)");
            return false;
        }

        report.Count($"{kind.Name}: had a way");
        enemy.TakeDamage(1, []);
        var play = new Play(world, report, $"seed {seed} furnished {kind.Name}");
        var health = world.Player.Health;
        var turns = new TurnCounter(enemy.Body.Position);
        var arrived = false;
        for (var tick = 0; tick < Seconds * SimulationClock.TicksPerSecond && !arrived; tick++)
        {
            play.Tick(PlayerInput.None);
            turns.Step(enemy.Body.Position);
            arrived = kind.HasArrived(world, health);
        }

        var at = enemy.Body.Position;
        var turning = kind.CountsTurns && turns.Turns > AllowedTurns;
        if (!arrived || turning)
        {
            var what = arrived
                ? $"turned back and forth {turns.Turns} times on the way to the player"
                : $"never reaches the player in {Seconds} s although there is a way, after {turns.Turns} turns";
            var replay = Hall is null
                ? string.Create(CultureInfo.InvariantCulture, $"--seeds {seed}{(Density is { } share ? " --density " + share.ToString(CultureInfo.InvariantCulture) : "")}")
                : "--hall <the file>";
            finding = string.Create(CultureInfo.InvariantCulture,
                $"seed {seed}: the {kind.Name} {what}; it stands at ({at.X:0.00}, {at.Z:0.00}), the player at ({player.X:0.00}, {player.Z:0.00}); hall {text.Replace('\n', '/')}; replay: furnished {replay}");
        }

        return true;
    }

    // The world of one kind in the hall, where the enemy stands at its mark.
    internal static GameWorld World(string text, Kind kind)
    {
        var rows = text.Split('\n');
        var z = Array.FindIndex(rows, row => row.Any(IsEnemy));
        (int X, int Z)[] start = [(rows[z].IndexOfAny(['E', 'G', 'T']), z)];
        var level = kind.Enter(LevelParser.Parse(WithoutEnemy(text)), start);

        // Gorm only walks: his charge and his throw would hide whether he finds his way.
        return new GameWorld(level, balance: Play.Balance with { Gorm = Play.Balance.Gorm with { NearRange = 0f, FarRange = 0f } });
    }
}
