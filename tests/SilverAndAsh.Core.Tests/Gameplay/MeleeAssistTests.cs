using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The aim help for melee blows (issue #1029): off as delivered; switched on, a swing that met nobody takes one enemy just
/// outside the cone - never through stone, bars or a prop, and never on a weak spot. Real ticks, the weapons of
/// <see cref="Balance.Default"/>; the two numbers of the help are the test's own, as the standard has it off.
/// </summary>
public class MeleeAssistTests
{
    private const float ExtraAngle = 10f;
    private const float ExtraRange = 0.4f;

    // Where the player stands in the open hall, and where they look: along +Z.
    private static readonly Vector3 Feet = new(11f, 0f, 9f);

    private static readonly Level Open = Hall();

    // The enemies stand still, notice nobody and live through every blow.
    private static readonly Balance Off = Balance.Default with
    {
        CrossbowSkeleton = Balance.Default.CrossbowSkeleton with { MaxHealth = 100_000, SightRange = 0f, WalkSpeed = 0f, EvadeSpeed = 0f },
        CryptWarden = Balance.Default.CryptWarden with { MaxHealth = 100_000, SightRange = 0f, Speed = 0f },
    };

    private static readonly Balance On = Off with
    {
        MeleeAssist = new MeleeAssistBalance { ExtraAngle = ExtraAngle, ExtraRange = ExtraRange },
    };

    // Each half alone: neither number may hang on the other one.
    private static readonly Balance AngleOnly = Off with { MeleeAssist = new MeleeAssistBalance { ExtraAngle = ExtraAngle } };

    private static readonly Balance ReachOnly = Off with { MeleeAssist = new MeleeAssistBalance { ExtraRange = ExtraRange } };

    private static MeleeBalance Blade => Balance.Default.Blade;

    [Fact]
    public void As_delivered_the_help_is_off_and_a_blow_just_beside_misses()
    {
        Assert.Equal(new MeleeAssistBalance(), Balance.Default.MeleeAssist);
        Assert.Equal(0f, Balance.Default.MeleeAssist.ExtraAngle);
        Assert.Equal(0f, Balance.Default.MeleeAssist.ExtraRange);

        var world = World(Open, Off, 1);
        Beside(world, 0, 5f);

        Swing(world, Vector3.UnitZ);

        Assert.Equal(Off.CrossbowSkeleton.MaxHealth, world.CrossbowSkeletons[0].Health);
    }

    [Theory]
    [InlineData(7f, 1f, true)]
    [InlineData(7f, -1f, true)]
    [InlineData(15f, 1f, false)]
    [InlineData(15f, -1f, false)]
    public void Switched_on_it_takes_an_enemy_just_beside_the_cone_and_none_further_out(float outside, float side, bool hit)
    {
        var world = World(Open, AngleOnly, 1);
        Beside(world, 0, outside * side);

        Swing(world, Vector3.UnitZ);

        Assert.Equal(hit, world.CrossbowSkeletons[0].Health < On.CrossbowSkeleton.MaxHealth);
    }

    [Theory]
    [InlineData(0.2f, true)]
    [InlineData(0.6f, false)]
    public void Switched_on_it_takes_an_enemy_just_beyond_the_reach_and_none_further_out(float beyond, bool hit)
    {
        var world = World(Open, ReachOnly, 1);
        var radius = world.CrossbowSkeletons[0].Body.Radius;
        world.CrossbowSkeletons[0].PlaceAt(Feet + new Vector3(0f, 0f, Blade.Range + radius + beyond));

        Swing(world, Vector3.UnitZ);

        Assert.Equal(hit, world.CrossbowSkeletons[0].Health < On.CrossbowSkeleton.MaxHealth);
    }

    [Fact]
    public void Without_the_help_nothing_beyond_the_reach_is_touched()
    {
        var world = World(Open, Off, 1);
        var radius = world.CrossbowSkeletons[0].Body.Radius;
        world.CrossbowSkeletons[0].PlaceAt(Feet + new Vector3(0f, 0f, Blade.Range + radius + 0.2f));

        Swing(world, Vector3.UnitZ);

        Assert.Equal(Off.CrossbowSkeleton.MaxHealth, world.CrossbowSkeletons[0].Health);
    }

    [Fact]
    public void A_blow_that_meets_an_enemy_takes_no_other_one_along()
    {
        var world = World(Open, On, 2);
        world.CrossbowSkeletons[0].PlaceAt(Feet + new Vector3(0f, 0f, 1.5f));
        Beside(world, 1, 5f);

        Swing(world, Vector3.UnitZ);

        Assert.True(world.CrossbowSkeletons[0].Health < On.CrossbowSkeleton.MaxHealth, "The blow met nobody - the test proves nothing.");
        Assert.Equal(On.CrossbowSkeleton.MaxHealth, world.CrossbowSkeletons[1].Health);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Of_two_just_outside_it_takes_only_the_one_nearer_to_the_look(int nearer)
    {
        var world = World(Open, On, 2);
        Beside(world, nearer, 3f);
        Beside(world, 1 - nearer, -8f);

        var events = Swing(world, Vector3.UnitZ);

        var hit = Assert.Single(events.OfType<CrossbowSkeletonHit>());
        Assert.Equal(world.CrossbowSkeletons[nearer].Id, hit.SkeletonId);
    }

    [Fact]
    public void A_training_dummy_in_the_cone_is_somebody_and_a_dummy_alone_outside_it_gets_no_help()
    {
        // The dummy stands on its cell; the player steps up in front of it.
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 11)
            .Select(row => row == 2 ? ".....P....." : row == 6 ? ".....D....." : "...........")));
        var world = new GameWorld(level.WithEnemies([], [], skeletonCells: [(1, 1)]), 1, On);
        var dummy = world.Dummies[0];
        var feet = dummy.Body.Position - new Vector3(0f, 0f, 1.5f);
        world.Player.PlaceAt(feet);
        var skeleton = world.CrossbowSkeletons[0];
        skeleton.PlaceAt(Outside(feet, Vector3.UnitZ, -5f, 2.1f));

        var met = Swing(world, Vector3.UnitZ);

        Assert.Single(met.OfType<DummyHit>());
        Assert.Equal(On.CrossbowSkeleton.MaxHealth, skeleton.Health);

        var alone = MeleeAssist.Pick(
            world.Level, world.Player.EyePosition, Looking(world.Player.EyePosition, dummy, Blade.Angle / 2f + 5f),
            world.Dummies, Blade, On.MeleeAssist);
        Assert.Null(alone);
    }

    [Theory]
    [InlineData("wall")]
    [InlineData("bars")]
    [InlineData("prop")]
    public void The_help_never_reaches_through_what_stops_a_blow(string obstacle)
    {
        var (level, player, enemy) = Behind(obstacle);

        Assert.True(HelpedHit(Open, player, enemy), "Without the obstacle the help does not reach there - the test proves nothing.");
        Assert.False(HelpedHit(level, player, enemy));
    }

    [Fact]
    public void A_helped_blow_never_counts_on_the_wound_of_the_warden()
    {
        // Behind the warden, a little out of reach, looking straight at the wound on its back.
        var world = new GameWorld(Open.WithEnemies([], [], null, [(5, 8)]), 3, On);
        var warden = world.CryptWardens[0];
        var back = -Vector3.Normalize(warden.Facing);
        world.Player.PlaceAt(warden.Position + (back * (Blade.Range + warden.Body.Radius + 0.2f)));
        RunTicks(world, PlayerInput.None, 1);
        var look = Vector3.Normalize(warden.WoundMiddle - world.Player.EyePosition);
        Assert.False(MeleeStrike.Hits(world.Level, world.Player.EyePosition, look, warden.Body, Blade), "In reach anyway - the test proves nothing.");
        Assert.Equal(HitZone.Wound, warden.ZoneOfBlow(world.Player.EyePosition, look));

        var events = Swing(world, look);

        Assert.False(Assert.Single(events.OfType<CryptWardenHit>()).Critical);
    }

    [Fact]
    public void A_blow_in_reach_still_counts_on_the_wound_of_the_warden_with_the_help_on()
    {
        var world = new GameWorld(Open.WithEnemies([], [], null, [(5, 8)]), 3, On);
        var warden = world.CryptWardens[0];
        world.Player.PlaceAt(warden.Position - (Vector3.Normalize(warden.Facing) * 1.8f));
        RunTicks(world, PlayerInput.None, 1);

        var events = Swing(world, Vector3.Normalize(warden.WoundMiddle - world.Player.EyePosition));

        Assert.True(Assert.Single(events.OfType<CryptWardenHit>()).Critical);
    }

    [Fact]
    public void The_help_turns_nobodys_view()
    {
        var world = World(Open, On, 1);
        Beside(world, 0, 5f);
        PhotoStudio.Face(world.Player, world.Player.EyePosition + Vector3.UnitZ);
        var (yaw, pitch) = (world.Player.View.YawRadians, world.Player.View.PitchRadians);

        var events = Run(world, PlayerInput.None with { Melee = true }, 1);
        events.AddRange(Run(world, PlayerInput.None, 30));

        Assert.Single(events.OfType<CrossbowSkeletonHit>());
        Assert.Equal(yaw, world.Player.View.YawRadians);
        Assert.Equal(pitch, world.Player.View.PitchRadians);
    }

    [Fact]
    public void The_help_takes_no_enemy_that_is_dead()
    {
        var world = World(Open, On, 1);
        var skeleton = world.CrossbowSkeletons[0];
        Beside(world, 0, 5f);
        var eye = world.Player.EyePosition;
        Assert.Same(skeleton, MeleeAssist.Pick(world.Level, eye, Vector3.UnitZ, world.Targets, Blade, On.MeleeAssist));

        ((ITarget)skeleton).TakeDamage(1_000_000, new List<GameEvent>());

        Assert.Null(MeleeAssist.Pick(world.Level, eye, Vector3.UnitZ, world.Targets, Blade, On.MeleeAssist));
    }

    [Fact]
    public void The_help_takes_no_enemy_a_blow_would_bounce_off()
    {
        var world = GormHallWorld(balance: On);
        EnterGormHall(world);
        var gorm = world.Gorm!;
        var eye = world.Player.EyePosition;
        var look = Looking(eye, gorm, Blade.Angle / 2f + 5f);
        world.Player.PlaceAt(gorm.Position - new Vector3(0f, 0f, 2.5f));
        eye = world.Player.EyePosition;
        look = Looking(eye, gorm, Blade.Angle / 2f + 5f);
        Assert.Same(gorm, MeleeAssist.Pick(world.Level, eye, look, world.Targets, Blade, On.MeleeAssist));

        gorm.BeginPhase2(new List<GameEvent>());

        Assert.True(gorm.Deflects);
        Assert.Null(MeleeAssist.Pick(world.Level, eye, look, world.Targets, Blade, On.MeleeAssist));
    }

    // ---- Helpers ---------------------------------------------------------------------------------------------------

    private static Level Hall() =>
        LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 11).Select(row => row == 4 ? ".....P....." : "...........")));

    // The player at Feet and `skeletons` crossbow skeletons (taller than a player's eyes: the cone is asked level with them),
    // each far away until a test places it.
    private static GameWorld World(Level level, Balance balance, int skeletons)
    {
        var world = new GameWorld(level.WithEnemies([], [], skeletonCells: [.. Enumerable.Range(0, skeletons).Select(i => (9 * i, 10))]), 1, balance);
        world.Player.PlaceAt(Feet);
        return world;
    }

    // Skeleton `index` stands `outside` degrees outside the blade's cone (negative: to the other side), well within reach.
    private static void Beside(GameWorld world, int index, float outside) =>
        world.CrossbowSkeletons[index].PlaceAt(Outside(Feet, Vector3.UnitZ, outside, 2.1f));

    // A place on the floor `distance` m from the tip of the cone of a player at `feet` who looks along `forward`,
    // `outside` degrees outside that cone.
    private static Vector3 Outside(Vector3 feet, Vector3 forward, float outside, float distance)
    {
        var degrees = MathF.CopySign((Blade.Angle / 2f) + MathF.Abs(outside), outside);
        var way = Vector3.Transform(forward, Matrix4x4.CreateRotationY(degrees * MathF.PI / 180f));
        return feet - (forward * Blade.ConeStartBehind) + (way * distance);
    }

    // A level look of a player whose eyes are at `eye` that has the middle of `target` so many degrees off the cone's axis,
    // measured from its tip: found by halving, as the tip moves with the look.
    private static Vector3 Looking(Vector3 eye, ITarget target, float degrees)
    {
        var axis = target.Body.Position with { Y = Math.Clamp(eye.Y, target.Body.Position.Y, target.Body.Position.Y + target.Body.Height) };
        var straight = MathF.Atan2(axis.X - eye.X, axis.Z - eye.Z);
        var (low, high) = (0f, MathF.PI / 2f);
        var look = Vector3.UnitZ;
        for (var step = 0; step < 30; step++)
        {
            var middle = (low + high) / 2f;
            look = new Vector3(MathF.Sin(straight + middle), 0f, MathF.Cos(straight + middle));
            var fromTip = Vector3.Normalize(axis - (eye - (look * Blade.ConeStartBehind)));
            (low, high) = MathF.Acos(Vector3.Dot(look, fromTip)) * 180f / MathF.PI < degrees ? (middle, high) : (low, middle);
        }

        return look;
    }

    // An obstacle between a player and an enemy: the level, where the two stand.
    private static (Level Level, Vector3 Player, Vector3 Enemy) Behind(string obstacle)
    {
        string Row(int z, int row, string with) => z == row ? with : z == 0 ? "P.........." : "...........";
        Level Rows(string with) => LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 11).Select(z => Row(z, 5, with))));
        return obstacle switch
        {
            // One cell of stone (x 10 to 12, z 10 to 12): the line goes round its corner.
            "wall" => (Rows(".....#....."), new Vector3(12.4f, 0f, 10.5f), new Vector3(11.5f, 0f, 12.45f)),

            // A barred door across the only way, 0.3 m thick in the middle of its cell.
            "bars" => (Rows("#####g#####"), new Vector3(10.5f, 0f, 10.4f), new Vector3(11.4f, 0f, 11.65f)),

            // A slab of stone as high as a man.
            "prop" => (
                Open.WithProps([new Prop(
                    new PropKind("test", "test", PropBody.Box(2f, 0.2f, 2.5f), PropAlignment.Free, PropMaterial.Stone) { Breaks = false },
                    11f, 11f)]),
                new Vector3(10.6f, 0f, 10.4f), new Vector3(11.4f, 0f, 11.65f)),
            _ => throw new ArgumentOutOfRangeException(nameof(obstacle)),
        };
    }

    // True if a swing at a skeleton that stands 5 degrees outside the cone does it harm, with the help on.
    private static bool HelpedHit(Level level, Vector3 player, Vector3 enemy)
    {
        var world = World(level, On, 1);
        world.Player.PlaceAt(player);
        var skeleton = world.CrossbowSkeletons[0];
        skeleton.PlaceAt(enemy);
        var look = Looking(world.Player.EyePosition, skeleton, (Blade.Angle / 2f) + 5f);
        Assert.False(MeleeStrike.Hits(Open, world.Player.EyePosition, look, skeleton.Body, Blade), "Inside the plain cone.");

        var events = Swing(world, look);

        return events.OfType<CrossbowSkeletonHit>().Any();
    }

    // One swing of the blade while looking along `look`.
    private static List<GameEvent> Swing(GameWorld world, Vector3 look)
    {
        PhotoStudio.Face(world.Player, world.Player.EyePosition + look);
        var events = Run(world, PlayerInput.None with { Melee = true }, 1);
        events.AddRange(Run(world, PlayerInput.None, 1));
        return events;
    }
}
