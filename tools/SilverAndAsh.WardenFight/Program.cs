using System.Globalization;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

// How hard the rooms with a crypt warden are (issue #1518). A developer tool, not part of the game: the fight bot enters
// each such room through a door with full health and level 0, and the same room without a warden (cap 0: the budget
// buys other enemies). Run from the repository folder:
//
//   dotnet run -c Release --project tools/SilverAndAsh.WardenFight -- [seeds 12] [reaction in s 0.25] [weapons all]
//
// It plays with the balancing of assets/balance.json, as the bot does.
var seeds = int.Parse(args.Length > 0 ? args[0] : "12", CultureInfo.InvariantCulture);
var reaction = float.Parse(args.Length > 1 ? args[1] : "0.25", CultureInfo.InvariantCulture);
var zero = new LevelZero(RoomTemplateParser.LoadAll(Path.Combine("assets", "rooms")));
var loaded = BalanceFile.Load(Path.Combine("assets", "balance.json"));
if (loaded.Warnings.Count > 0)
{
    Console.Error.WriteLine(string.Join(Environment.NewLine, loaded.Warnings));
    return 3;
}

var with = loaded.Balance;
Play.Use(with);
var without = with with { Difficulty = with.Difficulty with { CryptWardensPerLevelMax = 0 } };
if (!FightWeapons.TryParse(args.Length > 2 ? args[2] : "all", out var weapons))
{
    Console.Error.WriteLine($"Unknown weapons '{args[2]}'.");
    return 1;
}

foreach (var weapon in weapons)
{
    foreach (var (name, balance) in new[] { ("with", with), ("without", without) })
    {
        int fights = 0, won = 0, died = 0, other = 0, unsealed = 0, byWarden = 0;
        long ticks = 0;
        double damage = 0;
        var report = new Report();
        for (var seed = 1; seed <= seeds; seed++)
        {
            var level = zero.Build(seed, with);
            foreach (var room in EnemyPlacement.WardenRooms(level, with.Difficulty))
            {
                var world = zero.NewRun(seed, balance);
                FightMode.GiveStartWeapon(world, weapon);
                var target = world.Rooms.Single(state => state.Cells.SetEquals(room.FloorCells));
                var door = DoorClearance.OfRoom(room, level.Doors)[0];
                var inside = (X: door.Cell.X + (2 * (int)door.Inward.X), Z: door.Cell.Z + (2 * (int)door.Inward.Y));
                if (!room.FloorCells.Contains(inside))
                {
                    inside = door.Cell;
                }

                CoreInternals.PlaceAt(world.Player, world.Level.CellCenter(inside.X, inside.Z));
                var play = new Play(world, report, $"seed {seed} room {room.Index} {weapon}");
                var bot = new FightBot(play, weapon, balance, false, reaction);
                var progress = new FightMode.Progress(world);
                var sealedAt = -1L;
                var source = "none";
                while (!world.Player.IsDead && !target.IsCleared && world.Ticks < 7200 && progress.TicksUnchanged(world) < FightMode.StuckTicks)
                {
                    play.Tick(bot.Next());
                    source = DamageSource.Of(world) ?? source;
                    if (world.Events.OfType<RoomSealed>().Any() && sealedAt < 0)
                    {
                        sealedAt = world.Ticks;
                    }
                }

                if (sealedAt < 0)
                {
                    unsealed++;
                    continue;
                }

                fights++;
                damage += world.Statistics.DamageTaken;
                if (world.Player.IsDead)
                {
                    died++;
                    if (source.Contains("warden", StringComparison.OrdinalIgnoreCase))
                    {
                        byWarden++;
                    }
                }
                else if (target.IsCleared)
                {
                    won++;
                    ticks += world.Ticks - sealedAt;
                }
                else
                {
                    other++;
                    Console.WriteLine($"# not finished: seed {seed} room {room.Index} {weapon} {name} after {world.Ticks} ticks, player at {Play.Cell(world.Player.Position)}");
                }
            }
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{weapon} | {name} warden | reaction {reaction} | fights {fights} | cleared {won} | died {died} (last hit warden {byWarden}) | unfinished {other} | never sealed {unsealed} | damage avg {(fights == 0 ? 0 : damage / fights):0} | time cleared avg {(won == 0 ? 0 : ticks / 60.0 / won):0.0} s"));
    }
}

return 0;
