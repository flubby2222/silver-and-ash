using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1035: the number and the flash of an impact come when the drawn figure arrives, not while the hit-stop still holds
/// it short of the wall. The tests swing the charged club in a world and run the picture tick by tick in the order of the
/// game: the held blows, the held impacts, the numbers, the hit-stop, then one frame that draws the figures.
/// </summary>
public class HeldImpactsTests
{
    private const float Frame = SimulationClock.SecondsPerTick;
    private const int Size = 17;
    private const int Middle = 8;
    private const int WallRow = 11;
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };

    private static readonly Balance Calm = TestKit.Tough with
    {
        Ghoul = TestKit.Tough.Ghoul with { MaxHealth = 1_000_000, AttackReach = 0.01f, Speed = 0.001f },
    };

    // One tick of the picture: what the numbers and the flashes got, and where the figures were drawn after it.
    private sealed record Seen(List<GameEvent> Tick, List<GameEvent> Shown, List<int> Numbers, Dictionary<int, Vector3> Drawn);

    // The player in the middle of an open hall looks along +Z; a wall across it, unless the hall is left open. The ghouls are
    // put so many metres ahead, then the charged club is let go.
    private static (GameWorld World, List<Seen> Frames) Swing(bool wall, float hitStopStrength, params float[] ghoulsAhead) =>
        SwingAt(wall ? WallRow : null, hitStopStrength, ghoulsAhead);

    // `facing` -1: the player turns round, ghouls and wall the other way.
    private static (GameWorld World, List<Seen> Frames) SwingAt(int? wallRow, float hitStopStrength, float[] ghoulsAhead, float facing = 1f)
    {
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, Size).Select(z =>
            z == wallRow ? new string('#', Size) : new string('.', Middle) + (z == Middle ? 'P' : '.') + new string('.', Size - Middle - 1))));
        var cells = ghoulsAhead.Select((_, i) => (2 + i, 1)).ToList();
        var world = new GameWorld(level.WithEnemies(cells, []), 1, Calm);
        world.Player.EquipMelee(WeaponKind.Club);
        for (var tick = 0; tick < SimulationClock.SecondsToTicks(Balance.Default.Club.ChargeTime) + 2; tick++)
        {
            world.Tick(Melee);
        }

        for (var i = 0; i < ghoulsAhead.Length; i++)
        {
            var ghoul = world.Ghouls[i];
            ghoul.PlaceAt(world.Player.Position with { Y = ghoul.Body.Position.Y } + new Vector3(0f, 0f, facing * ghoulsAhead[i]));
        }

        PhotoStudio.Face(world.Player, world.Player.Position + new Vector3(0f, 0.5f, facing * 1.5f));
        var hitStop = new HitStop(world.Player.Id, HitStopSettings.Default) { Strength = hitStopStrength };
        var blows = new HeldBlows(world.Player.Id);
        var impacts = new HeldImpacts(hitStop);
        var numbers = new DamageNumbers();
        var frames = new List<Seen>();
        for (var tick = 0; tick < SimulationClock.TicksPerSecond; tick++)
        {
            // The figures of the frame before the swing are on screen already.
            var drawn = world.Ghouls.ToDictionary(ghoul => ghoul.Id, ghoul => hitStop.Shown(ghoul.Id, ghoul.ShownPosition));
            world.Tick(PlayerInput.None);
            var secondsToImpact = HitStop.SecondsToImpact(
                world.Player.Melee, world.Player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick);
            blows.Read(world, secondsToImpact);
            impacts.Read(blows.Shown);
            numbers.Tick(world, impacts.Shown, blows);
            foreach (var gameEvent in world.Events)
            {
                hitStop.OnEvent(gameEvent, secondsToImpact);
            }

            hitStop.Step(blows.SecondsOnTheWay(Frame, false));
            drawn = world.Ghouls.ToDictionary(ghoul => ghoul.Id, ghoul => hitStop.Shown(ghoul.Id, ghoul.ShownPosition));
            frames.Add(new Seen(
                [.. world.Events], [.. impacts.Shown],
                [.. numbers.Current.Where(number => number.Age == 0).Select(number => number.Amount)], drawn));
        }

        return (world, frames);
    }

    private static List<int> HitsShown(Seen frame, int ghoul, int damage) =>
        frame.Shown.OfType<GhoulHit>().Where(hit => hit.GhoulId == ghoul && hit.Damage == damage).Select(hit => hit.Damage).ToList();

    private static int First(List<Seen> frames, Func<Seen, bool> what) => frames.FindIndex(frame => what(frame));

    // Drawn at the place, or past it: every flight here goes along +Z.
    private static bool IsThere(Seen frame, Ghoul ghoul, Vector3 place) => frame.Drawn[ghoul.Id].Z >= place.Z - 0.1f;

    [Fact]
    public void The_number_and_the_flash_of_a_wall_come_when_the_drawn_figure_is_at_the_wall()
    {
        var (world, frames) = Swing(wall: true, hitStopStrength: 1f, 1.5f);
        var ghoul = world.Ghouls[0];
        var damage = Balance.Default.Impact.WallDamage;
        var hit = First(frames, frame => frame.Tick.OfType<EnemyImpact>().Any());
        var place = frames[hit].Tick.OfType<EnemyImpact>().Single().Place!.Value;

        var number = First(frames, frame => frame.Numbers.Contains(damage));

        Assert.True(number > hit + 3, $"The number came {number - hit} ticks after the impact of the tick.");
        Assert.Equal(First(frames, frame => IsThere(frame, ghoul, place)) + 1, number);
        Assert.NotEmpty(HitsShown(frames[number], ghoul.Id, damage));
        Assert.Single(frames, frame => HitsShown(frame, ghoul.Id, damage).Count > 0);
        Assert.Single(frames, frame => frame.Numbers.Contains(damage));
        // The blow itself shows at once.
        Assert.NotEmpty(frames[0].Numbers);
        Assert.NotEmpty(frames[0].Shown.OfType<GhoulHit>());
    }

    [Fact]
    public void A_flight_the_other_way_round_waits_for_the_figure_as_well()
    {
        // As the first test, but everything towards -Z.
        var (world, frames) = SwingAt(Size - 1 - WallRow, 1f, [1.5f], facing: -1f);
        var ghoul = world.Ghouls[0];
        var damage = Balance.Default.Impact.WallDamage;
        var hit = First(frames, frame => frame.Tick.OfType<EnemyImpact>().Any());
        var place = frames[hit].Tick.OfType<EnemyImpact>().Single().Place!.Value;

        var number = First(frames, frame => frame.Numbers.Contains(damage));

        Assert.True(number > hit + 3, $"The number came {number - hit} ticks after the impact of the tick.");
        Assert.Equal(First(frames, frame => frame.Drawn[ghoul.Id].Z <= place.Z + 0.1f) + 1, number);
    }

    [Fact]
    public void An_impact_in_the_very_tick_of_the_blow_still_waits_for_the_figure()
    {
        // The wall three metres ahead, the ghoul a finger short of it: the flight ends in the tick it starts, and only after
        // that tick is read does the hit-stop hold the figure where it stood.
        var (world, frames) = SwingAt(Middle + 2, 1f, [2.3f]);
        var ghoul = world.Ghouls[0];
        var damage = Balance.Default.Impact.WallDamage;
        var hit = First(frames, frame => frame.Tick.OfType<EnemyImpact>().Any());
        var place = frames[hit].Tick.OfType<EnemyImpact>().Single().Place!.Value;
        Assert.Contains(frames[hit].Tick, gameEvent => gameEvent is TargetHitBy);

        var number = First(frames, frame => frame.Numbers.Contains(damage));

        Assert.True(number > hit, "The number came with the blow.");
        Assert.Equal(First(frames, frame => IsThere(frame, ghoul, place)) + 1, number);
    }

    [Fact]
    public void Both_of_a_collision_show_when_the_hurled_figure_arrives()
    {
        var (world, frames) = Swing(wall: false, hitStopStrength: 1f, 1.5f, 5.4f);
        var (flyer, struck) = (world.Ghouls[0], world.Ghouls[1]);
        var damage = Balance.Default.Impact.EnemyDamage;
        var hit = First(frames, frame => frame.Tick.OfType<EnemyImpact>().Any());
        var place = frames[hit].Tick.OfType<EnemyImpact>().Single(impact => impact.TargetId == flyer.Id).Place!.Value;

        var shown = First(frames, frame => HitsShown(frame, struck.Id, damage).Count > 0);

        Assert.True(shown > hit + 3, $"It came {shown - hit} ticks after the impact of the tick.");
        Assert.Equal(First(frames, frame => IsThere(frame, flyer, place)) + 1, shown);
        Assert.NotEmpty(HitsShown(frames[shown], flyer.Id, damage));
        Assert.Equal([damage, damage], frames[shown].Numbers);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void With_the_hit_stop_off_an_impact_shows_in_its_own_tick(bool wall)
    {
        var (_, frames) = Swing(wall, hitStopStrength: 0f, wall ? [1.5f] : [1.5f, 5.4f]);
        var hit = First(frames, frame => frame.Tick.OfType<EnemyImpact>().Any());

        Assert.Equivalent(frames[hit].Tick, frames[hit].Shown, strict: true);
    }
}
