using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SilverAndAsh.Core.Balancing;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>
/// Mode "prints" (issue #484): one fingerprint line per seed for the rooms the generator laid out (before anything is
/// placed in them), one for the whole level (<see cref="SeedProbe.Fingerprint"/>) and one
/// for its loot (the loot report plays the run with <see cref="LootReport.Measure"/>; then everything that dropped and
/// is still lying, with ids and positions, plus what the player picked up). Run it on main and on a branch and diff the
/// two outputs: a refactor that must not change the game gives the same lines for every seed.
/// </summary>
internal static class Prints
{
    public static void Run(LevelZero zero, int seed, Report report)
    {
        // Issue #484, part 3: the rooms alone (the generator's layout, before enemies, chests and the rest are placed), so a
        // change to a later placement shows as a changed "level" line with an unchanged "rooms" line.
        var rooms = LevelGenerator.Generate(SeedProbe.GeneratorTries.Templates(zero), seed, Play.Balance.Layout);
        report.Count(string.Create(CultureInfo.InvariantCulture, $"rooms {seed:D6} {Hash(SeedProbe.Fingerprint(rooms))}"));
        report.Count(string.Create(CultureInfo.InvariantCulture, $"level {seed:D6} {Hash(SeedProbe.Fingerprint(zero.Build(seed, Play.Balance)))}"));
        report.Count(string.Create(CultureInfo.InvariantCulture, $"loot  {seed:D6} {Hash(LootFingerprint(zero.NewRun(seed, Play.Balance)))}"));
    }

    /// <summary>Everything the loot of a fresh run gave, as text: equal text = equal loot, piece by piece.</summary>
    public static string LootFingerprint(GameWorld world)
    {
        var run = LootReport.Measure(world);
        var text = new StringBuilder();
        foreach (var source in LootReport.Sources)
        {
            text.Append(CultureInfo.InvariantCulture, $"{source}: {run.BySource[source]}\n");
        }

        text.AppendJoin('\n', run.Pieces).Append('\n');
        text.Append(CultureInfo.InvariantCulture, $"chests {run.Chests} opened {run.ChestsOpened} locks {run.TreasureLocks}\n");
        foreach (var loot in world.Loot)
        {
            text.Append(CultureInfo.InvariantCulture, $"loot {loot.Id} {loot.Kind} {loot.Amount} {Place(loot.Position)}\n");
        }

        foreach (var pickup in world.Pickups)
        {
            text.Append(CultureInfo.InvariantCulture, $"pickup {pickup.Id} {pickup.Kind} {Place(pickup.Position)}\n");
        }

        foreach (var drop in world.EquipmentDrops)
        {
            text.Append(CultureInfo.InvariantCulture, $"equipment {drop.Id} {drop.Piece} {Place(drop.Position)}\n");
        }

        foreach (var player in world.Players)
        {
            text.Append(CultureInfo.InvariantCulture, $"player {player.Id} silver {player.Silver} keys {player.Keys} health {player.Health}\n");
        }

        return text.ToString();
    }

    private static string Place(System.Numerics.Vector3 position) =>
        string.Create(CultureInfo.InvariantCulture, $"{position.X:R},{position.Y:R},{position.Z:R}");

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
}
