using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The call as a player gets it: rules, pose and choir together (issue #1567), over the real ticks of a world as the game
/// runs them - the world ticks, the held blows read it, pose and sound are taken from what they let through. What breaks a
/// call off is dealt as in the game, too: a charged blow, a stun, a bullet.
/// </summary>
public partial class CryptWardenSummonTests
{
    private const string Choir = "waechter-ruf.wav";

    private static readonly int CallTicks = Ticks(Values.SummonWindUpTime);
    private static readonly int Window = Ticks(Balance.Default.Counter.Window);

    /// <summary>The picture of one tick: the film of a warden, whether its circle is drawn, whether it is seen to fall.</summary>
    private sealed record Shot(int Tick, WardenFilm Film, bool Circle, bool Falls);

    private sealed class Play
    {
        private readonly SoundCues _cues = new(1);
        private readonly CryptWardenReactions _reactions = new();
        private readonly HeldBlows _blows;
        private readonly HitStop _hold;
        private readonly Dictionary<int, List<Shot>> _shots = [];

        public Play(GameWorld world)
        {
            World = world;
            _blows = new HeldBlows(world.Player.Id);
            _hold = new HitStop(world.Player.Id, HitStopSettings.Default);
        }

        public GameWorld World { get; }

        public CryptWarden Warden => World.CryptWardens[0];

        public int Tick { get; private set; }

        public List<(int Tick, GameEvent Event)> Events { get; } = [];

        public List<(int Tick, SoundCue Cue)> Cues { get; } = [];

        public IReadOnlyList<(int Tick, SoundCue Cue)> Started => [.. Cues.Where(heard => heard.Cue.File == Choir && !heard.Cue.Stop)];

        public IReadOnlyList<(int Tick, SoundCue Cue)> Stopped => [.. Cues.Where(heard => heard.Cue.File == Choir && heard.Cue.Stop)];

        public bool ChoirIsHeld => _cues.PlayingChargeFiles.Contains(Choir);

        public IReadOnlyList<SoundCue> NewRun() => _cues.StopCharges();

        public List<Shot> ShotsOf(int index = 0) => _shots[World.CryptWardens[index].Id];

        public int[] TicksOf<T>() where T : GameEvent => [.. Events.Where(seen => seen.Event is T).Select(seen => seen.Tick)];

        /// <summary>One tick and the frame after it; the player looks at the first warden.</summary>
        public void Run(PlayerInput input, int ticks = 1)
        {
            for (var step = 0; step < ticks; step++)
            {
                PhotoStudio.Face(World.Player, Warden.Position + new Vector3(0f, 1f, 0f));
                World.Tick(input);
                Tick++;
                Events.AddRange(World.Events.Select(seen => (Tick, seen)));
                ShowTick();
                Cues.AddRange(_cues.For(World, _blows, SoundPack.Default, SoundListener.Of(World.Player)).Select(cue => (Tick, cue)));
                foreach (var warden in World.CryptWardens)
                {
                    var shot = new Shot(Tick, _reactions.FilmOf(warden), _reactions.ShowsCallCircle(warden), _reactions.SinceDeath(warden.Id) is not null);
                    (_shots.TryGetValue(warden.Id, out var shots) ? shots : _shots[warden.Id] = []).Add(shot);
                }
            }
        }

        public void RunUntil(Func<bool> done, PlayerInput? input = null, int most = 20 * Second)
        {
            for (var step = 0; step < most && !done(); step++)
            {
                Run(input ?? PlayerInput.None);
            }

            Assert.True(done(), "It never happened.");
        }

        /// <summary>Runs until the next event of this kind.</summary>
        public void RunUntilNext<T>(PlayerInput? input = null) where T : GameEvent
        {
            var before = TicksOf<T>().Length;
            RunUntil(() => TicksOf<T>().Length > before, input);
        }

        public void Stun(int index = 0) => Assert.True(World.ApplyStatus(World.CryptWardens[index], StatusKind.Stun, World.Player));

        /// <summary>The player right before the warden, where a blade reaches it.</summary>
        public void StepUp() => World.Player.PlaceAt(Warden.Position - new Vector3(0f, 0f, 1.5f));

        // As RunEvents of the game does it.
        private void ShowTick()
        {
            var player = World.Player;
            var toImpact = HitStop.SecondsToImpact(player.Melee, player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick);
            _blows.Read(World, toImpact);
            foreach (var enemy in _blows.Doomed)
            {
                _hold.Stand(enemy, toImpact);
            }

            foreach (var shown in _blows.Shown)
            {
                _reactions.OnEvent(shown);
            }

            foreach (var seen in World.Events)
            {
                _hold.OnEvent(seen, toImpact);
            }

            _hold.Step(SimulationClock.SecondsPerTick);
            _reactions.Update(_hold);
        }
    }

    private static readonly PlayerInput Charge = PlayerInput.None with { Melee = true };

    /// <summary>A warden so many ticks into its call: 0 is the tick in which it begins.</summary>
    private static Play IntoTheCall(int ticks, PlayerInput? input = null, Balance? balance = null)
    {
        var play = new Play(Hall(balance ?? OnlyCalls));
        play.RunUntilNext<CryptWardenSummonWindUp>(input);
        play.StepUp();
        play.Run(input ?? PlayerInput.None, ticks);
        return play;
    }

    /// <summary>In tick <paramref name="at"/> the choir fades as it began, the pose stops going on, and no ghoul ever comes of it.</summary>
    private static void AssertEndsTogether(Play play, int at)
    {
        var (tick, stop) = Assert.Single(play.Stopped);
        var start = Assert.Single(play.Started).Cue;
        Assert.Equal(at, tick);
        Assert.Equal((start.Voice, start.Volume, 0.25f), (stop.Voice, stop.Volume, stop.FadeSeconds));
        Assert.False(play.ChoirIsHeld);

        var shots = play.ShotsOf();
        Shot In(int when) => shots.Single(shot => shot.Tick == when);
        Assert.True(In(at - 1).Circle, "The circle was gone before the choir.");
        Assert.False(In(at).Circle, "The circle outlasts the choir.");
        Assert.Equal(1f, In(at).Film.CallWeight);
        Assert.Equal(In(at - 1).Film.CallTick, In(at).Film.CallTick);
        Assert.Empty(play.TicksOf<CryptWardenSummoned>());
        Assert.Empty(play.World.Ghouls);
    }

    [Fact]
    public void The_choir_begins_with_the_pose_and_rings_out_when_the_ghouls_rise()
    {
        var play = new Play(Hall(OnlyCalls));
        play.RunUntilNext<CryptWardenSummoned>();
        play.Run(PlayerInput.None, 4 * Second);

        var began = Assert.Single(play.TicksOf<CryptWardenSummonWindUp>());
        var rose = Assert.Single(play.TicksOf<CryptWardenSummoned>());
        var (tick, cue) = Assert.Single(play.Started);
        Assert.Equal(began, tick);
        Assert.Equal(began, play.ShotsOf().First(shot => shot.Film.CallWeight > 0f).Tick);
        Assert.InRange(cue.Volume, 0.01f, SoundBoard.RestVolume);
        Assert.Equal(CallTicks, rose - began);
        Assert.Empty(play.Stopped);
    }

    [Fact]
    public void The_choir_stands_still_with_the_world_until_the_ghouls_rise()
    {
        var play = IntoTheCall(0);

        for (var tick = 0; tick < CallTicks; tick++)
        {
            Assert.True(play.ChoirIsHeld, $"Let go of {tick} ticks into the call.");
            play.Run(PlayerInput.None);
        }

        Assert.Single(play.TicksOf<CryptWardenSummoned>());
        Assert.False(play.ChoirIsHeld);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(60)]
    [InlineData(118)]
    public void A_stun_ends_choir_and_pose_in_the_same_tick(int into)
    {
        var play = IntoTheCall(into);
        play.Stun();
        play.Run(PlayerInput.None, 30);

        AssertEndsTogether(play, Assert.Single(play.TicksOf<CryptWardenSummonBroken>()));
        Assert.Equal(0f, play.ShotsOf()[^1].Film.CallWeight);
    }

    [Fact]
    public void The_death_of_its_target_ends_choir_and_pose_in_the_same_tick()
    {
        var play = IntoTheCall(60);
        play.World.Hurt(play.World.Player, 1_000_000);
        play.Run(PlayerInput.None, 30);

        AssertEndsTogether(play, Assert.Single(play.TicksOf<CryptWardenSummonBroken>()));
    }

    [Fact]
    public void Shot_dead_while_it_calls_it_ends_choir_and_pose_in_the_tick_of_the_bullet()
    {
        var play = IntoTheCall(60);
        play.Warden.TakeDamage(play.Warden.Health - 1, []);
        play.RunUntilNext<CryptWardenDied>(PlayerInput.None with { Shoot = true });
        play.Run(PlayerInput.None, 3 * Second);

        var died = Assert.Single(play.TicksOf<CryptWardenDied>());
        AssertEndsTogether(play, died);
        Assert.Equal(died, play.ShotsOf().First(shot => shot.Falls).Tick);
        Assert.True(play.World.Rooms[0].IsCleared);
    }

    [Fact]
    public void Struck_dead_while_it_calls_it_ends_choir_and_pose_when_the_blade_is_seen_to_arrive()
    {
        var play = IntoTheCall(60);
        play.World.Player.EquipMelee(WeaponKind.SilverBlade);
        play.Warden.TakeDamage(play.Warden.Health - 1, []);
        play.Run(Charge);
        play.RunUntilNext<CryptWardenDied>();
        play.Run(PlayerInput.None, 3 * Second);

        // Issue #1583: the rules let it die in the tick of the swing, the picture and the sound when the point arrives.
        var died = Assert.Single(play.TicksOf<CryptWardenDied>());
        var falls = play.ShotsOf().First(shot => shot.Falls).Tick;
        Assert.InRange(falls - died, 5, 15);
        AssertEndsTogether(play, falls);
    }

    // The window has just opened, and it closes with the call.
    public static TheoryData<int> InTheWindow => [2, Window - 1];

    [Theory]
    [MemberData(nameof(InTheWindow))]
    public void A_counter_ends_choir_and_pose_in_the_tick_of_the_blow_and_a_new_call_waits_for_the_stagger(int intoTheWindow)
    {
        var play = IntoTheCall(CallTicks - Window + intoTheWindow - 1, Charge);
        play.Run(PlayerInput.None);

        var countered = Assert.Single(play.TicksOf<EnemyCountered>());
        Assert.Equal(play.Tick, countered);
        Assert.Equal(countered, Assert.Single(play.TicksOf<CryptWardenSummonBroken>()));
        play.Run(PlayerInput.None, 2);
        AssertEndsTogether(play, countered);

        // It is held for the weapon, flies, staggers - and only then calls anew, with a choir of its own.
        var gaveWay = 0;
        while (play.Started.Count == 1)
        {
            gaveWay += play.Warden.Stagger.IsActive || play.Warden.Knockback.IsActive ? 1 : 0;
            play.Run(PlayerInput.None);
            Assert.True(play.Tick < countered + (5 * Second), "It never called again.");
        }

        Assert.True(gaveWay >= Ticks(Balance.Default.Counter.KnockbackTime + Balance.Default.Stagger.Heavy.Seconds), $"It called again after {gaveWay} ticks.");
        Assert.Equal(play.TicksOf<CryptWardenSummonWindUp>(), play.Started.Select(heard => heard.Tick));
        Assert.NotEqual(play.Started[0].Cue.Voice, play.Started[1].Cue.Voice);
        play.Run(PlayerInput.None, CallTicks);
        Assert.Equal(3, play.World.Ghouls.Count);
    }

    // The last of them is the last tick before the window of the counter.
    public static TheoryData<int> BeforeTheWindow => [1, 50, CallTicks - Window - 1];

    [Theory]
    [MemberData(nameof(BeforeTheWindow))]
    public void A_charged_blow_before_the_window_staggers_it_and_the_call_goes_on(int into)
    {
        // The charge is ready before the call begins.
        var slow = OnlyCalls with { CryptWarden = OnlyCalls.CryptWarden with { SummonInterval = 2f } };
        var play = IntoTheCall(into - 1, Charge, slow);
        play.Run(PlayerInput.None);

        Assert.Equal(play.Tick, Assert.Single(play.TicksOf<EnemyStaggered>()));
        Assert.True(play.Warden.Stagger.IsActive);
        play.Run(PlayerInput.None, CallTicks - into);

        var began = Assert.Single(play.TicksOf<CryptWardenSummonWindUp>());
        Assert.Equal(began + CallTicks, Assert.Single(play.TicksOf<CryptWardenSummoned>()));
        Assert.Equal(3, play.World.Ghouls.Count);
        Assert.Single(play.Started);
        Assert.Empty(play.Stopped);
        Assert.All(play.ShotsOf().Where(shot => shot.Tick > began), shot => Assert.Equal(shot.Tick - began, shot.Film.CallTick, 0.01f));
    }

    [Fact]
    public void A_charged_blow_before_the_call_puts_it_off_and_nothing_is_heard_until_it_begins()
    {
        var slow = OnlyCalls with { CryptWarden = OnlyCalls.CryptWarden with { SummonInterval = 2f } };
        var undisturbed = new Play(Hall(slow));
        undisturbed.RunUntilNext<CryptWardenSummonWindUp>();
        var due = undisturbed.Tick;

        var play = new Play(Hall(slow));
        play.Run(Charge, due - 8);
        play.StepUp();
        play.Run(Charge);
        play.Run(PlayerInput.None);
        Assert.Single(play.TicksOf<EnemyStaggered>());

        while (play.Started.Count == 0)
        {
            play.Run(PlayerInput.None);
            Assert.True(play.Tick < due + (2 * Second), "It never called.");
            Assert.False(play.Started.Count > 0 && play.Warden.Stagger.IsActive, "It is heard while it staggers.");
        }

        Assert.True(play.Tick > due + 5, "The blow did not put it off - the test proves nothing.");
        Assert.Equal(play.Tick, Assert.Single(play.TicksOf<CryptWardenSummonWindUp>()));
        Assert.Equal(play.Tick, play.ShotsOf().First(shot => shot.Film.CallWeight > 0f).Tick);
    }

    [Fact]
    public void A_charged_blow_after_the_call_takes_neither_the_ghouls_nor_the_choir_back()
    {
        var play = IntoTheCall(CallTicks + 20, Charge);
        Assert.Equal(CryptWardenState.Recovering, play.Warden.State);
        play.Run(PlayerInput.None);
        Assert.Single(play.TicksOf<EnemyStaggered>());
        play.Run(PlayerInput.None, 3 * Second);

        Assert.Empty(play.TicksOf<EnemyCountered>());
        Assert.Empty(play.Stopped);
        Assert.Equal(3, play.World.Ghouls.Count(ghoul => !ghoul.IsDead));
    }

    [Theory]
    [InlineData(12f, 14f)]   // on a corner of the grid ...
    [InlineData(11f, 13f)]   // ... and in the middle of a cell
    public void Behind_a_column_it_calls_and_its_ghouls_come_round_the_column_and_strike(float x, float z)
    {
        // Issue #1731: the player leans on the column between him and the warden, where no blow could get at him before.
        var column = new Column(x, z);
        var behind = new Vector3(x, 0f, z - BodySizes.Player.Radius - Column.Radius - 0.02f);
        for (var seed = 1; seed <= 6; seed++)
        {
            var world = Hall(OnlyCalls, seed, furnish: level => level.WithColumns([column]));
            var play = new Play(world);
            play.RunUntilNext<CryptWardenSummonWindUp>();
            play.Warden.PlaceAt(new Vector3(x, 0f, z + 3f));
            world.Player.PlaceAt(behind);
            play.RunUntilNext<CryptWardenSummoned>();

            Assert.Equal(3, world.Ghouls.Count);
            AssertRule(world, world.Ghouls);
            Assert.Single(play.Started);
            Assert.Empty(play.Stopped);

            // At least two of them strike, and none of their blows goes into the column. The third may stand behind one that
            // strikes beside the column and wait there: there is no room to pass, for any ghoul.
            play.Run(PlayerInput.None, 10 * Second);
            var blows = play.Events.Select(seen => seen.Event).OfType<GhoulStruck>().ToList();
            Assert.True(blows.Select(blow => blow.GhoulId).Distinct().Count() >= 2, $"Seed {seed}: {blows.Count} blows of one ghoul.");
            Assert.All(blows, blow => Assert.True(blow.Hit, $"Seed {seed}: ghoul {blow.GhoulId} struck the column."));
        }
    }

    [Fact]
    public void Two_wardens_calling_one_after_the_other_have_a_choir_each_and_only_the_broken_one_ends()
    {
        var play = new Play(Hall(OnlyCalls, wardens: 2));
        play.RunUntil(() => play.World.CryptWardens.All(warden => warden.State == CryptWardenState.Advancing));
        play.Stun(1);
        play.RunUntil(() => play.Started.Count == 2);
        Assert.True(play.Started[0].Tick < play.Started[1].Tick);
        Assert.NotEqual(play.Started[0].Cue.Voice, play.Started[1].Cue.Voice);
        Assert.True(play.World.CryptWardens.All(warden => warden.IsAnnouncingSummon), "They do not call at the same time.");

        play.Stun(0);
        play.Run(PlayerInput.None);

        var (tick, stop) = Assert.Single(play.Stopped);
        Assert.Equal((play.Tick, play.Started[0].Cue.Voice), (tick, stop.Voice));
        Assert.True(play.ChoirIsHeld, "The other one still calls.");
        play.RunUntilNext<CryptWardenSummoned>();
        Assert.Equal(3, play.World.Ghouls.Count);
        Assert.All(play.World.Ghouls, ghoul => Assert.Equal(play.World.CryptWardens[1].Id, ghoul.SummonedBy));
        Assert.Single(play.Stopped);
    }

    [Fact]
    public void Two_wardens_calling_in_one_tick_share_a_choir_that_ends_with_the_last_of_them()
    {
        var play = new Play(Hall(OnlyCalls, wardens: 2));
        play.RunUntilNext<CryptWardenSummonWindUp>();
        Assert.Equal(2, play.TicksOf<CryptWardenSummonWindUp>().Length);
        Assert.Single(play.Started);
        play.Run(PlayerInput.None, 30);

        play.Stun(0);
        play.Run(PlayerInput.None);
        Assert.Empty(play.Stopped);

        play.Stun(1);
        play.Run(PlayerInput.None);
        Assert.Equal(play.Tick, Assert.Single(play.Stopped).Tick);
        Assert.False(play.ChoirIsHeld);
        Assert.Empty(play.World.Ghouls);
    }

    [Fact]
    public void Every_warden_of_a_level_has_a_voice_and_one_is_left_for_a_choir_that_still_rings()
    {
        Assert.True(SoundVoices.Of(SoundKind.CryptWardenSummonWindUp) > Balance.Default.Difficulty.CryptWardensPerLevelMax);
    }

    [Fact]
    public void A_new_run_ends_the_choir()
    {
        var play = IntoTheCall(30);

        var stop = Assert.Single(play.NewRun(), cue => cue.File == Choir);

        Assert.True(stop.Stop);
        Assert.Equal(0.25f, stop.FadeSeconds);
        Assert.False(play.ChoirIsHeld);
    }
}
