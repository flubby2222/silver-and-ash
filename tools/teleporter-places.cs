// New seeds for the walker tests by a teleporter (issue #1011): a new room moves the levels, and the wall or chest a test
// needs is gone. This tool reads the maps in tests/SilverAndAsh.Core.Tests/Gameplay/teleporter-places.txt and prints, for
// each one that no longer fits its seed, the first seeds whose teleporter has exactly the same surroundings and facing.
// A developer tool, not part of the game; it changes no file.
//
//   dotnet run tools/teleporter-places.cs -- [--to 8000] [--all]
//
// Run it from the repository folder. --to is the last seed tried, --all searches for the places that still fit too. Then
// put the new seed into the head line of the map and into the test; metres and checks of the test stay as they are.
#:project ../tests/SilverAndAsh.Core.Tests/SilverAndAsh.Core.Tests.csproj
#:property PublishAot=false

using System.Collections.Concurrent;
using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Tests.Gameplay;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var option = Array.IndexOf(args, "--to");
var last = option < 0 ? 8000 : int.Parse(args[option + 1], CultureInfo.InvariantCulture);
var catacombs = new LevelZero(RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms")));
var places = TeleporterPlaces.Parse(File.ReadLines(TeleporterPlaces.File));

var wanted = places.Where(place => args.Contains("--all") || !FitsAt(place, catacombs.Build(place.Seed, Balance.Default))).ToList();
Console.WriteLine($"{places.Count - places.Count(wanted.Contains)} of {places.Count} places still fit and are not searched.");
if (wanted.Count == 0)
{
    return;
}

var found = new ConcurrentBag<(TeleporterPlace Place, int Seed)>();
Parallel.For(0, last + 1, new ParallelOptions { MaxDegreeOfParallelism = 2 }, seed =>
{
    var level = catacombs.Build(seed, Balance.Default);
    foreach (var place in wanted.Where(place => FitsAt(place, level)))
    {
        found.Add((place, seed));
    }
});

foreach (var place in wanted)
{
    var seeds = found.Where(hit => hit.Place == place).Select(hit => hit.Seed).Order().Take(10).ToList();
    Console.WriteLine($"{place.Seed} {place.Site}: {(seeds.Count == 0 ? $"no seed up to {last}" : string.Join(", ", seeds))}");
}

static bool FitsAt(TeleporterPlace place, GeneratedLevel level) =>
    TeleporterPlaces.Fits(place, level, TeleporterPlaces.PlanOf(level, place.Site));
