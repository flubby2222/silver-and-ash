using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1001: the spiral staircase that rises in the boss room once the boss is dead is solid - from floor to ceiling a
/// round body of <see cref="Stairs.Radius"/>. Nobody walks through it (a player from every side, a ghoul hunting a player
/// behind it), and shots, blood bolts and thrown knives end at it. Climbing it with F stays as it was (the stairs tests in
/// <see cref="RunTests"/>). The world is the small boss fight of <see cref="TestKit.GormHallWorld"/>, driven tick by tick.
/// </summary>
public class StairsBodyTests
{
    private static readonly int RiseTicks = SimulationClock.SecondsToTicks(Balance.Default.Gorm.StairsRiseTime) + 1;
    private static readonly PlayerInput Forward = new(new Vector2(0f, 1f), Vector2.Zero, false);

    /// <summary>A little play for the bisection of the rays and for the last step of a walk.</summary>
    private const float Slack = 0.02f;

    /// <summary>The boss hall with Gorm dead and the stairs standing; returns the world and the stairs' middle.</summary>
    private static (GameWorld World, Vector3 Middle) StandingStairs(Level? level = null, Balance? balance = null, Func<(int X, int Z), bool>? inHall = null)
    {
        var world = GormHallWorld(level, balance: balance ?? Tough, inHall: inHall);
        EnterGormHall(world);
        world.Gorm!.TakeDamage(world.Gorm.Health, []);
        RunTicks(world, PlayerInput.None, RiseTicks);
        Assert.True(world.Stairs is { CanInteract: true }, "The stairs do not stand - the test would prove nothing.");
        return (world, world.Stairs!.Position);
    }

    /// <summary>Turns the view (like the mouse would) so it looks at <paramref name="point"/>.</summary>
    private static void AimAt(GameWorld world, Vector3 point)
    {
        var player = world.Player;
        var direction = Vector3.Normalize(point - player.EyePosition);
        var pixels = new Vector2(
            -(MathF.Atan2(direction.X, direction.Z) - player.View.YawRadians) / ControlSettings.MouseSensitivity,
            -(MathF.Asin(direction.Y) - player.View.PitchRadians) / ControlSettings.MouseSensitivity);
        player.Look(PlayerInput.None with { Look = pixels });
    }

    /// <summary>Puts the player <paramref name="distance"/> m from the stairs' middle towards (dx, dz), looking at the stairs.</summary>
    private static void StandBeside(GameWorld world, Vector3 middle, float dx, float dz, float distance = 3.5f)
    {
        world.Player.TeleportTo(middle + (Vector3.Normalize(new Vector3(dx, 0f, dz)) * distance));
        AimAt(world, middle with { Y = world.Player.EyePosition.Y });
    }

    // ---- Walking --------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(1f, 0f)]
    [InlineData(-1f, 0f)]
    [InlineData(0f, 1f)]
    [InlineData(0f, -1f)]
    [InlineData(1f, 1f)]
    public void A_player_walking_at_the_stairs_from_any_side_stops_at_their_edge(float dx, float dz)
    {
        var (world, middle) = StandingStairs();
        StandBeside(world, middle, dx, dz);

        var nearest = float.MaxValue;
        for (var tick = 0; tick < 3 * SimulationClock.TicksPerSecond; tick++)
        {
            world.Tick(Forward);
            nearest = MathF.Min(nearest, FlatDistance(world.Player.Position, middle));
        }

        Assert.True(
            nearest >= Stairs.Radius + BodySizes.Player.Radius - Slack,
            $"The player came within {nearest} m of the stairs' middle; their edge is {Stairs.Radius} m out.");
    }

    [Fact]
    public void A_player_stepping_sideways_into_the_stairs_stops_at_their_edge()
    {
        var (world, middle) = StandingStairs();

        // West of the stairs, looking south: a step to the right (strafe) leads east, into them.
        world.Player.TeleportTo(middle - new Vector3(3.5f, 0f, 0f));
        AimAt(world, world.Player.EyePosition - Vector3.UnitZ);
        var right = new PlayerInput(new Vector2(1f, 0f), Vector2.Zero, false);

        var nearest = float.MaxValue;
        for (var tick = 0; tick < 3 * SimulationClock.TicksPerSecond; tick++)
        {
            world.Tick(right);
            nearest = MathF.Min(nearest, FlatDistance(world.Player.Position, middle));
        }

        Assert.True(world.Player.Position.X > middle.X - 3.5f + 1f, "The strafe did not lead towards the stairs - the test would prove nothing.");
        Assert.True(
            nearest >= Stairs.Radius + BodySizes.Player.Radius - Slack,
            $"The player came within {nearest} m of the stairs' middle; their edge is {Stairs.Radius} m out.");
    }

    // The hall with a ghoul in the cell (1, 3), south-west of the stairs' cell (3, 6). That cell belongs to no room, so the
    // ghoul is awake from the start; it waits in its corner until the stairs stand.
    private const string GhoulHallMap = "##.P.##\n###.###\n#.....#\n#G....#\n#.....#\n#.....#\n#.....#\n#.....#\n#.....#\n#.....#\n#..T..#\n#.....#";

    [Fact]
    public void A_ghoul_hunting_a_player_behind_the_stairs_goes_round_them_not_through()
    {
        var (world, middle) = StandingStairs(LevelParser.Parse(GhoulHallMap), inHall: cell => cell != (1, 3));
        var ghoul = Assert.Single(world.Ghouls);

        // The player north of the stairs, the ghoul south of them: the straight way between them leads through the middle.
        world.Player.TeleportTo(middle + new Vector3(0f, 0f, 4f));
        ghoul.PlaceAt(middle - new Vector3(0f, 0f, 4f));

        var nearest = float.MaxValue;
        var reached = false;
        for (var tick = 0; tick < 8 * SimulationClock.TicksPerSecond && !reached; tick++)
        {
            world.Tick(PlayerInput.None);
            nearest = MathF.Min(nearest, FlatDistance(ghoul.Position, middle));
            reached = ghoul.Position.Z > middle.Z + Stairs.Radius;
        }

        Assert.True(reached, $"The ghoul never got past the stairs (it stands at {ghoul.Position}) - the test would prove nothing.");
        Assert.True(
            nearest >= Stairs.Radius + BodySizes.Ghoul.Radius - Slack,
            $"The ghoul came within {nearest} m of the stairs' middle; their edge is {Stairs.Radius} m out.");
    }

    // ---- Shots, bolts and knives ----------------------------------------------------------------------------------

    [Theory]
    [InlineData(WeaponKind.Pistol)]
    [InlineData(WeaponKind.StakeCrossbow)]
    public void A_shot_at_the_stairs_strikes_their_side(WeaponKind weapon)
    {
        var (world, middle) = StandingStairs();
        world.Player.Equip(0, weapon);
        StandBeside(world, middle, -1f, 0f);

        world.Tick(PlayerInput.None with { Shoot = true });

        var impacts = world.Events.OfType<BulletImpact>().ToList();
        Assert.NotEmpty(impacts);
        Assert.All(impacts, impact => Assert.InRange(FlatDistance(impact.Point, middle), Stairs.Radius - Slack, Stairs.Radius + Slack));
        Assert.All(impacts, impact => Assert.True(impact.Normal.X < -0.5f, $"The impact faces {impact.Normal}, not back to the shooter."));
    }

    [Fact]
    public void A_blood_bolt_at_the_stairs_ends_at_their_side()
    {
        var (world, middle) = StandingStairs();
        world.Player.TeleportTo(middle + new Vector3(0f, 0f, 4f));
        var start = middle + new Vector3(0f, 1f, -4f);
        var health = world.Player.Health;

        var bolt = world.Fire(start, Vector3.UnitZ);
        var impact = default(ProjectileImpact);
        for (var tick = 0; tick < 2 * SimulationClock.TicksPerSecond && impact is null; tick++)
        {
            world.Tick(PlayerInput.None);
            impact = world.Events.OfType<ProjectileImpact>().SingleOrDefault(e => e.ProjectileId == bolt.Id);
        }

        Assert.Equal(health, world.Player.Health);
        Assert.NotNull(impact);
        Assert.InRange(middle.Z - impact.Point.Z, Stairs.Radius - 0.1f, Stairs.Radius + Slack);
    }

    [Fact]
    public void A_thrown_knife_at_the_stairs_sticks_in_their_side()
    {
        var flight = Balance.Default.KnifeFlight with { Ricochets = 0 };
        var (world, middle) = StandingStairs(balance: Tough with { KnifeFlight = flight });
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        StandBeside(world, middle, 0f, -1f);

        world.Tick(PlayerInput.None with { Shoot = true });
        var stuck = world.Events.OfType<KnifeStuck>().SingleOrDefault();
        for (var tick = 0; tick < 4 * SimulationClock.TicksPerSecond && stuck is null; tick++)
        {
            world.Tick(PlayerInput.None);
            stuck = world.Events.OfType<KnifeStuck>().SingleOrDefault();
        }

        Assert.NotNull(stuck);
        Assert.Null(stuck.TargetId);
        Assert.InRange(FlatDistance(stuck.Point, middle), Stairs.Radius - 0.1f, Stairs.Radius + Slack);
        Assert.True(stuck.Point.Z < middle.Z, $"The knife stuck at z={stuck.Point.Z}, behind the stairs' middle z={middle.Z}.");
    }
}
