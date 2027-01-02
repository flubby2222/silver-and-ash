// Ranged weapons side by side (issue #1046), in real ticks of SilverAndAsh.Core and - in mode "bot" - with the player of
// the fight bot. A developer tool, not part of the game.
//
//   dotnet run -c Release tools/weapon-compare.cs -- <mode>[,<mode>...] [options]
//
// Modes
//   hits     shots and seconds to kill one enemy that stands still and does no harm: body and head (the crypt warden:
//            front, back, wound). The weapon starts loaded; it fires and reloads as soon as it may.
//   sustain  damage in --duration seconds on a target that does not fall (Gorm with huge health), reloads included.
//   groups   seconds and shots for several ghouls: in a row (piercing) and spread out, aiming at the nearest.
//   combo    a melee weapon with each ranged one on the durable target: time to the combo tiers and damage, striking as
//            soon as each hand is ready, strictly in turn, or in turn with a fully charged blow (held while the ranged
//            weapon is busy).
//   bot      room fights of the fight bot: rooms cleared, time, damage taken, and what a shot really brought - share of
//            shots that hit, enemies per shot, health taken per shot (overkill and misses included).
//
// Options
//   --balance FILE       (assets/balance.json)
//   --set a.b=VALUE      change one value of that file, may be repeated: --set stakeCrossbow.reloadTime=2.4
//   --weapons LIST       (pistol,rifle,blunderbuss,crossbow,knives; bot: pistol,rifle,crossbow - it cannot lead knives
//                        and does not know how to fight with a blunderbuss)
//   --melee NAME         (blade) for combo and bot
//   --distance CELLS     (3 = 6 m) for hits, sustain and groups
//   --seeds N            (20) hits and sustain average over them only for the blunderbuss' spread; bot plays 1..N
//   --duration S         (60) for sustain and combo
//   --rooms LIST         (all) for bot: "all" or names like combat/t-crossing,boss/great-hall
//   --depth 0..1         (1) for bot, as of "fight --depth"
//   --reaction LIST      (0,0.25) for bot
//   --ways LIST          (ranged,both) for bot
//
// The assembly carries the name of the test project, so the bot and the core let it in (InternalsVisibleTo).
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:project SilverAndAsh.BotRun/SilverAndAsh.BotRun.csproj
#:property PublishAot=false
#:property JsonSerializerIsReflectionEnabledByDefault=true
#:property AssemblyName=SilverAndAsh.Core.Tests

using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const int Rate = SimulationClock.TicksPerSecond;

if (args.Length == 0 || args[0].StartsWith('-'))
{
    Console.Error.WriteLine("Usage: <hits|sustain|groups|combo|bot>[,...] [--set a.b=VALUE] [--weapons LIST] ... (see the head of the file)");
    return 2;
}

var modes = args[0].Split(',');
var sets = args.Select((arg, at) => (arg, at)).Where(each => each.arg == "--set").Select(each => args[each.at + 1]).ToList();
var balance = LoadBalance(Option("--balance") ?? Path.Combine("assets", "balance.json"), sets);
var seeds = int.Parse(Option("--seeds") ?? "20");
var distance = int.Parse(Option("--distance") ?? "3");
var duration = int.Parse(Option("--duration") ?? "60");
var melee = Weapon(Option("--melee") ?? "blade");
var chosen = Option("--weapons")?.Split(',').Select(Weapon).ToArray();
var weapons = chosen ??
    [WeaponKind.Pistol, WeaponKind.Rifle, WeaponKind.Blunderbuss, WeaponKind.StakeCrossbow, WeaponKind.ThrowingKnives];

if (sets.Count > 0)
{
    Console.WriteLine($"Changed: {string.Join(", ", sets)}");
}

foreach (var mode in modes)
{
    Action run = mode switch
    {
        "hits" => Hits,
        "sustain" => Sustain,
        "groups" => Groups,
        "combo" => Combo,
        "bot" => Bot,
        _ => throw new ArgumentException($"Unknown mode '{mode}'."),
    };
    run();
}

return 0;

// ---- modes ----

void Hits()
{
    Console.WriteLine();
    Console.WriteLine($"Shots / seconds to kill, enemy at {distance * 2} m, from the first shot to death (in brackets: health the first shot takes):");
    Console.WriteLine($"| Enemy | Aim | {string.Join(" | ", weapons.Select(Name))} |");
    Console.WriteLine($"|---|---|{string.Concat(weapons.Select(_ => "---|"))}");
    (string Enemy, string Aim)[] rows =
    [
        ("ghoul", "body"), ("ghoul", "head"), ("strong ghoul", "body"), ("strong ghoul", "head"), ("bat", "body"),
        ("crossbow skeleton", "body"), ("crossbow skeleton", "head"), ("crypt warden", "front"), ("Gorm", "body"), ("Gorm", "head"),
    ];
    foreach (var (enemy, aim) in rows)
    {
        var cells = weapons.Select(weapon => Average(weapon, seed => Kill(enemy, aim, weapon, seed)));
        Console.WriteLine($"| {enemy} | {aim} | {string.Join(" | ", cells)} |");
    }

    // The warden turns to whoever hits him, so back and wound are reckoned with the game's own damage rules, not played.
    var rules = DamageRules.Standard(balance);
    foreach (var (aim, zone) in new[] { ("back", HitZone.Body), ("wound", HitZone.Wound) })
    {
        var cells = weapons.Select(weapon =>
        {
            var damage = rules.Calculate(new Hit(Weapons.ForDamage(weapon), zone, balance.Ranged(weapon).Damage)).Amount;
            var shots = (int)Math.Ceiling(balance.CryptWarden.MaxHealth / (double)(damage * balance.Ranged(weapon).Pellets));
            return $"{shots} shots, {damage} each (reckoned)";
        });
        Console.WriteLine($"| crypt warden | {aim} | {string.Join(" | ", cells)} |");
    }
}

(double Shots, double Seconds, double First)? Kill(string enemy, string aim, WeaponKind weapon, int seed)
{
    var world = Hall(enemy, seed, Harmless(enemy), [(7, 6 + distance)], weapon);
    var target = world.Targets.Single();
    var shooter = new Shooter(world.Player);
    var shots = 0;
    var first = -1;
    var firstDamage = 0;
    for (var tick = 0; tick < 600 * Rate; tick++)
    {
        var point = Aim(world, target, aim);
        PhotoStudio.Face(world.Player, point);
        var before = Health(target);
        world.Tick(shooter.Next());
        var fired = world.Events.OfType<ShotFired>().Count();
        shots += fired;
        if (fired > 0 && first < 0)
        {
            first = tick;
        }

        if (firstDamage == 0)
        {
            firstDamage = before - Health(target);
        }

        if (Health(target) <= 0)
        {
            return (shots, (tick - first) / (double)Rate, firstDamage);
        }
    }

    return null;
}

void Sustain()
{
    Console.WriteLine();
    Console.WriteLine($"Damage on a target that does not fall, enemy at {distance * 2} m, {duration} s, reloads included:");
    Console.WriteLine($"| Aim | {string.Join(" | ", weapons.Select(Name))} |");
    Console.WriteLine($"|---|{string.Concat(weapons.Select(_ => "---|"))}");
    foreach (var aim in new[] { "body", "head" })
    {
        var cells = weapons.Select(weapon =>
        {
            var results = SeedsFor(weapon).Select(seed => Run(weapon, null, seed, aim, false)).ToList();
            var shots = results.Average(each => each.Shots);
            return $"{results.Average(each => each.Damage) / duration:0.0}/s ({shots:0} shots)";
        });
        Console.WriteLine($"| {aim} | {string.Join(" | ", cells)} |");
    }

    Console.WriteLine($"| longest pause between two shots (s) | {string.Join(" | ", weapons.Select(weapon => $"{Run(weapon, null, 1, "body", false).Pause:0.00}"))} |");
}

void Groups()
{
    Console.WriteLine();
    Console.WriteLine("Ghouls that stand still: shots / seconds from the first shot until all are dead, aiming at the nearest:");
    Console.WriteLine($"| Group | Aim | {string.Join(" | ", weapons.Select(Name))} |");
    Console.WriteLine($"|---|---|{string.Concat(weapons.Select(_ => "---|"))}");
    (string Name, string Enemy, (int, int)[] Cells)[] groups =
    [
        ("2 in a row", "ghoul", [(7, 8), (7, 9)]),
        ("5 in a row", "ghoul", [(7, 8), (7, 9), (7, 10), (7, 11), (7, 12)]),
        ("5 spread out", "ghoul", [(3, 9), (5, 10), (7, 10), (9, 10), (11, 9)]),
        ("10 spread out", "ghoul", [(1, 9), (3, 9), (5, 9), (9, 9), (11, 9), (13, 9), (3, 12), (6, 12), (8, 12), (11, 12)]),
        ("3 strong, spread out", "strong ghoul", [(4, 10), (7, 10), (10, 10)]),
    ];
    foreach (var (name, enemy, cells) in groups)
    {
        foreach (var aim in new[] { "body", "head" })
        {
            var row = weapons.Select(weapon => Average(weapon, seed => Clear(enemy, cells, aim, weapon, seed)));
            Console.WriteLine($"| {name} | {aim} | {string.Join(" | ", row)} |");
        }
    }
}

(double Shots, double Seconds, double First)? Clear(string enemy, (int, int)[] cells, string aim, WeaponKind weapon, int seed)
{
    var world = Hall(enemy, seed, Harmless(enemy), cells, weapon);
    var shooter = new Shooter(world.Player);
    var shots = 0;
    var first = -1;
    for (var tick = 0; tick < 120 * Rate; tick++)
    {
        var alive = world.Targets.Where(each => Health(each) > 0)
            .OrderBy(each => Vector3.Distance(each.Body.Position, world.Player.Position)).ToList();
        if (alive.Count == 0)
        {
            return (shots, (tick - 1 - first) / (double)Rate, 0);
        }

        PhotoStudio.Face(world.Player, Aim(world, alive[0], aim));
        world.Tick(shooter.Next());
        var fired = world.Events.OfType<ShotFired>().Count();
        shots += fired;
        if (fired > 0 && first < 0)
        {
            first = tick;
        }
    }

    return null;
}

void Combo()
{
    var ranged = weapons.Where(weapon => weapon != WeaponKind.Blunderbuss || chosen is not null).ToList();
    Console.WriteLine();
    Console.WriteLine($"{Weapons.Info(melee).Name} plus one ranged weapon, body hits, target in reach (2 m) that does not fall, {duration} s:");
    Console.WriteLine("| Ranged | How | damage/s | combo hits: highest | s to tier 1 / 2 / 3 | share of time at tier 3 |");
    Console.WriteLine("|---|---|---|---|---|---|");
    var alone = Run(null, melee, 1, "body", false);
    Console.WriteLine($"| - | melee alone | {alone.Damage / duration:0.0} | {alone.MostHits} | - | - |");
    foreach (var weapon in ranged)
    {
        var only = Run(weapon, null, 1, "body", false);
        Console.WriteLine($"| {Name(weapon)} | ranged alone | {only.Damage / duration:0.0} | {only.MostHits} | - | - |");
        foreach (var how in new[] { "as ready", "in turn", "in turn, charged" })
        {
            var result = Run(weapon, melee, 1, "body", how != "as ready", how.EndsWith("charged", StringComparison.Ordinal));
            var tiers = string.Join(" / ", result.TierAt.Select(at => at < 0 ? "never" : $"{at / (double)Rate:0.0}"));
            Console.WriteLine($"| {Name(weapon)} | {how} | {result.Damage / duration:0.0} | {result.MostHits} | {tiers} | {result.TopShare:0%} |");
        }
    }
}

// One player on the durable target for the whole duration, with a ranged weapon, a melee weapon or both.
(double Damage, int Shots, double Pause, int MostHits, int[] TierAt, double TopShare) Run(
    WeaponKind? ranged, WeaponKind? withMelee, int seed, string aim, bool inTurn, bool charged = false)
{
    var values = Harmless("Gorm");
    values = values with { Gorm = values.Gorm with { MaxHealth = 10_000_000 } };
    var cell = withMelee is null ? 6 + distance : 7;
    var world = Hall("Gorm", seed, values, [(7, cell)], ranged ?? WeaponKind.Pistol);
    var player = world.Player;
    if (withMelee is { } held)
    {
        FightMode.GiveStartWeapon(world, held);
    }

    var target = world.Targets.Single();
    var start = Health(target);
    var shooter = new Shooter(player);
    var shots = 0;
    var last = -1;
    var pause = 0;
    var most = 0;
    var top = 0;
    int[] tierAt = [-1, -1, -1];
    var struck = false;
    var holding = 0;
    for (var tick = 0; tick < duration * Rate; tick++)
    {
        PhotoStudio.Face(player, Aim(world, target, aim));
        var next = player.Combo.NextHand;
        var mayShoot = ranged is not null && (!inTurn || next is null or WeaponHand.Ranged);
        var mayStrike = withMelee is not null && (!inTurn || next is WeaponHand.Melee || ranged is null);
        var input = shooter.Next(mayShoot);

        // A press and the release: the release swings. Once pressed, the blow is let go in any case. Uncharged the
        // release comes on the next tick, charged after the full charge time.
        if (holding > 0)
        {
            holding--;
            struck = holding > 0;
        }
        else if (!struck && mayStrike && player.MeleeCooldown.IsReady)
        {
            struck = true;
            holding = charged ? player.MeleeCharge.FullTicks + 2 : 1;
        }
        else
        {
            struck = false;
        }

        world.Tick(input with { Melee = struck });
        if (world.Events.OfType<ShotFired>().Any())
        {
            shots++;
            if (last >= 0)
            {
                pause = Math.Max(pause, tick - last);
            }

            last = tick;
        }

        most = Math.Max(most, player.Combo.Hits);
        for (var tier = 0; tier < 3; tier++)
        {
            if (tierAt[tier] < 0 && player.Combo.Tier > tier)
            {
                tierAt[tier] = tick;
            }
        }

        top += player.Combo.Tier == 3 ? 1 : 0;
    }

    return (start - Health(target), shots, pause / (double)Rate, most, tierAt, top / (double)(duration * Rate));
}

void Bot()
{
    var folder = Path.Combine("assets", "rooms");
    var rooms = new RoomFights { Choice = Option("--rooms") ?? "all", Depth = float.Parse(Option("--depth") ?? "1"), Melee = melee };
    if (rooms.Load(folder) is { } error)
    {
        throw new ArgumentException(error);
    }

    var reactions = (Option("--reaction") ?? "0,0.25").Split(',').Select(float.Parse).ToList();
    var ways = (Option("--ways") ?? "ranged,both").Split(',').Select(way => Enum.Parse<FightWay>(way, true)).ToList();
    var list = chosen ?? [WeaponKind.Pistol, WeaponKind.Rifle, WeaponKind.StakeCrossbow];
    var values = rooms.Deepened(balance);
    var jobs = (from template in rooms.Templates
                from weapon in list
                from way in ways
                from reaction in reactions
                from seed in Enumerable.Range(1, seeds)
                select (Template: template, Weapon: weapon, Way: way, Reaction: reaction, Seed: seed)).ToList();
    var results = new BotFight[jobs.Count];
    Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = 2 }, i =>
    {
        var job = jobs[i];
        results[i] = Play1(job.Template, job.Weapon, job.Way, job.Reaction, job.Seed, values);
    });

    Console.WriteLine();
    Console.WriteLine($"Room fights of the bot, depth {rooms.Depth}, seeds 1..{seeds}, {rooms.Templates.Count} room(s). Time: cleared fights only.");
    foreach (var boss in new[] { false, true })
    {
        var ofKind = Enumerable.Range(0, jobs.Count).Where(i => (jobs[i].Template.Kind == RoomKind.Boss) == boss).ToList();
        if (ofKind.Count == 0)
        {
            continue;
        }

        Console.WriteLine();
        Console.WriteLine(boss ? "Gorm:" : "Combat rooms:");
        Console.WriteLine("| Weapon | Way | Reaction | cleared | s | damage taken | shots | shots that hit | enemies per hit shot | 2+ enemies | health per shot |");
        Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var weapon in list)
        {
            foreach (var way in ways)
            {
                foreach (var reaction in reactions)
                {
                    var set = ofKind.Where(i => jobs[i].Weapon == weapon && jobs[i].Way == way && jobs[i].Reaction == reaction)
                        .Select(i => results[i]).ToList();
                    var won = set.Where(each => each.Cleared).ToList();
                    double shots = set.Sum(each => each.Shots);
                    double hit = set.Sum(each => each.HitShots);
                    Console.WriteLine($"| {Name(weapon)} | {way.ToString().ToLowerInvariant()} | {reaction:0.00} | {won.Count}/{set.Count} | "
                        + $"{(won.Count > 0 ? won.Average(each => each.Seconds) : 0):0.0} | {set.Average(each => each.Taken):0} | {shots / set.Count:0.0} | "
                        + $"{hit / Math.Max(1, shots):0%} | {set.Sum(each => each.Enemies) / Math.Max(1, hit):0.00} | {set.Sum(each => each.Multi) / Math.Max(1, hit):0%} | "
                        + $"{set.Sum(each => each.FromShots) / Math.Max(1, shots):0} |");
                }
            }
        }
    }
}

// As RoomFights.Fight plays a room, and it keeps count of the shots.
BotFight Play1(RoomTemplate template, WeaponKind weapon, FightWay way, float reaction, int seed, Balance values)
{
    var world = new RoomPreview(template).NewWorld(seed, values);
    var both = way == FightWay.Both;
    var held = way == FightWay.Ranged ? weapon : melee;
    FightMode.GiveStartWeapon(world, held);
    if (both)
    {
        FightMode.GiveStartWeapon(world, weapon);
    }

    var play = new Play(world, new Report(true), "weapon-compare");
    var bot = new FightBot(play, held, values, both, reaction, weapon);
    var room = world.Rooms[0];
    var progress = new FightMode.Progress(world);
    var before = new Dictionary<int, (ITarget Target, int Health)>();
    long entered = 0;
    var tally = new BotFight();
    while (!world.Player.IsDead && !room.IsCleared && world.Ticks < RoomFights.TickLimit && progress.TicksUnchanged(world) < FightMode.StuckTicks)
    {
        foreach (var target in world.Targets)
        {
            before[target.Id] = (target, Health(target));
        }

        play.Tick(bot.Next());
        if (world.Events.OfType<RoomSealed>().Any())
        {
            entered = world.Ticks;
        }

        if (!world.Events.OfType<ShotFired>().Any())
        {
            continue;
        }

        // Hitscan: whom a shot struck is told in its own tick. A blade blow in the same tick would not be told apart.
        var ranged = world.Events.OfType<TargetHitBy>().Where(hit => hit.Weapon == Weapons.ForDamage(weapon)).Select(hit => hit.TargetId).ToList();
        tally.Shots++;
        var enemies = ranged.Distinct().Count();
        if (enemies > 0)
        {
            tally.HitShots++;
            tally.Enemies += enemies;
            tally.Multi += enemies > 1 ? 1 : 0;
        }

        // Kept from before the tick: a struck enemy may be gone after it.
        foreach (var id in ranged.Distinct())
        {
            if (before.TryGetValue(id, out var was))
            {
                tally.FromShots += Math.Max(0, was.Health - Math.Max(0, Health(was.Target)));
            }
        }
    }

    tally.Cleared = room.IsCleared;
    tally.Seconds = (world.Ticks - entered) / (double)Rate;
    tally.Taken = world.Statistics.DamageTaken;
    return tally;
}

// ---- the hall and its enemies ----

GameWorld Hall(string enemy, int seed, Balance values, (int, int)[] cells, WeaponKind weapon)
{
    var hall = string.Join('\n', Enumerable.Range(0, 15).Select(row => row == 6 ? ".......P......." : "..............."));
    (int, int)[] none = [];
    var level = LevelParser.Parse(hall).WithEnemies(
        enemy.EndsWith("ghoul", StringComparison.Ordinal) ? cells : none,
        enemy == "bat" ? cells : none,
        enemy == "Gorm" ? cells : none,
        enemy == "crypt warden" ? cells : none,
        enemy == "crossbow skeleton" ? cells : none);
    var world = new GameWorld(level, seed, values) { PlayersCannotDie = true };
    FightMode.GiveStartWeapon(world, weapon);
    var slot = world.Player.RangedSlots.ToList().FindIndex(each => each?.Kind == weapon);
    if (world.Player.Ranged.Kind != weapon)
    {
        world.Tick(PlayerInput.None with { SelectSlot = slot });
    }

    // Let everyone wake and turn to the player.
    for (var tick = 0; tick < 2 * Rate; tick++)
    {
        PhotoStudio.Face(world.Player, new Vector3(world.Player.Position.X, 1.6f, world.Player.Position.Z + 5f));
        world.Tick(PlayerInput.None);
    }

    return world;
}

// Nobody walks, attacks, calls, leaps or is pushed; health and everything else is the file.
Balance Harmless(string enemy)
{
    var ghoul = balance.Variants.Ghoul;
    var strong = enemy == "strong ghoul";
    return balance with
    {
        Ghoul = balance.Ghoul with { Speed = 0.001f, AttackReach = 0.01f, HitReach = 0.01f, KnockbackFactor = 0f },
        GhoulLeap = balance.GhoulLeap with { Chance = 0f },
        Variants = balance.Variants with
        {
            Ghoul = ghoul with { MinDistance = 0, Chance = strong ? 1f : 0f, ChancePerStep = 0f, MaxChance = strong ? 1f : 0f, KnockbackFactor = 0f },
        },
        Bat = balance.Bat with { SightRange = 0.01f, FlySpeed = 0.001f, CircleSpeed = 0.001f, ClimbSpeed = 0.001f, KnockbackFactor = 0f },
        CrossbowSkeleton = balance.CrossbowSkeleton with { BoltDamage = 0, WalkSpeed = 0.001f, EvadeSpeed = 0.001f, KnockbackFactor = 0f },
        CryptWarden = balance.CryptWarden with
        {
            Speed = 0.001f, AttackReach = 0.01f, HitReach = 0.01f, RingTriggerRange = 0.01f, SummonMax = 0, KnockbackFactor = 0f,
        },
        Gorm = balance.Gorm with { Speed = 0f, NearRange = 0f, FarRange = 0f, ChargeRange = 0f },
    };
}

// A point to look at: for "head" the middle of those the game really counts as one, otherwise low on the body.
Vector3 Aim(GameWorld world, ITarget target, string aim)
{
    var body = target.Body;
    var low = body.Position + new Vector3(0f, body.Height * (target is Bat ? 0.5f : 0.35f), 0f);
    if (aim != "head")
    {
        return low;
    }

    var eye = world.Player.EyePosition;
    var towards = Vector3.Normalize(new Vector3(eye.X - body.Position.X, 0f, eye.Z - body.Position.Z));
    var head = new List<Vector3>();
    for (var up = 0.05f; up < 3.4f; up += 0.04f)
    {
        var point = body.Position + (towards * 0.25f) + new Vector3(0f, up, 0f);
        var direction = Vector3.Normalize(point - eye);
        var at = target.ShotBodies.Select(shot => Raycast.AgainstCylinder(eye, direction, shot)).Min();
        if (at is { } far && target.ZoneAlong(eye + (direction * far), direction, 60f) is HitZone.Head or HitZone.BossHead)
        {
            head.Add(point);
        }
    }

    return head.Count > 0 ? head[head.Count / 2] : throw new InvalidOperationException($"No point counts as the head of {target.GetType().Name}.");
}

int Health(ITarget target) => target switch
{
    Ghoul ghoul => ghoul.Health,
    Bat bat => bat.Health,
    CryptWarden warden => warden.Health,
    CrossbowSkeleton skeleton => skeleton.Health,
    Gorm gorm => gorm.Health,
    _ => 0,
};

// ---- small things ----

IEnumerable<int> SeedsFor(WeaponKind weapon) => Enumerable.Range(1, balance.Ranged(weapon).Spread > 0f ? seeds : 1);

string Average(WeaponKind weapon, Func<int, (double Shots, double Seconds, double First)?> play)
{
    var results = SeedsFor(weapon).Select(play).ToList();
    if (results.Any(each => each is null))
    {
        return "not in time";
    }

    var shots = results.Average(each => each!.Value.Shots);
    var seconds = results.Average(each => each!.Value.Seconds);
    var first = results.Average(each => each!.Value.First);
    var text = results.Count > 1 ? $"{shots:0.0} / {seconds:0.0}" : $"{shots:0} / {seconds:0.0}";
    return first > 0 ? $"{text} ({first:0})" : text;
}

static string Name(WeaponKind weapon) => Weapons.Info(weapon).Name;

static WeaponKind Weapon(string name) => name.ToLowerInvariant() switch
{
    "crossbow" => WeaponKind.StakeCrossbow,
    "knives" => WeaponKind.ThrowingKnives,
    "axe" => WeaponKind.HuntersAxe,
    "blade" => WeaponKind.SilverBlade,
    var other => Enum.Parse<WeaponKind>(other, true),
};

static Balance LoadBalance(string file, IReadOnlyList<string> sets)
{
    if (sets.Count > 0)
    {
        var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        var root = JsonNode.Parse(File.ReadAllText(file), null, options)!;
        foreach (var set in sets)
        {
            var (path, value) = (set.Split('=')[0].Split('.'), set.Split('=')[1]);
            var node = root;
            foreach (var part in path[..^1])
            {
                node = node[part] ?? throw new ArgumentException($"--set: '{part}' is not in {file}.");
            }

            if (node.AsObject().ContainsKey(path[^1]) is false)
            {
                throw new ArgumentException($"--set: '{path[^1]}' is not in {file}.");
            }

            node[path[^1]] = JsonNode.Parse(value);
        }

        Directory.CreateDirectory("tmp");
        file = Path.Combine("tmp", $"weapon-compare-{Environment.ProcessId}.json");
        File.WriteAllText(file, root.ToJsonString());
    }

    var loaded = BalanceFile.Load(file);
    if (loaded.Warnings.Count > 0)
    {
        throw new ArgumentException(string.Join(Environment.NewLine, loaded.Warnings));
    }

    return loaded.Balance;
}

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

// Presses the ranged button whenever the weapon may fire, and R as soon as the magazine is empty.
sealed class Shooter(Player player)
{
    private bool _pressed;

    public PlayerInput Next(bool mayShoot = true)
    {
        var magazine = player.Ranged.Magazine;
        _pressed = !_pressed && mayShoot && magazine.Rounds > 0 && !magazine.IsReloading && player.Ranged.Cooldown.IsReady;
        return PlayerInput.None with { Shoot = _pressed, Reload = magazine.Rounds == 0 && !magazine.IsReloading };
    }
}

sealed class BotFight
{
    public bool Cleared;
    public double Seconds;
    public int Taken;
    public int Shots;
    public int HitShots;
    public int Enemies;
    public int Multi;
    public long FromShots;
}
