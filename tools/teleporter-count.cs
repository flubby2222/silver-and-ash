// Where the midway teleporter stands (issue #1809): on the way from the start to the boss gate or beside it, in a dead
// end, how far along the way - and whether it keeps doors, chests and the well free. Also, for all three teleporters,
// whether a prop or a fixed body of a room stands in their cell or in front of them (issue #1815). And how often a level
// gets the far teleporter (issue #1825) and how far the combat rooms are from the nearest teleporter without and with it.
// A developer tool, not
// part of the game: it builds level 0 as the game does (LevelZero of SilverAndAsh.Core) and counts; nothing is played and no file is
// changed.
//
//   dotnet run tools/teleporter-count.cs -- [--balance assets/balance.json] [--seeds 1000] [--from 1] [--list 10]
//
// Run it from the repository folder. Levels are those of the seeds --from on. A "way" is a shortest one from the start
// teleporter to the one at the boss gate: counted in rooms through every door, and counted in cells walked with locked
// doors and cracked walls shut. A "dead end" is a room with only one neighbour. --list prints up to so many seeds whose
// midway teleporter is in a dead end or more than one room away from the way, and as many with a far teleporter. The
// distances of issue #1825 are counted in rooms through every door but locked ones and cracked walls.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var file = Option("--balance") ?? Path.Combine("assets", "balance.json");
var seeds = int.Parse(Option("--seeds") ?? "1000", CultureInfo.InvariantCulture);
var from = int.Parse(Option("--from") ?? "1", CultureInfo.InvariantCulture);
var list = int.Parse(Option("--list") ?? "0", CultureInfo.InvariantCulture);

var loaded = BalanceFile.Load(file);
foreach (var warning in loaded.Warnings)
{
    Console.Error.WriteLine(warning);
}

var levelZero = new LevelZero(RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms")));

int levels = 0, missing = 0, deadEnd = 0, roomsOn = 0, roomsBeside = 0, roomsFar = 0, walkOn = 0, walkBeside = 0;
int atDoor = 0, atChest = 0, atWell = 0, cutOff = 0, teleporters = 0, onPlate = 0, inFront = 0, around = 0;
double detourRooms = 0, detourCells = 0;
var along = new List<double>();
var odd = new List<string>();
var fars = new List<string>();
var farKinds = new SortedDictionary<RoomKind, int>();
var farthestBefore = new SortedDictionary<int, int>();
var farthestAfter = new SortedDictionary<int, int>();
var farthestBeforeWith = new SortedDictionary<int, int>();
var farthestAfterWith = new SortedDictionary<int, int>();
var outBefore = new SortedDictionary<int, int>();
int far = 0, farDeadEnd = 0, farNone = 0, farBesideProp = 0, farBad = 0, farCutOff = 0;
double outBeforeSum = 0, outAfterSum = 0;
var kinds = new SortedDictionary<RoomKind, int>();
for (var seed = from; seed < from + seeds; seed++)
{
    var built = levelZero.Build(seed, loaded.Balance);
    var plans = built.Teleporters ?? [];

    // What stands about each teleporter there is: props and the solid fittings of the rooms (issue #1815).
    var standing = built.Level.Props.Select(prop => prop.Ground)
        .Concat(built.Fittings.Models.Select(FittingSolid.Of).OfType<FittingSolid>().Where(solid => solid.Shape.Foot < 1f).Select(solid => solid.Shape.Ground))
        .ToList();
    bool Taken((int X, int Z) cell) => standing.Any(ground =>
        ground.Max.X > (cell.X * Level.CellSize) + 0.001f && ground.Min.X < ((cell.X + 1) * Level.CellSize) - 0.001f
        && ground.Max.Y > (cell.Z * Level.CellSize) + 0.001f && ground.Min.Y < ((cell.Z + 1) * Level.CellSize) - 0.001f);
    foreach (var plan in plans)
    {
        teleporters++;
        onPlate += Taken((plan.X, plan.Z)) ? 1 : 0;
        inFront += FrontOf(plan).Any(Taken) ? 1 : 0;
        around += Around(plan).Any(Taken) ? 1 : 0;
    }

    CountFar(seed, built);
    var midway = plans.FirstOrDefault(plan => plan.Site == TeleporterSite.Midway);
    var start = plans.FirstOrDefault(plan => plan.Site == TeleporterSite.Start);
    var gate = plans.FirstOrDefault(plan => plan.Site == TeleporterSite.BossGate);
    if (midway is null || start is null || gate is null)
    {
        missing++;
        continue;
    }

    levels++;
    var room = midway.Room;
    kinds[built.Rooms[room].Kind] = kinds.GetValueOrDefault(built.Rooms[room].Kind) + 1;
    List<int> Neighbours(int of) => built.Doors.Where(door => door.Joins(of)).Select(door => door.Beyond(of)).Distinct().ToList();

    // In rooms, through every door.
    var startRooms = Hops([start.Room], Neighbours);
    var gateRooms = Hops([gate.Room], Neighbours);
    var shortest = startRooms[gate.Room];
    var onWay = built.Rooms.Select(each => each.Index).Where(each => startRooms[each] + gateRooms[each] == shortest).ToList();
    var aside = Hops(onWay, Neighbours)[room];
    var isDeadEnd = Neighbours(room).Count <= 1;
    deadEnd += isDeadEnd ? 1 : 0;
    roomsOn += aside == 0 ? 1 : 0;
    roomsBeside += aside == 1 ? 1 : 0;
    roomsFar += aside > 1 ? 1 : 0;
    detourRooms += startRooms[room] + gateRooms[room] - shortest;

    // In cells walked: locked doors and cracked walls are shut.
    var shut = built.Doors.Where(door => door.Kind is DoorKind.Locked or DoorKind.Cracked).SelectMany(door => door.Cells).ToHashSet();
    var fromStart = Walk(built.Level, (start.X, start.Z), shut);
    var fromGate = Walk(built.Level, (gate.X, gate.Z), shut);
    var total = fromStart[(gate.X, gate.Z)];
    var walkWay = built.Rooms
        .Where(each => each.FloorCells.Any(cell => fromStart.ContainsKey(cell) && fromStart[cell] + fromGate[cell] == total))
        .Select(each => each.Index)
        .ToList();
    var walkAside = Hops(walkWay, Neighbours)[room];
    walkOn += walkAside == 0 ? 1 : 0;
    walkBeside += walkAside == 1 ? 1 : 0;
    var at = (midway.X, midway.Z);
    if (fromStart.ContainsKey(at))
    {
        detourCells += fromStart[at] + fromGate[at] - total;
        along.Add((double)fromStart[at] / (fromStart[at] + fromGate[at]));
    }

    // What the teleporter must leave free.
    atDoor += built.Doors.SelectMany(door => door.Cells).Any(cell => Math.Abs(cell.X - at.X) + Math.Abs(cell.Z - at.Z) < 2) ? 1 : 0;
    atChest += (built.Chests ?? []).Any(chest => Math.Abs(chest.X - at.X) + Math.Abs(chest.Z - at.Z) <= 1) ? 1 : 0;
    atWell += built.Well is { } well && Math.Max(Math.Abs(well.X - at.X), Math.Abs(well.Z - at.Z)) <= 1 ? 1 : 0;

    // Even with its whole cell taken, every cell that could be walked to from the start before still can.
    var player = (built.Level.PlayerStartX, built.Level.PlayerStartZ);
    var open = Walk(built.Level, player, []);
    var walled = Walk(built.Level, player, [at]);
    cutOff += open.Keys.Any(cell => cell != at && !walled.ContainsKey(cell)) ? 1 : 0;

    if ((isDeadEnd || aside > 1) && odd.Count < list)
    {
        odd.Add($"seed {seed}: room {room} ({built.Rooms[room].TemplateName}), {aside} rooms from the way{(isDeadEnd ? ", dead end" : "")}");
    }
}

string Share(int count) => $"{count} ({(levels == 0 ? 0 : 100.0 * count / levels):0.0} %)";
along.Sort();
double Quantile(double q) => along.Count == 0 ? double.NaN : along[(int)Math.Round(q * (along.Count - 1))];

Console.WriteLine($"Levels of the seeds {from}..{from + seeds - 1}: {levels} with all three teleporters, {missing} without one");
Console.WriteLine($"| midway teleporter | levels |");
Console.WriteLine("|---|---|");
Console.WriteLine($"| in a dead end (one neighbouring room) | {Share(deadEnd)} |");
Console.WriteLine($"| way in rooms: on it / one room beside / farther | {Share(roomsOn)} / {Share(roomsBeside)} / {Share(roomsFar)} |");
Console.WriteLine($"| way in cells walked: on it / one room beside / farther | {Share(walkOn)} / {Share(walkBeside)} / {Share(levels - walkOn - walkBeside)} |");
Console.WriteLine($"| mean detour | {detourRooms / Math.Max(1, levels):0.0} rooms, {detourCells / Math.Max(1, along.Count):0.0} cells |");
Console.WriteLine($"| share of the walking way behind it (0 = start, 1 = gate): 10 % / 25 % / median / 75 % / 90 % | {Quantile(0.1):0.00} / {Quantile(0.25):0.00} / {Quantile(0.5):0.00} / {Quantile(0.75):0.00} / {Quantile(0.9):0.00} |");
Console.WriteLine($"| kind of its room | {string.Join(", ", kinds.Select(kind => $"{kind.Key} {kind.Value}"))} |");
Console.WriteLine($"| beside or in a door / a chest / the well | {atDoor} / {atChest} / {atWell} |");
Console.WriteLine($"| cuts off a way (its cell taken as a wall) | {cutOff} |");
Console.WriteLine($"| all teleporters: how many / prop or fixed body in its cell / in front of it / in one of the 8 cells around | {teleporters} / {onPlate} / {inFront} / {around} |");
foreach (var line in odd)
{
    Console.WriteLine(line);
}

string Spread(SortedDictionary<int, int> counted) => string.Join(", ", counted.Select(each => $"{each.Key}: {each.Value}"));
string OfAll(int count, int of) => $"{count} ({(of == 0 ? 0 : 100.0 * count / of):0.0} %)";
Console.WriteLine();
Console.WriteLine($"| far teleporter (issue #1825), {seeds} levels | |");
Console.WriteLine("|---|---|");
Console.WriteLine($"| levels with a fourth teleporter | {OfAll(far, seeds)} |");
Console.WriteLine($"| called for (three combat rooms farther than three rooms) but no place | {farNone} |");
Console.WriteLine($"| farthest combat room, all levels, without it (rooms: levels) | {Spread(farthestBefore)} |");
Console.WriteLine($"| farthest combat room, all levels, with it | {Spread(farthestAfter)} |");
Console.WriteLine($"| farthest combat room, only the levels that get it, without it | {Spread(farthestBeforeWith)} |");
Console.WriteLine($"| farthest combat room, only the levels that get it, with it | {Spread(farthestAfterWith)} |");
Console.WriteLine($"| combat rooms farther than three rooms, without the fourth (rooms: levels) | {Spread(outBefore)} |");
Console.WriteLine($"| the same, mean of the levels that get it: without / with | {outBeforeSum / Math.Max(1, far):0.00} / {outAfterSum / Math.Max(1, far):0.00} |");
Console.WriteLine($"| kind of its room | {string.Join(", ", farKinds.Select(kind => $"{kind.Key} {kind.Value}"))} |");
Console.WriteLine($"| in a dead end (one room to walk to) | {OfAll(farDeadEnd, far)} |");
Console.WriteLine($"| beside a prop | {farBesideProp} |");
Console.WriteLine($"| beside or in a door / chest / well, on an enemy's start, on a wall piece's cell, behind a locked door or cracked wall | {farBad} |");
Console.WriteLine($"| cuts off a way (its cell taken as a wall) | {farCutOff} |");
foreach (var line in fars)
{
    Console.WriteLine(line);
}

return 0;

// The far teleporter of a level: how far the combat rooms are without and with it, and what it keeps off.
void CountFar(int seed, GeneratedLevel built)
{
    var plans = built.Teleporters ?? [];
    var plan = plans.FirstOrDefault(each => each.Site == TeleporterSite.Far);
    List<int> Open(int of) => built.Doors
        .Where(door => door.Joins(of) && door.Kind is not (DoorKind.Locked or DoorKind.Cracked))
        .Select(door => door.Beyond(of))
        .Distinct()
        .ToList();
    var without = Hops(plans.Where(each => each.Site != TeleporterSite.Far).Select(each => each.Room).Distinct().ToList(), Open);
    var with = Hops(plans.Select(each => each.Room).Distinct().ToList(), Open);
    var combat = built.Rooms.Where(each => each.Kind == RoomKind.Combat && without.ContainsKey(each.Index)).Select(each => each.Index).ToList();
    var before = combat.Max(each => without[each]);
    var after = combat.Max(each => with[each]);
    var beyond = combat.Count(each => without[each] > TeleporterPlacement.FarRooms);
    farthestBefore[before] = farthestBefore.GetValueOrDefault(before) + 1;
    farthestAfter[after] = farthestAfter.GetValueOrDefault(after) + 1;
    outBefore[beyond] = outBefore.GetValueOrDefault(beyond) + 1;
    if (plan is null)
    {
        farNone += beyond >= TeleporterPlacement.FarCombatRooms ? 1 : 0;
        return;
    }

    far++;
    farthestBeforeWith[before] = farthestBeforeWith.GetValueOrDefault(before) + 1;
    farthestAfterWith[after] = farthestAfterWith.GetValueOrDefault(after) + 1;
    outBeforeSum += beyond;
    var left = combat.Count(each => with[each] > TeleporterPlacement.FarRooms);
    outAfterSum += left;
    var room = built.Rooms[plan.Room];
    farKinds[room.Kind] = farKinds.GetValueOrDefault(room.Kind) + 1;
    farDeadEnd += Open(plan.Room).Count <= 1 ? 1 : 0;
    var at = (plan.X, plan.Z);
    farBesideProp += (room.PropSlots ?? []).Any(slot => Math.Abs(slot.X - plan.X) + Math.Abs(slot.Z - plan.Z) == 1) ? 1 : 0;
    var level = built.Level;
    var world = new GameWorld(level, seed, loaded.Balance, built.Doors, built.Rooms, built.Chests, built.Well);
    var enemies = world.Ghouls.Select(ghoul => ghoul.Body.Position)
        .Concat(world.Bats.Select(bat => bat.Body.Position))
        .Concat(world.CryptWardens.Select(warden => warden.Body.Position))
        .Concat(world.CrossbowSkeletons.Select(skeleton => skeleton.Body.Position))
        .Select(position => Level.ToGrid(position.X, position.Z));
    farBad += built.Doors.SelectMany(door => door.Cells).Any(cell => Math.Max(Math.Abs(cell.X - at.X), Math.Abs(cell.Z - at.Z)) < 2)
        || (built.Chests ?? []).Any(chest => Math.Abs(chest.X - at.X) + Math.Abs(chest.Z - at.Z) <= 1)
        || (built.Well is { } well && Math.Max(Math.Abs(well.X - at.X), Math.Abs(well.Z - at.Z)) <= 1)
        || enemies.Contains(at)
        || WallTilePlacement.Place(built).Any(tile => (tile.X, tile.Z) == at)
        || !without.ContainsKey(plan.Room)
        ? 1 : 0;
    var player = (level.PlayerStartX, level.PlayerStartZ);
    var walled = Walk(level, player, [at]);
    farCutOff += Walk(level, player, []).Keys.Any(cell => cell != at && !walled.ContainsKey(cell)) ? 1 : 0;
    if (fars.Count < list)
    {
        fars.Add($"seed {seed}: far teleporter in room {plan.Room} ({room.TemplateName}); combat rooms farther than three rooms {beyond} -> {left}, farthest {before} -> {after}");
    }
}

// The cells a teleporter looks into: the one it faces, both sides and the corner if it faces across; all four beside it if
// it is not turned.
static IEnumerable<(int X, int Z)> FrontOf(TeleporterPlan plan)
{
    var x = Math.Abs(plan.Facing.X) > 0.38f ? Math.Sign(plan.Facing.X) : 0;
    var z = Math.Abs(plan.Facing.Y) > 0.38f ? Math.Sign(plan.Facing.Y) : 0;
    if (x == 0 && z == 0)
    {
        return [(plan.X + 1, plan.Z), (plan.X - 1, plan.Z), (plan.X, plan.Z + 1), (plan.X, plan.Z - 1)];
    }

    return new[] { (X: plan.X + x, Z: plan.Z), (X: plan.X, Z: plan.Z + z), (X: plan.X + x, Z: plan.Z + z) }
        .Where(cell => cell != (plan.X, plan.Z))
        .Distinct();
}

static IEnumerable<(int X, int Z)> Around(TeleporterPlan plan) =>
    from x in new[] { -1, 0, 1 }
    from z in new[] { -1, 0, 1 }
    where x != 0 || z != 0
    select (plan.X + x, plan.Z + z);

// Steps from any of the rooms in from to every room.
static Dictionary<int, int> Hops(IReadOnlyList<int> from, Func<int, List<int>> neighbours)
{
    var steps = from.ToDictionary(room => room, _ => 0);
    var open = new Queue<int>(from);
    while (open.TryDequeue(out var room))
    {
        foreach (var next in neighbours(room))
        {
            if (steps.TryAdd(next, steps[room] + 1))
            {
                open.Enqueue(next);
            }
        }
    }

    return steps;
}

static Dictionary<(int X, int Z), int> Walk(Level level, (int X, int Z) from, IReadOnlyCollection<(int X, int Z)> shut)
{
    var steps = new Dictionary<(int X, int Z), int> { [from] = 0 };
    var open = new Queue<(int X, int Z)>([from]);
    while (open.TryDequeue(out var cell))
    {
        foreach (var next in new[] { (X: cell.X + 1, cell.Z), (X: cell.X - 1, cell.Z), (cell.X, Z: cell.Z + 1), (cell.X, Z: cell.Z - 1) })
        {
            if (!level[next.Item1, next.Item2].IsSolid && !shut.Contains(next) && steps.TryAdd(next, steps[cell] + 1))
            {
                open.Enqueue(next);
            }
        }
    }

    return steps;
}

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}
