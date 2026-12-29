using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// The sounds of the crossbow skeleton and of the death of the crypt warden (issue #1559), over the real ticks of a world as
/// the game runs them: the world ticks, the held blows read it, the sounds are picked from what they let through.
/// </summary>
public class CrossbowSkeletonSoundTests
{
    private const string Spanning = "skelett-ansage.wav";
    private const string Shot = "skelett-schuss.wav";
    private const string Hurt = "skelett-treffer-";
    private const string Step = "skelett-schritt-";
    private const string Flee = "skelett-flucht.wav";
    private const string Death = "skelett-tod.wav";
    private const string WardenDeath = "waechter-tod.wav";

    private static readonly int WindUpTicks = SimulationClock.SecondsToTicks(Balance.Default.CrossbowSkeleton.WindUpTime);

    // The weapon of a blow of blade or axe is seen to arrive so long after the swing.
    private const float ImpactSeconds = 0.15f;

    private static readonly int LongStun = 3 * SimulationClock.TicksPerSecond;

    private static readonly PlayerInput Strike = PlayerInput.None with { Melee = true };

    // The player in the middle looking along +Z; skeletons and wardens some cells of 2 m ahead of him.
    private sealed class Hall
    {
        private readonly SoundCues _cues = new(1);
        private readonly HeldBlows _blows;

        public Hall((int X, int Z)[] skeletons, (int X, int Z)[]? wardens = null, bool mortal = false)
        {
            var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 17).Select(z => z == 8 ? "........P........" : new string('.', 17))))
                .WithEnemies([], [], null, wardens ?? [], skeletons);
            World = new GameWorld(level, 1, Balance.Default) { PlayersCannotDie = !mortal };
            _blows = new HeldBlows(World.Player.Id);
        }

        public GameWorld World { get; }

        public int Tick { get; private set; }

        public List<(int Tick, GameEvent Event)> Events { get; } = [];   // as the world makes them

        public List<(int Tick, GameEvent Event)> Arrived { get; } = [];  // as this player hears them

        public List<(int Tick, SoundCue Cue)> Cues { get; } = [];

        public CrossbowSkeleton Skeleton(int index = 0) => World.CrossbowSkeletons[index];

        public void Run(PlayerInput input, int ticks = 1)
        {
            for (var step = 0; step < ticks; step++)
            {
                var targets = World.CrossbowSkeletons.Where(skeleton => !skeleton.IsDead).Select(skeleton => skeleton.Position)
                    .Concat(World.CryptWardens.Where(warden => !warden.IsDead).Select(warden => warden.Position)).ToList();
                if (targets.Count > 0)
                {
                    PhotoStudio.Face(World.Player, targets[0] + new Vector3(0f, 1f, 0f));
                }

                World.Tick(input);
                Tick++;
                _blows.Read(World, ImpactSeconds);
                Events.AddRange(World.Events.Select(e => (Tick, e)));
                Arrived.AddRange(_blows.Heard.Select(e => (Tick, e)));
                Cues.AddRange(_cues.For(World, _blows, SoundPack.Default, SoundListener.Of(World.Player)).Select(cue => (Tick, cue)));
            }
        }

        public void RunUntil(Func<bool> done, PlayerInput? input = null, int most = 900)
        {
            for (var step = 0; step < most && !done(); step++)
            {
                Run(input ?? PlayerInput.None);
            }

            Assert.True(done(), "It never happened.");
        }

        public void RunUntilEvent<T>(PlayerInput? input = null) where T : GameEvent
        {
            var before = Events.Count(e => e.Event is T);
            RunUntil(() => Events.Count(e => e.Event is T) > before, input);
        }

        public int[] TicksOf<T>() where T : GameEvent => [.. Events.Where(e => e.Event is T).Select(e => e.Tick)];

        public int[] ArrivalsOf<T>() where T : GameEvent => [.. Arrived.Where(e => e.Event is T).Select(e => e.Tick)];

        public List<(int Tick, SoundCue Cue)> Started(string file) =>
            [.. Cues.Where(h => !h.Cue.Stop && h.Cue.File.StartsWith(file, StringComparison.Ordinal))];

        public List<(int Tick, SoundCue Cue)> Stopped(string file) => [.. Cues.Where(h => h.Cue.Stop && h.Cue.File == file)];

        public int[] TicksStarted(string file) => [.. Started(file).Select(h => h.Tick)];

        public IReadOnlyList<string> Held => _cues.PlayingChargeFiles;

        public IReadOnlyList<SoundCue> NewRun() => _cues.StopCharges();
    }

    private static Hall OneSkeleton(bool mortal = false) => new([(8, 12)], mortal: mortal);

    // One skeleton in the middle of its spanning.
    private static Hall Spanned(bool mortal = false)
    {
        var hall = OneSkeleton(mortal);
        hall.RunUntilEvent<CrossbowSkeletonWindUp>();
        hall.Run(PlayerInput.None, 20);
        Assert.Equal(CrossbowSkeletonState.Announcing, hall.Skeleton().State);
        Assert.Empty(hall.Stopped(Spanning));
        return hall;
    }

    // The one sound that spans ends in the tick `at`, faded, on the voice it began on.
    private static void AssertFadedOut(Hall hall, int at)
    {
        var (tick, stop) = Assert.Single(hall.Stopped(Spanning));
        var start = hall.Started(Spanning)[^1].Cue;
        Assert.Equal(at, tick);
        Assert.Equal((start.Voice, start.Volume), (stop.Voice, stop.Volume));
        Assert.Equal(CrossbowSkeletonSpanning.FadeSeconds, stop.FadeSeconds);
        Assert.DoesNotContain(Spanning, hall.Held);
    }

    [Fact]
    public void The_spanning_sounds_when_the_skeleton_begins_and_the_shot_the_wind_up_time_later()
    {
        var hall = OneSkeleton();

        hall.Run(PlayerInput.None, 600);

        Assert.True(hall.TicksOf<CrossbowSkeletonShot>().Length >= 2);
        Assert.Equal(hall.TicksOf<CrossbowSkeletonWindUp>(), hall.TicksStarted(Spanning));
        Assert.Equal(hall.TicksOf<CrossbowSkeletonShot>(), hall.TicksStarted(Shot));
        Assert.All(hall.TicksStarted(Shot).Zip(hall.TicksStarted(Spanning)), pair => Assert.Equal(WindUpTicks, pair.First - pair.Second));
        Assert.Empty(hall.Stopped(Spanning));   // a shot leaves the sound to ring out
        Assert.All(hall.Started(Spanning), h => Assert.InRange(h.Cue.Volume, 0.01f, SoundBoard.RestVolume));
    }

    [Fact]
    public void The_peak_of_the_spanning_falls_on_the_shot()
    {
        var wav = GrateSoundTests.ReadWav(Path.Combine(RepositoryFiles.Find("assets/audio"), Spanning));
        var window = wav.SampleRate / 50;   // 20 ms

        var loudest = Enumerable.Range(0, wav.Samples.Length / window)
            .MaxBy(i => wav.Samples.Skip(i * window).Take(window).Sum(sample => (double)sample * sample));

        var tick = (loudest + 0.5f) * window / wav.SampleRate * SimulationClock.TicksPerSecond;
        Assert.InRange(tick, WindUpTicks - 3, WindUpTicks + 3);
    }

    [Fact]
    public void The_spanning_stands_with_the_world_until_the_shot()
    {
        var hall = OneSkeleton();
        hall.RunUntilEvent<CrossbowSkeletonWindUp>();

        Assert.Contains(Spanning, hall.Held);
        hall.RunUntilEvent<CrossbowSkeletonShot>();
        Assert.DoesNotContain(Spanning, hall.Held);
    }

    [Fact]
    public void A_player_who_comes_under_the_safe_distance_fades_the_spanning_out()
    {
        var hall = Spanned();

        hall.World.Player.PlaceAt(hall.Skeleton().Position - new Vector3(0f, 0f, 3f));
        hall.RunUntilEvent<CrossbowSkeletonBrokeOff>();

        AssertFadedOut(hall, hall.TicksOf<CrossbowSkeletonBrokeOff>().Single());
        hall.Run(PlayerInput.None, WindUpTicks);
        Assert.Empty(hall.TicksStarted(Shot));
    }

    [Fact]
    public void A_stun_fades_the_spanning_out()
    {
        var hall = Spanned();

        hall.Skeleton().Status.Apply(StatusKind.Stun, LongStun, 0);
        hall.Run(PlayerInput.None);

        AssertFadedOut(hall, hall.TicksOf<CrossbowSkeletonBrokeOff>().Single());
        Assert.Equal(hall.Tick, hall.TicksOf<CrossbowSkeletonBrokeOff>().Single());
    }

    [Fact]
    public void A_counter_fades_the_spanning_out_in_the_tick_of_the_blow()
    {
        var hall = OneSkeleton();
        hall.World.Player.EquipMelee(WeaponKind.SilverBlade);
        hall.RunUntilEvent<CrossbowSkeletonWindUp>(Strike);   // the blade is charged while it spans
        var window = SimulationClock.SecondsToTicks(Balance.Default.Counter.Window);
        hall.Run(Strike, WindUpTicks - window);
        hall.Skeleton().PlaceAt(hall.World.Player.Position + new Vector3(0f, 0f, 1.5f));

        hall.Run(PlayerInput.None);

        Assert.Contains(hall.Events, e => e.Tick == hall.Tick && e.Event is EnemyCountered);
        AssertFadedOut(hall, hall.Tick);
    }

    [Fact]
    public void A_missile_that_kills_a_spanning_skeleton_fades_the_spanning_out()
    {
        var hall = Spanned();
        hall.Skeleton().TakeDamage(hall.Skeleton().Health - 1, []);

        hall.RunUntilEvent<CrossbowSkeletonDied>(PlayerInput.None with { Shoot = true });

        Assert.Empty(hall.TicksOf<CrossbowSkeletonBrokeOff>());
        AssertFadedOut(hall, hall.TicksOf<CrossbowSkeletonDied>().Single());
    }

    [Fact]
    public void A_dead_target_fades_the_spanning_out()
    {
        var hall = Spanned(mortal: true);

        hall.World.Player.TakeDamage(hall.World.Player.Health, []);
        hall.RunUntilEvent<CrossbowSkeletonBrokeOff>();

        AssertFadedOut(hall, hall.TicksOf<CrossbowSkeletonBrokeOff>().Single());
    }

    [Fact]
    public void A_new_run_fades_the_spanning_out()
    {
        var hall = Spanned();
        var start = hall.Started(Spanning).Single().Cue;

        var stop = Assert.Single(hall.NewRun(), cue => cue.File == Spanning);

        Assert.True(stop.Stop);
        Assert.Equal((start.Voice, start.Volume, CrossbowSkeletonSpanning.FadeSeconds), (stop.Voice, stop.Volume, stop.FadeSeconds));
        Assert.DoesNotContain(hall.NewRun(), cue => cue.File == Spanning);
    }

    [Fact]
    public void Two_skeletons_spanning_one_after_the_other_have_a_voice_each_and_end_alone()
    {
        var hall = new Hall([(7, 12), (10, 12)]);
        hall.Skeleton(1).Status.Apply(StatusKind.Stun, SimulationClock.TicksPerSecond / 2, 0);
        hall.RunUntil(() => hall.TicksOf<CrossbowSkeletonWindUp>().Length == 2);
        var starts = hall.Started(Spanning);
        Assert.Equal(2, starts.Count);
        Assert.True(starts[0].Tick < starts[1].Tick);
        Assert.NotEqual(starts[0].Cue.Voice, starts[1].Cue.Voice);

        hall.Skeleton(0).Status.Apply(StatusKind.Stun, LongStun, 0);
        hall.Run(PlayerInput.None);

        var (tick, stop) = Assert.Single(hall.Stopped(Spanning));
        Assert.Equal((hall.Tick, starts[0].Cue.Voice), (tick, stop.Voice));
        Assert.Contains(Spanning, hall.Held);   // the other one spans on
        hall.RunUntilEvent<CrossbowSkeletonShot>();
        Assert.Single(hall.Stopped(Spanning));
        Assert.DoesNotContain(Spanning, hall.Held);
    }

    [Fact]
    public void Two_skeletons_of_one_tick_share_a_voice_that_ends_with_the_last_of_them()
    {
        // Near and far: their bolts have to land apart (issue #1403), else the second would wait with its spanning.
        var hall = new Hall([(7, 11), (8, 14)]);
        hall.RunUntilEvent<CrossbowSkeletonWindUp>();
        Assert.Equal(2, hall.TicksOf<CrossbowSkeletonWindUp>().Length);
        Assert.Single(hall.Started(Spanning));

        hall.Skeleton(0).Status.Apply(StatusKind.Stun, LongStun, 0);
        hall.Run(PlayerInput.None);
        Assert.Empty(hall.Stopped(Spanning));

        hall.Skeleton(1).Status.Apply(StatusKind.Stun, LongStun, 0);
        hall.Run(PlayerInput.None);
        AssertFadedOut(hall, hall.Tick);
    }

    [Fact]
    public void With_every_voice_taken_the_oldest_spanning_makes_way()
    {
        var cues = new SoundCues(1);
        var voices = Enumerable.Range(1, SoundVoices.Of(SoundKind.CrossbowSkeletonWindUp) + 1)
            .Select(id => cues.For([new CrossbowSkeletonWindUp(id)], SoundPack.Default).Single().Voice)
            .ToList();

        Assert.Equal(voices.Count - 1, voices.Distinct().Count());
        Assert.Equal(voices[0], voices[^1]);
        Assert.Empty(cues.For([new CrossbowSkeletonBrokeOff(1)], SoundPack.Default));   // its sound is gone already
        Assert.Equal(voices[1], cues.For([new CrossbowSkeletonBrokeOff(2)], SoundPack.Default).Single().Voice);
    }

    [Fact]
    public void A_skeleton_that_turns_to_run_cries_once_and_is_heard_step_by_step()
    {
        var hall = OneSkeleton();
        hall.RunUntilEvent<CrossbowSkeletonWindUp>();
        hall.World.Player.PlaceAt(hall.Skeleton().Position - new Vector3(0f, 0f, 3f));

        hall.RunUntilEvent<CrossbowSkeletonTurnedToFlee>();
        hall.RunUntil(() => hall.Skeleton().State != CrossbowSkeletonState.Evading);   // until it is far enough away

        var turned = Assert.Single(hall.TicksOf<CrossbowSkeletonTurnedToFlee>());
        Assert.Equal([turned], hall.TicksStarted(Flee));
        Assert.True(hall.TicksOf<CrossbowSkeletonStepped>().Length >= 3);
        Assert.Equal(hall.TicksOf<CrossbowSkeletonStepped>(), hall.TicksStarted(Step));
        var files = hall.Started(Step).Select(h => h.Cue.File).ToList();
        Assert.True(files.Distinct().Count() > 1);                              // the variants take turns,
        Assert.All(files.Zip(files.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));   // never the same twice
    }

    // Cornered, it turns to flee again and again (issue #1559, test of PR #1776): it is heard at most every two seconds.
    [Theory]
    [InlineData(119, false)]
    [InlineData(120, true)]
    public void A_flight_soon_after_the_last_one_is_not_heard(int after, bool heard)
    {
        var hall = OneSkeleton();
        hall.RunUntil(() => hall.Skeleton().State == CrossbowSkeletonState.Ready);
        var first = Frighten(hall);
        LetGo(hall);
        var second = Frighten(hall);
        LetGo(hall);
        Assert.InRange(second - first, 1, 119);
        Assert.Equal([first], hall.TicksStarted(Flee));

        hall.Run(PlayerInput.None, first + after - 1 - hall.Tick);
        var third = Frighten(hall);

        Assert.Equal(first + after, third);
        Assert.Equal([first, second, third], hall.TicksOf<CrossbowSkeletonTurnedToFlee>());   // it flees as ever
        Assert.Equal(heard ? [first, third] : [first], hall.TicksStarted(Flee));
    }

    [Fact]
    public void Each_skeleton_waits_only_for_itself()
    {
        var hall = new Hall([(4, 12), (12, 12)]);
        hall.RunUntil(() => hall.World.CrossbowSkeletons.All(skeleton => skeleton.State == CrossbowSkeletonState.Ready));

        var first = Frighten(hall, 0);
        var second = Frighten(hall, 1);

        Assert.InRange(second - first, 1, 119);
        Assert.Equal([first, second], hall.TicksStarted(Flee));
    }

    // The player stands right before the skeleton until it turns to flee; the tick in which it does.
    private static int Frighten(Hall hall, int index = 0)
    {
        hall.World.Player.PlaceAt(hall.Skeleton(index).Position - new Vector3(0f, 0f, 3f));
        hall.RunUntilEvent<CrossbowSkeletonTurnedToFlee>();
        return hall.TicksOf<CrossbowSkeletonTurnedToFlee>()[^1];
    }

    // The player is far off again until the skeleton has stopped running.
    private static void LetGo(Hall hall)
    {
        hall.World.Player.PlaceAt(new Vector3(hall.Skeleton().Position.X, 0f, 3f));
        hall.RunUntil(() => hall.Skeleton().State is not (CrossbowSkeletonState.Evading or CrossbowSkeletonState.Cornered));
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.HuntersAxe)]
    public void A_blow_is_heard_on_the_skeleton_when_the_weapon_arrives(WeaponKind weapon)
    {
        var hall = OneSkeleton();
        hall.World.Player.EquipMelee(weapon);
        hall.Skeleton().PlaceAt(hall.World.Player.Position + new Vector3(0f, 0f, 1.5f));

        hall.Run(Strike);
        hall.Run(PlayerInput.None, 60);

        var swung = hall.TicksOf<CrossbowSkeletonHit>().First();
        var arrives = hall.ArrivalsOf<CrossbowSkeletonHit>().First();
        Assert.True(arrives > swung);
        Assert.Equal(hall.ArrivalsOf<CrossbowSkeletonHit>(), hall.TicksStarted(Hurt));
    }

    [Fact]
    public void The_killing_blow_is_heard_as_the_fall_and_not_as_a_hit()
    {
        var hall = OneSkeleton();
        hall.World.Player.EquipMelee(WeaponKind.SilverBlade);
        hall.Skeleton().TakeDamage(hall.Skeleton().Health - 1, []);
        hall.Skeleton().PlaceAt(hall.World.Player.Position + new Vector3(0f, 0f, 1.5f));

        hall.Run(Strike);
        hall.Run(PlayerInput.None, 30);

        var falls = Assert.Single(hall.ArrivalsOf<CrossbowSkeletonDied>());
        Assert.Equal([falls], hall.TicksStarted(Death));
        Assert.Empty(hall.TicksStarted(Hurt));
    }

    [Fact]
    public void Another_skeleton_hit_in_the_tick_of_a_fall_is_still_heard_and_fire_is_not()
    {
        var cues = new SoundCues(1).For(
            [new CrossbowSkeletonHit(1, 5), new CrossbowSkeletonDied(1), new CrossbowSkeletonHit(2, 5)],
            SoundPack.Default);

        Assert.Single(cues, cue => cue.Kind == SoundKind.CrossbowSkeletonHurt);
        Assert.Single(cues, cue => cue.Kind == SoundKind.CrossbowSkeletonDied);
        Assert.Null(SoundBoard.KindFor(new CrossbowSkeletonHit(1, 5) { Kind = DamageKind.Burn }));
    }

    [Fact]
    public void The_fall_of_the_warden_sounds_once_when_its_fall_begins_and_plays_out()
    {
        var hall = new Hall([], wardens: [(8, 9)]);
        var warden = hall.World.CryptWardens[0];
        hall.World.Player.EquipMelee(WeaponKind.SilverBlade);
        warden.TakeDamage(warden.Health - 1, []);

        hall.Run(Strike);
        hall.Run(PlayerInput.None, 130);

        var falls = Assert.Single(hall.ArrivalsOf<CryptWardenDied>());
        Assert.Equal([falls], hall.TicksStarted(WardenDeath));
        Assert.Empty(hall.Stopped(WardenDeath));
        Assert.DoesNotContain(WardenDeath, hall.Held);
    }
}
