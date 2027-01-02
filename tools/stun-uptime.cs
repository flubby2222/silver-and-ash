// How much of the time an enemy cannot act while it is attacked without a break (issues #1594, #1088): stunned, pushed or
// staggering. A developer tool, not part of the game: it ticks real worlds of SilverAndAsh.Core.
//
//   dotnet run tools/stun-uptime.cs -- [--balance assets/balance.json] [--minutes 10] [--seed 1]
//       [--grace off,1,1.5] [--enemies "Ghoul,Gorm"] [--details] [--parallel 2]
//
// --grace: one report per time of grace after a stun (statusEffects.stun.graceSeconds), each instead of the file's value.
// "off" is the rule before #1088: no grace, and every hit renews the stun. "0" is "not renewed" alone. Without --grace:
// off,0,0.5,1,1.5,2.5,3.
// --details: one table per enemy; without it only the worst enemy of every cell and the attacks per minute.
//
// One enemy against one player who stands still, attacks as often as the weapon lets them and never misses on purpose.
// Neither of them dies. The enemy comes on, attacks, is pushed and walks back as in the game (the skeleton and Gorm stand,
// so that they stay within reach; the warden calls no ghouls). That is the upper bound of a real fight.
// A melee weapon is tapped, charged far enough to counter ("half") or charged fully; a firearm is tapped. A weapon that
// carries Stun is given the chance per hit of each tier, whatever its own tier is.
//
// A cell reads "share of the time the enemy cannot act / longest stretch of it in seconds". "Cannot act" counts every
// tick with a stun on it (not on Gorm, who only walks slower), a push under way or a stagger - also a stagger that lets
// an attack under way run on. The attacks are those the enemy got to the end of (a blow, a ring, a spit, a bite or a
// missed dive, a bolt, a hammer, swing or throw).
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

var file = Option("--balance") ?? Path.Combine("assets", "balance.json");
var minutes = double.Parse(Option("--minutes") ?? "10", CultureInfo.InvariantCulture);
var seed = int.Parse(Option("--seed") ?? "1", CultureInfo.InvariantCulture);
var parallel = new ParallelOptions { MaxDegreeOfParallelism = int.Parse(Option("--parallel") ?? "2", CultureInfo.InvariantCulture) };
var details = args.Contains("--details");
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var loaded = BalanceFile.Load(file);
foreach (var warning in loaded.Warnings)
{
    Console.Error.WriteLine(warning);
}

var balance = loaded.Balance;
var ticks = (int)(minutes * 60 * SimulationClock.TicksPerSecond);
// Negative stands for "off".
var graces = (Option("--grace") ?? "off,0,0.5,1,1.5,2.5,3").Split(',')
    .Select(part => part == "off" ? -1f : float.Parse(part, CultureInfo.InvariantCulture)).ToArray();
var enemies = Option("--enemies")?.Split(',') ?? ["Ghoul", "Strong ghoul", "Crypt Warden", "Skeleton", "Bat", "Gorm"];
var tiers = new[] { ItemTier.Common, ItemTier.Rare, ItemTier.Epic, ItemTier.Legendary, ItemTier.Vampiric };

// Column 0 is the same attack with a weapon that never stuns: what the pushes and staggers alone do.
var chances = tiers.Select(balance.StatusEffects.WeaponHitChance.Of).Prepend(0f).ToArray();
var headers = tiers.Select(tier => $"{tier} {balance.StatusEffects.WeaponHitChance.Of(tier) * 100:0.#} %").Prepend("no stun").ToArray();

// Stun says which of the two weapons carry it.
Setup[] setups =
[
    .. new[] { ("Club", WeaponKind.Club), ("Hunting Axe", WeaponKind.HuntersAxe), ("Whip", WeaponKind.Whip) }
        .SelectMany(melee => new[] { Charge.Tap, Charge.Half, Charge.Full }
            .Select(charge => new Setup($"{melee.Item1}, {charge.ToString().ToLowerInvariant()}", melee.Item2, charge, null, [melee.Item2]))),
    new("Rifle", null, Charge.Tap, WeaponKind.Rifle, [WeaponKind.Rifle]),
    new("Blunderbuss", null, Charge.Tap, WeaponKind.Blunderbuss, [WeaponKind.Blunderbuss]),
    new("Crossbow", null, Charge.Tap, WeaponKind.StakeCrossbow, [WeaponKind.StakeCrossbow]),
    new("Knives", null, Charge.Tap, WeaponKind.ThrowingKnives, [WeaponKind.ThrowingKnives]),
    new("Whip tap + Blunderbuss (both stun)", WeaponKind.Whip, Charge.Tap, WeaponKind.Blunderbuss, [WeaponKind.Whip, WeaponKind.Blunderbuss]),
    new("Whip half + Blunderbuss (both stun)", WeaponKind.Whip, Charge.Half, WeaponKind.Blunderbuss, [WeaponKind.Whip, WeaponKind.Blunderbuss]),
    new("Club tap + Knives (both stun)", WeaponKind.Club, Charge.Tap, WeaponKind.ThrowingKnives, [WeaponKind.Club, WeaponKind.ThrowingKnives]),
    new("Blade full (stagger) + Blunderbuss (stun)", WeaponKind.SilverBlade, Charge.Full, WeaponKind.Blunderbuss, [WeaponKind.Blunderbuss]),
    new("Blade full (stagger) + Rifle (stun)", WeaponKind.SilverBlade, Charge.Full, WeaponKind.Rifle, [WeaponKind.Rifle]),
    new("Club full + Blunderbuss (stun)", WeaponKind.Club, Charge.Full, WeaponKind.Blunderbuss, [WeaponKind.Blunderbuss]),
    new("Axe full (stagger) + Blunderbuss (stun)", WeaponKind.HuntersAxe, Charge.Full, WeaponKind.Blunderbuss, [WeaponKind.Blunderbuss]),
];

foreach (var grace in graces)
{
    var before = grace < 0f;
    var used = balance with
    {
        StatusEffects = balance.StatusEffects with { Stun = balance.StatusEffects.Stun with { GraceSeconds = MathF.Max(0f, grace) } },
    };
    var results = new Result[enemies.Length, setups.Length, chances.Length];
    Parallel.For(0, results.Length, parallel, index =>
    {
        var (enemy, setup, chance) = (index / (setups.Length * chances.Length), index / chances.Length % setups.Length, index % chances.Length);
        results[enemy, setup, chance] = Run(used, enemies[enemy], setups[setup], chances[chance], before);
    });
    var alone = enemies.Select(enemy => Run(used, enemy, null, 0f, before).Attacks).ToArray();

    var rule = before ? "before #1088 (no grace, every hit renews)" : $"grace {grace} s";
    Console.WriteLine($"\n## Stun {used.StatusEffects.Stun.Seconds} s, {rule} ({minutes} min per run, seed {seed})");
    Console.WriteLine("\n### Worst enemy of every cell: cannot act, share % / longest s\n");
    Header("Attack");
    for (var setup = 0; setup < setups.Length; setup++)
    {
        Row(setups[setup].Name, chance =>
        {
            var cells = Enumerable.Range(0, enemies.Length).Select(enemy => results[enemy, setup, chance]).Where(run => run.Reached).ToList();
            return cells.Count == 0 ? "-" : Cell(cells.Max(run => run.Share), cells.Max(run => run.Longest));
        });
    }

    Console.WriteLine("\n### Attacks per minute an enemy gets to the end of: fewest of all setups (the setup)\n");
    Header("Enemy (untouched)");
    for (var enemy = 0; enemy < enemies.Length; enemy++)
    {
        Row($"{enemies[enemy]} ({alone[enemy]:0.#})", chance =>
        {
            var worst = Enumerable.Range(0, setups.Length).Where(setup => results[enemy, setup, chance].Reached)
                .OrderBy(setup => results[enemy, setup, chance].Attacks).ToList();
            return worst.Count == 0 ? "-" : $"{results[enemy, worst[0], chance].Attacks:0.#} ({setups[worst[0]].Name})";
        });
    }

    if (!details)
    {
        continue;
    }

    for (var enemy = 0; enemy < enemies.Length; enemy++)
    {
        Console.WriteLine($"\n### {enemies[enemy]}: cannot act, share % / longest s / attacks per minute (untouched: {alone[enemy]:0.#})\n");
        Header("Attack");
        for (var setup = 0; setup < setups.Length; setup++)
        {
            Row(setups[setup].Name, chance => results[enemy, setup, chance] is { Reached: true } run
                ? $"{Cell(run.Share, run.Longest)} / {run.Attacks:0.#}"
                : "-");
        }
    }
}

return;

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

void Header(string first)
{
    Console.WriteLine($"| {first} | {string.Join(" | ", headers)} |");
    Console.WriteLine("|---" + string.Concat(headers.Select(_ => "|---")) + "|");
}

void Row(string name, Func<int, string> cell) =>
    Console.WriteLine($"| {name} | {string.Join(" | ", Enumerable.Range(0, chances.Length).Select(cell))} |");

static string Cell(double share, double longest) => $"{share * 100:0} / {longest:0.0}";

// One run. Without a setup the player does nothing.
Result Run(Balance start, string name, Setup? setup, float chance, bool before)
{
    var strong = name == "Strong ghoul" ? 1f : 0f;
    var own = start with
    {
        Player = start.Player with { MaxHealth = 1_000_000 },
        Variants = start.Variants with
        {
            Ghoul = start.Variants.Ghoul with { MinDistance = 0, Chance = strong, ChancePerStep = 0f, MaxChance = strong },
        },
        Ghoul = start.Ghoul with { MaxHealth = 1_000_000_000 },
        Bat = start.Bat with { MaxHealth = 1_000_000_000 },
        CryptWarden = start.CryptWarden with { MaxHealth = 1_000_000_000, SummonInterval = 1_000_000f },
        CrossbowSkeleton = start.CrossbowSkeleton with { MaxHealth = 1_000_000_000, WalkSpeed = 0f, EvadeSpeed = 0f, EvadeRange = 0f, EvadeEndRange = 0f },
        Gorm = start.Gorm with { MaxHealth = 1_000_000_000, Speed = 0f, ChargeRange = 0f, ChaseThrowTime = 0f },
        StatusEffects = start.StatusEffects with
        {
            WeaponHitChance = new WeaponHitChanceBalance { Common = chance, Rare = chance, Epic = chance, Legendary = chance, Vampiric = chance },
        },
    };

    const int size = 17, middle = 8;
    var map = string.Join('\n', Enumerable.Range(0, size).Select(z => new string('.', middle) + (z == middle ? 'P' : '.') + new string('.', size - middle - 1)));
    (int, int)[] Near(int cells) => [(middle, middle + cells)];
    var level = LevelParser.Parse(map);
    level = name switch
    {
        "Ghoul" or "Strong ghoul" => level.WithEnemies(Near(1), []),
        "Bat" => level.WithEnemies([], Near(2)),
        "Crypt Warden" => level.WithEnemies([], [], null, Near(1)),
        "Skeleton" => level.WithEnemies([], [], null, null, Near(1)),
        "Gorm" => level.WithEnemies([], [], Near(2)),
        _ => throw new ArgumentException($"Unknown enemy '{name}'."),
    };

    var world = new GameWorld(level, seed, own);
    var player = world.Player;
    var (body, status, stagger, pushed, stuns) = name switch
    {
        "Ghoul" or "Strong ghoul" => Of(world.Ghouls.Single(), e => e.Status, e => e.Stagger, e => e.Knockback.IsActive),
        "Bat" => Of(world.Bats.Single(), e => e.Status, e => e.Stagger, e => e.Knockback.IsActive),
        "Crypt Warden" => Of(world.CryptWardens.Single(), e => e.Status, e => e.Stagger, e => e.Knockback.IsActive),
        "Skeleton" => Of(world.CrossbowSkeletons.Single(), e => e.Status, e => e.Stagger, e => e.Knockback.IsActive),
        _ => Of(world.Gorm!, e => e.Status, e => e.Stagger, _ => false, stunHolds: false),
    };
    if (name == "Strong ghoul" && !world.Ghouls.Single().IsVariant)
    {
        throw new InvalidOperationException("The ghoul is not the strong one.");
    }

    int? slot = null;
    if (setup is not null)
    {
        foreach (var weapon in new[] { setup.Melee, setup.Ranged }.OfType<WeaponKind>())
        {
            if (player.Melee != weapon)
            {
                world.Give(player, GiveOptions.Find(weapon.ToString().ToLowerInvariant()));
            }
        }

        foreach (var weapon in setup.Stun)
        {
            world.WeaponEffects.Give(weapon, StatusKind.Stun);
        }

        slot = setup.Ranged is { } kind
            ? Enumerable.Range(0, player.RangedSlots.Count).First(index => player.RangedSlots[index]?.Kind == kind)
            : null;
    }

    var hold = 1;
    if (setup is { Melee: { } swung, Charge: not Charge.Tap })
    {
        var share = setup.Charge == Charge.Full ? 1f : own.Counter.MinCharge;
        hold = 1 + SimulationClock.SecondsToTicks(own.Melee(swung).ChargeTime * share);
    }

    var (unable, streak, longest, attacks, held, hits) = (0, 0, 0, 0, 0, 0);
    for (var tick = 0; tick < ticks; tick++)
    {
        var target = body();
        PhotoStudio.Face(player, target.Position + new Vector3(0f, target.Height / 2f, 0f));
        var input = PlayerInput.None;
        if (setup is not null)
        {
            // A press while the weapon cools down would be lost, so it waits for that.
            var swing = setup.Melee is not null && (player.MeleeCharge.IsCharging ? held < hold : player.MeleeCooldown.IsReady);
            input = input with { Melee = swing, Shoot = setup.Ranged is not null && tick % 2 == 0, SelectSlot = tick == 0 ? slot : null };
            held = swing ? held + 1 : 0;
        }

        world.Tick(input);
        if (before)
        {
            // Without an immunity every hit renews the stun, as it did before.
            Access.Immunities(status).Clear();
        }

        var down = (stuns && status.Has(StatusKind.Stun)) || pushed() || stagger.IsActive;
        streak = down ? streak + 1 : 0;
        unable += down ? 1 : 0;
        longest = Math.Max(longest, streak);
        hits += world.Events.Count(e => e is TargetHitBy);
        attacks += world.Events.Count(e => e is GhoulStruck or CryptWardenStruck or CryptWardenRingReleased or BatSpat or BatBit
            or BatDiveMissed or CrossbowSkeletonShot or GormSlammed or GormSwung or GormThrew);
    }

    return new(setup is null || hits > 0, unable / (double)ticks, longest / (double)SimulationClock.TicksPerSecond, attacks / minutes);
}

static (Func<CylinderBody> Body, StatusEffects Status, Stagger Stagger, Func<bool> Pushed, bool Stuns) Of<T>(
    T enemy, Func<T, StatusEffects> status, Func<T, Stagger> stagger, Func<T, bool> pushed, bool stunHolds = true)
    where T : ITarget =>
    (() => enemy.Body, status(enemy), stagger(enemy), () => pushed(enemy), stunHolds);

internal static class Access
{
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_immunities")]
    public static extern ref Dictionary<StatusKind, int> Immunities(StatusEffects status);
}

internal enum Charge
{
    Tap,
    Half,
    Full,
}

internal sealed record Setup(string Name, WeaponKind? Melee, Charge Charge, WeaponKind? Ranged, WeaponKind[] Stun);

internal readonly record struct Result(bool Reached, double Share, double Longest, double Attacks);
