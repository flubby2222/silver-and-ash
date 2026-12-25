// How much of the time an enemy is stunned while it is attacked without a break (issue #1594; the pause after a stun is
// set in #1088 from these numbers). A developer tool, not part of the game: it ticks real worlds of SilverAndAsh.Core.
//
//   dotnet run tools/stun-uptime.cs -- [--balance assets/balance.json] [--minutes 10] [--seed 1]
//
// The enemy stands still, does no harm and does not die; the player attacks as often as the weapon lets them and never
// misses on purpose. That is the upper bound of a real fight. Every weapon that can carry an effect is given Stun and is
// measured with the chance per hit of every tier; its own tier is marked.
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

var balance = loaded.Balance;
var ticks = (int)(minutes * 60 * SimulationClock.TicksPerSecond);
var stunTicks = Stun.DurationTicks(balance.StatusEffects.Stun);
var tiers = new[] { ItemTier.Common, ItemTier.Rare, ItemTier.Epic, ItemTier.Legendary, ItemTier.Vampiric };
double[] pauses = [0, 0.5, 1, 1.5, 2, 3, 5];

// Each attack: the weapons used at the same time, each with the distance in cells (2 m) the enemy stands at.
(string Name, WeaponKind[] Weapons, int Cells)[] attacks =
[
    ("Club, 2 m", [WeaponKind.Club], 1),
    ("Hunting Axe, 2 m", [WeaponKind.HuntersAxe], 1),
    ("Whip, 2 m", [WeaponKind.Whip], 1),
    ("Rifle, 8 m", [WeaponKind.Rifle], 4),
    ("Blunderbuss, 2 m", [WeaponKind.Blunderbuss], 1),
    ("Blunderbuss, 4 m", [WeaponKind.Blunderbuss], 2),
    ("Blunderbuss, 8 m", [WeaponKind.Blunderbuss], 4),
    ("Crossbow, 8 m", [WeaponKind.StakeCrossbow], 4),
    ("Knives, 8 m", [WeaponKind.ThrowingKnives], 4),
    ("Whip + Blunderbuss, 2 m", [WeaponKind.Whip, WeaponKind.Blunderbuss], 1),
    ("Club + Knives, 2 m", [WeaponKind.Club, WeaponKind.ThrowingKnives], 1),
];
var enemies = new[] { "Ghoul", "Crypt Warden" };

Console.WriteLine($"Stun {balance.StatusEffects.Stun.Seconds} s, {minutes} min per run, seed {seed}.");
foreach (var enemy in enemies)
{
    Console.WriteLine($"\n### {enemy}: share of the time stunned, by the chance per hit of a tier\n");
    Console.WriteLine("| Attack | " + string.Join(" | ", tiers.Select(tier => $"{tier} {Percent(balance.StatusEffects.WeaponHitChance.Of(tier))}")) + " |");
    Console.WriteLine("|---|" + string.Concat(tiers.Select(_ => "---|")));
    foreach (var attack in attacks)
    {
        var own = attack.Weapons.Length == 1 ? Weapons.Info(attack.Weapons[0]).Tier : (ItemTier?)null;
        var cells = tiers.Select(tier =>
        {
            var run = Run(enemy, attack.Weapons, attack.Cells, balance.StatusEffects.WeaponHitChance.Of(tier));
            var text = Percent(run.Stunned / (double)ticks);
            return tier == own ? $"**{text}**" : text;
        }).ToList();
        Console.WriteLine($"| {attack.Name} | {string.Join(" | ", cells)} |");
    }

    Console.WriteLine($"\n### {enemy}: with the weapons' own chances - longest unbroken stun, and the share with a pause after a stun\n");
    Console.WriteLine("Pause: no new stun takes hold while one runs and for that long after it (today: none, a hit renews the stun).\n");
    Console.WriteLine("| Attack | hits that stun /s | today | longest | " + string.Join(" | ", pauses.Select(pause => $"pause {pause} s")) + " |");
    Console.WriteLine("|---|---|---|---|" + string.Concat(pauses.Select(_ => "---|")));
    foreach (var attack in attacks)
    {
        // Both hands: each weapon rolls with the chance of its own tier.
        var run = Run(enemy, attack.Weapons, attack.Cells, chance: null);
        var shares = pauses.Select(pause => Percent(WithPause(run.Procs, (int)Math.Round(pause * SimulationClock.TicksPerSecond)) / (double)ticks));
        Console.WriteLine(
            $"| {attack.Name} | {run.Procs.Count / (minutes * 60):0.00} | {Percent(run.Stunned / (double)ticks)} | {run.Longest / (double)SimulationClock.TicksPerSecond:0.0} s | {string.Join(" | ", shares)} |");
    }
}

return;

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

static string Percent(double share) => (share * 100).ToString("0.#", CultureInfo.InvariantCulture) + " %";

// Ticks of stun if a stun only takes hold once "pause" ticks have passed since the last one ran out. A stun put on by a
// hit counts down once in that very tick, so it holds for one tick less than its duration - as measured in "today".
int WithPause(List<int> procs, int pause)
{
    var free = 0;
    var stunned = 0;
    foreach (var tick in procs)
    {
        if (tick >= free)
        {
            stunned += Math.Min(stunTicks - 1, ticks - tick);
            free = tick + stunTicks - 1 + pause;
        }
    }

    return stunned;
}

(int Stunned, int Longest, List<int> Procs) Run(string enemy, WeaponKind[] weapons, int cells, float? chance)
{
    var own = balance with
    {
        Ghoul = balance.Ghoul with { Speed = 0f, KnockbackFactor = 0f, AttackDamage = 0, MaxHealth = 1_000_000_000 },
        CryptWarden = balance.CryptWarden with { Speed = 0f, SwingDamage = 0, RingDamage = 0, MaxHealth = 1_000_000_000 },
    };
    if (chance is { } all)
    {
        own = own with
        {
            StatusEffects = own.StatusEffects with
            {
                WeaponHitChance = new WeaponHitChanceBalance { Common = all, Rare = all, Epic = all, Legendary = all, Vampiric = all },
            },
        };
    }

    var warden = enemy == "Crypt Warden";
    var map = "P\n" + string.Concat(Enumerable.Repeat(".\n", cells - 1)) + (warden ? "." : "G") + "\n.";
    var level = LevelParser.Parse(map);
    if (warden)
    {
        level = level.WithEnemies([], [], null, [(level.PlayerStartX, level.PlayerStartZ + cells)]);
    }

    var world = new GameWorld(level, seed, own);
    var player = world.Player;
    foreach (var weapon in weapons)
    {
        world.Give(player, GiveOptions.Find(weapon.ToString().ToLowerInvariant()));
        if (Weapons.Info(weapon).Hand == WeaponHand.Melee)
        {
            world.Wield(player, weapon);
        }

        world.WeaponEffects.Give(weapon, StatusKind.Stun);
    }

    var melee = weapons.Any(weapon => Weapons.Info(weapon).Hand == WeaponHand.Melee);
    var ranged = weapons.Where(weapon => Weapons.Info(weapon).Hand == WeaponHand.Ranged).Cast<WeaponKind?>().SingleOrDefault();
    int? slot = ranged is { } kind
        ? Enumerable.Range(0, player.RangedSlots.Count).First(index => player.RangedSlots[index]?.Kind == kind)
        : null;
    ITarget target = warden ? world.CryptWardens.Single() : world.Ghouls.Single();
    var status = warden ? world.CryptWardens.Single().Status : world.Ghouls.Single().Status;

    var procs = new List<int>();
    var stunned = 0;
    var streak = 0;
    var longest = 0;
    for (var tick = 0; tick < ticks; tick++)
    {
        var body = target.Body;
        PhotoStudio.Face(player, body.Position + new Vector3(0f, body.Height * 0.55f, 0f));
        var press = tick % 2 == 0;
        world.Tick(PlayerInput.None with { Melee = melee && press, Shoot = ranged is not null && press, SelectSlot = tick == 0 ? slot : null });
        if (world.Events.Any(e => e is StatusApplied { Kind: StatusKind.Stun }))
        {
            procs.Add(tick);
        }

        streak = status.Has(StatusKind.Stun) ? streak + 1 : 0;
        stunned += streak > 0 ? 1 : 0;
        longest = Math.Max(longest, streak);
    }

    if (procs.Count == 0 && (chance ?? 1f) > 0f)
    {
        throw new InvalidOperationException($"{enemy}, {string.Join(" + ", weapons)}, {cells * 2} m: not one stun - the attack does not reach.");
    }

    return (stunned, longest, procs);
}
