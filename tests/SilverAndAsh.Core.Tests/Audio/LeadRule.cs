using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// Steps a <see cref="MusicConductor"/> and checks the lead rule after every step (music architecture, section 6;
/// review of PR #1211): every entry that appears lies at least V ahead of the step, every entry that vanishes or
/// changes before its tick lay at least V ahead of it, and no section shares its tick with another section or a change
/// of piece - it would never sound. For every test that drives the plan; it counts what it saw, so a test can show it
/// proved something.
/// </summary>
internal sealed class LeadRule(MusicConductor conductor)
{
    private List<MusicEntry> _plan = [.. conductor.Plan];

    /// <summary>The conductor under watch.</summary>
    public MusicConductor Conductor => conductor;

    /// <summary>The entries planned so far under watch.</summary>
    public int Added { get; private set; }

    /// <summary>The entries struck out (or changed) before their tick so far under watch.</summary>
    public int Struck { get; private set; }

    /// <summary>One step at <paramref name="now"/>, checked.</summary>
    public MusicScore Step(long now, MusicTrack wanted, params GameEvent[] events) =>
        Check(now, conductor.Step(now, wanted, false, events));

    /// <summary>Steps from <paramref name="from"/> to <paramref name="to"/> (both included) without events, each checked.</summary>
    public MusicScore Steps(long from, long to, MusicTrack wanted)
    {
        var score = Step(from, wanted);
        for (var tick = from + 1; tick <= to; tick++)
        {
            score = Step(tick, wanted);
        }

        return score;
    }

    /// <summary>
    /// Something planned the conductor directly at <paramref name="now"/> (after the step of that tick): checked the same.
    /// </summary>
    public void Planned(long now) => Check(now, null);

    private MusicScore Check(long now, MusicScore? score)
    {
        var lead = conductor.Lead;
        var after = conductor.Plan.ToList();
        foreach (var entry in after.Except(_plan))
        {
            Assert.True(entry.Tick >= now + lead, $"{entry} planned at tick {now}, closer than V.");
            Added++;
        }

        foreach (var entry in _plan.Except(after).Where(entry => entry.Tick > now))
        {
            Assert.True(entry.Tick >= now + lead, $"{entry} struck out or changed at tick {now}, closer than V.");
            Struck++;
        }

        foreach (var section in after.Where(entry => entry.Kind == MusicChangeKind.Section))
        {
            Assert.DoesNotContain(after, other => !ReferenceEquals(other, section) && other.Tick == section.Tick
                && other.Kind is MusicChangeKind.Section or MusicChangeKind.Track);
        }

        _plan = after;
        return score!;
    }
}
