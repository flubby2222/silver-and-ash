using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1241: the roar into phase 2 is heard and shakes the screen when his jaw is wide open
/// (<see cref="GormRoarBroke"/> at <see cref="GormRoar.OpenAt"/>), not in the first tick while he still ducks
/// (<see cref="GormRoared"/>). The tests run the real ticks with <see cref="Balance.Default"/>.
/// </summary>
public class GormRoarBrokeTests
{
    private static readonly GormBalance Values = Balance.Default.Gorm;

    private static readonly int RoarTicks = SimulationClock.SecondsToTicks(Values.RoarTime);

    private sealed class Scene
    {
        public Scene()
        {
            var rows = Enumerable.Range(0, 25).Select(z => new string(Enumerable.Range(0, 15).Select(x => (x, z) == (7, 3) ? 'P' : '.').ToArray()));
            Level = LevelParser.Parse(string.Join('\n', rows));
            Player = new Player(Level, new Random(0));
            Gorm = new Gorm(9, Player.Position + new Vector3(0f, 0f, 3f), new Random(1), -Vector3.UnitZ);
        }

        public Level Level { get; }

        public Player Player { get; }

        public Gorm Gorm { get; }

        /// <summary>The events of each tick since he began to roar (index 0 = the first tick after <c>BeginPhase2</c>).</summary>
        public List<List<GameEvent>> Ticks { get; } = [];

        public void Roar()
        {
            var events = new List<GameEvent>();
            Gorm.BeginPhase2(events);
            Ticks.Add(events);
        }

        public void Tick(int count = 1)
        {
            for (var i = 0; i < count; i++)
            {
                Player.Tick(PlayerInput.None);
                var events = new List<GameEvent>();
                Gorm.Act(Level, [Player], [Player.Body], events);
                Ticks.Add(events);
            }
        }
    }

    [Fact]
    public void The_jaw_breaks_once_in_the_tick_his_roar_reaches_the_open_point_and_the_first_tick_has_only_the_roar()
    {
        var scene = new Scene();
        scene.Roar();
        scene.Tick(RoarTicks - 1);

        Assert.Equal(GormState.Roaring, scene.Gorm.State);
        var broke = scene.Ticks.Select((events, tick) => (events, tick)).Where(t => t.events.Any(e => e is GormRoarBroke)).ToList();
        var only = Assert.Single(broke);
        Assert.Equal(new GormRoarBroke(9), only.events.OfType<GormRoarBroke>().Single());
        Assert.Equal(1, scene.Ticks.Sum(events => events.OfType<GormRoarBroke>().Count()));

        // The tick he reaches the point: the first tick of the state whose progress is at least OpenAt.
        var expected = Enumerable.Range(1, RoarTicks).First(elapsed => elapsed / (float)RoarTicks >= GormRoar.OpenAt);
        Assert.Equal(expected, only.tick);
        Assert.InRange(only.tick, RoarTicks * 0.25, RoarTicks * 0.30);

        // GormRoared stays in the first tick (music and the roar effect hang on it), and only there.
        Assert.Single(scene.Ticks[0].OfType<GormRoared>());
        Assert.Equal(1, scene.Ticks.Sum(events => events.OfType<GormRoared>().Count()));
    }

    [Fact]
    public void The_rule_and_the_picture_agree_on_when_his_jaw_is_open()
    {
        // The rule (Gorm.RoarOpensAt) must not read the picture (architecture rule), so two numbers are held together here.
        Assert.Equal(GormRoar.OpenAt, Gorm.RoarOpensAt, 0.0001f);
    }

    [Fact]
    public void Nothing_fells_him_before_his_jaw_is_open_so_it_still_breaks()   // issue #1584: nothing gets through while he roars
    {
        var scene = new Scene();
        scene.Roar();
        scene.Tick(RoarTicks / 5);
        Assert.True(scene.Gorm.StateProgress < GormRoar.OpenAt);

        scene.Gorm.TakeDamage(Values.MaxHealth, scene.Ticks[^1]);
        Assert.False(scene.Gorm.IsDead);
        scene.Tick(RoarTicks);

        Assert.Single(scene.Ticks.SelectMany(events => events), e => e is GormRoarBroke);
    }

    [Fact]
    public void Only_a_roar_breaks_the_jaw_not_his_other_rests()
    {
        var scene = new Scene();
        scene.Tick(RoarTicks * 3);

        Assert.DoesNotContain(scene.Ticks.SelectMany(events => events), e => e is GormRoarBroke or GormRoared);
    }
}
