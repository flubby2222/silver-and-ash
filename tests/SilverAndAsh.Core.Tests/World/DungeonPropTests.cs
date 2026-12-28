using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1475: the pieces of the dungeon cell in play. A cage and a grille door stop bodies, shots and blows - of players
/// and of enemies -, but nobody's sight; a chain from the ceiling stops shots only and never falls, and so does the iron ball
/// of a shackle, which one walks through.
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

    // The leaf is 1.84 m wide in a passage of 2 m. What flies or strikes at the 8 cm beside it ends at the door as in its
    // middle: all rays end at its near face, whichever way the passage leads and from whichever side one comes.
    [Theory]
    [MemberData(nameof(AimsAtTheDoor))]
    public void Nothing_goes_through_beside_the_leaf_of_the_grille_door(WeaponKind weapon, float beside, int turns)
    {
        // Across and along the passage, seen from the door; turned by quarter turns.
        var (from, ghoul) = weapon switch
        {
            WeaponKind.Whip => (new Vector2(MathF.CopySign(1.15f, beside), -4.9f), new Vector2(MathF.CopySign(0.9f, beside), 1.46f)),
            WeaponKind.ThrowingKnives => (new Vector2(beside * 0.7f, -6.5f), new Vector2(beside * 1.07f, 1.6f)),
            _ => (new Vector2(beside, -4f), new Vector2(beside * 0.62f, 1.6f)),
        };
        if (beside == 0f)
        {
            (from, ghoul) = (new Vector2(0f, from.Y), new Vector2(0f, ghoul.Y));
        }

        var (world, door) = BehindAGrille(turns, from, ghoul);
        if (weapon == WeaponKind.Whip)
        {
            world.Player.EquipMelee(weapon);
        }
        else
        {
            world.Player.Equip(0, weapon);
        }

        PhotoStudio.Face(world.Player, At(door, turns, new Vector2(beside, 0f), weapon == WeaponKind.Whip ? 1.2f : 1.4f));
        var health = world.Enemies.Single().Health;

        var press = PlayerInput.None with { Melee = weapon == WeaponKind.Whip, Shoot = weapon != WeaponKind.Whip };
        var events = Run(world, press, 1).Concat(Run(world, PlayerInput.None, Second)).ToList();

        Assert.Equal(health, world.Enemies.Single().Health);
        Assert.Single(events, e => e is MeleeSwung or ShotFired);
        var ends = events.OfType<BulletImpact>().Select(impact => Prop.Turn(new Vector2(impact.Point.X, impact.Point.Z) - door.Centre, (4 - turns) % 4)).ToList();
        Assert.Equal(weapon == WeaponKind.Whip, ends.Count == 0);
        Assert.All(ends, end => Assert.True(end.Y <= -door.Kind.Body.HalfSize.Y + 0.01f, $"It ends at {end}, behind the near face of the door."));
    }

    public static TheoryData<WeaponKind, float, int> AimsAtTheDoor()
    {
        var aims = new TheoryData<WeaponKind, float, int>();
        foreach (var weapon in (WeaponKind[])[WeaponKind.Whip, WeaponKind.ThrowingKnives, WeaponKind.Blunderbuss, WeaponKind.Pistol])
        {
            foreach (var beside in (float[])[0f, 0.96f, -0.96f])
            {
                for (var turns = 0; turns < 4; turns++)
                {
                    aims.Add(weapon, beside, turns);
                }
            }
        }

        return aims;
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

    // The player first walks through the ball, turns round and shoots or throws at it: what lets a body through still stops
    // the shot - on its near side, not on the floor behind it.
    [Theory]
    [InlineData(WeaponKind.Pistol)]
    [InlineData(WeaponKind.ThrowingKnives)]
    public void After_walking_through_the_iron_ball_a_shot_and_a_throw_end_at_it(WeaponKind weapon)
    {
        var ball = new Prop(PropLibrary.BallAndChain, 5f, 5f);
        var flight = Balance.Default.KnifeFlight with { Ricochets = 0 };
        var world = new GameWorld(LevelParser.Parse("#####\n#.P.#\n#...#\n#...#\n#...#\n#####").WithProps([ball]), balance: Balance.Default with { KnifeFlight = flight });
        world.Player.Equip(0, weapon);
        var highest = 0f;
        Assert.True(RunUntil(world, PlayerInput.None with { Move = Vector2.UnitY }, 3 * Second, w =>
        {
            highest = MathF.Max(highest, w.Player.Position.Y);
            return w.Player.Position.Z > 7f;
        }), $"stopped at {world.Player.Position}");
        Assert.Equal(0f, highest, 0.001f);
        Assert.Equal(5f, world.Player.Position.X, 0.01f);
        RunTicks(world, PlayerInput.None, Second);

        PhotoStudio.Face(world.Player, new Vector3(5f, ball.Top / 2f, 5f));
        var events = Run(world, PlayerInput.None with { Shoot = true }, 1).Concat(Run(world, PlayerInput.None, Second)).ToList();

        var impact = Assert.Single(events.OfType<BulletImpact>());
        Assert.Equal(ball.Kind.Body.HalfSize.X, FlatDistance(impact.Point, new Vector3(5f, 0f, 5f)), 0.02f);
        Assert.InRange(impact.Point.Y, 0.01f, ball.Top);
        Assert.True(impact.Point.Z > 5f, $"It ends at {impact.Point}, the far side.");
    }

    // A blow aimed at the ball on the floor goes past it as past the hanging chain: nothing is struck. A bucket there is.
    [Theory]
    [InlineData("ball and chain", 0)]
    [InlineData("bucket", 1)]
    public void A_blow_at_the_iron_ball_strikes_nothing(string name, int struck)
    {
        var prop = new Prop(PropLibraryTests.Kind(name), 3f, 2.2f);
        var world = new GameWorld(LevelParser.Parse(".P.\n...\n...").WithProps([prop]));
        PhotoStudio.Face(world.Player, new Vector3(3f, 0.2f, 2.2f));

        var events = Run(world, PlayerInput.None with { Melee = true }, 1).Concat(Run(world, PlayerInput.None, Second)).ToList();

        Assert.Single(events.OfType<MeleeSwung>());
        Assert.Equal(struck, events.Count(e => e is PropStruck or PropBroken or PropDamaged));
    }

    // What stands behind the hanging chain is struck through it: the line of a blow asks what stops a blow, not a shot.
    [Fact]
    public void A_blow_past_a_hanging_chain_breaks_the_barrel_behind_it()
    {
        var chain = new Prop(PropLibrary.HangingChain, 3f, 1.2f, foot: Cell.DefaultCeilingHeight - PropLibrary.HangingChain.Body.Height);
        var barrel = new Prop(PropLibrary.Barrel, 3f, 2.2f);
        var world = new GameWorld(LevelParser.Parse(".P.\n...\n...").WithProps([chain, barrel]));
        var rim = new Vector3(3f, barrel.Top - 0.02f, barrel.Ground.Min.Y - 0.05f);
        PhotoStudio.Face(world.Player, rim with { Z = barrel.Ground.Min.Y });
        Assert.False(LineOfSight.IsClearForShots(world.Level, world.Player.EyePosition, rim), "The chain has to hang in the line - else the test proves nothing.");

        var events = Run(world, PlayerInput.None with { Melee = true }, 1).Concat(Run(world, PlayerInput.None, Second)).ToList();

        Assert.Equal(barrel, Assert.Single(events.OfType<PropBroken>()).Prop);
        Assert.Equal([chain], world.Level.Props);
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

    // A place in the passage of `door`, `place` metres across and along it, after `turns` quarter turns.
    private static Vector3 At(Prop door, int turns, Vector2 place, float height)
    {
        var flat = door.Centre + Prop.Turn(place, turns);
        return new Vector3(flat.X, height, flat.Y);
    }

    // Two rooms with the grille in the passage between them, a ghoul that stands still behind it.
    private static (GameWorld World, Prop Door) BehindAGrille(int turns, Vector2 player, Vector2 ghoul)
    {
        var level = LevelParser.Parse(turns % 2 == 0
            ? "#####\n#P..#\n#...#\n#...#\n##g##\n#...#\n#...#\n#...#\n#####"
            : "#########\n#P..#...#\n#...g...#\n#...#...#\n#########");
        var still = Tough with { Ghoul = Balance.Default.Ghoul with { Speed = 0f, MaxHealth = 100_000 } };
        var world = new GameWorld(level.WithEnemies([(1, 1)], []), seed: 1, still);
        var door = Assert.Single(world.Level.Props);
        world.Enemies.Single().PlaceAt(At(door, turns, ghoul, 0f));
        world.Player.TeleportTo(At(door, turns, player, 0f));
        return (world, door);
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
