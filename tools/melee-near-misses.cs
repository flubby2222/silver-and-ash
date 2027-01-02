// How often a melee blow misses narrowly, and by how much (issue #1029). A developer tool, not part of the game: it ticks
// real worlds of SilverAndAsh.Core, one fight per weapon and enemy.
//
//   dotnet run tools/melee-near-misses.cs -- [--balance assets/balance.json] [--swings 2000] [--seed 1]
//       [--aim-error 10] [--reaction 12] [--distance-error 0.35] [--weapons blade,club,axe,whip] [--enemies ghoul,bat]
//       [--help 5:0.2,8:0.3,12:0.4]
//
// The first table measures the weapons without the aim help (meleeAssist is set to 0 whatever the file says). With
// --help degrees:metres[,...] a second one fights the same fights again with the help switched on in the rules of the world,
// and counts by the hit events: how many blows the plain cone does not reach still did harm.
//
// The player of this tool is a model, not a person. Every tick it looks at the middle of the enemy as it was --reaction
// ticks ago, off by an angle drawn once per blow (normal, --aim-error degrees sideways and up each). It presses once that
// old picture is within reach, judged wrong by a distance drawn once per blow (normal, --distance-error metres), and lets
// go one tick later (an uncharged blow). It walks towards an enemy out of reach, back from one very close, and strafes,
// changing sides now and then (it also walks closer if its misjudgement asks for it). The enemy runs its own rules; nobody dies and the player takes no harm.
//
// A blow counts as a hit if the cone of the weapon reaches the enemy at the tick it is swung. Of a miss the tool names what
// lacked: degrees outside the cone (seen from its tip, as the "angle" of the file is; also as centimetres outside its
// side) and metres beyond its reach.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var file = Option("--balance") ?? Path.Combine("assets", "balance.json");
var swings = int.Parse(Option("--swings") ?? "2000");
var seed = int.Parse(Option("--seed") ?? "1");
var aimError = float.Parse(Option("--aim-error") ?? "10");
var reaction = int.Parse(Option("--reaction") ?? "12");
var distanceError = float.Parse(Option("--distance-error") ?? "0.35");
var weapons = (Option("--weapons") ?? "blade,club,axe,whip").Split(',').Select(Weapon).ToList();
var enemies = (Option("--enemies") ?? "ghoul,bat").Split(',');
var helps = (Option("--help") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Help).ToList();

var loaded = BalanceFile.Load(file);
foreach (var warning in loaded.Warnings)
{
    Console.Error.WriteLine(warning);
}

// Nobody dies: the fight goes on for as many blows as asked.
var balance = loaded.Balance with
{
    Player = loaded.Balance.Player with { MaxHealth = 1_000_000_000 },
    Ghoul = loaded.Balance.Ghoul with { MaxHealth = 1_000_000_000 },
    Bat = loaded.Balance.Bat with { MaxHealth = 1_000_000_000 },
    MeleeAssist = new MeleeAssistBalance(),
};

Console.WriteLine(
    $"{swings} blows per row, seed {seed}; aim off by {aimError} degrees (sigma), reaction {reaction} ticks, "
    + $"distance misjudged by {distanceError} m (sigma).\n");
Console.WriteLine("| Weapon | Enemy | Missed | only angle | only reach | both | Angle short: median / 80 % | Side: median cm | Reach short: median / 80 % cm | Misses within 5 / 10 degrees and 0.25 / 0.5 m |");
Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|");
foreach (var weapon in weapons)
{
    foreach (var enemy in enemies)
    {
        var result = Fight(balance, weapon, enemy);
        var misses = result.Misses;
        var angle = misses.Where(miss => miss.Degrees > 0f).Select(miss => miss.Degrees).Order().ToList();
        var side = misses.Where(miss => miss.Degrees > 0f).Select(miss => miss.SideCentimetres).Order().ToList();
        var reach = misses.Where(miss => miss.Metres > 0f).Select(miss => miss.Metres * 100f).Order().ToList();
        Console.WriteLine(
            $"| {weapon} | {enemy} | {Share(misses.Count, swings)} "
            + $"| {Share(misses.Count(miss => miss.Degrees > 0f && miss.Metres <= 0f), misses.Count)} "
            + $"| {Share(misses.Count(miss => miss.Degrees <= 0f && miss.Metres > 0f), misses.Count)} "
            + $"| {Share(misses.Count(miss => miss.Degrees > 0f && miss.Metres > 0f), misses.Count)} "
            + $"| {At(angle, 0.5)} / {At(angle, 0.8)} | {At(side, 0.5)} | {At(reach, 0.5)} / {At(reach, 0.8)} "
            + $"| {Share(misses.Count(miss => miss.Degrees <= 5f && miss.Metres <= 0.25f), misses.Count)} / "
            + $"{Share(misses.Count(miss => miss.Degrees <= 10f && miss.Metres <= 0.5f), misses.Count)} |");
    }
}

if (helps.Count > 0)
{
    Console.WriteLine("\nBlows that do no harm, and the share of the misses of the plain cone that the help turned into hits:\n");
    Console.WriteLine("| Weapon | Enemy | off | " + string.Join(" | ", helps.Select(help => $"{help.ExtraAngle} degrees, {help.ExtraRange} m")) + " |");
    Console.WriteLine("|---|---|" + string.Concat(helps.Prepend(new MeleeAssistBalance()).Select(_ => "---|")));
    foreach (var weapon in weapons)
    {
        foreach (var enemy in enemies)
        {
            var off = Fight(balance, weapon, enemy);
            var cells = helps.Select(help =>
            {
                var on = Fight(balance with { MeleeAssist = help }, weapon, enemy);
                return $"{Share(on.Misses.Count - on.Helped, swings)} ({Share(on.Helped, on.Misses.Count)})";
            });
            Console.WriteLine($"| {weapon} | {enemy} | {Share(off.Misses.Count - off.Helped, swings)} | {string.Join(" | ", cells)} |");
        }
    }
}

return;

static MeleeAssistBalance Help(string pair)
{
    var parts = pair.Split(':');
    return new MeleeAssistBalance
    {
        ExtraAngle = float.Parse(parts[0], CultureInfo.InvariantCulture),
        ExtraRange = float.Parse(parts[1], CultureInfo.InvariantCulture),
    };
}

static bool Harms(GameEvent e) => e is GhoulHit or BatHit or CrossbowSkeletonHit or CryptWardenHit;

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

static WeaponKind Weapon(string name) => name switch
{
    "blade" => WeaponKind.SilverBlade,
    "club" => WeaponKind.Club,
    "axe" => WeaponKind.HuntersAxe,
    "whip" => WeaponKind.Whip,
    _ => throw new ArgumentException($"Unknown weapon '{name}': blade, club, axe or whip."),
};

static string Share(int part, int whole) => whole == 0 ? "-" : $"{100.0 * part / whole:0.0} %";

static string At(List<float> sorted, double share) => sorted.Count == 0 ? "-" : $"{sorted[(int)(share * (sorted.Count - 1))]:0}";

// The blows of one fight that the plain cone does not reach (`Misses`), and how many of those did harm all the same.
(List<Miss> Misses, int Helped) Fight(Balance values, WeaponKind weapon, string enemy)
{
    // An open hall of 24 x 24 m, the enemy four cells in front of the player.
    var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 12).Select(z => z == 3 ? "......P....." : "............")));
    (int, int)[] cell = [(6, 7)];
    level = enemy switch
    {
        "ghoul" => level.WithEnemies(cell, []),
        "bat" => level.WithEnemies([], cell),
        "skeleton" => level.WithEnemies([], [], skeletonCells: cell),
        "warden" => level.WithEnemies([], [], wardenCells: cell),
        _ => throw new ArgumentException($"Unknown enemy '{enemy}': ghoul, bat, skeleton or warden."),
    };

    var world = new GameWorld(level, seed, values);
    var player = world.Player;
    if (weapon != WeaponKind.SilverBlade)
    {
        world.Give(player, GiveOptions.Find(weapon == WeaponKind.HuntersAxe ? "huntersaxe" : weapon.ToString().ToLowerInvariant()));
    }

    if (player.Melee != weapon)
    {
        throw new InvalidOperationException($"The player holds {player.Melee}, not {weapon} - the numbers would mean nothing.");
    }

    var target = world.Targets.Single(target => target is not TrainingDummy);
    var melee = values.Melee(weapon);
    var random = new Random(seed);
    var seen = new Queue<CylinderBody>();
    var misses = new List<Miss>();
    var (count, helped) = (0, 0);
    var (off, judged) = (Vector2.Zero, 0f);
    var (pressed, side, sideTicks) = (false, 1f, 0);
    Draw();
    for (var tick = 0; count < swings; tick++)
    {
        if (tick > swings * 2000)
        {
            throw new InvalidOperationException($"{weapon} against {enemy}: only {count} blows in {tick} ticks - the model of the player is stuck.");
        }

        seen.Enqueue(target.Body);
        var old = seen.Count > reaction ? seen.Dequeue() : seen.Peek();
        var to = old.Position + new Vector3(0f, old.Height / 2f, 0f) - player.EyePosition;
        var yaw = MathF.Atan2(to.X, to.Z) + off.X;
        var pitch = Math.Clamp(MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length()) + off.Y, -1.4f, 1.4f);
        PhotoStudio.Face(player, player.EyePosition + new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch)));

        if (--sideTicks <= 0)
        {
            (side, sideTicks) = (random.Next(3) - 1f, random.Next(20, 80));
        }

        // Where it thinks the enemy is: from the eyes to the surface of the old picture.
        var aim = old.Position with { Y = Math.Clamp(player.EyePosition.Y, old.Position.Y, old.Position.Y + old.Height) };
        var surface = Vector3.Distance(player.EyePosition, aim) - old.Radius;
        var flat = new Vector2(to.X, to.Z).Length();
        var walk = surface > MathF.Min(melee.Range * 0.8f, melee.Range + judged) ? 1f : flat < 1f ? -1f : 0f;   // close enough to press

        var press = false;
        if (pressed)
        {
            pressed = false;   // let go: the blow is swung in this tick
        }
        else if (player.MeleeCooldown.IsReady && surface <= melee.Range + judged)
        {
            (press, pressed) = (true, true);
        }

        var body = target.Body;   // where the blow finds it: the enemies act after the blows of a tick
        var hittable = target.IsHittable;
        world.Tick(PlayerInput.None with { Move = new Vector2(side, walk), Melee = press });
        foreach (var swing in world.Events.OfType<MeleeSwung>())
        {
            if (!hittable)
            {
                continue;
            }

            count++;
            var harmed = world.Events.Any(Harms);
            if (MeleeStrike.Hits(world.Level, swing.Origin, swing.Direction, body, melee))
            {
                if (!harmed)
                {
                    throw new InvalidOperationException("The cone reaches the enemy but nothing did harm - the tool asks at the wrong moment.");
                }
            }
            else
            {
                misses.Add(Lacking(swing, body, melee));
                helped += harmed ? 1 : 0;
            }

            Draw();
        }
    }

    return (misses, helped);

    void Draw()
    {
        off = new Vector2(Normal(random), Normal(random)) * (aimError * MathF.PI / 180f);
        judged = Normal(random) * distanceError;
    }
}

// What the cone of `melee` lacked to reach `body`: the same two questions MeleeStrike asks, as amounts.
static Miss Lacking(MeleeSwung swing, CylinderBody body, MeleeBalance melee)
{
    var axis = body.Position with { Y = Math.Clamp(swing.Origin.Y, body.Position.Y, body.Position.Y + body.Height) };
    var forward = Vector3.Normalize(swing.Direction);
    var fromTip = axis - (swing.Origin - (forward * melee.ConeStartBehind));
    var angle = MathF.Acos(Math.Clamp(Vector3.Dot(forward, Vector3.Normalize(fromTip)), -1f, 1f)) * 180f / MathF.PI;
    var degrees = MathF.Max(0f, angle - (melee.Angle / 2f));
    var metres = MathF.Max(0f, Vector3.Distance(swing.Origin, axis) - body.Radius - melee.Range);
    return new Miss(degrees, fromTip.Length() * MathF.Sin(MathF.Min(degrees, 90f) * MathF.PI / 180f) * 100f, metres);
}

static float Normal(Random random) =>
    MathF.Sqrt(-2f * MathF.Log(1f - random.NextSingle())) * MathF.Cos(MathF.Tau * random.NextSingle());

// What one blow lacked: degrees outside the cone, the same as centimetres outside its side, metres beyond its reach.
internal readonly record struct Miss(float Degrees, float SideCentimetres, float Metres);
