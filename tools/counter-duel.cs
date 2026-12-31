// What the counter (issue #1087) does to a duel: a player who stands still fights one enemy with a melee weapon, in several
// ways. A developer tool, not part of the game: it ticks real worlds of SilverAndAsh.Core.
//
//   dotnet run tools/counter-duel.cs -- [--balance assets/balance.json] [--duels 10] [--lag 0.05]
//
//   plain      strikes as soon as the weapon is ready and the enemy in reach, never charged
//   blind      charges just far enough for a counter and strikes as soon as the enemy is in reach, never minding the star
//   uneven     blind, but waits up to half a second longer before each blow, by chance - a steady rhythm can fall in step
//              with the enemy, this one cannot
//   charged    as blind, with the full charge
//   star+0.20  charges fully, holds and lets go so many seconds after the star flashed (the reaction time: from the first
//              picture with the star to the tick that gets the released button). --lag adds what screen and mouse take.
//
// Per cell: seconds until the enemy is dead, blows of the enemy that hit the player, counters - averages of all duels, each
// with its own seed.
//
// The second table asks how often a blow counters: a fight of a minute against an enemy that never dies, in which every
// blow comes a little off the mark, as from a hand (a normal scatter of 0.04 s): the share of the blows that hit that were
// counters. The player neither dies nor dodges, so the hits show what the counter saves, not how hard a fight is.
// The bot (BotRun fight) hardly ever charges, so its runs do not show the counter.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

var lag = float.Parse(Option("--lag") ?? "0", CultureInfo.InvariantCulture);
const int LimitSeconds = 120;
const int ScatterSeconds = 60;
const float Scatter = 0.04f;
var file = Option("--balance") ?? Path.Combine("assets", "balance.json");
var duels = int.Parse(Option("--duels") ?? "10", CultureInfo.InvariantCulture);
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var loaded = BalanceFile.Load(file);
foreach (var warning in loaded.Warnings)
{
    Console.Error.WriteLine(warning);
}

var map = string.Join('\n', Enumerable.Range(0, 17).Select(z => new string('.', 8) + (z == 8 ? 'P' : '.') + new string('.', 8)));
WeaponKind[] weapons = [WeaponKind.SilverBlade, WeaponKind.Club, WeaponKind.HuntersAxe, WeaponKind.Whip];
string[] ways = ["plain", "blind", "charged", "star+0.20"];
string[] timed = ["blind", "uneven", "charged", "star+0.15", "star+0.20", "star+0.25", "star+0.30", "star+0.35", "star+0.40"];
string[] enemies = ["ghoul", "strong ghoul", "crypt warden"];

Console.WriteLine($"{duels} duels per cell: seconds to the kill / hits taken / counters");
foreach (var enemy in enemies)
{
    Console.WriteLine($"\n### {enemy}\n");
    Console.WriteLine("| Weapon | " + string.Join(" | ", ways) + " |");
    Console.WriteLine("|---" + string.Concat(ways.Select(_ => "|---")) + "|");
    foreach (var weapon in weapons)
    {
        Console.WriteLine($"| {weapon} | {string.Join(" | ", ways.Select(way => Average(enemy, weapon, way)))} |");
    }
}

Console.WriteLine($"\nCounters per blow that hit, {duels} fights of {ScatterSeconds} s per cell, every blow scattered by {Scatter} s, screen and mouse {lag} s\n");
Console.WriteLine("| Enemy, weapon | " + string.Join(" | ", timed) + " |");
Console.WriteLine("|---" + string.Concat(timed.Select(_ => "|---")) + "|");
foreach (var enemy in enemies)
{
    foreach (var weapon in weapons)
    {
        Console.WriteLine($"| {enemy}, {weapon} | {string.Join(" | ", timed.Select(way => Share(enemy, weapon, way)))} |");
    }
}

return;

string Share(string enemy, WeaponKind weapon, string way)
{
    var runs = Enumerable.Range(1, duels).Select(seed => Duel(enemy, weapon, way, seed, scattered: true)).ToList();
    return $"{100.0 * runs.Sum(run => run.Counters) / Math.Max(1, runs.Sum(run => run.Blows)):0} %";
}

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

string Average(string enemy, WeaponKind weapon, string way)
{
    var runs = Enumerable.Range(1, duels).Select(seed => Duel(enemy, weapon, way, seed)).ToList();
    var open = runs.Count(run => run.Seconds >= LimitSeconds);
    return $"{runs.Average(run => run.Seconds):0.0} s / {runs.Average(run => run.Hits):0.00} / {runs.Average(run => run.Counters):0.00}"
        + (open > 0 ? $" ({open} not over after {LimitSeconds} s)" : "");
}

(double Seconds, int Hits, int Counters, int Blows) Duel(string name, WeaponKind weapon, string way, int seed, bool scattered = false)
{
    var chance = name == "strong ghoul" ? 1f : 0f;
    var variant = loaded.Balance.Variants.Ghoul with { MinDistance = 0, Chance = chance, ChancePerStep = 0f, MaxChance = chance };
    var balance = loaded.Balance with
    {
        Player = loaded.Balance.Player with { MaxHealth = 1_000_000 },
        Variants = loaded.Balance.Variants with { Ghoul = variant },
    };
    if (scattered)
    {
        balance = balance with
        {
            Ghoul = balance.Ghoul with { MaxHealth = 1_000_000 },
            CryptWarden = balance.CryptWarden with { MaxHealth = 1_000_000 },
        };
    }

    var hand = new Random(seed);
    int Late() => scattered
        ? (int)MathF.Round(Scatter * SimulationClock.TicksPerSecond * MathF.Sqrt(-2f * MathF.Log(1f - hand.NextSingle())) * MathF.Cos(MathF.Tau * hand.NextSingle()))
        : 0;
    int Pause() => hand.Next(SimulationClock.TicksPerSecond / 2);
    var (late, pause) = (Late(), Pause());
    (int, int)[] at = [(8, 12)];
    var level = LevelParser.Parse(map).WithEnemies(name == "crypt warden" ? [] : at, [], null, name == "crypt warden" ? at : []);
    var world = new GameWorld(level, seed, balance);
    if (world.Player.Melee != weapon)
    {
        world.Give(world.Player, GiveOptions.Find(weapon.ToString().ToLowerInvariant()));
    }

    var enemy = world.Ghouls.Concat<ITarget>(world.CryptWardens).Single();
    var values = balance.Melee(weapon);
    var full = SimulationClock.SecondsToTicks(values.ChargeTime) + 1;
    var enough = SimulationClock.SecondsToTicks(values.ChargeTime * balance.Counter.MinCharge) + 1;
    int? mark = way.StartsWith("star+", StringComparison.Ordinal)
        ? SimulationClock.SecondsToTicks(float.Parse(way[5..], CultureInfo.InvariantCulture) + lag)
        : null;
    var (held, hits, counters, blows, tick) = (0, 0, 0, 0, 0);
    var sinceStar = -1;   // ticks since the first picture with the star; -1: none seen that has not been answered
    for (; tick < (scattered ? ScatterSeconds : LimitSeconds) * SimulationClock.TicksPerSecond && enemy.IsHittable; tick++)
    {
        PhotoStudio.Face(world.Player, enemy.Body.Position + new Vector3(0f, enemy.Body.Height / 2f, 0f));
        var reached = MeleeStrike.Hits(world.Level, world.Player.EyePosition, world.Player.View.Forward, enemy.Body, values);
        var star = enemy switch { Ghoul ghoul => ghoul.CounterWindow, CryptWarden warden => warden.CounterWindow, _ => default };
        sinceStar = sinceStar >= 0 ? sinceStar + 1 : star.IsOpen && star.TicksLeft == star.Ticks ? 1 : -1;
        var reaction = mark + late;
        var strikes = reached && (way switch
        {
            "plain" => held >= 1,
            "blind" => held >= enough + Math.Abs(late),
            "uneven" => held >= enough + pause,
            "charged" => held >= full + Math.Abs(late),
            _ => held >= full && sinceStar >= reaction,
        });
        if (sinceStar >= reaction)
        {
            sinceStar = -1;   // struck, or not ready: wait for the next star
        }

        // Plain: the button goes down only with the enemy in reach, so the blow is not charged. A press while the weapon
        // cools down would be lost, so it waits for that.
        var press = world.Player.MeleeCharge.IsCharging ? !strikes : world.Player.MeleeCooldown.IsReady && (way != "plain" || reached);
        world.Tick(PlayerInput.None with { Melee = press });
        held = press ? held + 1 : 0;
        if (world.Events.Any(e => e is MeleeSwung))
        {
            (late, pause) = (Late(), Pause());
        }

        hits += world.Events.Count(e => e is PlayerHit);
        counters += world.Events.Count(e => e is EnemyCountered);
        blows += world.Events.Count(e => e is TargetHitBy);
    }

    return ((double)tick / SimulationClock.TicksPerSecond, hits, counters, blows);
}
