// How long an enemy takes to fall while a player strikes with both hands, in both variants of the combo (issue #1797), and
// the most one hit can do with combo, critical hit and boons. A developer tool, not part of the game: it ticks real
// worlds of SilverAndAsh.Core.
//
//   dotnet run tools/combo-killtime.cs -- [--balance assets/balance.json] [--boons 10] [--seed 1]
//
// Variant A (more experience) changes no damage, so its times are also those of the game without any combo. "B" is the
// variant with more damage, "B, stage 3" the same with every hit at the third tier from the first one on (the most a
// combo that is already running can do). Two ways of playing: "both" uses each hand as soon as it is ready (which breaks
// the combo now and then), "in turn" waits for the hand that counts next.
//
// The enemy stands in reach, does no harm and is not pushed; the player aims at its body and strikes without charging.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var file = Option("--balance") ?? Path.Combine("assets", "balance.json");
var boons = int.Parse(Option("--boons") ?? "10", CultureInfo.InvariantCulture);
var seed = int.Parse(Option("--seed") ?? "1", CultureInfo.InvariantCulture);

var loaded = BalanceFile.Load(file);
foreach (var warning in loaded.Warnings)
{
    Console.Error.WriteLine(warning);
}

var standard = loaded.Balance;
var combo = standard.Combo;
(string Name, ComboBalance Values)[] variants =
[
    ("A", combo with { BonusIsDamage = false }),
    ("B", combo with { BonusIsDamage = true }),
    ("B, stage 3", combo with
    {
        BonusIsDamage = true, FirstTierHits = 1, SecondTierHits = 2, ThirdTierHits = 3,
        FirstTierDamage = combo.ThirdTierDamage, SecondTierDamage = combo.ThirdTierDamage,
    }),
];
(WeaponKind Melee, WeaponKind Ranged)[] pairs =
[
    (WeaponKind.SilverBlade, WeaponKind.Pistol),
    (WeaponKind.HuntersAxe, WeaponKind.Rifle),
    (WeaponKind.Club, WeaponKind.StakeCrossbow),
    (WeaponKind.Whip, WeaponKind.Blunderbuss),
];
string[] enemies = ["ghoul", "strong ghoul", "bat", "crossbow skeleton", "crypt warden", "Gorm"];

foreach (var inTurn in new[] { false, true })
{
    Console.WriteLine();
    Console.WriteLine($"Seconds to kill, {(inTurn ? "the hands strictly in turn" : "both hands as soon as they are ready")} (hits in brackets):");
    Console.WriteLine($"| Enemy | Weapons | {string.Join(" | ", variants.Select(variant => variant.Name))} |");
    Console.WriteLine($"|---|---|{string.Concat(variants.Select(_ => "---|"))}");
    foreach (var enemy in enemies)
    {
        foreach (var (melee, ranged) in pairs)
        {
            var cells = variants.Select(variant => KillTime(enemy, melee, ranged, variant.Values, inTurn));
            Console.WriteLine($"| {enemy} | {melee} + {ranged} | {string.Join(" | ", cells)} |");
        }
    }
}

MostOfOneHit();

string KillTime(string enemy, WeaponKind melee, WeaponKind ranged, ComboBalance values, bool inTurn)
{
    var balance = Harmless(standard with { Combo = values }, enemy == "strong ghoul");
    var hall = string.Join('\n', Enumerable.Range(0, 15).Select(row => row == 6 ? ".......P......." : "..............."));
    (int, int)[] ahead = [(7, 7)];
    (int, int)[] none = [];
    var level = LevelParser.Parse(hall).WithEnemies(
        enemy.EndsWith("ghoul", StringComparison.Ordinal) ? ahead : none,
        enemy == "bat" ? ahead : none,
        enemy == "Gorm" ? ahead : none,
        enemy == "crypt warden" ? ahead : none,
        enemy == "crossbow skeleton" ? ahead : none);
    var world = new GameWorld(level, seed, balance) { PlayersCannotDie = true };
    var player = world.Player;
    Tool.EquipMelee(player, melee, null);
    Tool.Equip(player, 0, ranged);
    var target = world.Targets.Single();

    var hits = 0;
    for (var tick = 0; tick < 300 * SimulationClock.TicksPerSecond; tick++)
    {
        PhotoStudio.Face(player, target.Body.Position + new Vector3(0f, target.Body.Height * (enemy == "bat" ? 0.5f : 0.35f), 0f));
        var next = player.Combo.NextHand;
        var strike = !inTurn || next is null or WeaponHand.Melee;
        var shoot = !inTurn || next is WeaponHand.Ranged;
        var press = tick % 2 == 0;
        world.Tick(PlayerInput.None with
        {
            Melee = strike && press && player.MeleeCooldown.IsReady,
            Shoot = shoot && press && player.Ranged.Cooldown.IsReady,
            Reload = player.Ranged.Magazine.Rounds == 0,
        });
        hits += world.Events.OfType<TargetHitBy>().Count(hit => hit.TargetId == target.Id);
        if (world.Events.Any(gameEvent => gameEvent is GhoulDied or BatDied or CryptWardenDied or CrossbowSkeletonDied or GormDied))
        {
            return $"{(tick + 1) / (double)SimulationClock.TicksPerSecond:0.00} ({hits})";
        }
    }

    return $"never ({hits})";
}

// Nobody walks, attacks, calls or is pushed; health and everything else is the file.
static Balance Harmless(Balance balance, bool strong)
{
    var ghoul = balance.Variants.Ghoul;
    return balance with
    {
        Ghoul = balance.Ghoul with { Speed = 0.001f, AttackReach = 0.01f, HitReach = 0.01f, KnockbackFactor = 0f },
        Variants = balance.Variants with
        {
            Ghoul = ghoul with { MinDistance = 0, Chance = strong ? 1f : 0f, ChancePerStep = 0f, MaxChance = strong ? 1f : 0f, KnockbackFactor = 0f },
        },
        Bat = balance.Bat with { SightRange = 0.01f, FlySpeed = 0.001f, CircleSpeed = 0.001f, ClimbSpeed = 0.001f, KnockbackFactor = 0f },
        CrossbowSkeleton = balance.CrossbowSkeleton with { BoltDamage = 0, SightRange = 0.01f, WalkSpeed = 0.001f, EvadeSpeed = 0.001f, KnockbackFactor = 0f },
        CryptWarden = balance.CryptWarden with
        {
            Speed = 0.001f, AttackReach = 0.01f, HitReach = 0.01f, RingTriggerRange = 0.01f, SummonMax = 0, KnockbackFactor = 0f,
        },
        Gorm = balance.Gorm with { Speed = 0f, NearRange = 0f, FarRange = 0f, ChargeRange = 0f },
    };
}

// The highest single hit: head, a charged blow, the far end of the whip, a marked target, Hunter's Eye and `boons` chosen
// boons split between Damage and Crit Damage in the best way - with and without the third tier of the combo in variant B.
void MostOfOneHit()
{
    var rules = DamageRules.Standard(standard);
    var eye = standard.Items.HuntersEyeCritDamage;
    var marked = new StatusEffects();
    marked.Apply(StatusKind.Marked, 1, 0);
    (Weapon Weapon, int Damage, float Charge, float Distance)[] weapons =
    [
        (Weapon.Blade, standard.Blade.Damage, 1f, 1f),
        (Weapon.Club, standard.Club.Damage, 1f, 1f),
        (Weapon.HuntersAxe, standard.HuntersAxe.Damage, 1f, 1f),
        (Weapon.Whip, standard.Whip.Damage, 1f, standard.Whip.FarDamage),
        (Weapon.Pistol, standard.Pistol.Damage, 0f, 1f),
        (Weapon.Rifle, standard.Rifle.Damage, 0f, 1f),
        (Weapon.Blunderbuss, standard.Blunderbuss.Damage, 0f, 1f),
        (Weapon.StakeCrossbow, standard.StakeCrossbow.Damage, 0f, 1f),
        (Weapon.ThrowingKnives, standard.ThrowingKnives.Damage, 0f, 1f),
    ];

    Console.WriteLine();
    Console.WriteLine($"Most one hit can do (head, charged, whip at its end, marked target, Hunter's Eye, {boons} boons split in the best way):");
    Console.WriteLine("| Weapon | without combo | with combo tier 3 | boons Damage / Crit | Blunderbuss: all pellets |");
    Console.WriteLine("|---|---|---|---|---|");
    foreach (var (weapon, damage, charge, distance) in weapons)
    {
        (int Without, int With, int Damage) best = (0, 0, 0);
        for (var damageBoons = 0; damageBoons <= boons; damageBoons++)
        {
            var hit = new Hit(weapon, HitZone.Head, damage, charge, damageBoons, marked,
                standard.Player.CritDamage + eye + (standard.Boons.CritDamage * (boons - damageBoons)), 1f, distance);
            var with = rules.Calculate(hit with { ComboDamage = standard.Combo.ThirdTierDamage }).Amount;
            if (with > best.With)
            {
                best = (rules.Calculate(hit).Amount, with, damageBoons);
            }
        }

        var pellets = weapon == Weapon.Blunderbuss
            ? $"{best.Without * standard.Blunderbuss.Pellets} / {best.With * standard.Blunderbuss.Pellets}"
            : "";
        Console.WriteLine($"| {weapon} | {best.Without} | {best.With} | {best.Damage} / {boons - best.Damage} | {pellets} |");
    }
}

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

// What a loadout needs and a tool may not call: the game's own methods, not copies of them.
static class Tool
{
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "EquipMelee")]
    public static extern void EquipMelee(Player player, WeaponKind kind, Cooldown? wait);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Equip")]
    public static extern void Equip(Player player, int slot, WeaponKind kind);
}
