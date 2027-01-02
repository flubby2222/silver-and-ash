// Where the enemies and the loot of the levels stand (issue #1012): how many enemies of each kind, chests and sure keys,
// how far the enemies start from the doors of their room, how many cells of a room are ever used, and how many enemies
// have to move when the grates fall (issue #987). A developer tool, not part of the game: it builds level 0 as the game
// does (LevelZero of SilverAndAsh.Core); nothing is played and no file is changed.
//
//   dotnet run -c Release tools/enemy-places.cs -- [--seeds 1000]
//
// Run it from the repository folder whenever rooms, points or the placement change, before and after: it only uses what
// the game has always offered, so a copy of it also measures an older state. "Moved at the grates" works it out from the
// places alone, for a player one cell behind each door of a room in turn. The time is that of one level on one core after
// a short run-in; compare it only with a run on the same, equally busy computer.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var option = Array.IndexOf(args, "--seeds");
var seeds = option < 0 ? 1000 : int.Parse(args[option + 1], CultureInfo.InvariantCulture);
var balance = BalanceFile.Load(Path.Combine("assets", "balance.json")).Balance;
var levelZero = new LevelZero(RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms")));
for (var seed = 1; seed <= 20; seed++)
{
    levelZero.Build(seed, balance);
}

// As GameWorld.ReachWhileEmerging: two dashes, the rest of the time in the air at top speed.
var player = balance.Player;
var reach = (2f * player.DashDistance) + (player.MaxSpeed * player.AirSpeedMultiplier * (1f + player.PerfectJumpSpeedBonus)
    * (balance.Difficulty.EmergeTime - (2f * player.DashDuration)));
var needed = reach + balance.Difficulty.PlayerDistance;

var times = new List<double>();
var kinds = new SortedDictionary<string, int>(StringComparer.Ordinal);
var perRoom = new List<int>();
var nearestDoor = new List<float>();
var (chests, locked, keys, entries, moved, inZone) = (0, 0, 0, 0, 0, 0);
var used = new SortedDictionary<string, HashSet<(int X, int Z)>>(StringComparer.Ordinal);
var counts = new SortedDictionary<string, List<int>>(StringComparer.Ordinal);
for (var seed = 1; seed <= seeds; seed++)
{
    var clock = Stopwatch.StartNew();
    var built = levelZero.Build(seed, balance);
    times.Add(clock.Elapsed.TotalMilliseconds);

    var level = built.Level;
    var skeletons = levelZero.NewRun(seed, balance).CrossbowSkeletons.Select(skeleton => skeleton.Body.Position).ToList();
    var enemies = new[] { ("ghoul", level.GhoulPositions), ("bat", level.BatPositions), ("skeleton", skeletons), ("warden", level.WardenPositions) }
        .SelectMany(kind => kind.Item2.Select(at => (Kind: kind.Item1, Cell: Level.ToGrid(at.X, at.Z)))).ToList();
    foreach (var kind in enemies.CountBy(enemy => enemy.Kind))
    {
        kinds[kind.Key] = kinds.GetValueOrDefault(kind.Key) + kind.Value;
    }

    var plans = built.Chests ?? [];
    chests += plans.Count;
    locked += plans.Count(chest => chest.IsLocked);
    var giving = LootPlan.ChestsGivingEquipment(seed, plans, built.Rooms, level.BossPositions.Count > 0, balance);
    keys += LootPlan.GuaranteedKeys(seed, plans, built.Rooms, built.Doors, LootPlan.Guarantee(seed, plans, built.Rooms, giving, balance)).Values.Sum();

    foreach (var room in built.Rooms.Where(room => room.Kind == RoomKind.Combat))
    {
        var here = enemies.Where(enemy => room.FloorCells.Contains(enemy.Cell)).Select(enemy => enemy.Cell).ToList();
        perRoom.Add(here.Count);
        counts.TryAdd(room.TemplateName, []);
        counts[room.TemplateName].Add(here.Count);
        used.TryAdd(room.TemplateName, []);

        // Turned rooms count apart: the plain cells of a template are compared only within the same size and place.
        used[room.TemplateName].UnionWith(here.Select(cell => (((cell.X - room.X) * 100) + room.Width, ((cell.Z - room.Z) * 100) + room.Depth)));
        var doors = DoorClearance.OfRoom(room, built.Doors);
        foreach (var cell in here)
        {
            nearestDoor.Add(doors.Min(door => DoorClearance.Metres(cell, door)));
            inZone += doors.Any(door => InZone(cell, door)) ? 1 : 0;
        }

        foreach (var door in doors)
        {
            var at = new Vector2(door.Cell.X, door.Cell.Z) + door.Inward;
            entries += here.Count;
            moved += here.Count(cell => Vector2.Distance(at, new Vector2(cell.X, cell.Z)) * Level.CellSize < needed);
        }
    }
}

nearestDoor.Sort();
times.Sort();
Console.WriteLine($"Level 0 of the seeds 1..{seeds}");
Console.WriteLine();
Console.WriteLine("| | |");
Console.WriteLine("| --- | --- |");
Console.WriteLine($"| enemies, all | {kinds.Values.Sum()} |");
foreach (var (kind, count) in kinds)
{
    Console.WriteLine($"| ... {kind}s | {count} |");
}

Console.WriteLine($"| enemies per combat room, average (least - most) | {perRoom.Average():F2} ({perRoom.Min()} - {perRoom.Max()}) |");
Console.WriteLine($"| chests / locked ones / sure keys | {chests} / {locked} / {keys} |");
Console.WriteLine($"| m from an enemy to the nearest door, average / median / least | {nearestDoor.Average():F2} / {nearestDoor[nearestDoor.Count / 2]:F2} / {nearestDoor[0]:F2} |");
Console.WriteLine($"| enemies in the entrance zone (6 x 4 m) of a door of the room | {inZone} |");
Console.WriteLine($"| enemies nearer than {needed:F1} m to a player behind a door: moved at the grates | {100.0 * moved / entries:F1} % |");
foreach (var (name, cells) in used)
{
    Console.WriteLine($"| {name}: rooms / enemies per room / cells used over all turns | {counts[name].Count} / {counts[name].Average():F2} / {cells.Count} |");
}

Console.WriteLine($"| ms per level, average / median / 99 % / most | {times.Average():F2} / {times[seeds / 2]:F2} / {times[seeds * 99 / 100]:F2} / {times[^1]:F2} |");

// 6 m wide, 4 m deep, straight behind the door.
static bool InZone((int X, int Z) cell, RoomDoor door)
{
    var offset = new Vector2(cell.X - door.Cell.X, cell.Z - door.Cell.Z);
    var deep = Vector2.Dot(offset, door.Inward);
    return deep is > 0.5f and < 2.5f && (offset - (door.Inward * deep)).Length() < 1.5f;
}
