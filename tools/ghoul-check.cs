// Is the stronger ghoul too easy (issue #1043)? A developer tool, not part of the game: it ticks real worlds of
// SilverAndAsh.Core and changes no file of the game.
//
//   dotnet run -c Release tools/ghoul-check.cs -- kill     [--balance a.json[,b.json]] [--only NAME]
//   dotnet run -c Release tools/ghoul-check.cs -- approach [--balance a.json[,b.json]] [--seeds 50] [--from 10] [--only NAME]
//   dotnet run -c Release tools/ghoul-check.cs -- levels   [--balance a.json] [--seeds 1000]
//   dotnet run -c Release tools/ghoul-check.cs -- setups --out FOLDER [--balance a.json]
//
// kill      hits and seconds until a ghoul 2 m ahead falls: it does no harm and is not pushed, the player aims perfectly
//           and uses every weapon as soon as it is ready (reload included). "charged" holds the blow until it is full.
//           With two weapons the faster of "as soon as ready" and "strictly in turn" is taken (combo, issue #1797).
// approach  the ghoul starts --from metres ahead and does everything the game lets it; the player stands still, aims
//           perfectly and attacks as soon as something can reach: in how many seeds it began a blow or a leap, how often
//           it hurt him, how long until the first hit on him and how long it lived ('nothing': he does not fight back).
// levels    the rooms of level 0 with a stronger ghoul: what else stands in them, how far from the start, and the player
//           level to expect there (every nearer combat room cleared, half of those as far).
// setups    writes one folder per ghoul group (assets/rooms, assets/models and a changed assets/balance.json) for the
//           fight bot: BotRun fight --room combat/l-hall,combat/niches,combat/pillars,combat/t-crossing
//           --reaction 0.25,0.4 --repo FOLDER/<group>   ("--room all" would add the boss room)
//
// Loadouts: "none"; "mid" = 2x Damage, 1x Crit Damage; "late" = 4x Damage, 2x Crit Damage and Hunter's Eye.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const int Second = SimulationClock.TicksPerSecond;
var mode = args.Length > 0 ? args[0] : "";
var files = (Option("--balance") ?? Path.Combine("assets", "balance.json")).Split(',');
var only = Option("--only") ?? "";

Loadout[] loadouts =
[
    new("none", 0, 0, false),
    new("mid", 2, 1, false),
    new("late", 4, 2, true),
];

Setup[] setups =
[
    new("nothing", null, null, false),
    new("blade", WeaponKind.SilverBlade, null, false),
    new("blade charged", WeaponKind.SilverBlade, null, false, Charged: true),
    new("club", WeaponKind.Club, null, false),
    new("axe", WeaponKind.HuntersAxe, null, false),
    new("axe charged", WeaponKind.HuntersAxe, null, false, Charged: true),
    new("whip", WeaponKind.Whip, null, false),
    new("pistol body", null, WeaponKind.Pistol, false),
    new("pistol head", null, WeaponKind.Pistol, true),
    new("rifle body", null, WeaponKind.Rifle, false),
    new("rifle head", null, WeaponKind.Rifle, true),
    new("blunderbuss body", null, WeaponKind.Blunderbuss, false),
    new("crossbow body", null, WeaponKind.StakeCrossbow, false),
    new("crossbow head", null, WeaponKind.StakeCrossbow, true),
    new("knives body", null, WeaponKind.ThrowingKnives, false),
    new("knives head", null, WeaponKind.ThrowingKnives, true),
    new("blade+pistol body", WeaponKind.SilverBlade, WeaponKind.Pistol, false),
    new("blade+pistol head", WeaponKind.SilverBlade, WeaponKind.Pistol, true),
    new("club+pistol head", WeaponKind.Club, WeaponKind.Pistol, true),
    new("axe+rifle head", WeaponKind.HuntersAxe, WeaponKind.Rifle, true),
    new("blade+knives head", WeaponKind.SilverBlade, WeaponKind.ThrowingKnives, true),
];

switch (mode)
{
    case "kill":
        foreach (var file in files)
        {
            KillTable(file, Load(file));
        }

        return 0;
    case "approach":
        foreach (var file in files)
        {
            ApproachTable(file, Load(file));
        }

        return 0;
    case "levels":
        Levels(Load(files[0]));
        return 0;
    case "setups":
        WriteSetups(files[0], Option("--out") ?? throw new ArgumentException("setups needs --out FOLDER"));
        return 0;
    default:
        Console.Error.WriteLine("Usage: kill | approach | levels | setups --out FOLDER  [--balance a.json[,b.json]]");
        return 2;
}

Balance Load(string file)
{
    var loaded = BalanceFile.Load(file);
    foreach (var warning in loaded.Warnings)
    {
        Console.Error.WriteLine($"{file}: {warning}");
    }

    return loaded.Balance;
}

void KillTable(string file, Balance balance)
{
    Console.WriteLine();
    Console.WriteLine($"## kill, {Path.GetFileName(file)}: seconds (hits) - normal ghoul {Health(balance, false)} HP, stronger ghoul {Health(balance, true)} HP");
    Console.WriteLine();
    Console.WriteLine($"| weapons | {string.Join(" | ", loadouts.Select(l => $"normal, {l.Name}"))} | {string.Join(" | ", loadouts.Select(l => $"strong, {l.Name}"))} |");
    Console.WriteLine($"|---|{string.Concat(Enumerable.Repeat("---|", loadouts.Length * 2))}");
    foreach (var setup in setups.Where(s => s.Name.Contains(only) && (s.Melee ?? s.Ranged) is not null))
    {
        var cells = from strong in new[] { false, true }
                    from loadout in loadouts
                    select Kill(balance, setup, loadout, strong);
        Console.WriteLine($"| {setup.Name} | {string.Join(" | ", cells)} |");
    }
}

int Health(Balance balance, bool strong) => strong
    ? EnemyVariants.Scaled(balance.Ghoul.MaxHealth, balance.Variants.Ghoul.HealthFactor)
    : balance.Ghoul.MaxHealth;

string Kill(Balance balance, Setup setup, Loadout loadout, bool strong)
{
    var turns = setup is { Melee: not null, Ranged: not null } ? new[] { false, true } : [false];
    var results = turns.Select(inTurn => KillOnce(balance, setup, loadout, strong, inTurn)).ToList();
    var best = results.OrderBy(r => r.Ticks).First();
    return best.Ticks == int.MaxValue ? "never" : $"{best.Ticks / (double)Second:0.0} ({best.Hits})";
}

(int Ticks, int Hits) KillOnce(Balance balance, Setup setup, Loadout loadout, bool strong, bool inTurn)
{
    var world = World(Harmless(balance, strong), 2, 1);
    var player = world.Player;
    Arm(world, setup, loadout);
    var ghoul = world.Ghouls.Single();
    var striker = new Striker(setup, inTurn);
    var hits = 0;
    for (var tick = 0; tick < 120 * Second; tick++)
    {
        PhotoStudio.Face(player, Aim(ghoul, setup.Head));
        world.Tick(striker.Next(player, ghoul, melee: true));
        hits += world.Events.OfType<GhoulHit>().Any(hit => hit.Kind == DamageKind.Strike) ? 1 : 0;
        if (ghoul.IsDead)
        {
            return (tick + 1, hits);
        }
    }

    return (int.MaxValue, hits);
}

void ApproachTable(string file, Balance balance)
{
    var seeds = int.Parse(Option("--seeds") ?? "50");
    var ahead = float.Parse(Option("--from") ?? "10");
    Console.WriteLine();
    Console.WriteLine($"## approach, {Path.GetFileName(file)}: ghoul starts {ahead} m ahead, player stands, perfect aim, {seeds} seeds");
    Console.WriteLine("share of seeds in which it began a blow or leap / share in which it hurt him / mean damage taken / mean s until the first hit on him / mean s until it died");
    Console.WriteLine("('nothing': he does not fight back; the damage is that of 30 s)");
    Console.WriteLine();
    Console.WriteLine($"| weapons | {string.Join(" | ", loadouts.Select(l => $"normal, {l.Name}"))} | {string.Join(" | ", loadouts.Select(l => $"strong, {l.Name}"))} |");
    Console.WriteLine($"|---|{string.Concat(Enumerable.Repeat("---|", loadouts.Length * 2))}");
    foreach (var setup in setups.Where(s => s.Name.Contains(only)))
    {
        var cells = from strong in new[] { false, true }
                    from loadout in loadouts
                    select Approach(balance, setup, loadout, strong, seeds, ahead);
        Console.WriteLine($"| {setup.Name} | {string.Join(" | ", cells)} |");
    }
}

string Approach(Balance balance, Setup setup, Loadout loadout, bool strong, int seeds, float ahead)
{
    var (began, hurt, damage, ticks, died) = (0, 0, 0, 0L, 0);
    var firstHits = 0L;
    var values = Strong(balance with { Player = balance.Player with { MaxHealth = 100000 } }, strong);
    for (var seed = 1; seed <= seeds; seed++)
    {
        var world = World(values, ahead, seed);
        var player = world.Player;
        Arm(world, setup, loadout);
        var ghoul = world.Ghouls.Single();
        var striker = new Striker(setup, false);
        var start = player.Health;
        var announced = false;
        var firstHit = 0;
        for (var tick = 0; tick < 30 * Second; tick++)
        {
            var aim = Aim(ghoul, setup.Head);
            PhotoStudio.Face(player, aim);
            var reaches = setup.Melee is { } melee && MeleeStrike.Hits(world.Level, player.EyePosition,
                Vector3.Normalize(aim - player.EyePosition), ghoul.Body, balance.Melee(melee));
            world.Tick(striker.Next(player, ghoul, reaches));
            announced |= world.Events.Any(e => e is GhoulWindUp or GhoulLeapAnnounced);
            firstHit = firstHit == 0 && player.Health < start ? tick + 1 : firstHit;
            if (ghoul.IsDead)
            {
                ticks += tick + 1;
                died++;
                break;
            }
        }

        var taken = start - player.Health;
        damage += taken;
        hurt += taken > 0 ? 1 : 0;
        firstHits += firstHit;
        began += announced ? 1 : 0;
    }

    var time = died == 0 ? "-" : $"{ticks / (double)died / Second:0.0}";
    var first = hurt == 0 ? "-" : $"{firstHits / (double)hurt / Second:0.0}";
    return $"{100 * began / seeds} % / {100 * hurt / seeds} % / {damage / (double)seeds:0} / {first} / {time}";
}

// A player at one end of a wide hall, the ghoul straight ahead of him.
GameWorld World(Balance balance, float metres, int seed)
{
    const int Size = 15;
    var hall = string.Join('\n', Enumerable.Range(0, Size).Select(row => row == 3 ? ".......P......." : new string('.', Size)));
    var level = LevelParser.Parse(hall).WithEnemies([(7, 3 + Math.Max(1, (int)MathF.Round(metres / Level.CellSize)))], []);
    return new GameWorld(level, seed, balance) { PlayersCannotDie = false };
}

void Arm(GameWorld world, Setup setup, Loadout loadout)
{
    var player = world.Player;
    if (setup.Melee is { } melee)
    {
        Tool.EquipMelee(player, melee, null);
    }

    if (setup.Ranged is { } ranged)
    {
        Tool.Equip(player, 0, ranged);
    }

    var counts = Tool.BoonCounts(player);
    counts[Boon.Damage] = loadout.Damage;
    counts[Boon.CritDamage] = loadout.Crit;
    if (loadout.Eye)
    {
        Tool.Take(player, ItemKind.HuntersEye);
    }
}

Vector3 Aim(Ghoul ghoul, bool head)
{
    var body = ghoul.Body.Height / BodySizes.Ghoul.Height;
    return head
        ? ghoul.Position + (ghoul.Facing * (BodySizes.Ghoul.HeadForward * body))
            + new Vector3(0f, (BodySizes.Ghoul.HeadTop - (BodySizes.Ghoul.HeadHeight / 2f)) * body, 0f)
        : ghoul.Position + new Vector3(0f, ghoul.Body.Height * 0.4f, 0f);
}

// Nobody walks, attacks or is pushed; health and everything else is the file.
Balance Harmless(Balance balance, bool strong)
{
    var values = Strong(balance, strong);
    return values with
    {
        Ghoul = values.Ghoul with { Speed = 0.001f, AttackReach = 0.01f, HitReach = 0.01f, KnockbackFactor = 0f },
        GhoulLeap = values.GhoulLeap with { Chance = 0f },
    };
}

// Every ghoul is the stronger one, or none is.
Balance Strong(Balance balance, bool strong) => balance with
{
    Variants = balance.Variants with
    {
        Ghoul = balance.Variants.Ghoul with { MinDistance = 0, Chance = strong ? 1f : 0f, ChancePerStep = 0f, MaxChance = strong ? 1f : 0f },
    },
};

void Levels(Balance balance)
{
    var seeds = int.Parse(Option("--seeds") ?? "1000");
    var levelZero = new LevelZero(RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms")));
    var distances = new SortedDictionary<int, int>();
    var estimated = new SortedDictionary<int, int>();
    var company = new SortedDictionary<string, int>();
    var (strongAll, rooms, roomsWithStrong, normalBeside, batsBeside, skeletonsBeside, wardensBeside, alone) = (0, 0, 0, 0, 0, 0, 0, 0);
    var perLevel = new List<int>();
    for (var seed = 1; seed <= seeds; seed++)
    {
        var world = levelZero.NewRun(seed, balance);
        var far = Distances(world);
        var combat = world.Rooms.Where(room => room.Kind == RoomKind.Combat).ToList();
        var xp = combat.ToDictionary(room => room.Index, room => Inside(world, room).Xp(balance));
        var strongHere = 0;
        foreach (var room in combat)
        {
            rooms++;
            var inside = Inside(world, room);
            if (inside.Strong == 0)
            {
                continue;
            }

            roomsWithStrong++;
            strongHere += inside.Strong;
            normalBeside += inside.Normal;
            batsBeside += inside.Bats;
            skeletonsBeside += inside.Skeletons;
            wardensBeside += inside.Wardens;
            alone += inside is { Strong: 1, Normal: 0, Bats: 0, Skeletons: 0, Wardens: 0 } ? 1 : 0;
            var key = $"{inside.Strong} strong, {inside.Normal} normal, {inside.Bats} bats, {inside.Skeletons} skeletons, {inside.Wardens} wardens";
            company[key] = company.GetValueOrDefault(key) + 1;
            var distance = far[room.Index];
            distances[distance] = distances.GetValueOrDefault(distance) + inside.Strong;
            var earlier = combat.Where(other => far[other.Index] < distance).Sum(other => xp[other.Index])
                + (combat.Where(other => far[other.Index] == distance && other != room).Sum(other => xp[other.Index]) / 2);
            var level = LevelOf(balance, earlier);
            estimated[level] = estimated.GetValueOrDefault(level) + inside.Strong;
        }

        strongAll += strongHere;
        perLevel.Add(strongHere);
    }

    Console.WriteLine($"Levels of the seeds 1..{seeds}");
    Console.WriteLine($"stronger ghouls per level: {perLevel.Average():0.00} ({perLevel.Min()} - {perLevel.Max()})");
    Console.WriteLine($"combat rooms with one: {roomsWithStrong} of {rooms} ({100.0 * roomsWithStrong / rooms:0} %), per level {(double)roomsWithStrong / seeds:0.0}");
    Console.WriteLine($"in such a room on average: {(double)strongAll / roomsWithStrong:0.00} strong, {(double)normalBeside / roomsWithStrong:0.00} normal, {(double)batsBeside / roomsWithStrong:0.00} bats, {(double)skeletonsBeside / roomsWithStrong:0.00} skeletons, {(double)wardensBeside / roomsWithStrong:0.00} wardens");
    Console.WriteLine($"rooms with a lone strong ghoul: {100.0 * alone / roomsWithStrong:0.0} %");
    Console.WriteLine($"most common: {string.Join("; ", company.OrderByDescending(c => c.Value).Take(5).Select(c => $"{c.Key} ({100.0 * c.Value / roomsWithStrong:0} %)"))}");
    Console.WriteLine($"rooms from the start, strong ghouls: {string.Join(", ", distances.Select(d => $"{d.Key}: {100.0 * d.Value / strongAll:0} %"))}");
    Console.WriteLine($"expected player level on meeting one: {string.Join(", ", estimated.Select(d => $"{d.Key}: {100.0 * d.Value / strongAll:0} %"))}");
}

static int LevelOf(Balance balance, int xp)
{
    var level = 0;
    while (true)
    {
        var cost = balance.Experience.LevelCosts.Last(entry => entry.FromLevel <= level).Cost;
        if (xp < cost)
        {
            return level;
        }

        xp -= cost;
        level++;
    }
}

// Rooms from the start room, along the doors.
static Dictionary<int, int> Distances(GameWorld world)
{
    var start = world.Rooms.First(room => room.Kind == RoomKind.Start).Index;
    var far = new Dictionary<int, int> { [start] = 0 };
    var queue = new Queue<int>([start]);
    while (queue.TryDequeue(out var room))
    {
        foreach (var door in world.Doors.Where(door => door.RoomA == room || door.RoomB == room))
        {
            var other = door.RoomA == room ? door.RoomB : door.RoomA;
            if (far.TryAdd(other, far[room] + 1))
            {
                queue.Enqueue(other);
            }
        }
    }

    return far;
}

static Crowd Inside(GameWorld world, RoomState room)
{
    bool Here(Vector3 position) => room.Cells.Contains(Level.ToGrid(position.X, position.Z));
    var ghouls = world.Ghouls.Where(g => Here(g.Position)).ToList();
    return new Crowd(ghouls.Count(g => g.IsVariant), ghouls.Count(g => !g.IsVariant), world.Bats.Count(b => Here(b.Position)),
        world.CrossbowSkeletons.Count(s => Here(s.Position)), world.CryptWardens.Count(w => Here(w.Position)));
}

// For the fight bot: one group per folder, ghouls only; the room budget buys exactly that many.
void WriteSetups(string file, string folder)
{
    (string Name, int Ghouls, int Strong)[] groups =
        [("1n", 1, 0), ("1s", 1, 1), ("3n", 3, 0), ("3s", 3, 1), ("5n", 5, 0), ("5s", 5, 2)];
    var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    foreach (var (name, ghouls, strong) in groups)
    {
        var json = JsonNode.Parse(File.ReadAllText(file), documentOptions: options)!;
        var difficulty = json["difficulty"]!;
        var budget = ghouls * (int)difficulty["ghoulCost"]!;
        difficulty["budgetNear"] = budget;
        difficulty["budgetFar"] = budget;
        difficulty["ghoulWeightNear"] = 1;
        difficulty["ghoulWeightFar"] = 1;
        difficulty["batWeightNear"] = 0;
        difficulty["batWeightFar"] = 0;
        difficulty["crossbowSkeletonWeight"] = 0;
        difficulty["maxElitesPerRoom"] = strong;
        var variant = json["variants"]!["ghoul"]!;
        variant["minDistance"] = 0;
        variant["chancePerStep"] = 0;
        variant["chance"] = strong > 0 ? 1 : 0;
        variant["maxChance"] = strong > 0 ? 1 : 0;
        var target = Path.Combine(folder, name, "assets");
        foreach (var kind in Directory.GetDirectories(Path.Combine("assets", "rooms")))
        {
            var into = Directory.CreateDirectory(Path.Combine(target, "rooms", Path.GetFileName(kind))).FullName;
            foreach (var room in Directory.GetFiles(kind))
            {
                File.Copy(room, Path.Combine(into, Path.GetFileName(room)), true);
            }
        }

        // The room fittings name models beside the rooms, and the bot run checks that they are there.
        var models = Directory.CreateDirectory(Path.Combine(target, "models")).FullName;
        foreach (var model in Directory.GetFiles(Path.Combine("assets", "models"), "*.glb"))
        {
            File.Copy(model, Path.Combine(models, Path.GetFileName(model)), true);
        }

        File.WriteAllText(Path.Combine(target, "balance.json"), json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{name}: {ghouls} ghouls, {strong} of them stronger");
    }
}

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

record Loadout(string Name, int Damage, int Crit, bool Eye);

record Setup(string Name, WeaponKind? Melee, WeaponKind? Ranged, bool Head, bool Charged = false);

record Crowd(int Strong, int Normal, int Bats, int Skeletons, int Wardens)
{
    public int Xp(Balance balance) => ((Strong + Normal) * balance.Experience.Ghoul) + (Bats * balance.Experience.Bat)
        + (Skeletons * balance.Experience.CrossbowSkeleton) + (Wardens * balance.Experience.CryptWarden);
}

// What the hands do in one tick: press when ready, hold a charged blow until it is full, reload an empty magazine.
sealed class Striker(Setup setup, bool inTurn)
{
    private bool _pressed;

    public PlayerInput Next(Player player, Ghoul target, bool melee)
    {
        _pressed = !_pressed;
        var next = player.Combo.NextHand;
        var strikes = setup.Melee is not null && melee && (!inTurn || next is null or WeaponHand.Melee);
        var shoots = setup.Ranged is not null && (!inTurn || next is WeaponHand.Ranged || setup.Melee is null);

        // A charged blow is drawn back as soon as the weapon is ready and held until it is full and something is in reach.
        var charge = player.MeleeCharge;
        var swing = !setup.Charged ? strikes && _pressed && player.MeleeCooldown.IsReady
            : charge.IsCharging ? !(melee && (charge.IsFull || charge.IsStalled))
            : _pressed && player.MeleeCooldown.IsReady;

        return PlayerInput.None with
        {
            Melee = swing,
            Shoot = shoots && _pressed && player.Ranged.Cooldown.IsReady,
            Reload = setup.Ranged is not null && player.Ranged.Magazine.Rounds == 0,
        };
    }
}

// What a loadout needs and a tool may not call: the game's own members, not copies of them.
static class Tool
{
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "EquipMelee")]
    public static extern void EquipMelee(Player player, WeaponKind kind, Cooldown? wait);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Equip")]
    public static extern void Equip(Player player, int slot, WeaponKind kind);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_boonCounts")]
    public static extern ref Dictionary<Boon, int> BoonCounts(Player player);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Take")]
    public static extern void Take(Player player, ItemKind kind);
}
