// The props of the room templates as numbers: where they really stand (metres, by PropPlacement), how close they are to
// each other, and whether the arrangement keeps the rules (issue #1815). A developer tool, not part of the game: it reads
// the templates with SilverAndAsh.Core; nothing is played and no file of the game is changed.
//
//   dotnet run tools/raum-props.cs -- [--rooms assets/rooms] [--balance assets/balance.json] [--json <file>]
//
// Prints one line per room: pieces, groups (pieces no farther than --near metres apart, edge to edge, default 2.5), pieces
// that stand alone, expected breakable props. After that every breach of the rules of PropRoomPlacementTests in any of the
// eight positions a room can have (turned, mirrored): a gap beside a prop between 5 cm and 1.2 m, a prop at a door or by a
// chest. Exit code 1 if there is one. --json writes what tools/raum-props-grundriss.ps1 draws.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false

using System.Globalization;
using System.Numerics;
using System.Text;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

const float Closed = 0.05f;
const float Way = 1.2f;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var near = float.Parse(Option("--near") ?? "2.5", CultureInfo.InvariantCulture);
var loaded = BalanceFile.Load(Option("--balance") ?? Path.Combine("assets", "balance.json"));
var chance = loaded.Balance.Props.SmallChance;
var full = loaded.Balance with { Props = loaded.Balance.Props with { SmallChance = 1f } };
var templates = RoomTemplateParser.LoadAll(Option("--rooms") ?? Path.Combine("assets", "rooms"));
var breaches = new List<string>();
var json = new List<string>();
var (allPieces, allAlone) = (0, 0);
Console.WriteLine("room                    pieces groups alone breakable (expected per room)");
foreach (var template in templates.Where(template => template.Kind != RoomKind.Boss))
{
    var pieces = Pieces(template, full);
    var groups = Groups(pieces.Select(piece => piece.Ground).ToList(), near);
    var alone = groups.Count(group => group.Count == 1);
    var breakable = pieces.Sum(piece => piece.Props.Count(prop => prop.Kind.Breaks) * (piece.Small ? chance : 1f));
    Console.WriteLine($"{template.Name,-24}{pieces.Count,5}{groups.Count,7}{alone,6}{breakable,9:0.0}");
    (allPieces, allAlone) = (allPieces + pieces.Count, allAlone + alone);
    json.Add(Json(template, pieces, groups, breakable));
    for (var turns = 0; turns < 4; turns++)
    {
        foreach (var mirrored in new[] { false, true })
        {
            breaches.AddRange(Breaches((mirrored ? template.Mirrored() : template).Rotated(turns), $"{template.Name}, turned {turns}{(mirrored ? ", mirrored" : string.Empty)}"));
        }
    }
}

Console.WriteLine($"{"all",-24}{allPieces,5}{string.Empty,7}{allAlone,6}");
foreach (var breach in breaches)
{
    Console.WriteLine($"BREACH {breach}");
}

if (Option("--json") is { } file)
{
    File.WriteAllText(file, $"[\n{string.Join(",\n", json)}\n]\n");
}

return breaches.Count == 0 ? 0 : 1;

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

// What stands in one cell is one piece (the three crates of a stack), in metres from the corner of the template.
static List<Piece> Pieces(RoomTemplate template, Balance balance)
{
    var level = new RoomPreview(template, withEnemies: false).Build(seed: 1, balance).Level;
    return template.PropSlots
        .Select(slot => (slot, set: PropLibrary.SetFor(slot.Symbol)!))
        .Select(place => (place.slot, place.set, props: PropPlacement.InCell(level, place.set, place.slot.X + 1, place.slot.Z + 1).ToList()))
        .Select(place => new Piece(place.slot, place.set.ChangesPerRun, place.props))
        .ToList();
}

IEnumerable<string> Breaches(RoomTemplate template, string name)
{
    var pieces = Pieces(template, full);
    var walls = (from x in Enumerable.Range(0, template.Width)
                 from z in Enumerable.Range(0, template.Depth)
                 where template.CellAt(x, z).IsSolid
                 select new GroundBox(new Vector2(x + 1, z + 1) * Level.CellSize, new Vector2(x + 2, z + 2) * Level.CellSize)).ToList();
    foreach (var piece in pieces)
    {
        var what = $"'{piece.Slot.Symbol}' at ({piece.Slot.X}, {piece.Slot.Z}) of {name}";
        var others = walls.Concat(pieces.Where(other => other != piece).Select(other => other.Ground)).ToList();
        foreach (var side in new[] { Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY })
        {
            var gap = others.Min(other => GapTowards(piece.Ground, other, side));
            if (gap > Closed && gap < Way - 0.001f)
            {
                yield return $"gap of {gap:0.00} m beside {what}";
            }
        }

        if (template.DoorSlots.Any(door => Math.Max(Math.Abs(door.X - piece.Slot.X), Math.Abs(door.Z - piece.Slot.Z)) <= 1))
        {
            yield return $"at a door: {what}";
        }

        if (template.ChestSlots.Any(chest => Math.Abs(chest.X - piece.Slot.X) + Math.Abs(chest.Z - piece.Slot.Z) <= 1))
        {
            yield return $"by a chest: {what}";
        }
    }
}

// As in PropRoomPlacementTests: how far the obstacle is from the face of the prop on this side.
static float GapTowards(GroundBox prop, GroundBox obstacle, Vector2 side)
{
    var overlap = side.X != 0f
        ? MathF.Min(prop.Max.Y, obstacle.Max.Y) - MathF.Max(prop.Min.Y, obstacle.Min.Y)
        : MathF.Min(prop.Max.X, obstacle.Max.X) - MathF.Max(prop.Min.X, obstacle.Min.X);
    var gap = side.X > 0f ? obstacle.Min.X - prop.Max.X
        : side.X < 0f ? prop.Min.X - obstacle.Max.X
        : side.Y > 0f ? obstacle.Min.Y - prop.Max.Y
        : prop.Min.Y - obstacle.Max.Y;
    return overlap > 0.001f && gap > -0.001f ? gap : float.PositiveInfinity;
}

static List<List<int>> Groups(List<GroundBox> grounds, float near)
{
    var groups = new List<List<int>>();
    foreach (var index in Enumerable.Range(0, grounds.Count))
    {
        var touching = groups.Where(group => group.Any(other => grounds[other].DistanceTo(grounds[index]) <= near)).ToList();
        groups.RemoveAll(touching.Contains);
        groups.Add([.. touching.SelectMany(group => group), index]);
    }

    return groups;
}

static string Json(RoomTemplate template, List<Piece> pieces, List<List<int>> groups, float breakable)
{
    var text = new StringBuilder();
    var rows = Enumerable.Range(0, template.Depth).Select(z => string.Concat(Enumerable.Range(0, template.Width)
        .Select(x => template.DoorSlots.Any(door => (door.X, door.Z) == (x, z)) ? '+' : template.CellAt(x, z).IsSolid ? '#' : '.')));
    text.Append($"{{\"name\":\"{template.Name}\",\"rows\":[{string.Join(",", rows.Select(row => $"\"{row}\""))}],");
    text.Append($"\"chests\":[{string.Join(",", template.ChestSlots.Select(chest => $"[{chest.X},{chest.Z}]"))}],");
    text.Append($"\"groups\":{groups.Count},\"alone\":{groups.Count(group => group.Count == 1)},\"breakable\":{breakable:0.0},\"boxes\":[");
    var boxes = pieces.SelectMany(piece => piece.Props.Select(prop => Box(prop.Kind.Name, prop.Kind.Body.IsRound, piece.Small, prop.Ground, -Level.CellSize)))
        .Concat((template.Fittings?.Groups ?? []).SelectMany(group => group.Pieces).OfType<FittedModel>()
            .Select(model => (model, solid: FittingSolid.Of(model)))
            .Where(fitted => fitted.solid is not null)
            .Select(fitted => Box(fitted.model.Model, fitted.solid!.Shape.Kind.Body.IsRound, false, fitted.solid.Shape.Ground, 0f)));
    return text.Append(string.Join(",", boxes)).Append("]}").ToString();
}

static string Box(string kind, bool round, bool small, GroundBox ground, float shift) =>
    $"{{\"kind\":\"{kind}\",\"round\":{(round ? "true" : "false")},\"small\":{(small ? "true" : "false")},\"at\":["
    + $"{ground.Min.X + shift:0.###},{ground.Min.Y + shift:0.###},{ground.Max.X + shift:0.###},{ground.Max.Y + shift:0.###}]}}";

internal sealed record Piece(PropSlot Slot, bool Small, List<Prop> Props)
{
    public GroundBox Ground { get; } = Props.Select(prop => prop.Ground).Aggregate((a, b) => a.Around(b));
}
