using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The healing signs of the crypt warden's ring (issue #1608), over the real ticks of a world: the signs read the events of
/// every tick and then tick, as the game does it.
/// </summary>
public class CryptWardenHealSignsTests
{
    private static readonly CryptWardenBalance Values = Balance.Default.CryptWarden;
    private static readonly int IntervalTicks = SimulationClock.SecondsToTicks(Values.RingInterval);
    private static readonly int WindUpTicks = SimulationClock.SecondsToTicks(Values.RingWindUpTime);

    // Only the ring: the blow never starts (tiny reach), the warden hardly moves, the ghoul does no harm.
    private static readonly Balance RingOnly = Balance.Default with
    {
        CryptWarden = Values with { AttackReach = 0.1f, HitReach = 0.1f, Speed = 0.01f },
        Ghoul = Balance.Default.Ghoul with { AttackDamage = 0 },
    };

    // A world with a player, a warden and one hurt ghoul in its ring; the signs read along.
    private sealed class Hall
    {
        public Hall(int ghoulHurtBy = 40)
        {
            var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 14).Select(row => row == 2 ? "...P..." : ".......")))
                .WithEnemies([(3, 6)], [], null, [(3, 7)]);
            World = new GameWorld(level, 0, RingOnly);
            World.Player.PlaceAt(Warden.Position - new Vector3(0f, 0f, Values.RingRadius - 0.1f));
            Ghoul.TakeDamage(ghoulHurtBy, []);
        }

        public GameWorld World { get; }

        public CryptWardenHealSigns Signs { get; } = new();

        public Ghoul Ghoul => World.Ghouls[0];

        public CryptWarden Warden => World.CryptWardens[0];

        public void Step()
        {
            World.Tick(PlayerInput.None);
            foreach (var gameEvent in World.Events)
            {
                Signs.OnEvent(gameEvent);
            }

            Signs.Tick(World);
        }

        // Steps until the ring has gone out.
        public void RunUntilRelease()
        {
            for (var step = 0; step < IntervalTicks + (2 * WindUpTicks); step++)
            {
                Step();
                if (World.Events.Any(e => e is CryptWardenRingReleased))
                {
                    return;
                }

                Assert.Equal(0, Signs.Count);
            }

            throw new InvalidOperationException("No ring went out.");
        }

        public HealParticle[] Shown() => [.. Signs.Particles(Vector3.UnitX)];

        // The middle one of the crosses of a sign stands straight over its enemy; before it rises, the first one.
        public Vector3 CrossOver() => Shown().First(particle => particle.IsCross).Centre;
    }

    [Fact]
    public void A_healed_enemy_gets_its_sign_when_the_wave_of_light_reaches_it_and_loses_it_when_the_sign_is_over()
    {
        var hall = new Hall();
        hall.RunUntilRelease();
        Assert.Equal(1, hall.Signs.Count);
        var distance = Vector2.Distance(
            new(hall.Ghoul.Position.X, hall.Ghoul.Position.Z), new(hall.Warden.Position.X, hall.Warden.Position.Z));
        var arrival = (int)MathF.Round(Math.Min(1f, distance / Values.RingRadius) * CryptWardenRingWave.SpreadTicks);
        Assert.InRange(arrival, 2, CryptWardenRingWave.SpreadTicks);

        for (var tick = 1; tick < arrival; tick++)
        {
            hall.Step();
        }

        Assert.Empty(hall.Shown());
        hall.Step();
        Assert.Single(hall.Shown(), particle => particle.IsCross);

        for (var tick = 1; tick < CryptWardenHealSigns.LifeTicks; tick++)
        {
            hall.Step();
        }

        Assert.Equal(1, hall.Signs.Count);
        hall.Step();
        Assert.Equal(0, hall.Signs.Count);
    }

    [Fact]
    public void An_enemy_at_full_health_gets_no_sign()
    {
        var hall = new Hall(ghoulHurtBy: 0);
        hall.RunUntilRelease();
        hall.Step();

        Assert.Equal(hall.Ghoul.MaxHealth, hall.Ghoul.Health);
        Assert.Equal(0, hall.Signs.Count);
    }

    [Fact]
    public void The_sign_goes_with_its_enemy_when_it_moves_and_stays_with_it_when_it_dies()
    {
        var hall = new Hall();
        hall.RunUntilRelease();
        for (var tick = 0; tick < CryptWardenRingWave.SpreadTicks; tick++)
        {
            hall.Step();
        }

        var before = hall.Ghoul.ShownPosition;
        ((IEnemy)hall.Ghoul).PlaceAt(before + new Vector3(1.5f, 0f, 0f));
        hall.Step();
        Assert.True(Vector3.Distance(before, hall.Ghoul.ShownPosition) > 1f, "The ghoul did not move.");
        AssertOver(hall);

        hall.Ghoul.TakeDamage(hall.Ghoul.Health, []);
        hall.Step();

        Assert.True(hall.Ghoul.IsDead);
        Assert.Equal(1, hall.Signs.Count);
        AssertOver(hall);

        // An enemy that is gone altogether leaves the sign where it was.
        var last = hall.CrossOver();
        hall.Signs.Tick([], hall.World.CryptWardens);
        Assert.InRange(Vector2.Distance(new(last.X, last.Z), new(hall.CrossOver().X, hall.CrossOver().Z)), 0f, 0.5f);
    }

    // The crosses stand over the enemy: at most one step of their row to the side, over its head.
    private static void AssertOver(Hall hall)
    {
        var foot = hall.Ghoul.ShownPosition;
        var crosses = hall.Shown().Where(particle => particle.IsCross).ToArray();
        Assert.NotEmpty(crosses);
        Assert.All(crosses, cross =>
        {
            Assert.InRange(cross.Centre.X - foot.X, -0.23f, 0.23f);
            Assert.InRange(cross.Centre.Z - foot.Z, -0.001f, 0.001f);
            Assert.True(cross.Centre.Y >= foot.Y + hall.Ghoul.Body.Height, $"A cross inside the enemy, {cross.Centre}.");
        });
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(2.2f)]
    public void Three_crosses_rise_one_after_the_other_and_the_sparks_run_from_the_floor_to_the_chest(float height)
    {
        var foot = new Vector3(3f, 1f, 5f);
        HealParticle[] At(int age) => [.. CryptWardenHealSigns.Particles(age, foot, height, Vector3.UnitZ)];

        Assert.Empty(At(-1));
        Assert.Empty(At(CryptWardenHealSigns.LifeTicks));
        var start = Assert.Single(At(0));
        Assert.Equal(new HealParticle(foot + new Vector3(0f, height + CryptWardenHealSigns.CrossOverHead, -0.22f), CryptWardenHealSigns.CrossSize, HealShade.Pale, IsCross: true), start);
        Assert.Equal(3, At(20).Count(particle => particle.IsCross));
        Assert.True(At(20).First(particle => particle.IsCross).Centre.Y > start.Centre.Y);
        Assert.Equal(HealShade.Middle, At(30).First(particle => particle.IsCross).Shade);

        var sparks = At(12).Where(particle => !particle.IsCross).ToArray();
        Assert.NotEmpty(sparks);
        Assert.All(sparks, spark =>
        {
            Assert.InRange(spark.Centre.Y, foot.Y, foot.Y + (height * CryptWardenHealSigns.SparkGoalShare));
            Assert.InRange(Vector2.Distance(new(spark.Centre.X, spark.Centre.Z), new(foot.X, foot.Z)), 0f, CryptWardenHealSigns.SparkCircle);
        });
        Assert.DoesNotContain(At(34), particle => !particle.IsCross);
    }
}
