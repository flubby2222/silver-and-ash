using System.Globalization;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>How a run ended - or that it is still on.</summary>
public enum RunOutcome
{
    Running,
    Won,
    Lost,

    /// <summary>Left before it was won or lost: back to the title, restarted, or the game closed (issue #963).</summary>
    Aborted,
}

/// <summary>
/// The numbers of one run, counted from the world's events (the world feeds every tick's events in). Time only
/// runs while the run is on: not in the Esc pause, not while a bonus is chosen, not after victory or death.
/// </summary>
public sealed class RunStatistics
{
    /// <summary>Ticks the run has been going.</summary>
    public int Ticks { get; private set; }

    /// <summary>How long the run has been going, in seconds.</summary>
    public float Seconds => Ticks / (float)SimulationClock.TicksPerSecond;

    // Deaths so far, by the event that tells of them; which events count is EnemyTally's table.
    private readonly Dictionary<Type, int> _slain = [];

    public int GhoulsKilled => Slain(typeof(GhoulDied));

    public int BatsKilled => Slain(typeof(BatDied));

    /// <summary>Crossbow skeletons killed (issue #334).</summary>
    public int SkeletonsKilled => Slain(typeof(CrossbowSkeletonDied));

    /// <summary>Crypt wardens killed (issue #1690).</summary>
    public int WardensKilled => Slain(typeof(CryptWardenDied));

    /// <summary>Damage done to enemies (training dummies do not count).</summary>
    public int DamageDealt { get; private set; }

    /// <summary>Damage the players took.</summary>
    public int DamageTaken { get; private set; }

    /// <summary>Arenas whose enemies were all killed.</summary>
    public int RoomsCleared { get; private set; }

    /// <summary>Silver the players picked up (silver still lying around does not count).</summary>
    public int SilverCollected { get; private set; }

    /// <summary>True once Gorm is dead.</summary>
    public bool GormSlain { get; private set; }

    /// <summary>Ticks of the fight against Gorm: from entering the boss room until he died (or the run ended).</summary>
    public int BossFightTicks { get; private set; }

    /// <summary>The fight against Gorm in seconds.</summary>
    public float BossFightSeconds => BossFightTicks / (float)SimulationClock.TicksPerSecond;

    private bool _bossFightOn;

    /// <summary>
    /// True once pieces were handed to the run for a try (<c>--give</c>, <see cref="GiveOptions.GiveTo"/>, issue #722):
    /// it is then no run the balancing round may count, and <see cref="RunLog.AppendRun"/> leaves it out.
    /// </summary>
    internal bool StartedWithGifts { get; private set; }

    /// <summary>Says that pieces were handed to the run from outside the game (<see cref="StartedWithGifts"/>).</summary>
    internal void MarkGiftedStart() => StartedWithGifts = true;

    /// <summary>One more tick of the run (and of the boss fight, while it is on).</summary>
    public void AddTick()
    {
        Ticks++;
        if (_bossFightOn)
        {
            BossFightTicks++;
        }
    }

    /// <summary>Counts what <paramref name="events"/> (one tick's events) tell.</summary>
    public void Count(IEnumerable<GameEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        foreach (var gameEvent in events)
        {
            CountDeath(gameEvent);
            switch (gameEvent)
            {
                case GhoulHit hit:
                    DamageDealt += hit.Damage;
                    break;
                case BatHit hit:
                    DamageDealt += hit.Damage;
                    break;
                case GormHit hit:
                    DamageDealt += hit.Damage;
                    break;
                case CrossbowSkeletonHit hit:
                    DamageDealt += hit.Damage;
                    break;
                case CryptWardenHit hit:
                    DamageDealt += hit.Damage;
                    break;
                case PlayerHit hit:
                    DamageTaken += hit.Damage;
                    break;
                case RoomCleared:
                    RoomsCleared++;
                    break;
                case SilverTaken taken:
                    SilverCollected += taken.Amount;
                    break;
                case BossFightStarted:
                    _bossFightOn = true;
                    break;
                case GormDied:
                    GormSlain = true;
                    _bossFightOn = false;
                    break;
            }
        }
    }

    private int Slain(Type death) => _slain.GetValueOrDefault(death);

    private void CountDeath(GameEvent gameEvent)
    {
        var death = gameEvent.GetType();
        if (EnemyTally.All.Any(kind => kind.Death == death))
        {
            _slain[death] = Slain(death) + 1;
        }
    }
}

/// <summary>Everything worth keeping about a run: shown on the end screen and written to the local run log.</summary>
public sealed record RunSummary(
    int Seed,
    RunOutcome Outcome,
    float Seconds,
    int GhoulsKilled,
    int BatsKilled,
    int DamageDealt,
    int DamageTaken,
    int Level,
    int RoomsCleared,
    int ArenaRooms,
    int Silver,
    bool GormSlain = false,
    float GormFightSeconds = 0f,
    int Ticks = 0,
    string? Room = null,
    int SkeletonsKilled = 0,
    int WardensKilled = 0)
{
    /// <summary>The run time as minutes:seconds, e.g. "12:34".</summary>
    public string Time
    {
        get
        {
            var whole = (int)Seconds;
            return string.Create(CultureInfo.InvariantCulture, $"{whole / 60}:{whole % 60:00}");
        }
    }

    /// <summary>
    /// One line for the run log, e.g. "2026-11-15 18:40:12 | won | seed 123 | 12:34 | ghouls 31 | ... | ticks 45264 |
    /// room boss/great-hall.txt". New fields go to the end, so older lines stay readable (tools/spielzeit.ps1); a run with
    /// killed crossbow skeletons (issue #334) or crypt wardens (issue #1690) ends with " | skeletons 2 | wardens 1".
    /// <see cref="Room"/> is where the run ended; "-" in a level without rooms.
    /// </summary>
    public string ToLogLine(DateTimeOffset when) => string.Create(
        CultureInfo.InvariantCulture,
        $"{when:yyyy-MM-dd HH:mm:ss} | {Outcome.ToString().ToLowerInvariant()} | seed {Seed} | {Time} | ghouls {GhoulsKilled} | "
        + $"bats {BatsKilled} | dealt {DamageDealt} | taken {DamageTaken} | level {Level} | rooms {RoomsCleared}/{ArenaRooms} | silver {Silver} | gorm {(GormSlain ? "slain" : "alive")} {MinutesAndSeconds(GormFightSeconds)} | ticks {Ticks} | room {Room ?? "-"}{LaterKills}");

    private string LaterKills => string.Concat(EnemyTally.All
        .Where(kind => kind.EndsLogLine && kind.Killed(this) != 0)
        .Select(kind => string.Create(CultureInfo.InvariantCulture, $" | {kind.LogName} {kind.Killed(this)}")));

    /// <summary>The fight against Gorm as minutes:seconds, e.g. "1:23" (0:00 if it never began).</summary>
    public string GormFightTime => MinutesAndSeconds(GormFightSeconds);

    private static string MinutesAndSeconds(float seconds)
    {
        var whole = (int)seconds;
        return string.Create(CultureInfo.InvariantCulture, $"{whole / 60}:{whole % 60:00}");
    }
}

/// <summary>
/// The local run log: one line per finished run, e.g. in <c>%LOCALAPPDATA%\SilverAndAsh\runs.log</c>. Nothing is sent
/// anywhere. A log that cannot be written never stops the game.
/// </summary>
public static class RunLog
{
    /// <summary>
    /// Adds <paramref name="line"/> at the end of the file (created with its folder if needed). False if that failed.
    /// Not public: the game writes a run only through <see cref="AppendRun"/>, which leaves test worlds out (issue #722).
    /// </summary>
    internal static bool Append(string path, string line)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.AppendAllText(path, line + Environment.NewLine);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Adds <paramref name="line"/>, the end of a run in <paramref name="world"/>, to the log at <paramref name="path"/> -
    /// unless it is no normal run, which the balancing round may not count; then nothing is written. No normal run are a
    /// test world (<see cref="GameWorld.IsTestWorld"/>: a player who cannot die and carries every weapon, or who plays one
    /// room on its own, <see cref="RoomPreview"/>, issue #754) and a run that got pieces handed out for a try
    /// (<c>--give</c>, <see cref="RunStatistics.StartedWithGifts"/>, issue #722). False only if writing failed.
    /// </summary>
    public static bool AppendRun(string path, GameWorld world, string line)
    {
        ArgumentNullException.ThrowIfNull(world);
        return world.IsTestWorld || world.Statistics.StartedWithGifts || Append(path, line);
    }
}
