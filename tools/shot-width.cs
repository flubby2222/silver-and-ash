// How often a shot with an aiming error hits, with the radii of the shots (issue #1028) and with lines without width.
// A developer tool, not part of the game: it ticks real worlds of SilverAndAsh.Core, one for each shot.
//
//   dotnet run tools/shot-width.cs -- [--balance assets/balance.json] [--shots 400] [--error 1.5] [--distances 6,12] [--seed 1]
//
// The player aims at the middle of the trunk or of the head (the wound, for a crypt warden seen from behind) and is off by a
// normally distributed angle: --error is its standard deviation in degrees, sideways and up. Before and after take the same
// errors, shot by shot. The enemy is awake but stands still and does no harm; the one seen from behind has not noticed anyone.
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
var file = Option("--balance") ?? Path.Combine("assets", "balance.json");
var shots = int.Parse(Option("--shots") ?? "400");
var error = float.Parse(Option("--error") ?? "1.5") * MathF.PI / 180f;
var distances = (Option("--distances") ?? "6,12").Split(',').Select(int.Parse).ToList();
var seed = int.Parse(Option("--seed") ?? "1");

const int FlightTicks = 60;
const int DrawTicks = 90;

var loaded = BalanceFile.Load(file);
foreach (var warning in loaded.Warnings)
{
    Console.Error.WriteLine(warning);
}

var after = Calm(loaded.Balance);
var none = new ShotWidthBalance();
var before = after with
{
    ShotWidths = new ShotWidthsBalance { Pistol = none, Rifle = none, Blunderbuss = none, StakeCrossbow = none, ThrowingKnives = none },
};
WeaponKind[] guns = [WeaponKind.Pistol, WeaponKind.Rifle, WeaponKind.Blunderbuss, WeaponKind.StakeCrossbow, WeaponKind.ThrowingKnives];
string[] enemies = ["Ghoul", "Crossbow Skeleton", "Crypt Warden", "Crypt Warden, behind"];

Console.WriteLine($"{shots} shots per cell, error {Option("--error") ?? "1.5"} degrees, seed {seed}: lines without width -> radii of {file}\n");
Console.WriteLine("| Weapon | Enemy | Distance | Aim | Shots that hit | of them critical | Damage per shot |");
Console.WriteLine("|---|---|---|---|---|---|---|");
foreach (var gun in guns)
{
    foreach (var enemy in enemies)
    {
        foreach (var distance in distances)
        {
            foreach (var head in enemy == "Crypt Warden" ? [false] : new[] { false, true })
            {
                var (old, now) = (Measure(before, gun, enemy, distance, head), Measure(after, gun, enemy, distance, head));
                var aim = !head ? "trunk" : enemy.StartsWith("Crypt", StringComparison.Ordinal) ? "wound" : "head";
                Console.WriteLine(
                    $"| {gun} | {enemy} | {distance} m | {aim} | {Percent(old.Hits, shots)} -> {Percent(now.Hits, shots)} "
                    + $"| {Percent(old.Critical, old.Hits)} -> {Percent(now.Critical, now.Hits)} "
                    + $"| {old.Damage / (double)shots:0.0} -> {now.Damage / (double)shots:0.0} |");
            }
        }
    }
}

return;

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

static string Percent(int part, int of) => of == 0 ? "-" : $"{100.0 * part / of:0.0} %";

static Balance Calm(Balance balance) => balance with
{
    Player = balance.Player with { MaxHealth = 1_000_000 },
    Ghoul = balance.Ghoul with { Speed = 0f, MaxHealth = 1_000_000 },
    GhoulLeap = balance.GhoulLeap with { MinDistance = 1000f, MaxDistance = 1000f },
    CrossbowSkeleton = balance.CrossbowSkeleton with { WalkSpeed = 0f, EvadeSpeed = 0f, MaxHealth = 1_000_000 },
    CryptWarden = balance.CryptWarden with { Speed = 0f, MaxHealth = 1_000_000 },
};

(int Hits, int Critical, int Damage) Measure(Balance balance, WeaponKind gun, string enemy, int distance, bool head)
{
    if (enemy.EndsWith("behind", StringComparison.Ordinal))
    {
        balance = balance with { CryptWarden = balance.CryptWarden with { SightRange = 0.01f } };
    }

    // Three cells wide, the player in the middle of its short side; the enemy gets to `distance` by whole cells of 2 m.
    var cells = distance / 2;
    var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, cells + 4).Select(z => z == 0 ? ".P." : "...")));
    (int, int)[] cell = [(1, cells)];
    level = enemy switch
    {
        "Ghoul" => level.WithEnemies(cell, []),
        "Crossbow Skeleton" => level.WithEnemies([], [], skeletonCells: cell),
        _ => level.WithEnemies([], [], wardenCells: cell),
    };

    var random = new Random(seed);
    var (hits, critical, damage) = (0, 0, 0);
    for (var shot = 0; shot < shots; shot++)
    {
        var off = new Vector2(Normal(random), Normal(random)) * error;
        var wait = DrawTicks + random.Next(60);   // not always in the same pose
        var world = new GameWorld(level, seed + shot, balance);
        var player = world.Player;
        world.Give(player, GiveOptions.Find(gun.ToString().ToLowerInvariant()));
        var slot = Enumerable.Range(0, player.RangedSlots.Count).First(index => player.RangedSlots[index]?.Kind == gun);
        for (var tick = 0; tick < wait; tick++)
        {
            world.Tick(PlayerInput.None with { SelectSlot = tick == 0 ? slot : null });
        }

        var target = world.Targets.Single(target => target is not TrainingDummy);
        var body = target.ShotBodies[head && target.ShotBodies.Count > 1 ? 1 : 0];
        var to = (head && target is CryptWarden warden ? warden.WoundMiddle : body.Position + new Vector3(0f, body.Height / 2f, 0f)) - player.EyePosition;
        var yaw = MathF.Atan2(to.X, to.Z) + off.X;
        var pitch = MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length()) + off.Y;
        PhotoStudio.Face(player, player.EyePosition + new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch)));

        var (struck, hard) = (false, false);
        var fired = false;
        for (var tick = 0; tick < FlightTicks; tick++)
        {
            world.Tick(PlayerInput.None with { Shoot = tick == 0 });
            fired |= world.Events.Any(e => e is ShotFired);
            foreach (var (dealt, isCritical) in world.Events.Select(Hit).OfType<(int, bool)>())
            {
                struck = true;
                hard |= isCritical;
                damage += dealt;
            }
        }

        if (!fired)
        {
            throw new InvalidOperationException($"{gun} did not fire - the numbers would mean nothing.");
        }

        hits += struck ? 1 : 0;
        critical += hard ? 1 : 0;
    }

    return (hits, critical, damage);
}

static (int Damage, bool Critical)? Hit(GameEvent e) => e switch
{
    GhoulHit hit => (hit.Damage, hit.Critical),
    CrossbowSkeletonHit hit => (hit.Damage, hit.Critical),
    CryptWardenHit hit => (hit.Damage, hit.Critical),
    _ => null,
};

static float Normal(Random random) =>
    MathF.Sqrt(-2f * MathF.Log(1f - random.NextSingle())) * MathF.Cos(MathF.Tau * random.NextSingle());
