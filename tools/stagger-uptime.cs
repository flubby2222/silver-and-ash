// How much of the time an enemy staggers while it is struck with charged melee blows without a break (issue #1086; the
// values are checked in #1088). A developer tool, not part of the game: it ticks real worlds of SilverAndAsh.Core.
//
//   dotnet run tools/stagger-uptime.cs -- [--balance assets/balance.json] [--minutes 10] [--seed 1]
//       [--boons 0,1,3] [--charges 0,1] [--per-boon 0.03] [--curve 0.06,0.2]
//
// --boons: one table per number of chosen stagger boons (issue #1595), --charges: the columns (share of a full charge),
// --per-boon: try another strength than the file's. --curve first,cap: instead of the same share for every choice, the
// first one gives `first`, every further one less, never more than `cap` together: cap * (1 - (1 - first / cap) ^ choices).
// Only measured here, the game adds the same share each time. Each cell names the share of the blows that stagger and the
// share of the time the enemy staggers, then the longest unbroken stagger and the shortest pause between two staggers, in
// ticks: an enemy held for good would show a pause of 0.
//
// The enemy stands in reach, does no harm and does not die; the player charges to the given share, strikes and charges
// again at once. Nobody is pushed away (knockback factor 0), so the slide of the club, which counts as staggering in the
// game, is missing here: a ghoul that is pushed, or struck only when its time of grace is over, gets to higher shares.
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

var file = Option("--balance") ?? Path.Combine("assets", "balance.json");
var minutes = double.Parse(Option("--minutes") ?? "10", CultureInfo.InvariantCulture);
var seed = int.Parse(Option("--seed") ?? "1", CultureInfo.InvariantCulture);
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var loaded = BalanceFile.Load(file);
foreach (var warning in loaded.Warnings)
{
    Console.Error.WriteLine(warning);
}

var perBoon = float.Parse(Option("--per-boon") ?? loaded.Balance.Boons.Stagger.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

var curve = Option("--curve") is null ? null : Numbers("--curve", "");

// Nobody walks, is pushed, attacks or dies; everything else is the file. A level up offers every boon, so that the one
// measured here can always be chosen.
var balance = loaded.Balance with
{
    Boons = loaded.Balance.Boons with { Offered = Enum.GetValues<Boon>().Length },
    Ghoul = loaded.Balance.Ghoul with { Speed = 0f, KnockbackFactor = 0f, AttackDamage = 0, MaxHealth = 1_000_000_000 },
    Gorm = loaded.Balance.Gorm with { Speed = 0f, NearRange = 0f, FarRange = 0f, ChargeRange = 0f, MaxHealth = 1_000_000_000 },
};
var ticks = (int)(minutes * 60 * SimulationClock.TicksPerSecond);
WeaponKind[] weapons = [WeaponKind.SilverBlade, WeaponKind.Club, WeaponKind.HuntersAxe, WeaponKind.Whip];
var charges = Numbers("--charges", "0,0.25,0.5,0.75,1");
var boonCounts = Numbers("--boons", "0").Select(count => (int)count).ToArray();

var rule = curve is null
    ? $"{perBoon * 100:0.#} % per stagger boon"
    : $"first stagger boon {curve[0] * 100:0.#} %, never more than {curve[1] * 100:0.#} %";
Console.WriteLine($"{minutes} min per run, seed {seed}, {rule}.");
Console.WriteLine("Per cell: blows that stagger / time staggering (staggers per minute, blows per minute; longest stagger / shortest pause in ticks).");
foreach (var (name, symbol, variant) in new[] { ("Ghoul", 'G', false), ("Variant ghoul (heavy)", 'G', true), ("Gorm", 'T', false) })
{
    foreach (var boons in boonCounts)
    {
        Console.WriteLine($"\n### {name}, {boons} boons (+{Added(boons) * 100:0.#} %)\n");
        Console.WriteLine("| Weapon | " + string.Join(" | ", charges.Select(charge => $"charge {charge * 100:0} %")) + " |");
        Console.WriteLine("|---|" + string.Concat(charges.Select(_ => "---|")));
        foreach (var weapon in weapons)
        {
            Console.WriteLine($"| {weapon} | {string.Join(" | ", charges.Select(charge => Run(symbol, variant, weapon, charge, boons)))} |");
        }
    }
}

return;

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

float[] Numbers(string name, string fallback) =>
    [.. (Option(name) ?? fallback).Split(',').Select(part => float.Parse(part, CultureInfo.InvariantCulture))];

// What that many boons add to the chance of a blow.
float Added(int boons) => curve is null ? perBoon * boons : curve[1] * (1f - MathF.Pow(1f - (curve[0] / curve[1]), boons));

string Run(char symbol, bool variant, WeaponKind weapon, float charge, int boons)
{
    // The game adds one share per boon: the same share each time, chosen so that the sum is what is measured.
    var used = balance with { Boons = balance.Boons with { Stagger = boons == 0 ? 0f : Added(boons) / boons } };
    if (variant)
    {
        var always = balance.Variants.Ghoul with { MinDistance = 0, Chance = 1f, ChancePerStep = 0f, MaxChance = 1f, HealthFactor = 1f };
        // The blow of the variant always does at least one point, so the player gets health that lasts the whole run.
        used = used with { Variants = used.Variants with { Ghoul = always }, Player = used.Player with { MaxHealth = 1_000_000 } };
    }

    var world = new GameWorld(LevelParser.Parse($"P\n{symbol}\n."), seed, used);
    if (variant && !world.Ghouls.Single().IsVariant)
    {
        throw new InvalidOperationException("The ghoul is not the variant.");
    }

    if (world.Player.Melee != weapon)
    {
        world.Give(world.Player, GiveOptions.Find(weapon.ToString().ToLowerInvariant()));
    }

    var events = new List<GameEvent>();
    for (var i = 0; i < boons; i++)
    {
        Access.AddExperience(world.Player, world.Player.ExperienceToNextLevel - world.Player.Experience, events);
        if (!Access.Choose(world.Player, Boon.Stagger, events))
        {
            throw new InvalidOperationException("The stagger boon could not be chosen.");
        }
    }

    ITarget target = symbol == 'T' ? world.Gorm! : world.Ghouls.Single();
    var stagger = symbol == 'T' ? world.Gorm!.Stagger : world.Ghouls.Single().Stagger;
    var hold = 1 + (int)MathF.Round(charge * SimulationClock.SecondsToTicks(balance.Melee(weapon).ChargeTime));
    var (staggering, staggers, blows, held) = (0, 0, 0, 0);
    var (stretch, longest, pause, shortest) = (0, 0, 0, int.MaxValue);
    for (var tick = 0; tick < ticks; tick++)
    {
        PhotoStudio.Face(world.Player, target.Body.Position + new Vector3(0f, target.Body.Height / 2f, 0f));
        // A press while the weapon cools down would be lost, so it waits for that.
        var press = world.Player.MeleeCharge.IsCharging ? held < hold : world.Player.MeleeCooldown.IsReady;
        world.Tick(PlayerInput.None with { Melee = press });
        held = press ? held + 1 : 0;
        staggering += stagger.IsActive ? 1 : 0;
        if (stagger.IsActive)
        {
            // A new stagger after an earlier one: the pause between them.
            shortest = stretch == 0 && longest > 0 ? Math.Min(shortest, pause) : shortest;
            longest = Math.Max(longest, ++stretch);
            pause = 0;
        }
        else
        {
            stretch = 0;
            pause++;
        }

        staggers += world.Events.Count(e => e is EnemyStaggered);
        blows += world.Events.Count(e => e is TargetHitBy);
    }

    if (world.Player.Health <= 0)
    {
        throw new InvalidOperationException("The player died, the cell would be wrong.");
    }

    var free = shortest == int.MaxValue ? "-" : shortest.ToString(CultureInfo.InvariantCulture);
    var share = blows == 0 ? 0.0 : staggers * 100.0 / blows;
    return $"{share:0.#} % / {staggering * 100.0 / ticks:0.#} % ({staggers / minutes:0.#}, {blows / minutes:0.#}; {longest} / {free})";
}

// The level up and the choice are the world's own, not open to a tool: this one reaches in instead of copying the rule.
internal static class Access
{
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "AddExperience")]
    public static extern void AddExperience(Player player, int amount, ICollection<GameEvent> events);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Choose")]
    public static extern bool Choose(Player player, Boon boon, ICollection<GameEvent> events);
}
