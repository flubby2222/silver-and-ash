// How often a run shows pieces of equipment of each tier, and how often one piece is to be had, by source (issue #1799).
// A developer tool, not part of the game: it plays the loot of real runs of SilverAndAsh.Core.
//
//   dotnet run -c Release tools/loot-tiers.cs -- [--balance assets/balance.json] [--seeds 1000] [--piece whip]
//
// Each seed is played twice: once as LootReport does it (every enemy falls, every chest is opened, then Gorm - no well),
// and once with Sirius' Relief first, thrown into until it is used up (silver is put into the player's purse for it), then
// the same. The well comes first, so it draws from a full loot pool: that is its upper bound.
// The assembly carries the name of the test project so that it may fill the purse (InternalsVisibleTo).
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:property PublishAot=false
#:property AssemblyName=SilverAndAsh.Core.Tests

using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Balancing;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

var file = Option("--balance") ?? Path.Combine("assets", "balance.json");
var seeds = int.Parse(Option("--seeds") ?? "1000", CultureInfo.InvariantCulture);
var name = Option("--piece") ?? "whip";
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var wanted = Equipment.All.FirstOrDefault(piece => string.Equals(piece.Name, name, StringComparison.OrdinalIgnoreCase))
    ?? throw new ArgumentException($"No piece of equipment is called '{name}'.");

var loaded = BalanceFile.Load(file);
foreach (var warning in loaded.Warnings)
{
    Console.Error.WriteLine(warning);
}

var balance = loaded.Balance;
var levelZero = new LevelZero(RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms")));
var runs = Enumerable.Range(1, seeds).AsParallel().AsOrdered()
    .Select(seed => (Plain: Play(seed, false), WithWell: Play(seed, true)))
    .ToList();

Console.WriteLine($"{seeds} runs (seeds 1..{seeds}), {Path.GetFileName(file)}; {wanted.Name} is {wanted.Tier}.");
Console.WriteLine();
Console.WriteLine("Pieces of equipment per run, by tier (mean | share of runs with at least one)");
Console.WriteLine();
Console.WriteLine("| Tier | without the well | with the well |");
Console.WriteLine("|---|---|---|");
foreach (var tier in Enum.GetValues<ItemTier>())
{
    Console.WriteLine($"| {tier} | {Figure(runs.Select(run => run.Plain), tier)} | {Figure(runs.Select(run => run.WithWell), tier)} |");
}

Console.WriteLine();
Console.WriteLine($"Runs in which the {wanted.Name} comes up, by source (share of all runs)");
Console.WriteLine();
Console.WriteLine("| Source | without the well | with the well |");
Console.WriteLine("|---|---|---|");
var sources = runs.SelectMany(run => run.Plain.Concat(run.WithWell)).Where(found => found.Piece == wanted)
    .Select(found => found.Source).Distinct().Order(StringComparer.Ordinal).ToList();
foreach (var source in sources)
{
    Console.WriteLine($"| {source} | {Share(runs.Select(run => run.Plain), source)} | {Share(runs.Select(run => run.WithWell), source)} |");
}

Console.WriteLine($"| any | {Share(runs.Select(run => run.Plain), null)} | {Share(runs.Select(run => run.WithWell), null)} |");
return 0;

string? Option(string option)
{
    var at = Array.IndexOf(args, option);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

string Figure(IEnumerable<List<Found>> all, ItemTier tier)
{
    var counts = all.Select(run => run.Count(found => found.Piece.Tier == tier)).ToList();
    return $"{counts.Average():0.000} \\| {counts.Count(count => count > 0) * 100.0 / counts.Count:0.0} %";
}

string Share(IEnumerable<List<Found>> all, string? source)
{
    var hits = all.Select(run => run.Any(found => found.Piece == wanted && (source is null || found.Source == source))).ToList();
    return $"{hits.Count(hit => hit) * 100.0 / hits.Count:0.0} %";
}

List<Found> Play(int seed, bool useWell)
{
    var world = levelZero.NewRun(seed, balance);
    var found = new List<Found>();
    if (useWell && world.Well is { } well)
    {
        UseUp(world, well, found);
    }

    found.AddRange(LootReport.Measure(world).Pieces.Select(piece => new Found(SourceOf(piece), piece.Piece)));
    return found;
}

static string SourceOf(LootPiece piece) =>
    piece.Source is LootReport.TreasureChests or LootReport.SecretChests
        ? $"{piece.Source}, {(piece.Chest!.IsLocked ? "locked" : "unlocked")}"
        : piece.Source;

// Stands in front of the well and throws until it takes nothing more.
static void UseUp(GameWorld world, WellOfSirius well, List<Found> found)
{
    var player = world.Player;
    player.AddSilver(well.Price * well.ThrowsLeft);
    foreach (var step in new[] { new Vector3(0f, 0f, 1.2f), new Vector3(0f, 0f, -1.2f), new Vector3(1.2f, 0f, 0f), new Vector3(-1.2f, 0f, 0f) })
    {
        player.PlaceAt(well.Position + step);
        var to = well.Position + new Vector3(0f, WellOfSirius.Height / 3f, 0f) - player.EyePosition;
        var turn = MathF.IEEERemainder(player.View.YawRadians - MathF.Atan2(to.X, to.Z), MathF.Tau);
        var pitch = MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length());
        player.Look(PlayerInput.None with { Look = new Vector2(turn, player.View.PitchRadians - pitch) / ControlSettings.MouseSensitivity });
        if (ReferenceEquals(world.InteractionTarget(player), well))
        {
            break;
        }
    }

    for (var tick = 0; tick < 3000 && !well.IsSpent; tick++)
    {
        world.Tick(well.CanInteract ? PlayerInput.None with { Interact = tick % 2 == 0 } : PlayerInput.None);
        found.AddRange(world.Events.OfType<WellOfSiriusGave>().Select(gave => new Found("Sirius' Relief", gave.Piece)));
    }

    if (!well.IsSpent || world.Player.Health <= 0)
    {
        throw new InvalidOperationException($"Seed {world.Seed}: the well could not be used up (throws left {well.ThrowsLeft}).");
    }
}

internal sealed record Found(string Source, Equipment Piece);
