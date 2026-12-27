// How far apart the attacks of several enemies land on a player who stands still and never dies (issue #1403), with and
// without the rule that keeps them apart. A developer tool, not part of the game: it ticks real worlds of SilverAndAsh.Core.
//
//   dotnet run tools/attack-spacing.cs -- [--balance assets/balance.json] [--seeds 5] [--seconds 60]
//
// "off" sets attackTurns.gap and attackTurns.behindDelay to 0, "on" takes them from the file. One row for each group of
// enemies (G ghoul, B bat, W crypt warden, S crossbow skeleton, which stands 8 m away) in a hall without walls nearby; the
// player looks towards the first of them all the time, so the ones behind are out of its sight. Nobody dies, so the hits show
// the pressure, not how hard a fight is; for a player who dodges and strikes back run the bot (BotRun fight --room).
//
//   landings   seconds between two attacks: least / mean / share under the gap
//   hits/s     hits the player takes in a second
//   turns      seconds from one attack of an enemy to its next: mean / longest - nobody may starve
//   ghoul, bat, skeleton   seconds one was ready before it could begin: mean / longest
//
// A second table shows how ghouls pass that time in the open, at a wall and in a corner: how often one changes the way round
// the player, how many of these changes come within a second after its last one, and how much of the time they stand.
#:project ../src/SilverAndAsh.Core/SilverAndAsh.Core.csproj
#:project SilverAndAsh.BotRun/SilverAndAsh.BotRun.csproj
#:property PublishAot=false

using System.Globalization;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var loaded = BalanceFile.Load(Option("--balance") ?? Path.Combine("assets", "balance.json"));
foreach (var warning in loaded.Warnings)
{
    Console.Error.WriteLine(warning);
}

var seeds = int.Parse(Option("--seeds") ?? "5", CultureInfo.InvariantCulture);
var seconds = int.Parse(Option("--seconds") ?? "60", CultureInfo.InvariantCulture);
const int Immortal = 100_000_000;
var on = loaded.Balance with { Player = loaded.Balance.Player with { MaxHealth = Immortal } };
var off = on with { AttackTurns = on.AttackTurns with { Gap = 0f, BehindDelay = 0f } };
var limit = SimulationClock.SecondsToTicks(on.AttackTurns.Gap);

Console.WriteLine($"gap {on.AttackTurns.Gap} s, behindDelay {on.AttackTurns.BehindDelay} s, {seeds} seeds of {seconds} s each");
Console.WriteLine();
Console.WriteLine("| enemies | rule | landings | hits/s | turns | ghoul | bat | skeleton |");
Console.WriteLine("|---|---|---|---|---|---|---|---|");
foreach (var enemies in new[] { "GG", "GGG", "GGGGG", "GGGGGGGG", "BB", "BBBB", "GGBB", "GGGBBW", "S", "SS", "SSS", "GS", "GGGS", "GGBBS", "GWS", "GGGBBWS" })
{
    foreach (var (name, balance) in new[] { ("off", off), ("on", on) })
    {
        Console.WriteLine($"| {enemies} | {name} | {Stand(enemies, balance)} |");
    }
}

Console.WriteLine();
Console.WriteLine("| ghouls wait | changes of side per s and ghoul | within 1 s after the last | stand |");
Console.WriteLine("|---|---|---|---|");
foreach (var (scene, _, _) in WaitingSides.Scenes)
{
    var sides = WaitingSides.Watch(scene, on, seeds, seconds);
    Console.WriteLine($"| {scene} | {sides.PerSecond:0.00} ({sides.Changes}) | {sides.WithinASecond} | {100 * sides.Stood:0} % |");
}

string Stand(string enemies, Balance balance)
{
    (int, int)[] places = [(8, 10), (10, 10), (6, 10), (10, 8), (6, 8), (8, 6), (10, 6), (6, 6)];
    (int, int)[] far = [(7, 12), (9, 12), (11, 11)];
    (int, int)[] Of(char kind) => [.. enemies.Where(each => each != 'S').Zip(places).Where(each => each.First == kind).Select(each => each.Second)];
    var hall = string.Join('\n', Enumerable.Range(0, 17).Select(z => new string('.', 8) + (z == 8 ? 'P' : '.') + new string('.', 8)));
    var level = LevelParser.Parse(hall).WithEnemies(Of('G'), Of('B'), null, Of('W'), far[..enemies.Count(each => each == 'S')]);
    var landings = new List<long>();
    var turns = new List<long>();
    var ghouls = new List<int>();
    var bats = new List<int>();
    var skeletons = new List<int>();
    var hits = 0;
    for (var seed = 1; seed <= seeds; seed++)
    {
        var world = new GameWorld(level, seed, balance);
        var spacing = new AttackSpacing(balance);
        var last = new Dictionary<int, long>();
        for (var tick = 0; tick < seconds * SimulationClock.TicksPerSecond; tick++)
        {
            world.Tick(PlayerInput.None);
            spacing.Add(world);
            hits += world.Events.Count(each => each is PlayerHit);
            foreach (var id in world.Events.Select(Attacker).OfType<int>())
            {
                if (last.TryGetValue(id, out var before))
                {
                    turns.Add(world.Ticks - before);
                }

                last[id] = world.Ticks;
            }
        }

        landings.AddRange(spacing.BetweenLandings);
        ghouls.AddRange(spacing.GhoulWaits);
        bats.AddRange(spacing.BatWaits);
        skeletons.AddRange(spacing.SkeletonWaits);
    }

    return $"{AttackSpacing.Text(landings, limit)} | {(double)hits / (seeds * seconds):0.0} | {AttackSpacing.Text(turns.Select(each => (int)each))} | {AttackSpacing.Text(ghouls)} | {AttackSpacing.Text(bats)} | {AttackSpacing.Text(skeletons)}";
}

static int? Attacker(GameEvent each) => each switch
{
    GhoulWindUp begun => begun.GhoulId,
    BatSpitWindUp begun => begun.BatId,
    BatScreeched begun => begun.BatId,
    CryptWardenWindUp begun => begun.WardenId,
    CrossbowSkeletonWindUp begun => begun.SkeletonId,
    CryptWardenRingWindUp begun => begun.WardenId,
    _ => null,
};

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}
