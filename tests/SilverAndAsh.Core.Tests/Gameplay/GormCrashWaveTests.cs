using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1253: a charge that ends on a wall sends out a small shock wave. Each test runs the real charge tick by tick:
/// the target runs across so he misses, he runs on straight (no turning) into the back wall, and a bystander stands
/// beside the crash.
/// </summary>
public class GormCrashWaveTests
{
    private static readonly GormBalance Values = Balance.Default.Gorm;
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly PlayerInput Across = PlayerInput.None with { Move = new Vector2(1f, 0f) };

    // He runs on his line, only the charge: no hammer, swing or throw, no turning towards a player.
    private static readonly Balance StraightCharge = Tough with
    {
        Gorm = Tough.Gorm with { NearRange = 0f, FarRange = 0f, ChargeTurnRate = 0f },
    };

    // Beside his line, past the reach of his arms, so he does not run into the bystander - but inside the wave.
    private static float Inside => Values.ChargeClubReach + BodySizes.Player.Radius + 0.2f;

    // Beside his line and out of the wave's reach.
    private static float Outside => Values.ChargeCrashRadius + 0.7f;

    private sealed class Scene
    {
        private readonly Player[] _players;

        public Scene(Level level, float bystanderSide, bool through = false, float? otherSide = null)
        {
            Level = level;
            Wear = through ? new ColumnWear(Balance.Default.Columns.HitsToBreak) : null;
            Target = new Player(level, new Random(0), balance: StraightCharge);
            Bystander = new Player(level, new Random(2), balance: StraightCharge) { Id = 1 };
            Gorm = new Gorm(9, Target.Position + new Vector3(0f, 0f, 16f), new Random(1), -Vector3.UnitZ, StraightCharge);
            // At the height of his body when he stands against the wall, off his line.
            Bystander.PlaceAt(new Vector3(Target.Position.X + bystanderSide, Target.Position.Y, BodySizes.Gorm.Radius));
            _players = [Target, Bystander];
            if (otherSide is { } side)
            {
                Other = new Player(level, new Random(3), balance: StraightCharge) { Id = 2 };
                Other.PlaceAt(new Vector3(Target.Position.X + side, Target.Position.Y, BodySizes.Gorm.Radius));
                _players = [Target, Bystander, Other];
            }

            Gorm.TakeDamage(StraightCharge.Gorm.MaxHealth / 2, Events);
            Gorm.BeginPhase2(Events);
            Run(SimulationClock.SecondsToTicks(StraightCharge.Gorm.RoarTime), PlayerInput.None);
        }

        public Level Level { get; }

        public ColumnWear? Wear { get; }

        public Player Target { get; }

        public Player Bystander { get; }

        /// <summary>A second bystander (with an Id of his own), if the scene has one.</summary>
        public Player? Other { get; }

        /// <summary>What the bystander does while the charge goes on (nothing by default).</summary>
        public PlayerInput BystanderInput { get; set; } = PlayerInput.None;

        /// <summary>The tick the scene is at, counted from 0.</summary>
        public int TickNumber { get; private set; }

        public int? CrashedAt { get; private set; }

        /// <summary>The tick the wave first hit the given player, if it did.</summary>
        public int? HitAt(Player player) => _hitAt.GetValueOrDefault(player.Id) is var tick && tick > 0 ? tick : null;

        /// <summary>Where the crash wave started, once there was one.</summary>
        public Vector3? CrashOrigin { get; private set; }

        private readonly Dictionary<int, int> _hitAt = [];

        public Gorm Gorm { get; }

        public List<GameEvent> Events { get; } = [];

        /// <summary>The largest radius the crash wave was seen at, 0 if there never was one.</summary>
        public float WidestWave { get; private set; }

        public void Tick(PlayerInput targetInput)
        {
            Target.Tick(targetInput);
            Bystander.Tick(BystanderInput);
            Other?.Tick(PlayerInput.None);
            var events = new List<GameEvent>();
            Gorm.Act(Level, _players, _players.Select(player => player.Body).ToArray(), events, columns: Wear);
            Events.AddRange(events);
            TickNumber++;
            CrashedAt ??= events.OfType<GormChargeCrashed>().Any() ? TickNumber : null;
            CrashOrigin ??= Gorm.CrashWave?.Origin;
            foreach (var hit in events.OfType<ShockwaveHit>())
            {
                _hitAt.TryAdd(hit.PlayerId, TickNumber);
            }

            WidestWave = MathF.Max(WidestWave, Gorm.CrashWave?.Radius ?? 0f);
        }

        public void Run(int ticks, PlayerInput input)
        {
            for (var tick = 0; tick < ticks; tick++)
            {
                Tick(input);
            }
        }

        /// <summary>Until his charge starts, then through it (the target running across) and the whole winded rest.</summary>
        public void ThroughTheCharge()
        {
            for (var tick = 0; tick < 10 * Second && Gorm.State != GormState.Charging; tick++)
            {
                Tick(PlayerInput.None);
            }

            Assert.Equal(GormState.Charging, Gorm.State);
            for (var tick = 0; tick < 10 * Second && Gorm.State == GormState.Charging; tick++)
            {
                Tick(Across);
            }

            Assert.Equal(GormState.Recovering, Gorm.State);
            Run(Second, PlayerInput.None);
        }

        public int WavesHitting(Player player) => Events.OfType<ShockwaveHit>().Count(hit => hit.PlayerId == player.Id);
    }

    // The back wall is 3 rows behind the player, so the run (16 m to the player) ends there; 15 cells wide.
    private static Level WallHall(int depth = 25, int row = 3)
    {
        var rows = Enumerable.Range(0, depth).Select(z => new string(Enumerable.Range(0, 15).Select(x => (x, z) == (7, row) ? 'P' : '.').ToArray()));
        return LevelParser.Parse(string.Join('\n', rows));
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void A_crash_into_the_wall_hurts_a_player_inside_the_waves_reach_once(float sign)
    {
        Assert.True(Inside < Values.ChargeCrashRadius, "The test's 'inside' must lie inside the wave.");
        var scene = new Scene(WallHall(), sign * Inside);
        var health = scene.Bystander.Health;

        scene.ThroughTheCharge();

        Assert.Single(scene.Events.OfType<GormChargeCrashed>());
        Assert.False(scene.Events.Any(e => e is GormChargeHit), "He must not have run into anyone - the wave does the harm.");
        Assert.Equal(1, scene.WavesHitting(scene.Bystander));
        Assert.Equal(health - Values.HammerDamage, scene.Bystander.Health);
        Assert.Null(scene.Gorm.CrashWave);
    }

    [Fact]
    public void The_wave_stops_at_its_radius_and_does_not_reach_a_player_outside()
    {
        var scene = new Scene(WallHall(), Outside);
        var health = scene.Bystander.Health;

        scene.ThroughTheCharge();

        Assert.Single(scene.Events.OfType<GormChargeCrashed>());
        // It is seen growing up to the last tick before it dies at its radius.
        Assert.InRange(scene.WidestWave, Values.ChargeCrashRadius - (Values.ShockwaveSpeed * SimulationClock.SecondsPerTick), Values.ChargeCrashRadius);
        Assert.Equal(0, scene.WavesHitting(scene.Bystander));
        Assert.Equal(health, scene.Bystander.Health);
    }

    [Fact]
    public void The_wave_hits_just_inside_its_radius_and_spares_a_player_just_outside_it()
    {
        // Two bystanders on his two sides, one a hand's breadth inside the radius, the other a hand's breadth outside it.
        var scene = new Scene(WallHall(), Values.ChargeCrashRadius - 0.1f, otherSide: -(Values.ChargeCrashRadius + 0.15f));

        scene.ThroughTheCharge();

        Assert.NotNull(scene.CrashOrigin);
        Assert.InRange(EnemySteering.FlatDistance(scene.CrashOrigin!.Value, scene.Bystander.Position), Values.ChargeCrashRadius - 0.2f, Values.ChargeCrashRadius);
        Assert.InRange(EnemySteering.FlatDistance(scene.CrashOrigin!.Value, scene.Other!.Position), Values.ChargeCrashRadius, Values.ChargeCrashRadius + 0.25f);
        Assert.Equal(1, scene.WavesHitting(scene.Bystander));
        Assert.Equal(0, scene.WavesHitting(scene.Other!));
    }

    [Fact]
    public void The_wave_reaches_a_player_when_its_speed_says_it_does()
    {
        var scene = new Scene(WallHall(), Inside);

        scene.ThroughTheCharge();

        var distance = EnemySteering.FlatDistance(scene.CrashOrigin!.Value, scene.Bystander.Position);
        var expected = distance / (Values.ShockwaveSpeed * SimulationClock.SecondsPerTick);
        var ticksAfterCrash = scene.HitAt(scene.Bystander)!.Value - scene.CrashedAt!.Value;
        Assert.InRange(ticksAfterCrash, expected - 1.5f, expected + 1.5f);
    }

    [Fact]
    public void Two_players_beside_the_crash_are_each_hit_once_whatever_their_Ids()
    {
        var scene = new Scene(WallHall(), Inside, otherSide: -Inside);

        scene.ThroughTheCharge();

        Assert.NotEqual(scene.Bystander.Id, scene.Other!.Id);
        Assert.Equal(1, scene.WavesHitting(scene.Bystander));
        Assert.Equal(1, scene.WavesHitting(scene.Other!));
    }

    [Fact]
    public void A_column_beside_the_crash_covers_the_player_behind_it_but_not_the_one_on_the_open_side()
    {
        // The column stands between the crash and the bystander (+X side); the other bystander (-X side) is in the open.
        var level = WallHall();
        var probe = new Player(level, new Random(0));
        var column = new Column(probe.Position.X + 1.5f, BodySizes.Gorm.Radius);
        var scene = new Scene(level.WithColumns([column]), Inside, otherSide: -Inside);

        scene.ThroughTheCharge();

        Assert.Single(scene.Events.OfType<GormChargeCrashed>());
        Assert.Equal(0, scene.WavesHitting(scene.Bystander));
        Assert.Equal(1, scene.WavesHitting(scene.Other!));
    }

    [Fact]
    public void A_player_in_the_air_when_the_wave_passes_is_not_hurt()
    {
        var scene = new Scene(WallHall(), Inside);
        var health = scene.Bystander.Health;
        for (var tick = 0; tick < 10 * Second && scene.Gorm.State != GormState.Charging; tick++)
        {
            scene.Tick(PlayerInput.None);
        }

        for (var tick = 0; tick < 10 * Second && scene.Gorm.State == GormState.Charging; tick++)
        {
            scene.Tick(Across);
        }

        // The crash has happened and the wave starts to run: the bystander jumps now, holds the button a moment and lands.
        Assert.NotNull(scene.CrashedAt);
        var highest = 0f;
        for (var tick = 0; tick < Second; tick++)
        {
            scene.BystanderInput = PlayerInput.None with { Jump = tick < 8 };
            scene.Tick(PlayerInput.None);
            highest = MathF.Max(highest, scene.Bystander.Position.Y - scene.Level.CellAt(scene.Bystander.Position).FloorHeight);
        }

        Assert.Single(scene.Events.OfType<GormChargeCrashed>());
        Assert.True(highest > Values.ShockwaveHeight, "The player must have been up in the air.");
        Assert.Equal(0, scene.WavesHitting(scene.Bystander));
        Assert.Equal(health, scene.Bystander.Health);
    }

    [Fact]
    public void Running_out_of_breath_without_a_wall_sends_out_no_wave()
    {
        // A hall long enough for the whole run: he stops by himself.
        var scene = new Scene(WallHall(depth: 70, row: 40), Inside);

        scene.ThroughTheCharge();

        Assert.Equal(GormChargeEnding.RanOut, scene.Gorm.ChargeEnding);
        Assert.DoesNotContain(scene.Events, e => e is GormChargeCrashed or ShockwaveHit);
        Assert.Equal(0f, scene.WidestWave);
    }

    [Fact]
    public void A_column_he_breaks_on_his_run_sends_out_no_wave()
    {
        // A column on his line: in a world it breaks under him and he runs on (issue #1232) - no crash, no wave.
        var level = WallHall(depth: 70, row: 40);
        var probe = new Player(level, new Random(0));
        var scene = new Scene(level.WithColumns([new Column(probe.Position.X, probe.Position.Z + 8f)]), Inside, through: true);

        scene.ThroughTheCharge();

        Assert.Contains(scene.Events, e => e is ColumnBroke);
        Assert.DoesNotContain(scene.Events, e => e is GormChargeCrashed or ShockwaveHit);
        Assert.Equal(0f, scene.WidestWave);
    }

    [Fact]
    public void A_second_crash_in_the_same_fight_hits_the_same_player_again()
    {
        // Two real charges, one after the other: the first ends on the back wall (the bystander beside it is hit), the
        // second runs the other way and ends on the far wall - the bystander has meanwhile come to stand beside that crash.
        const int depth = 25;
        var scene = new Scene(WallHall(depth), Inside);
        var health = scene.Bystander.Health;

        scene.ThroughTheCharge();
        Assert.Equal(1, scene.WavesHitting(scene.Bystander));

        // Both players stay about 18 m from him on the open side (the target is the nearer), in his sight (so that he charges the other way, from afar).
        for (var tick = 0; tick < 30 * Second && scene.Gorm.State != GormState.Charging; tick++)
        {
            scene.Target.PlaceAt(new Vector3(scene.Gorm.Position.X, scene.Target.Position.Y, scene.Gorm.Position.Z + 18f));
            scene.Bystander.PlaceAt(new Vector3(scene.Gorm.Position.X + 2f, scene.Bystander.Position.Y, scene.Gorm.Position.Z + 19f));
            scene.Tick(PlayerInput.None);
        }

        Assert.Equal(GormState.Charging, scene.Gorm.State);
        // He runs straight on his line to the far wall: stand beside the place where he will end, inside the wave's reach.
        var gorm = scene.Gorm;
        var endZ = (depth * Level.CellSize) - BodySizes.Gorm.Radius;
        var endX = gorm.Position.X + (gorm.Facing.X / gorm.Facing.Z * (endZ - gorm.Position.Z));
        var side = endX > depth * Level.CellSize / 2f ?  -Inside : Inside;
        scene.Bystander.PlaceAt(new Vector3(endX + side, scene.Bystander.Position.Y, endZ));

        for (var tick = 0; tick < 10 * Second && gorm.State == GormState.Charging; tick++)
        {
            scene.Tick(Across);
        }

        Assert.Equal(2, scene.Events.OfType<GormChargeCrashed>().Count());
        scene.Run(Second, PlayerInput.None);
        Assert.Equal(2, scene.WavesHitting(scene.Bystander));
        Assert.Equal(health - (2 * Values.HammerDamage), scene.Bystander.Health);
    }

    [Fact]
    public void A_charge_that_runs_into_a_player_sends_out_no_wave()
    {
        var scene = new Scene(WallHall(), Outside);
        for (var tick = 0; tick < 10 * Second && scene.Gorm.State != GormState.Recovering; tick++)
        {
            scene.Tick(PlayerInput.None);
        }

        Assert.Contains(scene.Events, e => e is GormChargeHit);
        Assert.DoesNotContain(scene.Events, e => e is GormChargeCrashed);
        Assert.Equal(0f, scene.WidestWave);
    }
}
