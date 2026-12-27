using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// The sounds of the crypt warden's light ring (issue #1608), over the real ticks of a world with two wardens: the sounds are
/// picked from the events of every tick, as the game does it.
/// </summary>
public class CryptWardenRingSoundTests
{
    private const string Announcement = "lichtring-ankuendigung.wav";
    private const string Release = "lichtring-ausloesung.wav";
    private const string Heal = "lichtring-heilung.wav";

    private static readonly CryptWardenBalance Values = Balance.Default.CryptWarden;
    private static readonly int WindUpTicks = SimulationClock.SecondsToTicks(Values.RingWindUpTime);
    private static readonly int IntervalTicks = SimulationClock.SecondsToTicks(Values.RingInterval);
    private static readonly int PeakTicks = SimulationClock.SecondsToTicks(SoundBoard.RingWarningPeakSeconds);
    private static readonly int HealTicks = SoundBoard.FollowUpDelayTicks(SoundKind.CryptWardenRingHeal);

    // Only the ring: the blow never starts (tiny reach), the warden hardly moves. Two rings may overlap here, as they still do
    // when they go for different players; on one player they come one after the other (issue #1403).
    private static readonly Balance RingOnly = Balance.Default with
    {
        CryptWarden = Values with { AttackReach = 0.1f, HitReach = 0.1f, Speed = 0.01f },
        AttackTurns = Balance.Default.AttackTurns with { Gap = 0f },
    };

    // A world with a player and hurt wardens in reach of each other; the cues of every tick, numbered from 1.
    private sealed class Hall
    {
        private readonly SoundCues _cues = new(1);
        private readonly List<GameEvent> _outside = [];

        public Hall(int wardens)
        {
            var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 14).Select(row => row == 4 ? "...P..." : ".......")))
                .WithEnemies([], [], null, [.. new[] { (3, 5), (3, 6) }.Take(wardens)]);
            World = new GameWorld(level, 0, RingOnly);
            foreach (var warden in World.CryptWardens)
            {
                warden.TakeDamage(100, []);
            }
        }

        public GameWorld World { get; }

        public int Tick { get; private set; }

        public List<(int Tick, GameEvent Event)> Events { get; } = [];

        public List<(int Tick, SoundCue Cue)> Heard { get; } = [];

        public CryptWarden Warden(int index) => World.CryptWardens[index];

        // A blow from outside the tick of the world; its events are heard with the next one.
        public void Kill(CryptWarden warden) => warden.TakeDamage(warden.Health, _outside);

        // A missile kills after the wardens have acted: what `killedAtTheEnd` says follows their events of the same tick.
        public void Step(CryptWarden? killedAtTheEnd = null)
        {
            World.Tick(PlayerInput.None);
            Tick++;
            var events = _outside.Concat(World.Events).ToList();
            _outside.Clear();
            killedAtTheEnd?.TakeDamage(killedAtTheEnd.Health, events);
            Events.AddRange(events.Select(e => (Tick, e)));
            Heard.AddRange(_cues.For(events, SoundPack.Pack1).Select(cue => (Tick, cue)));
        }

        public void Steps(int ticks)
        {
            for (var step = 0; step < ticks; step++)
            {
                Step();
            }
        }

        // The tick of the next event of type T of `warden`.
        public int RunUntil<T>(Func<T, bool> which) where T : GameEvent
        {
            for (var step = 0; step < IntervalTicks + (2 * WindUpTicks); step++)
            {
                Step();
                if (Events.Any(e => e.Tick == Tick && e.Event is T of && which(of)))
                {
                    return Tick;
                }
            }

            throw new InvalidOperationException($"No {typeof(T).Name} came.");
        }

        public int RunUntilWindUp(int index = 0) => RunUntil<CryptWardenRingWindUp>(e => e.WardenId == Warden(index).Id);

        public int[] TicksOf(string file, bool stop = false) => [.. Heard.Where(h => h.Cue.File == file && h.Cue.Stop == stop).Select(h => h.Tick)];

        public IReadOnlyList<string> Held => _cues.PlayingChargeFiles;

        public IReadOnlyList<SoundCue> NewRun() => _cues.StopCharges();
    }

    [Fact]
    public void The_announcement_starts_so_that_its_peak_falls_on_the_release_and_release_and_healing_follow_once()
    {
        var hall = new Hall(wardens: 2);

        // The second one holds still for a long while: only the first rings.
        hall.Warden(1).Status.Apply(StatusKind.Stun, IntervalTicks * 3, sourcePlayerId: 1);
        var windUp = hall.RunUntilWindUp();
        var released = hall.RunUntil<CryptWardenRingReleased>(_ => true);
        hall.Steps(HealTicks * 3);

        Assert.Equal(windUp + WindUpTicks, released);
        Assert.Equal([released - PeakTicks], hall.TicksOf(Announcement));
        Assert.Equal([released], hall.TicksOf(Release));
        Assert.Equal([released + HealTicks], hall.TicksOf(Heal));
        Assert.Empty(hall.TicksOf(Announcement, stop: true));
    }

    // The second ring starts while the first one's announcement and healing still wait.
    [Fact]
    public void Of_two_rings_shortly_after_each_other_each_is_announced_goes_out_and_heals()
    {
        const int Later = 20;
        var hall = new Hall(wardens: 2);
        hall.Warden(1).Status.Apply(StatusKind.Stun, Later, sourcePlayerId: 1);

        var first = hall.RunUntil<CryptWardenRingReleased>(e => e.WardenId == hall.Warden(0).Id);
        var second = hall.RunUntil<CryptWardenRingReleased>(e => e.WardenId == hall.Warden(1).Id);
        hall.Steps(HealTicks * 3);

        Assert.InRange(second - first, 1, HealTicks - 1);
        Assert.Equal([first - PeakTicks, second - PeakTicks], hall.TicksOf(Announcement));
        Assert.Equal([first, second], hall.TicksOf(Release));
        Assert.Equal([first + HealTicks, second + HealTicks], hall.TicksOf(Heal));
    }

    [Fact]
    public void Two_rings_in_the_same_tick_are_heard_once_each()
    {
        var hall = new Hall(wardens: 2);

        var released = hall.RunUntil<CryptWardenRingReleased>(_ => true);
        hall.Steps(HealTicks * 3);

        Assert.Equal(2, hall.Events.Count(e => e.Event is CryptWardenRingReleased));
        Assert.Equal([released - PeakTicks], hall.TicksOf(Announcement));
        Assert.Equal([released], hall.TicksOf(Release));
        Assert.Equal([released + HealTicks], hall.TicksOf(Heal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_stun_or_death_during_the_announcement_stops_its_sound_and_no_release_is_heard(bool death)
    {
        var hall = new Hall(wardens: 1);
        hall.RunUntilWindUp();
        hall.Steps(WindUpTicks - PeakTicks + 10);
        Assert.Equal([Announcement], hall.Held);

        if (death)
        {
            hall.Kill(hall.Warden(0));
        }
        else
        {
            hall.Warden(0).Status.Apply(StatusKind.Stun, WindUpTicks * 2, sourcePlayerId: 1);
        }

        hall.Step();
        var broken = hall.Tick;
        hall.Steps(WindUpTicks);

        Assert.Single(hall.TicksOf(Announcement));
        Assert.Equal([broken], hall.TicksOf(Announcement, stop: true));
        Assert.Empty(hall.TicksOf(Release));
        Assert.Empty(hall.Held);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_stun_or_death_before_the_sound_has_started_leaves_it_unheard(bool death)
    {
        var hall = new Hall(wardens: 1);
        hall.RunUntilWindUp();
        hall.Steps(5);

        if (death)
        {
            hall.Kill(hall.Warden(0));
        }
        else
        {
            hall.Warden(0).Status.Apply(StatusKind.Stun, WindUpTicks * 2, sourcePlayerId: 1);
        }

        hall.Steps(WindUpTicks);

        Assert.DoesNotContain(hall.Heard, h => h.Cue.File == Announcement || h.Cue.File == Release);
    }

    // Two that share one sound (same tick): it stands for both, and only when neither announces any more is it stopped.
    [Fact]
    public void A_shared_announcement_rings_on_while_one_of_the_two_still_announces()
    {
        var hall = new Hall(wardens: 2);
        hall.RunUntilWindUp();
        hall.Steps(WindUpTicks - PeakTicks + 10);

        hall.Kill(hall.Warden(0));
        hall.Step();
        Assert.Empty(hall.TicksOf(Announcement, stop: true));

        hall.Kill(hall.Warden(1));
        hall.Step();
        Assert.Equal([hall.Tick], hall.TicksOf(Announcement, stop: true));
    }

    // The later one's sound has taken the voice: breaking off the earlier one must not silence it.
    [Fact]
    public void Breaking_off_the_earlier_of_two_announcements_leaves_the_later_one_ringing()
    {
        const int Later = 20;
        var hall = new Hall(wardens: 2);
        hall.Warden(1).Status.Apply(StatusKind.Stun, Later, sourcePlayerId: 1);
        hall.RunUntilWindUp(index: 1);
        hall.Steps(WindUpTicks - PeakTicks + 5);
        Assert.Equal(2, hall.TicksOf(Announcement).Length);

        hall.Kill(hall.Warden(0));
        hall.Step();
        Assert.Empty(hall.TicksOf(Announcement, stop: true));

        hall.Kill(hall.Warden(1));
        hall.Step();
        Assert.Equal([hall.Tick], hall.TicksOf(Announcement, stop: true));
    }

    // The later one's announcement started the one voice anew: breaking off the later one must not end the earlier one's.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Breaking_off_the_later_of_two_announcements_leaves_the_earlier_one_ringing_until_its_release(bool death)
    {
        const int Later = 20;
        var hall = new Hall(wardens: 2);
        hall.Warden(1).Status.Apply(StatusKind.Stun, Later, sourcePlayerId: 1);
        hall.RunUntilWindUp(index: 1);
        hall.Steps(WindUpTicks - PeakTicks + 5);
        Assert.Equal(2, hall.TicksOf(Announcement).Length);

        if (death)
        {
            hall.Kill(hall.Warden(1));
        }
        else
        {
            hall.Warden(1).Status.Apply(StatusKind.Stun, WindUpTicks * 2, sourcePlayerId: 1);
        }

        hall.Step();
        Assert.Empty(hall.TicksOf(Announcement, stop: true));
        Assert.Equal([Announcement], hall.Held);

        var released = hall.RunUntil<CryptWardenRingReleased>(_ => true);

        Assert.Equal([released], hall.TicksOf(Release));
        Assert.Empty(hall.TicksOf(Announcement, stop: true));
        Assert.Empty(hall.Held);
    }

    [Fact]
    public void A_target_that_dies_during_the_announcement_stops_its_sound_and_no_release_is_heard()
    {
        var hall = new Hall(wardens: 1);
        hall.RunUntilWindUp();
        hall.Steps(WindUpTicks - PeakTicks + 10);
        Assert.Equal([Announcement], hall.Held);

        hall.World.Player.TakeDamage(hall.World.Player.MaxHealth, []);
        hall.Step();
        var broken = hall.Tick;
        hall.Steps(WindUpTicks);

        Assert.Single(hall.Events, e => e.Event is CryptWardenRingBroken);
        Assert.Equal([broken], hall.TicksOf(Announcement, stop: true));
        Assert.Empty(hall.TicksOf(Release));
        Assert.Empty(hall.Held);
    }

    // Two players (online co-op): the target dies and the warden starts its ring anew for the other one in the same tick.
    [Fact]
    public void A_ring_that_breaks_off_and_starts_anew_in_the_same_tick_is_announced_again()
    {
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 9).Select(row => row == 4 ? "....P...." : ".........")));
        var first = new Player(level, new Random(0), balance: RingOnly);
        var second = new Player(level, new Random(1), balance: RingOnly);
        var warden = new CryptWarden(1, first.Position + new Vector3(0f, 0f, 1f), -Vector3.UnitZ, RingOnly);
        second.PlaceAt(first.Position - new Vector3(0f, 0f, 0.5f));
        var cues = new SoundCues(1);
        var heard = new List<SoundCue>();

        List<GameEvent> Step()
        {
            var events = new List<GameEvent>();
            warden.Act(level, [first, second], [], events, null, [warden]);
            warden.Tick(events);
            heard.AddRange(cues.For(events, SoundPack.Pack1));
            return events;
        }

        void RunUntil<T>() where T : GameEvent
        {
            for (var step = 0; step < IntervalTicks + (2 * WindUpTicks); step++)
            {
                if (Step().OfType<T>().Any())
                {
                    return;
                }
            }

            throw new InvalidOperationException($"No {typeof(T).Name} came.");
        }

        RunUntil<CryptWardenRingWindUp>();
        for (var step = 0; step < WindUpTicks - PeakTicks + 10; step++)
        {
            Step();
        }

        first.TakeDamage(first.MaxHealth, []);
        var tick = Step();
        Assert.Single(tick, e => e is CryptWardenRingBroken);
        Assert.Single(tick, e => e is CryptWardenRingWindUp);
        RunUntil<CryptWardenRingReleased>();

        Assert.Equal(2, heard.Count(cue => cue.File == Announcement && !cue.Stop));
        Assert.Single(heard, cue => cue.File == Announcement && cue.Stop);
        Assert.Single(heard, cue => cue.File == Release);
    }

    // A bolt can kill it in the very tick it starts its ring: then nothing is announced.
    [Fact]
    public void A_death_later_in_the_tick_that_starts_the_ring_leaves_it_unheard()
    {
        var start = new Hall(wardens: 1).RunUntilWindUp();
        var hall = new Hall(wardens: 1);
        hall.Steps(start - 1);

        hall.Step(killedAtTheEnd: hall.Warden(0));
        hall.Steps(WindUpTicks);

        Assert.Equal(
            [typeof(CryptWardenRingWindUp), typeof(CryptWardenDied)],
            hall.Events.Where(e => e.Tick == start && e.Event is CryptWardenRingWindUp or CryptWardenDied).Select(e => e.Event.GetType()));
        Assert.DoesNotContain(hall.Heard, h => h.Cue.File == Announcement || h.Cue.File == Release);
    }

    [Fact]
    public void The_announcement_stands_with_the_world_until_its_ring_goes_out_and_then_rings_out()
    {
        var hall = new Hall(wardens: 1);
        hall.RunUntilWindUp();
        Assert.Empty(hall.Held);
        hall.Steps(WindUpTicks - PeakTicks);
        Assert.Equal([Announcement], hall.Held);

        hall.RunUntil<CryptWardenRingReleased>(_ => true);

        Assert.Empty(hall.Held);
        Assert.Empty(hall.TicksOf(Announcement, stop: true));
    }

    [Fact]
    public void A_new_run_stops_the_announcement_and_forgets_what_waits()
    {
        var hall = new Hall(wardens: 1);
        hall.RunUntilWindUp();
        hall.Steps(WindUpTicks - PeakTicks + 3);

        var stopped = hall.NewRun();

        Assert.Contains(stopped, cue => cue.Stop && cue.File == Announcement);
        Assert.Empty(hall.Held);
    }
}
