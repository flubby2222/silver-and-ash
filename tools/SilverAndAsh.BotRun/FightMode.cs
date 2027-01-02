using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>How a fight run ended.</summary>
internal enum FightEnd
{
    Won,
    Died,

    /// <summary>Nothing changed for <see cref="FightMode.StuckTicks"/> ticks: no enemy hurt, no room cleared, no new cell.</summary>
    Stuck,

    /// <summary>The run reached <see cref="FightMode.TickLimit"/> and was ended.</summary>
    TickLimit,
}

/// <summary>What one seed and weapon came to (issue #803): everything the output line says.</summary>
internal sealed record FightResult(
    int Seed, WeaponKind Weapon, FightEnd End, long Ticks, int Level, int CombatCleared, int CombatTotal,
    string Place, string LastDamage, int DamageTaken, int DamageDealt)
{
    /// <summary>What the kills gave and how far the combo came (issue #1593); null leaves it out of the line.</summary>
    public KillExperience? Experience { get; init; }

    /// <summary>How often the bot turned round its targets, by rule (issue #1514); printed in a line of its own.</summary>
    public CircleTurns Circle { get; init; }

    /// <summary>Attacks announced and attacks that hit, by kind (issue #1404); printed in a line of its own.</summary>
    public AttackTally Attacks { get; init; } = new();

    /// <summary>The fight against Gorm (issue #1803); null if the run never got to it. Printed in a line of its own.</summary>
    public BossFightTimes? Boss { get; init; }
    /// <summary>What the rooms of the crypt warden cost (issue #1567); printed in a line of its own at the end.</summary>
    public WardenRooms Wardens { get; init; } = new();

    public bool Won => End == FightEnd.Won;

    public string Line() => string.Create(CultureInfo.InvariantCulture,
        $"seed {Seed} {Weapon}: {Outcome(End)} after {Clock(Ticks)} ({Ticks} ticks) | level {Level} | combat rooms {CombatCleared}/{CombatTotal} cleared | {Where(End)} {Place} | last damage {LastDamage} | damage taken {DamageTaken} | damage dealt {DamageDealt}{(Experience is { } gained ? " | " + gained.Text() : "")}");

    private static string Outcome(FightEnd end) => end switch
    {
        FightEnd.Won => "WON",
        FightEnd.Died => "LOST",
        FightEnd.Stuck => "STUCK (no progress)",
        _ => "TICK LIMIT",
    };

    private static string Where(FightEnd end) => end == FightEnd.Died ? "died in" : "ended in";

    /// <summary>Game time as minutes:seconds.tenths from ticks (60 per second).</summary>
    public static string Clock(long ticks)
    {
        var tenths = ticks * 10 / 60;
        return string.Create(CultureInfo.InvariantCulture, $"{tenths / 600}:{tenths / 10 % 60:00}.{tenths % 10}");
    }
}

/// <summary>The weapons the fight mode plays, and the names the command line gives them.</summary>
internal static class FightWeapons
{
    public static IReadOnlyList<WeaponKind> All { get; } =
        [WeaponKind.SilverBlade, WeaponKind.Pistol, WeaponKind.HuntersAxe, WeaponKind.Whip, WeaponKind.StakeCrossbow];

    private static readonly Dictionary<string, WeaponKind> Names = new()
    {
        ["blade"] = WeaponKind.SilverBlade,
        ["silverblade"] = WeaponKind.SilverBlade,
        ["pistol"] = WeaponKind.Pistol,
        ["axe"] = WeaponKind.HuntersAxe,
        ["huntersaxe"] = WeaponKind.HuntersAxe,
        ["whip"] = WeaponKind.Whip,
        ["crossbow"] = WeaponKind.StakeCrossbow,
        ["stakecrossbow"] = WeaponKind.StakeCrossbow,
        // Selectable by name only: "all" stays the five weapons above, the run is long enough already.
        ["rifle"] = WeaponKind.Rifle,
    };

    /// <summary>Reads "all" or a list like "blade,whip" (also in any case, with - or _ inside the names).</summary>
    public static bool TryParse(string text, out IReadOnlyList<WeaponKind> weapons)
    {
        weapons = [];
        if (text.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            weapons = All;
            return true;
        }

        var found = new List<WeaponKind>();
        foreach (var part in text.Split(','))
        {
            var key = part.Replace("-", "").Replace("_", "").Trim().ToLowerInvariant();
            if (!Names.TryGetValue(key, out var kind))
            {
                return false;
            }

            if (!found.Contains(kind))
            {
                found.Add(kind);
            }
        }

        weapons = found;
        return found.Count > 0;
    }

    /// <summary>The message for a --weapon value that is no weapon (issue #805, hint 263): it names the valid ones.</summary>
    public static string UnknownMessage(string text) => $"Unknown weapon '{text}'. Valid: all, {Known}.";

    public static string Known { get; } = string.Join(", ", Names.Keys.Order());
}

/// <summary>
/// Mode "fight" (issue #803): a mortal player with a real weapon fights his way from the start to Gorm, played by the
/// simple bot <see cref="FightBot"/>. Nothing is set but the start weapon, which comes the way --give gives it
/// (<see cref="GiveOptions.GiveTo"/>). Not part of "all": a run takes long, and a lost fight is no finding.
/// Its win rate is no lower bound of what a player achieves: unless --reaction says otherwise the bot reacts without
/// delay, and it knows reaches and times exactly, so it shows what clean dodging allows (issue #1514). It does not pick
/// its weapon. With --room it fights room templates instead of the way to Gorm, three ways each
/// (<see cref="RoomFights"/>, issue #1404).
/// </summary>
internal sealed class FightMode
{
    /// <summary>A run ends after this many ticks (20 minutes of game time).</summary>
    public const int TickLimit = 60 * 60 * 20;

    /// <summary>A run ends as stuck after this many ticks without a change (30 seconds).</summary>
    public const int StuckTicks = 60 * 30;

    private readonly Dictionary<WeaponKind, (int Won, int Played)> _tally = [];
    private readonly Dictionary<WeaponKind, KillExperience> _experience = [];
    private readonly Dictionary<WeaponKind, AttackTally> _attacks = [];
    private readonly Dictionary<WeaponKind, List<BossFightTimes>> _bossFights = [];
    private readonly Dictionary<WeaponKind, WardenRooms> _wardens = [];
    private bool _noted;

    /// <summary>The balancing the player and the enemies have - mortal, unlike <see cref="Play.Balance"/>.</summary>
    public Balance Balance { get; set; } = Balance.Default;

    public IReadOnlyList<WeaponKind> Weapons { get; set; } = FightWeapons.All;

    /// <summary>
    /// --both-hands (issue #1593): a bot with a melee weapon shoots whenever the combo wants the ranged hand next, and
    /// every line and the end say what experience the kills gave.
    /// </summary>
    public bool BothHands { get; set; }

    /// <summary>
    /// --reaction (issue #1404): seconds a threat must show before the bot gets out of its way. A run to Gorm takes one
    /// value; a room comparison takes several and plays each. 0 is the bot as it was before.
    /// </summary>
    public IReadOnlyList<float> Reactions { get; set; } = [0f];

    /// <summary>--room and its options (issue #1404): the room comparison, played instead of the way to Gorm.</summary>
    public RoomFights Rooms { get; } = new();

    private float Reaction => Reactions[0];

    public const string ReadingNote = "NOTE the fight bot plays simply and the same every time (walk or aim, attack, reload, heal at half health, rooms in order up to Gorm; it goes round its target, gets out of the way of announced blows and shots and dodges when walking is not enough, but picks no weapon and visits no side rooms). It reacts without delay and knows reaches and times exactly, so its win rate is no lower bound of what a player achieves; it shows what clean dodging allows.";

    /// <summary>What a reader must know about the bot: <see cref="ReadingNote"/>, with its reaction time if it has one.</summary>
    public static string NoteFor(float reaction) => reaction <= 0f
        ? ReadingNote
        : ReadingNote.Replace("It reacts without delay and knows", string.Create(CultureInfo.InvariantCulture,
            $"It gets out of the way of a threat only {reaction:0.00} s after it shows, but walks, aims and attacks at once; it knows"));

    public void Run(LevelZero zero, int seed, Report report)
    {
        if (Rooms.Active)
        {
            Rooms.Seeds.Add(seed); // played all together after the last seed, so they can run side by side
            return;
        }

        if (!_noted)
        {
            Console.WriteLine(NoteFor(Reaction));
            _noted = true;
        }

        foreach (var weapon in Weapons)
        {
            report.Try($"seed {seed} fight {weapon}", () =>
            {
                var result = Fight(zero, seed, weapon, report);
                Console.WriteLine(result.Line());
                Console.WriteLine($"seed {seed} {weapon}: {result.Circle.Text()}");
                Console.WriteLine($"seed {seed} {weapon}: attacks announced/hit: {result.Attacks.Text()}");
                Tally(weapon).Add(result.Attacks);
                if (result.Boss is { } against)
                {
                    Console.WriteLine($"seed {seed} {weapon}: {against.Text()}");
                    Fights(weapon).Add(against);
                }
                Wardens(weapon).Add(result.Wardens);
                var (won, played) = _tally.GetValueOrDefault(weapon);
                _tally[weapon] = (won + (result.Won ? 1 : 0), played + 1);
                report.Count($"{weapon}: {Outcome(result)}");
                if (result.Experience is { } gained)
                {
                    _experience[weapon] = _experience.TryGetValue(weapon, out var before) ? before.With(gained) : gained;
                }
            });
        }
    }

    /// <summary>One line per weapon: how many of the runs were won. With --room: plays the rooms and prints their tables.</summary>
    public void PrintWinRates(Report report)
    {
        if (Rooms.Active)
        {
            Rooms.PlayAndPrint(Balance, Reactions, report);
            return;
        }

        Console.WriteLine();
        Console.WriteLine(NoteFor(Reaction));
        foreach (var weapon in Weapons)
        {
            var (won, played) = _tally.GetValueOrDefault(weapon);
            Console.WriteLine(WinRateLine(weapon, won, played));
            Console.WriteLine($"ATTACKS {weapon} (announced/hit): {Tally(weapon).Text()}");
            if (_bossFights.TryGetValue(weapon, out var against))
            {
                foreach (var line in BossLines(weapon, against))
                {
                    Console.WriteLine(line);
                }
            }

            Console.WriteLine(WardenLine(weapon, Wardens(weapon)));
            if (_experience.TryGetValue(weapon, out var gained))
            {
                Console.WriteLine($"EXPERIENCE {weapon}: {gained.Text()}");
            }
        }
    }

    /// <summary>The line about the rooms of the crypt warden of one weapon; tools/fight-table.py reads it.</summary>
    public static string WardenLine(WeaponKind weapon, WardenRooms rooms) => $"WARDEN ROOMS {weapon}: {rooms.Text()}";

    /// <summary>The two lines about the fights of one weapon against Gorm; tools/fight-table.py reads them.</summary>
    public static IEnumerable<string> BossLines(WeaponKind weapon, IReadOnlyList<BossFightTimes> fights) =>
        [$"GORM {weapon} {BossFightTimes.Header}", $"GORM {weapon} {BossFightTimes.Cells(fights)}"];

    private List<BossFightTimes> Fights(WeaponKind weapon) =>
        _bossFights.TryGetValue(weapon, out var fights) ? fights : _bossFights[weapon] = [];

    private AttackTally Tally(WeaponKind weapon) =>
        _attacks.TryGetValue(weapon, out var tally) ? tally : _attacks[weapon] = new();

    private WardenRooms Wardens(WeaponKind weapon) =>
        _wardens.TryGetValue(weapon, out var rooms) ? rooms : _wardens[weapon] = new();

    public static string WinRateLine(WeaponKind weapon, int won, int played) => string.Create(CultureInfo.InvariantCulture,
        $"WIN RATE {weapon}: {won}/{played} ({(played == 0 ? 0 : 100.0 * won / played):0}%)");

    private static string Outcome(FightResult result) => result.End switch
    {
        FightEnd.Won => "won",
        FightEnd.Died => "lost",
        FightEnd.Stuck => "stuck",
        _ => "tick limit",
    };

    /// <summary>Plays one seed with one weapon until it is won, lost, stuck or out of ticks.</summary>
    public FightResult Fight(LevelZero zero, int seed, WeaponKind weapon, Report report)
    {
        var world = zero.NewRun(seed, Balance);
        GiveStartWeapon(world, weapon);
        var play = new Play(world, report, $"seed {seed} fight {weapon}");
        var bot = new FightBot(play, weapon, Balance, BothHands, Reaction);
        var kills = new KillLog(Balance);
        var attacks = new AttackTally();
        var boss = new BossWatch();
        var wardens = new WardenRooms();
        var lastDamage = "none";
        var progress = new Progress(world);
        var end = FightEnd.TickLimit;
        while (true)
        {
            if (world.IsWon)
            {
                end = FightEnd.Won;
                break;
            }

            if (world.Player.IsDead)
            {
                end = FightEnd.Died;
                break;
            }

            if (world.Ticks >= TickLimit)
            {
                break;
            }

            play.Tick(bot.Next());
            lastDamage = DamageSource.Of(world) ?? lastDamage;
            kills.Add(world.Events, world.Player.Combo.Tier);
            attacks.Add(world);
            boss.Add(world);
            wardens.Add(world);
            if (progress.TicksUnchanged(world) >= StuckTicks)
            {
                end = FightEnd.Stuck;
                break;
            }
        }

        return new FightResult(
            seed, weapon, end, world.Ticks, world.Player.Level,
            world.Rooms.Count(room => room.Kind == RoomKind.Combat && room.IsCleared),
            world.Rooms.Count(room => room.Kind == RoomKind.Combat),
            PlaceOf(world), lastDamage, world.Statistics.DamageTaken, world.Statistics.DamageDealt)
        {
            Experience = BothHands ? kills.Result : null,
            Circle = bot.CircleTurns,
            Attacks = attacks,
            Boss = boss.Result(world.Ticks),
            Wardens = wardens,
        };
    }

    // The one way to a start weapon: the one --give uses. The two start weapons are already in hand.
    internal static void GiveStartWeapon(GameWorld world, WeaponKind weapon)
    {
        var player = world.Player;
        if (player.Melee != weapon && !player.RangedSlots.Any(slot => slot?.Kind == weapon))
        {
            GiveOptions.GiveTo(world, [GiveOptions.Find(weapon.ToString())]);
        }
    }

    private static string PlaceOf(GameWorld world)
    {
        var cell = Play.Cell(world.Player.Position);
        return world.Rooms.FirstOrDefault(room => room.Cells.Contains(cell)) is { } room
            ? room.Kind == RoomKind.Boss ? "Gorm" : $"room {room.Index} ({room.Kind})"
            : "between rooms";
    }

    /// <summary>Counts the ticks the world stays as it is: the player's cell, the health of all enemies, the rooms cleared, the doors open.</summary>
    internal sealed class Progress(GameWorld world)
    {
        private (int X, int Z, int Enemies, int Cleared, int Doors) _seen = Snapshot(world);
        private long _since = world.Ticks;

        public long TicksUnchanged(GameWorld now)
        {
            var current = Snapshot(now);
            if (current != _seen)
            {
                _seen = current;
                _since = now.Ticks;
            }

            return now.Ticks - _since;
        }

        private static (int X, int Z, int Enemies, int Cleared, int Doors) Snapshot(GameWorld now)
        {
            var (x, z) = Play.Cell(now.Player.Position);
            var health = now.Ghouls.Sum(each => each.Health) + now.Bats.Sum(each => each.Health) + now.CryptWardens.Sum(each => each.Health)
                + now.CrossbowSkeletons.Sum(each => each.Health) + (now.Gorm?.Health ?? 0);
            return (x, z, health, now.Rooms.Count(room => room.IsCleared), now.Doors.Count(door => door.IsOpen));
        }
    }
}
