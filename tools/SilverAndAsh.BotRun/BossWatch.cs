using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.BotRun;

/// <summary>
/// What one fight against Gorm was like beyond its outcome (issue #1803). Times are ticks from the start of the boss fight.
/// Only single values, so that two runs of the same seed compare equal.
/// </summary>
/// <param name="Ticks">The fight until Gorm fell, or until the run ended.</param>
/// <param name="Phase2At">The drop of the boss music, on which phase 2 begins; null if it never came.</param>
/// <param name="Columns">The columns standing when the fight began.</param>
/// <param name="ColumnsBroken">Of those, the ones that broke before the fight ended.</param>
/// <param name="ColumnsGoneAt">The tick the last column broke; null if one stood to the end.</param>
/// <param name="Phase1Sections">Starts of the sections of phase 1 (the first one, percussion and loop).</param>
/// <param name="Phase2Passes">Started passes of the 16 s loop of phase 2.</param>
/// <param name="Changes">Changes of section of the boss piece.</param>
/// <param name="OffBar">Of those, changes that did not fall on a bar of the grid.</param>
internal sealed record BossFightTimes(
    bool Killed, long Ticks, long? Phase2At, int Columns, int ColumnsBroken, long? ColumnsGoneAt, int Phase1Sections, int Phase2Passes, int Changes, int OffBar)
{
    private static string Seconds(long? ticks) => ticks is null
        ? "-"
        : (ticks.Value / (double)SimulationClock.TicksPerSecond).ToString("0.0", CultureInfo.InvariantCulture);

    public string Text() => string.Create(CultureInfo.InvariantCulture,
        $"{(Killed ? "Gorm fell" : "Gorm stands")} after {Seconds(Ticks)} s, phase 2 at {Seconds(Phase2At)} s, {ColumnsBroken}/{Columns} columns broke, last column at {Seconds(ColumnsGoneAt)} s, music: {Phase1Sections} sections in phase 1, {Phase2Passes} passes of phase 2, {OffBar}/{Changes} changes off the bar");

    /// <summary>
    /// "Gorm" rows for a group of fights: how long he took, when phase 2 and the last column came, what was left of the
    /// fight then, and how often the music went round. Means over the fights that have the value.
    /// </summary>
    public static string Cells(IReadOnlyList<BossFightTimes> fights)
    {
        static string Mean(IEnumerable<long> values)
        {
            var all = values.ToList();
            return all.Count == 0 ? "-" : (all.Average() / SimulationClock.TicksPerSecond).ToString("0.0", CultureInfo.InvariantCulture);
        }

        var won = fights.Where(each => each.Killed).ToList();
        var bare = won.Where(each => each.ColumnsGoneAt is not null).ToList();
        var after = bare.Count == 0 ? "-" : string.Create(CultureInfo.InvariantCulture,
            $"{Mean(bare.Select(each => each.Ticks - each.ColumnsGoneAt!.Value))} ({100 * bare.Average(each => (each.Ticks - each.ColumnsGoneAt!.Value) / (double)each.Ticks):0}%)");
        return string.Create(CultureInfo.InvariantCulture,
            $"| {won.Count}/{fights.Count} | {Mean(won.Select(each => each.Ticks))} | {Mean(won.Where(each => each.Phase2At is not null).Select(each => each.Phase2At!.Value))} | {(won.Count == 0 ? 0 : won.Average(each => each.ColumnsBroken)):0.0}/{fights.Max(each => each.Columns)} | {fights.Count(each => each.ColumnsGoneAt is not null)}/{fights.Count} | {Mean(bare.Select(each => each.ColumnsGoneAt!.Value))} | {after} | {(won.Count == 0 ? 0 : won.Average(each => each.Phase1Sections)):0.0} | {(won.Count == 0 ? 0 : won.Average(each => each.Phase2Passes)):0.0} | {fights.Sum(each => each.OffBar)}/{fights.Sum(each => each.Changes)} |");
    }

    public const string Header =
        "| Gorm fell | fight s | phase 2 at s | columns broken | all columns broke | at s | fight after that s (share) | sections in phase 1 | passes of phase 2 | changes off the bar |";

    public const string Rule = "|---|---|---|---|---|---|---|---|---|---|";
}

/// <summary>Watches the fight against Gorm tick by tick and says what it was like (<see cref="BossFightTimes"/>).</summary>
internal sealed class BossWatch
{
    private long? _start;
    private long? _end;
    private long? _phase2;
    private long? _phase2Loop;
    private long? _columnsGone;
    private int _columns;
    private int _standing;
    private string? _section;
    private long _gridStart;
    private int _phase1Sections;
    private int _changes;
    private int _offBar;

    /// <summary>One step, after the world's tick.</summary>
    public void Add(GameWorld world)
    {
        if (_start is null)
        {
            if (!world.IsBossFightOn)
            {
                return;
            }

            _start = world.Ticks;
            _columns = world.Level.Columns.Count;
        }

        if (_end is not null)
        {
            return;
        }

        if (world.Gorm is { IsDead: true })
        {
            _end = world.Ticks;
            return;
        }

        _standing = world.Level.Columns.Count;
        if (_columnsGone is null && _standing == 0)
        {
            _columnsGone = world.Ticks;
        }

        Listen(world.Music.Score, world.Ticks);
    }

    /// <summary>The section changes off the bar so far.</summary>
    internal int OffBar => _offBar;

    /// <summary>One step of the music; <see cref="Add"/> calls it, a test with a score of its own.</summary>
    internal void Listen(MusicScore score, long now)
    {
        if (score.Track != MusicTrack.BossFight || score.Section is not { } section)
        {
            return;
        }

        if (section != _section)
        {
            if (_section is not null)
            {
                _changes++;
                var bar = MusicPieces.InRun[MusicTrack.BossFight].TicksPerBar;
                _offBar += (now - _gridStart) % bar == 0 ? 0 : 1;
            }

            Enter(section, now);
            _section = section;
        }

        _gridStart = score.Clock.Start;
    }

    private void Enter(string section, long now)
    {
        if (section is BossSections.Phase1 or BossSections.Phase1Loop or BossSections.Percussion)
        {
            _phase1Sections++;
        }
        else if (section == BossSections.Drop)
        {
            _phase2 = now;
        }
        else if (section == BossSections.Phase2)
        {
            _phase2Loop = now;
        }
    }

    /// <summary>What the fight was like up to <paramref name="now"/>; null if it never began.</summary>
    public BossFightTimes? Result(long now)
    {
        if (_start is not { } start)
        {
            return null;
        }

        var end = _end ?? now;
        var piece = MusicPieces.InRun[MusicTrack.BossFight];
        long pass = piece.Section(BossSections.Phase2).Bars * piece.TicksPerBar;
        var passes = _phase2Loop is { } loop ? (int)((end - loop + pass - 1) / pass) : 0;
        return new BossFightTimes(
            _end is not null, end - start, _phase2 - start, _columns, _columns - _standing, _columnsGone - start, _phase1Sections, passes, _changes, _offBar);
    }
}
