// What the counter (issue #1087) does to a duel: a player who stands still fights one enemy with a melee weapon, in three
// ways. A developer tool, not part of the game: it ticks real worlds of SilverAndAsh.Core.
//
//   dotnet run tools/counter-duel.cs -- [--balance assets/balance.json] [--duels 20]
//
//   plain    strikes as soon as the weapon is ready and the enemy in reach
//   charged  charges fully, strikes as soon as the enemy is in reach
//   counter  charges fully, holds until the enemy announces an attack and strikes then
//
// Per cell: seconds until the enemy is dead, blows of the enemy that hit the player, counters - averages of all duels, each
// with its own seed. The player neither dies nor dodges, so the hits show what the counter saves, not how hard a fight is.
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

const int LimitSeconds = 120;
var file = Option("--balance") ?? Path.Combine("assets", "balance.json");
var duels = int.Parse(Option("--duels") ?? "20", CultureInfo.InvariantCulture);
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var loaded = BalanceFile.Load(file);
foreach (var warning in loaded.Warnings)
{
    Console.Error.WriteLine(warning);
}

var map = string.Join('\n', Enumerable.Range(0, 17).Select(z => new string('.', 8) + (z == 8 ? 'P' : '.') + new string('.', 8)));
WeaponKind[] weapons = [WeaponKind.SilverBlade, WeaponKind.Club, WeaponKind.HuntersAxe, WeaponKind.Whip];
string[] ways = ["plain", "charged", "counter"];

Console.WriteLine($"{duels} duels per cell: seconds to the kill / hits taken / counters");
foreach (var enemy in new[] { "ghoul", "strong ghoul", "crypt warden" })
{
    Console.WriteLine($"\n### {enemy}\n");
    Console.WriteLine("| Weapon | " + string.Join(" | ", ways) + " |");
    Console.WriteLine("|---|---|---|---|");
    foreach (var weapon in weapons)
    {
        Console.WriteLine($"| {weapon} | {string.Join(" | ", ways.Select(way => Average(enemy, weapon, way)))} |");
    }
}

return;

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

(double Seconds, int Hits, int Counters) Duel(string name, WeaponKind weapon, string way, int seed)
{
    var chance = name == "strong ghoul" ? 1f : 0f;
    var variant = loaded.Balance.Variants.Ghoul with { MinDistance = 0, Chance = chance, ChancePerStep = 0f, MaxChance = chance };
    var balance = loaded.Balance with
    {
        Player = loaded.Balance.Player with { MaxHealth = 1_000_000 },
        Variants = loaded.Balance.Variants with { Ghoul = variant },
    };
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
    var (held, hits, counters, tick) = (0, 0, 0, 0);
    for (; tick < LimitSeconds * SimulationClock.TicksPerSecond && enemy.IsHittable; tick++)
    {
        PhotoStudio.Face(world.Player, enemy.Body.Position + new Vector3(0f, enemy.Body.Height / 2f, 0f));
        var reached = MeleeStrike.Hits(world.Level, world.Player.EyePosition, world.Player.View.Forward, enemy.Body, values);
        var announces = enemy is Ghoul { IsAnnouncingBlow: true } or CryptWarden { IsAnnouncingBlow: true } or CryptWarden { IsAnnouncingRing: true };
        var strikes = reached && (way == "plain" ? held >= 1 : held >= full && (way == "charged" || announces));

        // Plain: the button goes down only with the enemy in reach, so the blow is not charged. A press while the weapon
        // cools down would be lost, so it waits for that.
        var press = world.Player.MeleeCharge.IsCharging ? !strikes : world.Player.MeleeCooldown.IsReady && (way != "plain" || reached);
        world.Tick(PlayerInput.None with { Melee = press });
        held = press ? held + 1 : 0;
        hits += world.Events.Count(e => e is PlayerHit);

        // By name: the tool also runs on a version from before the counter, for the comparison.
        counters += world.Events.Count(e => e.GetType().Name == "EnemyCountered");
    }

    return ((double)tick / SimulationClock.TicksPerSecond, hits, counters);
}
