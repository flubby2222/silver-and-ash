// From how many sides a group of ghouls stands round a player (issue #1816), with and without the rule that spreads them.
// A developer tool, not part of the game: it ticks real worlds of SilverAndAsh.Core.
//
//   dotnet run -c Release tools/ghoul-sides.cs -- [--balance assets/balance.json] [--seeds 10] [--seconds 15] [--ghouls 3,4,5]
//                                                 [--from 2] [--near 8] [--budget 10] [--places hall,rooms,furnished] [--rule off,on]
//                                                 [--only "niches stands"] [--each]
//
// --only counts only the rows whose place and player contain that text, --each writes a row for every seed.
//
// "off" sets surround.angle and attackTurns.waitSlack to 0, "on" takes it from the file. In the hall, without walls nearby, the ghouls come as a
// bunch from one side, 8 to 10 m away; the rooms are the combat rooms of assets/rooms with ghouls only, as many as --budget
// buys, where the player comes in through the doorway, walks on for a second and a half and then
//
//   stands     does nothing
//   strafes    runs to one side and back, 0.75 s each
//   kites      runs away from the nearest ghoul for 1.5 s, then stands for a second, as somebody who strikes in between
//   circles    runs along a circle 6 m wide (in the hall only)
//   turning    runs another way every half second
//
// "furnished" (only if --places names it) is another small hall with props at random for every seed and five ghouls far from the
// player, who strafes, kites or turns: there the ways are narrow.
//
// In a room nobody backs into the doorway again: in the game it is shut during a fight, here it is an open niche, and whoever
// stands in it has everybody in a row before them whatever the ghouls do.
//
// Nobody dies, and the player looks at the nearest ghoul. Counted four times a second, from --from seconds after the first one
// noticed the player on, if at least three are within --near metres:
//
//   sides      groups of ghouls with at least 45 degrees between them, seen from the player: in a row that is 1
//   empty      the widest angle round the player without any ghoul: about 350 in a row, 360/n if they stand all round
//   in a row   the share of ghouls with another one right in front of them on their line to the player
//   blow       seconds until the first one draws back
//   hits/s     hits the player takes in a second
//   turns      how often one that walks turns by more than 120 degrees from one tick to the next, for each ghoul and minute
//   way        degrees its way bends in a second while it walks: a tremble shows here
//   trembles   how often one with nobody within 1.6 m turns like that three times or more within a second, in all runs together
//   stuck      ghouls that have not drawn back once in the last 6 s of the run although the player stands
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

const int Second = SimulationClock.TicksPerSecond;
const int Immortal = 100_000_000;
var seeds = int.Parse(Option("--seeds") ?? "10");
var seconds = int.Parse(Option("--seconds") ?? "15");
var from = float.Parse(Option("--from") ?? "2");
var near = float.Parse(Option("--near") ?? "8");
var budget = int.Parse(Option("--budget") ?? "10");
var shipped = loaded.Balance;
var on = shipped with
{
    Player = shipped.Player with { MaxHealth = Immortal },
    Ghoul = shipped.Ghoul with { MaxHealth = Immortal / 100 },
    Variants = shipped.Variants with { Ghoul = shipped.Variants.Ghoul with { Chance = 0f, ChancePerStep = 0f, MaxChance = 0f } },
    Difficulty = shipped.Difficulty with { BudgetNear = budget, GhoulWeightNear = 1f, BatWeightNear = 0f, CrossbowSkeletonFromShare = 1f },
};
var rules = new List<(string Name, Balance Balance)>();
foreach (var rule in (Option("--rule") ?? "off,on").Split(','))
{
    rules.Add((rule, rule == "off" ? on with { Surround = on.Surround with { Angle = 0f }, AttackTurns = on.AttackTurns with { WaitSlack = 0f } } : on));
}

var rooms = RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms")).Where(room => room.Kind == RoomKind.Combat).ToList();
var places = (Option("--places") ?? "hall,rooms").Split(',');

Console.WriteLine($"{seeds} seeds of {seconds} s each, counted from {from} s on within {near} m");
Console.WriteLine();
Console.WriteLine("| place | player | rule | ghouls | sides | empty | in a row | blow | hits/s | turns | way | trembles | stuck |");
Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
if (places.Contains("hall"))
{
    foreach (var count in (Option("--ghouls") ?? "3,4,5").Split(',').Select(int.Parse))
    {
        foreach (var how in new[] { "stands", "strafes", "kites", "circles", "turning" })
        {
            foreach (var (rule, balance) in rules)
            {
                Row($"hall {count}", how, rule, Enumerable.Range(1, seeds).Select(seed => (Hall(count, seed, balance), new Random(seed))));
            }
        }
    }
}

if (places.Contains("rooms"))
{
    foreach (var room in rooms)
    {
        foreach (var how in new[] { "stands", "kites", "turning" })
        {
            foreach (var (rule, balance) in rules)
            {
                Row(Path.ChangeExtension(room.Name, null)!, how, rule, Enumerable.Range(1, seeds).Select(seed => (new RoomPreview(room).NewWorld(seed, balance), new Random(seed))));
            }
        }
    }
}

if (places.Contains("furnished"))
{
    foreach (var how in new[] { "strafes", "kites", "turning" })
    {
        foreach (var (rule, balance) in rules)
        {
            Row("furnished", how, rule, Enumerable.Range(1, seeds).Select(seed => (Furnished(seed, balance), new Random(seed))));
        }
    }
}

void Row(string place, string how, string rule, IEnumerable<(GameWorld, Random)> worlds)
{
    if (!$"{place} {how}".Contains(Option("--only") ?? ""))
    {
        return;
    }

    var all = new Sides();
    var seed = 0;
    foreach (var (world, random) in worlds)
    {
        Watch(world, random, place, how, place.StartsWith("hall") || place == "furnished" ? 0 : 3 * Second / 2, all);
        seed++;
        if (args.Contains("--each"))
        {
            Console.WriteLine($"| {place} seed {seed} | {how} | {rule} | {all.Text()} |");
            all = new Sides();
        }
    }

    if (args.Contains("--each"))
    {
        return;
    }

    Console.WriteLine($"| {place} | {how} | {rule} | {all.Text()} |");
}

// A bunch in front of the player, 8 to 10 m away and a little different with every seed.
static GameWorld Hall(int count, int seed, Balance balance)
{
    const int Middle = 15;
    (int, int)[] bunch = [(0, 4), (1, 4), (-1, 4), (0, 5), (1, 5), (-1, 5), (2, 4), (-2, 4)];
    var map = string.Join('\n', Enumerable.Range(0, 31).Select(z => new string('.', Middle) + (z == Middle ? 'P' : '.') + new string('.', Middle)));
    var shift = new Random(seed).Next(-2, 3);
    return new GameWorld(
        LevelParser.Parse(map).WithEnemies([.. bunch[..count].Select(each => (Middle + each.Item1 + shift, Middle + each.Item2))], []), seed, balance);
}

// Six to twelve cells wide, with a prop on every 8th to 33rd cell; the ghouls come from the free cells farthest from the player.
static GameWorld Furnished(int seed, Balance balance)
{
    const string Props = "bpctseuk";
    var random = new Random(seed);
    var size = 6 + random.Next(7);
    var share = 0.03 + (random.NextDouble() * 0.09);
    var rows = Enumerable.Range(0, size + 2)
        .Select(z => Enumerable.Range(0, size + 2)
            .Select(x => x == 0 || z == 0 || x > size || z > size ? '#' : random.NextDouble() < share ? Props[random.Next(Props.Length)] : '.').ToArray())
        .ToArray();
    var (playerX, playerZ) = (1 + random.Next(size), 1 + random.Next(size));
    rows[playerZ][playerX] = 'P';
    var far = Enumerable.Range(0, (size + 2) * (size + 2)).Select(i => (X: i % (size + 2), Z: i / (size + 2)))
        .Where(cell => rows[cell.Z][cell.X] == '.')
        .OrderByDescending(cell => Math.Abs(cell.X - playerX) + Math.Abs(cell.Z - playerZ)).Take(5).ToList();
    var world = new GameWorld(LevelParser.Parse(string.Join('\n', rows.Select(row => new string(row)))).WithEnemies(far, []), seed, balance);
    foreach (var ghoul in world.Ghouls)
    {
        ghoul.TakeDamage(1, []);   // awake, also those who do not see the player yet
    }

    return world;
}

void Watch(GameWorld world, Random random, string place, string how, int walksIn, Sides all)
{
    var (noticed, first) = (-1, -1);
    var middle = world.Player.Position;   // in a room the doorway
    var way = Vector3.UnitX;
    var (before, headings, drewBack) = (new Dictionary<int, Vector3>(), new Dictionary<int, Vector3>(), new Dictionary<int, int>());
    var turnedAt = new Dictionary<int, List<int>>();
    noticed = place == "furnished" ? 0 : noticed;
    for (var tick = 0; noticed < 0 ? tick < 20 * Second : tick < noticed + (seconds * Second); tick++)
    {
        var ghouls = world.Ghouls.Where(each => each.IsHittable).ToList();
        foreach (var ghoul in ghouls)
        {
            before[ghoul.Id] = ghoul.Position;
        }

        world.Tick(Play(world, ghouls, random, noticed < 0 ? -1 : tick - noticed - walksIn, how, middle, walksIn > 0, ref way));
        noticed = noticed < 0 && world.Events.Any(each => each is GhoulNoticed) ? tick : noticed;
        if (noticed < 0)
        {
            continue;
        }

        all.Ticks++;
        all.Hits += world.Events.Count(each => each is PlayerHit);
        foreach (var windUp in world.Events.OfType<GhoulWindUp>())
        {
            first = first < 0 ? tick : first;
            drewBack[windUp.GhoulId] = tick;
        }

        foreach (var ghoul in ghouls.Where(each => each.State == GhoulState.Chasing))
        {
            var step = (ghoul.Position - before[ghoul.Id]) with { Y = 0f };
            if (step.Length() * Second < 0.3f)
            {
                continue;
            }

            var heading = Vector3.Normalize(step);
            if (headings.TryGetValue(ghoul.Id, out var last))
            {
                var bend = MathF.Acos(Math.Clamp(Vector3.Dot(last, heading), -1f, 1f)) * 180f / MathF.PI;
                all.Walked++;
                all.Bent += bend;
                all.Turned += bend > 120f ? 1 : 0;
                if (bend > 120f && world.Ghouls.All(each => each == ghoul || Vector3.Distance(each.Position, ghoul.Position) > 1.6f))
                {
                    turnedAt.TryAdd(ghoul.Id, []);
                    turnedAt[ghoul.Id].Add(tick);
                }
            }

            headings[ghoul.Id] = heading;
        }

        if (tick - noticed >= from * Second && tick % (Second / 4) == 0)
        {
            all.Count(ghouls.Select(each => (each.Position - world.Player.Position) with { Y = 0f }).Where(each => each.Length() <= near).ToList());
        }
    }

    foreach (var ticks in turnedAt.Values)
    {
        for (var i = 0; i < ticks.Count;)
        {
            var together = ticks.Skip(i).TakeWhile(each => each < ticks[i] + Second).Count();
            all.Trembles += together >= 3 ? 1 : 0;
            i += together;
        }
    }

    if (noticed >= 0)
    {
        all.FirstBlows.Add(first < 0 ? seconds : (first - noticed) / (float)Second);
        all.Stuck += how == "stands" ? world.Ghouls.Count(each => noticed + ((seconds - 6) * Second) > drewBack.GetValueOrDefault(each.Id, -1)) : 0;
    }
}

static PlayerInput Play(GameWorld world, List<Ghoul> ghouls, Random random, int tick, string how, Vector3 middle, bool inRoom, ref Vector3 way)
{
    if (tick < 0 || ghouls.Count == 0)
    {
        // Through the doorway: they come out only then. In the hall they have noticed the player in the first tick. Where nobody
        // sees the player from there, they go and look for the nearest one.
        if (world.Ticks > 2 * Second && world.Ghouls.MinBy(each => Vector3.Distance(each.Position, world.Player.Position)) is { } hidden
            && Pathfinder.FindPath(world.Level, Level.ToGrid(world.Player.Position.X, world.Player.Position.Z), Level.ToGrid(hidden.Position.X, hidden.Position.Z)) is { Count: > 1 } path)
        {
            PhotoStudio.Face(world.Player, world.Level.CellCenter(path[1].X, path[1].Z) + new Vector3(0f, 1f, 0f));
        }

        return PlayerInput.None with { Move = Vector2.UnitY, PlainPace = true };
    }

    var player = world.Player.Position;
    var nearest = ghouls.MinBy(each => Vector3.Distance(each.Position, player))!;
    PhotoStudio.Face(world.Player, nearest.Position + new Vector3(0f, 0.5f, 0f));
    switch (how)
    {
        case "strafes":
            return PlayerInput.None with { Move = new Vector2(tick / 45 % 2 == 0 ? 1f : -1f, 0f), PlainPace = true };
        case "kites":
            if (tick % 150 >= 90)
            {
                return PlayerInput.None;
            }

            way = -world.Player.View.FlatForward;
            break;
        case "circles":
            // Along the circle, and back to it if it has left it. Its way in the world is turned into the view.
            var centre = middle + new Vector3(6f, 0f, 0f);
            var outward = Vector3.Normalize((player - centre) with { Y = 0f });
            var off = Vector3.Distance(player, centre) - 6f;
            way = Vector3.Normalize(new Vector3(-outward.Z, 0f, outward.X) - (outward * Math.Clamp(off, -1f, 1f)));
            break;
        case "turning":
            if (tick % 30 == 0)
            {
                var (sin, cos) = MathF.SinCos(random.NextSingle() * MathF.Tau);
                way = new Vector3(sin, 0f, cos);
            }

            break;
        default:
            return PlayerInput.None;
    }

    var door = (middle - player) with { Y = 0f };
    if (inRoom && door.Length() < 3.5f && Vector3.Dot(way, door) > 0f)
    {
        var beside = Vector3.Normalize(new Vector3(-door.Z, 0f, door.X));
        way = Vector3.Dot(way, beside) >= 0f ? beside : -beside;
    }

    var ahead = world.Player.View.FlatForward;
    return PlayerInput.None with { Move = new Vector2(Vector3.Dot(way, new Vector3(-ahead.Z, 0f, ahead.X)), Vector3.Dot(way, ahead)), PlainPace = true };
}

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

internal sealed class Sides
{
    private const float Apart = 45f;
    private const float BodyWidth = 0.6f;   // metres to the side: closer to the line of another than that it is behind it

    private int _samples;
    private double _ghouls;
    private double _groups;
    private double _empty;
    private double _behind;

    public long Ticks { get; set; }

    public int Hits { get; set; }

    public long Walked { get; set; }

    public double Bent { get; set; }

    public int Turned { get; set; }

    public int Trembles { get; set; }

    public int Stuck { get; set; }

    public List<float> FirstBlows { get; } = [];

    public void Count(List<Vector3> offsets)
    {
        if (offsets.Count < 3)
        {
            return;
        }

        var angles = offsets.Select(each => MathF.Atan2(each.Z, each.X) * 180f / MathF.PI).Order().ToList();
        var gaps = angles.Zip(angles.Skip(1).Append(angles[0] + 360f), (one, next) => next - one).ToList();
        _samples++;
        _ghouls += offsets.Count;
        _groups += Math.Max(1, gaps.Count(gap => gap >= Apart));
        _empty += gaps.Max();
        _behind += offsets.Count(each => offsets.Any(other => IsBehind(each, other))) / (double)offsets.Count;
    }

    public string Text() => _samples == 0
        ? "- | - | - | - | - | - | - | - | - | -"
        : $"{_ghouls / _samples:0.0} | {_groups / _samples:0.00} | {_empty / _samples:0} | {100 * _behind / _samples:0} % | {FirstBlows.Average():0.0} | {Hits * 60.0 / Ticks:0.00} | {Turned * 3600.0 / Math.Max(1, Walked):0.0} | {Bent * 60 / Math.Max(1, Walked):0} | {Trembles} | {Stuck}";

    private static bool IsBehind(Vector3 one, Vector3 other)
    {
        var distance = one.Length();
        var along = Vector3.Dot(other, one) / distance;
        return other != one && along > 0f && along < distance && (other - (one * (along / distance))).Length() < BodyWidth;
    }
}
