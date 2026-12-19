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
        public Scene(Level level, float bystanderSide, bool through = false)
        {
            Level = level;
            Wear = through ? new ColumnWear(Balance.Default.Columns.HitsToBreak) : null;
            Target = new Player(level, new Random(0), balance: StraightCharge);
            Bystander = new Player(level, new Random(2), balance: StraightCharge);
            Gorm = new Gorm(9, Target.Position + new Vector3(0f, 0f, 16f), new Random(1), -Vector3.UnitZ, StraightCharge);
            // At the height of his body when he stands against the wall, off his line.
            Bystander.PlaceAt(new Vector3(Target.Position.X + bystanderSide, Target.Position.Y, BodySizes.Gorm.Radius));
            Gorm.TakeDamage(StraightCharge.Gorm.MaxHealth / 2, Events);
            Gorm.BeginPhase2(Events);
            Run(SimulationClock.SecondsToTicks(StraightCharge.Gorm.RoarTime), PlayerInput.None);
        }

        public Level Level { get; }

        public ColumnWear? Wear { get; }

        public Player Target { get; }

        public Player Bystander { get; }

        public Gorm Gorm { get; }

        public List<GameEvent> Events { get; } = [];

        /// <summary>The largest radius the crash wave was seen at, 0 if there never was one.</summary>
        public float WidestWave { get; private set; }

        public void Tick(PlayerInput targetInput)
        {
            Target.Tick(targetInput);
            Bystander.Tick(PlayerInput.None);
            var events = new List<GameEvent>();
            Gorm.Act(Level, [Target, Bystander], [Target.Body, Bystander.Body], events, columns: Wear);
            Events.AddRange(events);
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
