// What the table of resistances in balance.json does to a fight (issue #1036). A developer tool, not part of the game:
// it ticks real worlds of SilverAndAsh.Core.
//
//   dotnet run -c Release tools/resistance-compare.cs -- --balance assets/balance.json,tmp/other.json [--seeds 5]
//       [--enemies "Strong ghoul,Gorm"] [--parallel 2] [--limit 10]
//
// One enemy against one player who stands still, attacks as often as the weapons let them and reloads when empty. The
// enemy has the health of the file and attacks as in the game (the skeleton stands, so that it stays within reach; the
// warden calls no ghouls). The player does not die. A weapon that carries an effect is given the chance per hit of an
// epic weapon of the file. A fight ends when the enemy dies, or after --limit minutes.
//
// One table per enemy and one line per file and attack, each the mean over the seeds:
//   time       seconds until the enemy is dead
//   out        share of the fight the enemy cannot act: stunned (not Gorm), pushed or staggering
//   slowed     share of the fight it is slowed by a chill or (Gorm) a stun
//   attacks    attacks it got to the end of in the fight (a blow, a ring, a spit, a bite or a dive, a bolt, a swing)
//   damage     health the player lost in the fight
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var files = (Option("--balance") ?? Path.Combine("assets", "balance.json")).Split(',');
var seeds = int.Parse(Option("--seeds") ?? "5");
var limit = (int)(double.Parse(Option("--limit") ?? "10") * 60 * SimulationClock.TicksPerSecond);
var parallel = new ParallelOptions { MaxDegreeOfParallelism = int.Parse(Option("--parallel") ?? "2") };
var enemies = Option("--enemies")?.Split(',') ?? ["Ghoul", "Strong ghoul", "Bat", "Skeleton", "Crypt Warden", "Gorm"];

var balances = files.Select(file =>
{
    var loaded = BalanceFile.Load(file);
    return loaded.Warnings.Count == 0
        ? loaded.Balance
        : throw new InvalidOperationException($"{file}: {string.Join(" / ", loaded.Warnings)}");
}).ToArray();

Setup[] setups =
[
    new("Club full (stagger only)", WeaponKind.Club, true, null, null),
    new("Rifle (stun)", null, false, WeaponKind.Rifle, StatusKind.Stun),
    new("Blade full + Blunderbuss (stun)", WeaponKind.SilverBlade, true, WeaponKind.Blunderbuss, StatusKind.Stun),
    new("Whip tap + Blunderbuss (stun)", WeaponKind.Whip, false, WeaponKind.Blunderbuss, StatusKind.Stun),
    new("Whip full + Rifle (chill)", WeaponKind.Whip, true, WeaponKind.Rifle, StatusKind.GraveChill),
];

var results = new Result[enemies.Length, setups.Length, files.Length, seeds];
Parallel.For(0, results.Length, parallel, index =>
{
    var (seed, file) = (index % seeds, index / seeds % files.Length);
    var (setup, enemy) = (index / (seeds * files.Length) % setups.Length, index / (seeds * files.Length * setups.Length));
    results[enemy, setup, file, seed] = Run(balances[file], enemies[enemy], setups[setup], seed + 1);
});

for (var enemy = 0; enemy < enemies.Length; enemy++)
{
    Console.WriteLine($"\n### {enemies[enemy]} ({seeds} seeds)\n");
    Console.WriteLine("| Attack | File | time s | out % | slowed % | attacks | damage | unfinished |");
    Console.WriteLine("|---|---|---|---|---|---|---|---|");
    for (var setup = 0; setup < setups.Length; setup++)
    {
        for (var file = 0; file < files.Length; file++)
        {
            var runs = Enumerable.Range(0, seeds).Select(seed => results[enemy, setup, file, seed]).ToList();
            Console.WriteLine($"| {setups[setup].Name} | {Path.GetFileNameWithoutExtension(files[file])} | {runs.Average(run => run.Seconds):0.0} "
                + $"| {runs.Average(run => run.Out) * 100:0} | {runs.Average(run => run.Slowed) * 100:0} "
                + $"| {runs.Average(run => run.Attacks):0.0} | {runs.Average(run => run.Damage):0} | {runs.Count(run => !run.Killed)} |");
        }
    }
}

return;

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

Result Run(Balance start, string name, Setup setup, int seed)
{
    var strong = name == "Strong ghoul" ? 1f : 0f;
    var epic = start.StatusEffects.WeaponHitChance.Epic;
    var own = start with
    {
        Player = start.Player with { MaxHealth = 1_000_000 },
        Variants = start.Variants with
        {
            Ghoul = start.Variants.Ghoul with { MinDistance = 0, Chance = strong, ChancePerStep = 0f, MaxChance = strong },
        },
        CryptWarden = start.CryptWarden with { SummonInterval = 1_000_000f },
        CrossbowSkeleton = start.CrossbowSkeleton with { WalkSpeed = 0f, EvadeSpeed = 0f, EvadeRange = 0f, EvadeEndRange = 0f },
        StatusEffects = start.StatusEffects with
        {
            WeaponHitChance = new WeaponHitChanceBalance { Common = epic, Rare = epic, Epic = epic, Legendary = epic, Vampiric = epic },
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
    var gorm = name == "Gorm";
    var (body, status, stagger, pushed, dead) = name switch
    {
        "Ghoul" or "Strong ghoul" => Of(world.Ghouls.Single(), e => e.Status, e => e.Stagger, e => e.Knockback.IsActive, e => e.IsDead),
        "Bat" => Of(world.Bats.Single(), e => e.Status, e => e.Stagger, e => e.Knockback.IsActive, e => e.IsDead),
        "Crypt Warden" => Of(world.CryptWardens.Single(), e => e.Status, e => e.Stagger, e => e.Knockback.IsActive, e => e.IsDead),
        "Skeleton" => Of(world.CrossbowSkeletons.Single(), e => e.Status, e => e.Stagger, e => e.Knockback.IsActive, e => e.IsDead),
        _ => Of(world.Gorm!, e => e.Status, e => e.Stagger, _ => false, e => e.IsDead),
    };

    foreach (var weapon in new[] { setup.Melee, setup.Ranged }.OfType<WeaponKind>())
    {
        if (player.Melee != weapon)
        {
            world.Give(player, GiveOptions.Find(weapon.ToString().ToLowerInvariant()));
        }
    }

    if (setup.Effect is { } effect && setup.Ranged is { } carries)
    {
        world.WeaponEffects.Give(carries, effect);
        if (setup.Melee is { } swung && effect == StatusKind.GraveChill)
        {
            world.WeaponEffects.Give(swung, effect);
        }
    }

    var slot = setup.Ranged is { } kind
        ? Enumerable.Range(0, player.RangedSlots.Count).First(index => player.RangedSlots[index]?.Kind == kind)
        : (int?)null;
    var hold = 1;
    if (setup is { Melee: { } held_, Charged: true })
    {
        hold = 1 + SimulationClock.SecondsToTicks(own.Melee(held_).ChargeTime);
    }

    var (tick, unable, slowed, attacks, damage, held) = (0, 0, 0, 0, 0, 0);
    for (; tick < limit && !dead(); tick++)
    {
        var target = body();
        PhotoStudio.Face(player, target.Position + new Vector3(0f, target.Height / 2f, 0f));
        var swing = setup.Melee is not null && (player.MeleeCharge.IsCharging ? held < hold : player.MeleeCooldown.IsReady);
        var input = PlayerInput.None with
        {
            Melee = swing,
            Shoot = setup.Ranged is not null && tick % 2 == 0,
            Reload = setup.Ranged is not null && tick > 0 && player.Ranged.Magazine.Rounds == 0,
            SelectSlot = tick == 0 ? slot : null,
        };
        held = swing ? held + 1 : 0;

        world.Tick(input);
        var down = (!gorm && status.Has(StatusKind.Stun)) || pushed() || stagger.IsActive;
        unable += down ? 1 : 0;
        slowed += status.Has(StatusKind.GraveChill) || (gorm && status.Has(StatusKind.Stun)) ? 1 : 0;
        attacks += world.Events.Count(e => e is GhoulStruck or CryptWardenStruck or CryptWardenRingReleased or BatSpat or BatBit
            or BatDiveMissed or CrossbowSkeletonShot or GormSlammed or GormSwung or GormThrew);
        damage += world.Events.OfType<PlayerHit>().Sum(hit => hit.Damage);
    }

    var fight = Math.Max(1, tick);
    return new(dead(), tick / (double)SimulationClock.TicksPerSecond, unable / (double)fight, slowed / (double)fight, attacks, damage);
}

static (Func<SilverAndAsh.Core.Physics.CylinderBody> Body, StatusEffects Status, Stagger Stagger, Func<bool> Pushed, Func<bool> Dead) Of<T>(
    T enemy, Func<T, StatusEffects> status, Func<T, Stagger> stagger, Func<T, bool> pushed, Func<T, bool> dead)
    where T : ITarget =>
    (() => enemy.Body, status(enemy), stagger(enemy), () => pushed(enemy), () => dead(enemy));

internal sealed record Setup(string Name, WeaponKind? Melee, bool Charged, WeaponKind? Ranged, StatusKind? Effect);

internal readonly record struct Result(bool Killed, double Seconds, double Out, double Slowed, int Attacks, int Damage);
