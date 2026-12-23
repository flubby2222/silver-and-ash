#:project ../../../../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false
// Bildprobe Minimap (Issue #992): Kartendaten aus einem echten Seed. Baut dieselbe Welt wie die Foto-Szenen (PhotoStudio),
// setzt den Erkundungsstand (Weg vom Startraum zum Standort, ein paar Abzweige) und schreibt NUR, was das Spiel als bekannt
// fuehrt (entdeckte Raeume, IsKnown-Tueren, offene Kisten nicht, gefundene Teleporter) als JSON.
// Aufruf: dotnet run kartendaten.cs -- <Repo-Wurzel> <Ausgabe.json>
using System.Reflection;
using System.Text.Json;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

var repo = args[0];
var templates = RoomTemplateParser.LoadAll(Path.Combine(repo, "assets", "rooms"));
var studio = new PhotoStudio(templates);
var levelZero = new LevelZero(templates);
var scenes = new Dictionary<string, object>();

// Je Szene: Raumart des Fotos und wie viel vorher erkundet ist (Anzahl Raeume ausser dem Weg).
foreach (var (scene, kind, extra, discoverAll) in new[]
{
    ("room-combat", RoomKind.Combat, 3, false),
    ("room-corridor", RoomKind.Corridor, 6, false),
    ("room-treasure", RoomKind.Treasure, 9, false),
    ("spaet", RoomKind.Antechamber, 0, true),
})
{
    var world = scene == "spaet" ? studio.AtAntechamberEntrance() : studio.InRoom(kind);
    var seed = world.Seed;
    var generated = levelZero.Build(seed, Balance.Default);
    world.Tick(PlayerInput.None);   // Arenen verriegeln, der eigene Raum gilt als entdeckt
    // Im Tuerdurchgang (Vorraum-Szene) steht der Spieler auf keiner Raumzelle: dann gilt der Vorraum.
    var cell = ((int)(world.Player.Position.X / Level.CellSize), (int)(world.Player.Position.Z / Level.CellSize));
    var here = world.Rooms.FirstOrDefault(r => r.Cells.Contains(cell)) ?? world.Rooms.First(r => r.Kind == kind);
    var start = world.Rooms.First(r => r.Kind == RoomKind.Start);

    var previous = Search(world, start.Index);
    var found = new HashSet<int>();
    var passed = new HashSet<int>();
    for (var at = here.Index; ; at = previous[at].Room)
    {
        found.Add(at);
        if (at == start.Index)
        {
            break;
        }

        passed.Add(previous[at].Door);
    }

    // Abzweige: Raeume neben bereits gefundenen, der Reihe nach (nie das Boss-Zimmer), bis extra erreicht ist.
    var wanted = discoverAll ? int.MaxValue : found.Count + extra;
    for (var changed = true; changed && found.Count < wanted;)
    {
        changed = false;
        foreach (var door in world.Doors)
        {
            var next = found.Contains(door.RoomA) ? door.RoomB : door.RoomA;
            if (found.Count < wanted && (found.Contains(door.RoomA) ^ found.Contains(door.RoomB))
                && world.Rooms[next].Kind is not RoomKind.Boss and not RoomKind.Secret and not RoomKind.Treasure)
            {
                found.Add(next);
                passed.Add(door.Id);
                changed = true;
            }
        }
    }

    foreach (var index in found)
    {
        Set(world.Rooms[index], nameof(RoomState.IsDiscovered), true);
        if (index != here.Index && world.Rooms[index].IsArena)
        {
            Set(world.Rooms[index], nameof(RoomState.IsCleared), true);
        }
    }

    foreach (var door in world.Doors.Where(d => passed.Contains(d.Id) && !d.IsBarred && d.Kind is DoorKind.Normal or DoorKind.Locked))
    {
        Set(door, nameof(Door.IsOpen), true);
    }

    var p = world.Player.Position;
    var teleporters = generated.Teleporters!.Where(t => found.Any(i => world.Rooms[i].Cells.Contains((t.X, t.Z))))
        .Select(t => new { x = t.X, z = t.Z }).ToList();
    scenes[scene] = new
    {
        seed,
        player = new { x = p.X / Level.CellSize, z = p.Z / Level.CellSize, yaw = world.Player.View.YawRadians },
        rooms = world.Rooms.Where(r => r.IsDiscovered).Select(r => new
        {
            kind = r.Kind.ToString(), cleared = r.IsCleared, cells = r.Cells.Select(c => new[] { c.X, c.Z }).ToList(),
        }).ToList(),
        doors = world.Doors.Where(world.IsKnown).Select(d => new
        {
            kind = d.Kind.ToString(), open = d.IsOpen, barred = d.IsBarred, cells = d.Cells.Select(c => new[] { c.X, c.Z }).ToList(),
        }).ToList(),
        chests = world.KnownChests.Select(c => new { x = c.Position.X / Level.CellSize, z = c.Position.Z / Level.CellSize, locked = c.IsLocked }).ToList(),
        teleporters,
        totalRooms = world.Rooms.Count,
    };
    Console.WriteLine($"{scene}: seed {seed}, Raum {here.Index} ({here.Kind}), {found.Count}/{world.Rooms.Count} entdeckt, "
        + $"Tueren {world.Doors.Count(world.IsKnown)} (verschlossen {world.Doors.Count(d => world.IsKnown(d) && d.Kind == DoorKind.Locked && !d.IsOpen)}, "
        + $"Boss {world.Doors.Count(d => world.IsKnown(d) && d.Kind == DoorKind.Boss)}), Teleporter {teleporters.Count}, Kisten {world.KnownChests.Count()}");
}

// Ueberdeckung oben links: die laengste Ausruestungskarte, die es geben kann (alle Stuecke, unter der Anzeige oben links).
var font = PixelFont.Parse(File.ReadAllText(Path.Combine(repo, "assets", "fonts", "kapitell.json")));
var hud = new HudLayout(HudParts.Parse(File.ReadAllText(Path.Combine(repo, "assets", "hud", "hud_parts.json"))), font);
var shop = studio.StartRun();
var cardBottom = Equipment.All.Max(piece => GearLayout.Card(GearCards.Of(shop, shop.Players[0], piece), font, GearLayout.Top(hud)).Bounds.Bottom);
Console.WriteLine($"laengste Ausruestungskarte endet bei Zeile {cardBottom} von 480 ({Equipment.All.Count} Stuecke)");
scenes["hud"] = new { cardBottom };

File.WriteAllText(args[1], JsonSerializer.Serialize(scenes));

static Dictionary<int, (int Room, int Door)> Search(GameWorld world, int from)
{
    var previous = new Dictionary<int, (int, int)> { [from] = (from, -1) };
    var queue = new Queue<int>([from]);
    while (queue.TryDequeue(out var at))
    {
        foreach (var door in world.Doors.Where(d => d.RoomA == at || d.RoomB == at).Where(d => d.Kind != DoorKind.Cracked))
        {
            var next = door.RoomA == at ? door.RoomB : door.RoomA;
            if (previous.TryAdd(next, (at, door.Id)))
            {
                queue.Enqueue(next);
            }
        }
    }

    return previous;
}

static void Set(object target, string property, object value) =>
    target.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
        .GetSetMethod(true)!.Invoke(target, [value]);
