// What the levels of a seed offer for a playtest: how early the things on the playtest list can be reached. A developer
// tool, not part of the game: it builds the levels as the game does (LevelZero of SilverAndAsh.Core) and counts;
// nothing is played and no file is changed.
//
//   dotnet run tools/seed-survey.cs -- --seed 850                 -> the seed's first two levels, in detail
//   dotnet run tools/seed-survey.cs -- --search 3000 [--top 10]   -> the best seeds of 1..3000 by the same figures
//
// Run it from the repository folder. "rooms" is the distance from the start room; "m" is the walk over the floor cells
// of rooms and doors (locked doors counted as open).
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var balance = BalanceFile.Load(Path.Combine("assets", "balance.json")).Balance;
var levelZero = new LevelZero(RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms")));
string[] early = ["barrel", "large crate", "table", "chair"];

if (Option("--search") is { } count)
{
    var found = new List<(int Score, int Seed, string Line)>();
    for (var seed = 1; seed <= int.Parse(count, CultureInfo.InvariantCulture); seed++)
    {
        var first = Look(seed);
        var second = Look(SeedStreams.Next(seed));
        // Everything the list needs in the first level; then: short ways count.
        var missing = first.Missing.Count;
        var score = (missing * 1000) + (first.BossRooms * 20) + (first.NearestWarden * 5) + (first.PropRooms * 10)
            + (first.WardenOnWay ? 0 : 100) + (second.Missing.Count * 30) + first.Metres / 10;
        found.Add((score, seed, $"seed {seed}: {first.Short} | level 2: {second.Short}"));
    }

    foreach (var entry in found.OrderBy(entry => entry.Score).ThenBy(entry => entry.Seed).Take(int.Parse(Option("--top") ?? "10", CultureInfo.InvariantCulture)))
    {
        Console.WriteLine($"{entry.Score,5}  {entry.Line}");
    }
}
else
{
    var seed = int.Parse(Option("--seed") ?? "1", CultureInfo.InvariantCulture);
    foreach (var (name, levelSeed) in new[] { ("level 1", seed), ("level 2", SeedStreams.Next(seed)) })
    {
        var look = Look(levelSeed);
        Console.WriteLine($"{name} (seed {levelSeed}): {look.Short}");
        Console.WriteLine($"  props, nearest room of each kind: {string.Join(", ", look.PropKinds.OrderBy(kind => kind.Value).Select(kind => $"{kind.Key} {kind.Value}"))}");
        Console.WriteLine($"  missing: {(look.Missing.Count == 0 ? "nothing" : string.Join(", ", look.Missing))}");
    }
}

return 0;

Seen Look(int seed)
{
    var built = levelZero.Build(seed, balance);
    var rooms = built.Rooms;
    var boss = rooms.Single(room => room.Kind == RoomKind.Boss);
    var start = rooms.Single(room => room.Kind == RoomKind.Start);
    PlacedRoom RoomAt((int X, int Z) cell) => rooms.First(room => room.FloorCells.Contains(cell));

    var links = rooms.ToDictionary(room => room.Index, _ => new List<int>());
    foreach (var door in built.Doors)
    {
        links[door.RoomA].Add(door.RoomB);
        links[door.RoomB].Add(door.RoomA);
    }

    // Rooms on a shortest way from the start to the boss room.
    var fromBoss = new Dictionary<int, int> { [boss.Index] = 0 };
    var queue = new Queue<int>([boss.Index]);
    while (queue.Count > 0)
    {
        var at = queue.Dequeue();
        foreach (var next in links[at].Where(next => !fromBoss.ContainsKey(next)))
        {
            fromBoss[next] = fromBoss[at] + 1;
            queue.Enqueue(next);
        }
    }

    var onWay = rooms.Where(room => room.DistanceFromStart + fromBoss[room.Index] == boss.DistanceFromStart).Select(room => room.Index).ToHashSet();

    var walkable = rooms.SelectMany(room => room.FloorCells).Concat(built.Doors.SelectMany(door => door.MoreCells.Append((door.X, door.Z)))).ToHashSet();
    var steps = new Dictionary<(int X, int Z), int>();
    var startCell = (built.Level.PlayerStartX, built.Level.PlayerStartZ);
    steps[startCell] = 0;
    var cells = new Queue<(int X, int Z)>([startCell]);
    while (cells.Count > 0)
    {
        var (x, z) = cells.Dequeue();
        foreach (var next in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) })
        {
            if (walkable.Contains(next) && !steps.ContainsKey(next))
            {
                steps[next] = steps[(x, z)] + 1;
                cells.Enqueue(next);
            }
        }
    }

    var metres = (int)(boss.FloorCells.Where(steps.ContainsKey).Select(cell => steps[cell]).DefaultIfEmpty(0).Min() * Level.CellSize);
    var wardens = built.Level.WardenPositions.Select(position => RoomAt(Level.ToGrid(position.X, position.Z))).ToList();
    var chests = built.Chests ?? [];
    var lockedDoors = built.Doors.Where(door => door.Kind == DoorKind.Locked).ToList();
    var teleporters = built.Teleporters?.Count ?? 0;
    var secrets = rooms.Where(room => room.Kind == RoomKind.Secret).ToList();
    var propKinds = built.Level.Props
        .GroupBy(prop => prop.Kind.Name)
        .ToDictionary(group => group.Key, group => group.Min(prop =>
        {
            var cell = Level.ToGrid(prop.Centre.X, prop.Centre.Y);
            return rooms.Where(room => room.FloorCells.Contains(cell)).Select(room => room.DistanceFromStart).DefaultIfEmpty(99).Min();
        }));
    var propRooms = early.Max(kind => propKinds.GetValueOrDefault(kind, 99));

    var missing = new List<string>();
    if (chests.Count(chest => chest.IsLocked) == 0) { missing.Add("locked chest"); }
    if (lockedDoors.Count == 0) { missing.Add("locked door"); }
    if (teleporters < 3) { missing.Add("third teleporter"); }
    if (built.Well is null) { missing.Add("well"); }
    if (secrets.Count == 0) { missing.Add("secret room"); }
    missing.AddRange(early.Where(kind => !propKinds.ContainsKey(kind)));

    var warden = wardens.OrderBy(room => room.DistanceFromStart).FirstOrDefault();
    var wardenOnWay = wardens.Any(room => onWay.Contains(room.Index));
    int Nearest(IEnumerable<int> distances) => distances.DefaultIfEmpty(-1).Min();
    var line = $"wardens {wardens.Count} (nearest {warden?.DistanceFromStart ?? -1} rooms, {(wardenOnWay ? "one on the way" : "none on the way")}), "
        + $"Gorm {boss.DistanceFromStart} rooms / {metres} m, chests {chests.Count} (nearest any {Nearest(chests.Select(chest => rooms[chest.Room].DistanceFromStart))} rooms), locked chests {chests.Count(chest => chest.IsLocked)} (nearest locked {Nearest(chests.Where(chest => chest.IsLocked).Select(chest => rooms[chest.Room].DistanceFromStart))} rooms), "
        + $"locked doors {lockedDoors.Count} (nearest {Nearest(lockedDoors.Select(door => Math.Min(rooms[door.RoomA].DistanceFromStart, rooms[door.RoomB].DistanceFromStart)))} rooms), "
        + $"teleporters {teleporters}, well {(built.Well is null ? "none" : $"{rooms[built.Well.Room].DistanceFromStart} rooms")}, "
        + $"secret {Nearest(secrets.Select(room => room.DistanceFromStart))}, barrel/crate/table/chair by room {propRooms}";
    return new Seen(line, missing, boss.DistanceFromStart, warden?.DistanceFromStart ?? 99, wardenOnWay, propRooms, metres, propKinds);
}

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

sealed record Seen(string Short, List<string> Missing, int BossRooms, int NearestWarden, bool WardenOnWay, int PropRooms, int Metres, Dictionary<string, int> PropKinds);
