// How often the stronger ghoul really leaps after it has announced a leap (issue #1581), against players who stand, run or change their way.
// A developer tool, not part of the game: it ticks real worlds of SilverAndAsh.Core.
//
//   dotnet run tools/leap-announcements.cs -- [--balance assets/balance.json] [--seeds 40] [--seconds 25] [--chance 1] [--cooldown 1]
//
// Every ghoul is a stronger one (the limit of elites per room is lifted for that, issue #1812) and nobody dies. With --chance and --cooldown they leap more often than in the game, so that there is something
// to count; the values as shipped are "--chance 0.25 --cooldown 8". The hall has no walls nearby and one ghoul, the rooms are the combat rooms of
// assets/rooms with the ghouls they come with; there the player comes in through the doorway and first strays about
// for a second. The player looks at the ghoul that leaps, or else at the nearest one, and
//
//   stands     does nothing
//   aside      runs to one side, every 2.5 s to the other one
//   away       runs backwards
//   towards    runs at the ghoul
//   turning    runs another way every half second
//   anyhow     the same, but stands now and then, jumps and dashes
//
// "leapt" are the take-offs, "hit" the leaps whose claw has hit. What is missing between "announced" and "leapt" broke off before the take-off.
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
var loaded = BalanceFile.Load(Option("--balance") ?? Path.Combine("assets", "balance.json"));
foreach (var warning in loaded.Warnings)
{
    Console.Error.WriteLine(warning);
}

var seeds = (int)Number("--seeds", 40);
var seconds = (int)Number("--seconds", 25);
var (chance, cooldown) = (Number("--chance", 1), Number("--cooldown", 1));
const int Immortal = 100_000_000;
const int Straying = SimulationClock.TicksPerSecond;
var shipped = loaded.Balance;
var balance = shipped with
{
    Player = shipped.Player with { MaxHealth = Immortal },
    Ghoul = shipped.Ghoul with { MaxHealth = Immortal / 100 },
    Bat = shipped.Bat with { MaxHealth = Immortal / 100 },
    Variants = shipped.Variants with { Ghoul = shipped.Variants.Ghoul with { MinDistance = 0, Chance = 1f, MaxChance = 1f } },
    GhoulLeap = shipped.GhoulLeap with { Chance = chance, Cooldown = cooldown },
    // The rooms come with a plan, so the limit of elites per room would make most of their ghouls ordinary ones.
    Difficulty = shipped.Difficulty with { MaxElitesPerRoom = 1000 },
};
var rooms = RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms")).Where(room => room.Kind == RoomKind.Combat).ToList();

Console.WriteLine($"chance {chance}, cooldown {cooldown} s, {seeds} seeds of {seconds} s each, {rooms.Count} rooms");
Console.WriteLine();
Console.WriteLine("| place | player | announced | leapt | share | hit |");
Console.WriteLine("|---|---|---|---|---|---|");
foreach (var (place, worlds) in new (string, Func<IEnumerable<(GameWorld, Random)>>)[] { ("hall", Halls), ("rooms", Rooms) })
{
    foreach (var how in new[] { "stands", "aside", "away", "towards", "turning", "anyhow" })
    {
        var (announced, leapt, hit) = (0, 0, 0);
        foreach (var (world, random) in worlds())
        {
            var move = new Vector2(1f, 0f);
            var counted = new HashSet<int>();   // whose leap was announced after the straying about
            for (var tick = place == "rooms" ? -Straying : 0; tick < seconds * SimulationClock.TicksPerSecond; tick++)
            {
                world.Tick(Play(tick < 0 ? "turning" : how, world, random, tick, ref move));
                foreach (var each in world.Events)
                {
                    announced += tick >= 0 && each is GhoulLeapAnnounced begun && counted.Add(begun.GhoulId) ? 1 : 0;
                    leapt += each is GhoulLeapt off && counted.Contains(off.GhoulId) ? 1 : 0;
                    hit += each is GhoulStruck { InLeap: true, Hit: true } struck && counted.Contains(struck.GhoulId) ? 1 : 0;
                    if (each is GhoulLeapLanded landed)
                    {
                        counted.Remove(landed.GhoulId);
                    }
                    else if (each is GhoulLeapBrokenOff broken)
                    {
                        counted.Remove(broken.GhoulId);
                    }
                }
            }
        }

        Console.WriteLine($"| {place} | {how} | {announced} | {leapt} | {(announced == 0 ? "-" : $"{100f * leapt / announced:0} %")} | {hit} |");
    }
}

IEnumerable<(GameWorld World, Random Random)> Halls()
{
    var map = string.Join('\n', Enumerable.Range(0, 25).Select(z => new string('.', 12) + (z == 12 ? 'P' : '.') + new string('.', 12)));
    for (var seed = 1; seed <= seeds; seed++)
    {
        var random = new Random(seed * 1000);
        yield return (new GameWorld(LevelParser.Parse(map).WithEnemies([(random.Next(4, 20), random.Next(15, 20))], [], null, []), seed, balance), random);
    }
}

IEnumerable<(GameWorld World, Random Random)> Rooms()
{
    for (var seed = 1; seed <= seeds; seed++)
    {
        for (var i = 0; i < rooms.Count; i++)
        {
            var random = new Random((seed * 1000) + i);
            var world = new RoomPreview(rooms[i]).NewWorld(seed, balance);
            yield return (world, random);
        }
    }
}

static PlayerInput Play(string how, GameWorld world, Random random, int tick, ref Vector2 move)
{
    var ghoul = world.Ghouls.Where(each => each.IsHittable).OrderBy(each => each.State == GhoulState.Leaping ? 0 : 1)
        .ThenBy(each => Vector3.Distance(each.Position, world.Player.Position)).FirstOrDefault();
    if (ghoul is null)
    {
        return PlayerInput.None with { Move = Vector2.UnitY, PlainPace = true };   // through the doorway: they come only then
    }

    PhotoStudio.Face(world.Player, ghoul.Body.Position + new Vector3(0f, ghoul.Body.Height / 2f, 0f));
    if (tick % 30 == 0)
    {
        move = how switch
        {
            "stands" => Vector2.Zero,
            "aside" => tick % 150 == 0 ? new Vector2((random.Next(2) * 2) - 1, 0f) : move,
            "away" => new Vector2(0f, -1f),
            "towards" => new Vector2(0f, 1f),
            "anyhow" when random.Next(4) == 0 => Vector2.Zero,
            _ => new Vector2(random.Next(-1, 2), random.Next(-1, 2)),
        };
    }

    var wild = how == "anyhow";
    return PlayerInput.None with { Move = move, PlainPace = true, Jump = wild && random.Next(120) == 0, Dash = wild && random.Next(150) == 0 };
}

float Number(string name, float otherwise) => Option(name) is { } text ? float.Parse(text, CultureInfo.InvariantCulture) : otherwise;

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}
