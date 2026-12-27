using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1475: the pieces of the dungeon cell in play. A cage and a grille door stop bodies, shots and blows - of players
/// and of enemies -, but nobody's sight; a chain from the ceiling stops shots only and never falls.
/// </summary>
public class DungeonPropTests
{
    private const int Second = SimulationClock.TicksPerSecond;

    // The player in the cell (2, 1) before the passage, the other one in the cell (2, 3) behind it.
    private const string Passage = "#####\n#.P.#\n##{0}##\n#...#\n#####";

    private static readonly Vector3 BeforeTheDoor = new(5f, 0f, 4.45f);
    private static readonly Vector3 BehindTheDoor = new(5f, 0f, 5.65f);

    public enum Walker
    {
        Ghoul,
        CryptWarden,
    }

    // Through the middle of a bar and through the gap beside it: a grille is one body (rule of issue #1007).
    [Theory]
    [InlineData('g', 0f)]
    [InlineData('g', 0.15f)]
    [InlineData('g', -0.4f)]
    [InlineData('i', 0f)]
    [InlineData('i', 0.2f)]
    [InlineData('i', -0.35f)]
    public void A_shot_ends_at_the_grille_wherever_it_meets_it_and_one_sees_through(char symbol, float beside)
    {
        // The door in its passage, the cage in the middle of the room.
        var row = symbol == 'g' ? "##g##" : $"#.{symbol}.#";
        var level = LevelParser.Parse($"#####\n#.P.#\n#...#\n{row}\n#.D.#\n#####");
        var world = new GameWorld(level);
        world.Player.TeleportTo(new Vector3(5f + beside, 0f, 3f));

        var events = Run(world, PlayerInput.None with { Shoot = true }, 1);

        var impact = Assert.Single(events.OfType<BulletImpact>());
        Assert.InRange(impact.Point.Z, 6f, 7f);
        Assert.Empty(events.OfType<DummyHit>());
        var (from, to) = (new Vector3(5f + beside, 1f, 3f), new Vector3(5f + beside, 1f, 9f));
        Assert.True(LineOfSight.IsClear(level, from, to));
        Assert.False(LineOfSight.IsClearForShots(level, from, to));
        Assert.False(LineOfSight.IsClearForBlows(level, from, to));
    }

    [Fact]
    public void Nobody_gets_through_the_grille_door()
    {
        var world = new GameWorld(LevelParser.Parse(string.Format(null, Passage, 'g')));

        RunTicks(world, PlayerInput.None with { Move = new Vector2(0f, 1f) }, 3 * Second);

        var door = Assert.Single(world.Level.Props);
        Assert.True(world.Player.Position.Z <= door.Ground.Min.Y - BodySizes.Player.Radius + 0.01f, $"{world.Player.Position}");
        Assert.True(world.Player.Position.Z > 3f, "The player has to walk against the door - else the test proves nothing.");
    }

    // They used to strike through it: whether a blow lands was a question of sight.
    [Theory]
    [InlineData(Walker.Ghoul)]
    [InlineData(Walker.CryptWarden)]
    public void An_enemy_behind_the_grille_sees_the_player_and_does_not_strike_through_it(Walker walker)
    {
        var world = Before(walker, LevelParser.Parse(string.Format(null, Passage, 'g')));
        var eyes = new Vector3(0f, 1f, 0f);
        Assert.True(LineOfSight.IsClear(world.Level, BehindTheDoor + eyes, BeforeTheDoor + eyes));
        var health = world.Player.Health;

        var events = Run(world, PlayerInput.None, 5 * Second);

        Assert.Empty(Blows(events));
        Assert.Empty(events.OfType<GhoulWindUp>());
        Assert.Empty(events.OfType<CryptWardenWindUp>());
        Assert.Equal(health, world.Player.Health);
        var reach = walker == Walker.Ghoul ? Balance.Default.Ghoul.AttackReach : Balance.Default.CryptWarden.AttackReach;
        Assert.True(
            EnemySteering.FlatDistance(world.Enemies.Single().ShownPosition, world.Player.Position) <= reach,
            "It has to stand in reach - else the test proves nothing.");
    }

    // A curtain stops only sight, a chain only shots: a blow goes past both. Otherwise the enemy would draw back, miss and
    // draw back again for good.
    [Theory]
    [InlineData(Walker.Ghoul, true)]
    [InlineData(Walker.Ghoul, false)]
    [InlineData(Walker.CryptWarden, true)]
    [InlineData(Walker.CryptWarden, false)]
    public void Past_a_curtain_and_a_hanging_chain_the_first_blow_lands(Walker walker, bool curtain)
    {
        var kind = curtain
            ? PropLibrary.GrilleDoor with { BlocksWay = false, BlocksShots = false, BlocksSight = true }
            : PropLibrary.HangingChain;
        var level = LevelParser.Parse(string.Format(null, Passage, '.')).WithProps([new Prop(kind, 5f, 5f, foot: 0f)]);
        var world = Before(walker, level);

        var blows = new List<bool>();
        for (var tick = 0; tick < 5 * Second && blows.Count == 0; tick++)
        {
            blows.AddRange(Blows(Run(world, PlayerInput.None, 1)));
        }

        Assert.Equal([true], blows);
    }

    [Fact]
    public void A_player_strikes_past_a_hanging_chain_and_a_shot_ends_at_it()
    {
        var level = LevelParser.Parse(".P.\n.D.\n...").WithProps([new Prop(PropLibrary.HangingChain, 3f, 2f)]);
        var (blade, pistol) = (new GameWorld(level), new GameWorld(level));

        var blow = Run(blade, PlayerInput.None with { Melee = true }, 1).Concat(Run(blade, PlayerInput.None, Second)).ToList();
        var shot = Run(pistol, PlayerInput.None with { Shoot = true }, 1);

        Assert.Single(blow.OfType<DummyHit>());
        Assert.False(PropStrike.Reaches(level, blade.Player.EyePosition, Vector3.UnitZ, level.Props[0], Balance.Default.Melee(WeaponKind.SilverBlade), out _));
        Assert.Empty(shot.OfType<DummyHit>());
        Assert.Single(shot.OfType<BulletImpact>());
    }

    // The way of a blow past it is not its hit: nothing is struck, so nothing sounds. The candle stand in the same place is.
    [Theory]
    [InlineData("hanging chain", false)]
    [InlineData("candle stand", true)]
    public void A_blow_aimed_at_it_strikes_the_iron_that_stands_and_not_the_one_that_hangs(string name, bool strikes)
    {
        var level = LevelParser.Parse(".P.\n...\n...").WithProps([new Prop(PropLibraryTests.Kind(name), 3f, 2f)]);
        var eye = new Vector3(3f, 0.9f, 1f);

        Assert.NotNull(PropStrike.AimedAt(eye, Vector3.UnitZ, level.Props[0]));
        Assert.Equal(strikes, PropStrike.Reaches(level, eye, Vector3.UnitZ, level.Props[0], Balance.Default.Melee(WeaponKind.SilverBlade), out _));
    }

    // Whenever a prop breaks, everything without a hold falls. The chain has the ceiling, the crate on the other has none.
    [Fact]
    public void A_hanging_chain_stays_up_when_a_prop_breaks_and_the_crate_beside_it_falls()
    {
        var world = new GameWorld(LevelParser.Parse("######\n#c.h.#\n#....#\n#..P.#\n######"));
        var chain = world.Props.Single(piece => piece.Prop.Kind == PropLibrary.HangingChain);
        var lower = world.Props.Single(piece => piece.Prop.Kind == PropLibrary.LargeCrate);
        var foot = chain.Prop.Foot;

        world.HitAtOnce(lower, int.MaxValue, Vector3.UnitZ);
        RunTicks(world, PlayerInput.None, 3 * Second);

        Assert.Equal(0f, world.Props.Single(piece => piece.Prop.Kind == PropLibrary.SmallCrate).Prop.Foot);
        Assert.True(chain.IsStanding);
        Assert.Equal(foot, chain.Prop.Foot);
        Assert.Contains(chain.Prop, world.Level.Props);
    }

    // The player before the passage, the enemy behind it, awake.
    private static GameWorld Before(Walker walker, Level level)
    {
        (int X, int Z)[] here = [(2, 3)];
        var world = new GameWorld(
            walker == Walker.Ghoul ? level.WithEnemies(here, []) : level.WithEnemies([], [], null, here), seed: 1, Tough);
        world.Player.TeleportTo(BeforeTheDoor);
        var enemy = world.Enemies.Single();
        enemy.PlaceAt(BehindTheDoor);
        enemy.TakeDamage(1, []);
        return world;
    }

    private static List<bool> Blows(IEnumerable<GameEvent> events) => events
        .Select(e => e switch { GhoulStruck blow => blow.Hit, CryptWardenStruck blow => blow.Hit, _ => (bool?)null })
        .OfType<bool>()
        .ToList();
}
