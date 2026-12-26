// How much of the time an enemy staggers while it is struck with charged melee blows without a break (issue #1086; the
// values are checked in #1088). A developer tool, not part of the game: it ticks real worlds of SilverAndAsh.Core.
//
//   dotnet run tools/stagger-uptime.cs -- [--balance assets/balance.json] [--minutes 10] [--seed 1]
//
// The enemy stands in reach, does no harm and does not die; the player charges to the given share, strikes and charges
// again at once. Nobody is pushed away (knockback factor 0), so the slide of the club, which counts as staggering in the
// game, is missing here: a ghoul that is pushed, or struck only when its time of grace is over, gets to higher shares.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

var file = Option("--balance") ?? Path.Combine("assets", "balance.json");
var minutes = double.Parse(Option("--minutes") ?? "10", CultureInfo.InvariantCulture);
var seed = int.Parse(Option("--seed") ?? "1", CultureInfo.InvariantCulture);
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var loaded = BalanceFile.Load(file);
foreach (var warning in loaded.Warnings)
{
    Console.Error.WriteLine(warning);
}

// Nobody walks, is pushed, attacks or dies; everything else is the file.
var balance = loaded.Balance with
{
    Ghoul = loaded.Balance.Ghoul with { Speed = 0f, KnockbackFactor = 0f, AttackDamage = 0, MaxHealth = 1_000_000_000 },
    Gorm = loaded.Balance.Gorm with { Speed = 0f, NearRange = 0f, FarRange = 0f, ChargeRange = 0f, MaxHealth = 1_000_000_000 },
};
var ticks = (int)(minutes * 60 * SimulationClock.TicksPerSecond);
WeaponKind[] weapons = [WeaponKind.SilverBlade, WeaponKind.Club, WeaponKind.HuntersAxe, WeaponKind.Whip];
float[] charges = [0f, 0.25f, 0.5f, 0.75f, 1f];

Console.WriteLine($"{minutes} min per run, seed {seed}. Per cell: share of the time staggering (staggers per minute, blows per minute).");
foreach (var (name, symbol) in new[] { ("Ghoul", 'G'), ("Gorm", 'T') })
{
    Console.WriteLine($"\n### {name}\n");
    Console.WriteLine("| Weapon | " + string.Join(" | ", charges.Select(charge => $"charge {charge * 100:0} %")) + " |");
    Console.WriteLine("|---|" + string.Concat(charges.Select(_ => "---|")));
    foreach (var weapon in weapons)
    {
        Console.WriteLine($"| {weapon} | {string.Join(" | ", charges.Select(charge => Run(symbol, weapon, charge)))} |");
    }
}

return;

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

string Run(char symbol, WeaponKind weapon, float charge)
{
    var world = new GameWorld(LevelParser.Parse($"P\n{symbol}\n."), seed, balance);
    if (world.Player.Melee != weapon)
    {
        world.Give(world.Player, GiveOptions.Find(weapon.ToString().ToLowerInvariant()));
    }

    ITarget target = symbol == 'T' ? world.Gorm! : world.Ghouls.Single();
    var stagger = symbol == 'T' ? world.Gorm!.Stagger : world.Ghouls.Single().Stagger;
    var hold = 1 + (int)MathF.Round(charge * SimulationClock.SecondsToTicks(balance.Melee(weapon).ChargeTime));
    var (staggering, staggers, blows, held) = (0, 0, 0, 0);
    for (var tick = 0; tick < ticks; tick++)
    {
        PhotoStudio.Face(world.Player, target.Body.Position + new Vector3(0f, target.Body.Height / 2f, 0f));
        // A press while the weapon cools down would be lost, so it waits for that.
        var press = world.Player.MeleeCharge.IsCharging ? held < hold : world.Player.MeleeCooldown.IsReady;
        world.Tick(PlayerInput.None with { Melee = press });
        held = press ? held + 1 : 0;
        staggering += stagger.IsActive ? 1 : 0;
        staggers += world.Events.Count(e => e is EnemyStaggered);
        blows += world.Events.Count(e => e is TargetHitBy);
    }

    return $"{staggering * 100.0 / ticks:0.#} % ({staggers / minutes:0.#}, {blows / minutes:0.#})";
}
