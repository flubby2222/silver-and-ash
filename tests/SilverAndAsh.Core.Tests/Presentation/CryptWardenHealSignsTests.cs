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

    // The crosses stand on the head of the enemy: at most one step of their row to the side, over where its shot bodies end.
    private static void AssertOver(Hall hall)
    {
        var head = hall.Ghoul.ShotBodies.MaxBy(shot => shot.Position.Y + shot.Height);
        var top = head.Position.Y + head.Height;
        var size = CryptWardenHealSigns.CrossSizeFor(hall.Ghoul.Body.Radius, hall.Ghoul.Body.Height);
        var crosses = hall.Shown().Where(particle => particle.IsCross).ToArray();
        Assert.NotEmpty(crosses);
        Assert.All(crosses, cross =>
        {
            Assert.Equal(size, cross.Size);
            Assert.InRange(cross.Centre.X - head.Position.X, -(CryptWardenHealSigns.CrossApart * size) - 0.001f, (CryptWardenHealSigns.CrossApart * size) + 0.001f);
            Assert.InRange(cross.Centre.Z - head.Position.Z, -0.001f, 0.001f);
            Assert.InRange(cross.Centre.Y, top, top + size + CryptWardenHealSigns.CrossRise);
        });
    }

    [Theory]
    [InlineData(0.95f, 0.32f)]
    [InlineData(2.2f, 0.48f)]
    public void Three_crosses_rise_one_after_the_other_from_the_head_and_the_sparks_run_from_the_floor_to_the_chest(float headTop, float size)
    {
        var foot = new Vector3(3f, 1f, 5f);
        var ahead = new Vector3(0.33f, 0f, 0f);
        HealParticle[] At(int age) => [.. CryptWardenHealSigns.Particles(age, foot, headTop, ahead, size, Vector3.UnitZ)];

        Assert.Empty(At(-1));
        Assert.Empty(At(CryptWardenHealSigns.LifeTicks));
        var start = Assert.Single(At(0));
        var first = foot + ahead + new Vector3(0f, headTop + (size / 6f), -0.8f * size);
        Assert.True(Vector3.Distance(first, start.Centre) < 0.001f, $"The first cross starts at {start.Centre}, not {first}.");
        Assert.Equal((size, HealShade.Pale, true), (start.Size, start.Shade, start.IsCross));
        Assert.Equal(3, At(20).Count(particle => particle.IsCross));
        Assert.True(At(20).First(particle => particle.IsCross).Centre.Y > start.Centre.Y);
        Assert.Equal(HealShade.Middle, At(30).First(particle => particle.IsCross).Shade);

        var sparks = At(12).Where(particle => !particle.IsCross).ToArray();
        Assert.NotEmpty(sparks);
        Assert.All(sparks, spark =>
        {
            Assert.InRange(spark.Centre.Y, foot.Y, foot.Y + (headTop * CryptWardenHealSigns.SparkGoalShare));
            Assert.InRange(Vector2.Distance(new(spark.Centre.X, spark.Centre.Z), new(foot.X, foot.Z)), 0f, CryptWardenHealSigns.SparkCircle);
        });
        Assert.DoesNotContain(At(34), particle => !particle.IsCross);
    }

    [Theory]
    [InlineData(0.32f)]
    [InlineData(0.48f)]
    public void The_crosses_of_a_sign_never_cover_each_other(float size)
    {
        var mostAtOnce = 0;
        for (var age = 0; age < CryptWardenHealSigns.LifeTicks; age++)
        {
            var crosses = CryptWardenHealSigns.Particles(age, Vector3.Zero, 1f, Vector3.Zero, size, Vector3.UnitX)
                .Where(particle => particle.IsCross).ToArray();
            mostAtOnce = Math.Max(mostAtOnce, crosses.Length);
            for (var one = 0; one < crosses.Length; one++)
            {
                for (var other = one + 1; other < crosses.Length; other++)
                {
                    Assert.False(Cover(crosses[one], crosses[other]), $"Two crosses cover each other at age {age}.");
                }
            }
        }

        Assert.Equal(3, mostAtOnce);
    }

    // True if the bars of two flat crosses (a third as thick as long), seen from the front, share any area.
    private static bool Cover(HealParticle one, HealParticle other)
    {
        static (float Wide, float High)[] Bars(float size) => [(size / 2f, size / 6f), (size / 6f, size / 2f)];
        var across = MathF.Abs(one.Centre.X - other.Centre.X);
        var up = MathF.Abs(one.Centre.Y - other.Centre.Y);
        return Bars(one.Size).Any(a => Bars(other.Size).Any(b => across < a.Wide + b.Wide && up < a.High + b.High));
    }

    [Theory]
    [InlineData(0.4f, 1f, 0.32f)]      // ghoul
    [InlineData(0.52f, 1.3f, 0.416f)]  // stronger ghoul
    [InlineData(0.35f, 0.4f, 0.28f)]   // bat
    [InlineData(0.5f, 2.2f, 0.48f)]    // crypt warden: taller than the probe's figure
    public void A_small_body_gets_small_crosses_and_a_tall_one_those_of_the_probe(float radius, float height, float side) =>
        Assert.Equal(side, CryptWardenHealSigns.CrossSizeFor(radius, height), 0.001f);

    [Fact]
    public void The_healed_body_brightens_for_a_moment_when_the_wave_reaches_it()
    {
        var hall = new Hall();
        hall.RunUntilRelease();
        var flashes = new List<float>();
        for (var tick = 0; tick < CryptWardenRingWave.SpreadTicks + 12; tick++)
        {
            Assert.Equal(0f, hall.Signs.FlashOf(hall.Warden.Id));
            var flash = hall.Signs.FlashOf(hall.Ghoul.Id);
            Assert.Equal(hall.Shown().Any(particle => particle.IsCross), flash > 0f || flashes.Count > 0);
            if (flash > 0f)
            {
                flashes.Add(flash);
            }

            hall.Step();
        }

        Assert.Equal([0.6f, 0.6f, 0.6f, 0.6f, 0.3f, 0.3f, 0.3f, 0.3f], flashes);
    }
}
