using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issues #1855 and #1867: the barrels, buckets, the urn and the jug of Gorm's hall break and give silver like the same
/// props anywhere else. They are set by the room's fittings, where the pictures of them stood before, and move nothing in
/// the other rooms.
/// </summary>
public class HallPropTests
{
    private const int Second = SimulationClock.TicksPerSecond;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly RoomTemplate Hall =
        Templates.Single(template => template.Kind == RoomKind.Boss && template.Fittings is not null);

    // Every prop holds silver, amounts far apart so that one piece is told from another.
    private static readonly Balance Full = Balance.Default with
    {
        Props = Balance.Default.Props with { SilverChances = SilverChanceOfEveryKind(1f), SilverMin = 1, SilverMax = 1000 },
    };

    public static TheoryData<int, string> Attacks => new()
    {
        { 0, "blow" }, { 0, "shot" }, { 0, "knife" }, { 0, "dash" }, { 1, "blow" }, { 1, "shot" }, { 1, "knife" }, { 1, "dash" },
    };

    // As it is drawn, and mirrored and turned.
    private static GeneratedLevel Built(int hall, Balance balance, bool withEnemies = false) =>
        new RoomPreview(hall == 0 ? Hall : Hall.Mirrored().Rotated(1), withEnemies).Build(1, balance);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void The_hall_has_two_barrels_two_buckets_an_urn_and_the_jug_to_break(int hall)
    {
        var built = Built(hall, Full);
        var world = new GameWorld(built.Level, balance: Full);

        // Issue #1867: the jug was a picture of the room and now breaks like the others.
        Assert.Equal(
            ["barrel", "barrel", "bucket", "bucket", "jug", "urn"],
            world.Props.Select(piece => piece.Prop.Kind.Name).Order());
        Assert.All(world.Props, piece => Assert.True(piece.Prop.Kind.Breaks && piece.Silver > 0 && piece.Prop.Foot == 0f));
        // Only the props draw them: no picture of one stands beside it.
        Assert.DoesNotContain(
            built.Fittings.Models, model => model.Model is "prop_fass" or "prop_eimer" or "prop_urne" or "prop_tonkrug" or "tonkrug");
    }

    // By the west wall, turned as its picture was, but 1.1 m further along than that stood: there it was below the console of
    // a fire bowl, and a player on it got under the console ducked only (issue #1758). The acceptance criterion of issue #1867
    // names this place. The preview puts a ring of wall round the hall, so its places are those of the fittings file plus that.
    [Fact]
    public void The_jug_stands_by_the_west_wall_clear_of_the_bowl()
    {
        var jug = Assert.Single(Built(0, Full).Level.Props, prop => prop.Kind == PropLibrary.Jug);

        var ring = RoomPreview.Ring * Level.CellSize;
        Assert.Equal(new Vector2(2.32f + ring, 21.45f + ring), jug.Centre);
        Assert.Equal((0f, new PropPose(60f)), (jug.Foot, jug.Pose));
    }

    // Issue #1867: the picture of the jug held nobody back; the jug that breaks does, as the urn and the barrels.
    [Fact]
    public void A_player_walking_at_the_jug_is_held_back_and_it_stays_whole()
    {
        var built = Built(0, Full);
        var jug = Assert.Single(built.Level.Props, prop => prop.Kind == PropLibrary.Jug);
        var world = new GameWorld(built.Level, built.Seed, Full);
        world.Player.PlaceAt(new Vector3(jug.Centre.X + 2f, 0f, jug.Centre.Y));
        PhotoStudio.Face(world.Player, new Vector3(jug.Centre.X, world.Player.EyePosition.Y, jug.Centre.Y));

        var events = Run(world, PlayerInput.None with { Move = new Vector2(0f, 1f) }, Second);

        var held = jug.Centre.X + jug.Kind.Body.HalfSize.X + BodySizes.Player.Radius;
        Assert.InRange(world.Player.Position.X, held - 0.02f, held + 0.02f);
        Assert.Empty(events.OfType<PropBroken>());
        Assert.Contains(jug, world.Level.Props);
    }

    // The broken jug is wider than the room behind it: turned to one who stands beside it, its shards would be in the wall,
    // so they are turned straight out from it - in every way the hall can lie.
    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(false, 2)]
    [InlineData(false, 3)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    [InlineData(true, 3)]
    public void The_shards_of_the_jug_lie_before_the_wall(bool mirrored, int turns)
    {
        var template = (mirrored ? Hall.Mirrored() : Hall).Rotated(turns);
        var level = new RoomPreview(template, withEnemies: false).Build(1, Full).Level;
        var jug = Assert.Single(level.Props, prop => prop.Kind == PropLibrary.Jug);
        var corners = GlbMeshes.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/prop_tonkrug_broken.glb")))
            .Values.SelectMany(mesh => mesh.Corners).ToList();
        bool InTheWall(float turn) => corners.Select(corner => Vector3.Transform(corner, Matrix4x4.CreateRotationY(turn)))
            .Any(corner => level.CellAt(new Vector3(jug.Centre.X + corner.X, 0f, jug.Centre.Y + corner.Z)).IsSolid);

        Assert.True(corners.Max(corner => new Vector2(corner.X, corner.Z).Length()) <= PropRemains.Reaches[PropLibrary.Jug]);
        Assert.False(InTheWall(Assert.NotNull(PropRemains.TurnFromWall(level, jug))));
        Assert.Contains(Enumerable.Range(0, 36), step => InTheWall(step * MathF.Tau / 36f));
    }

    // Only the jug by its wall: the other pieces of the hall, and a jug out in the room, turn to the one who broke them.
    [Fact]
    public void Nothing_else_in_the_hall_turns_its_remains_from_a_wall()
    {
        var level = Built(0, Full).Level;
        var jug = Assert.Single(level.Props, prop => prop.Kind == PropLibrary.Jug);
        var inTheRoom = new Prop(PropLibrary.Jug, jug.Centre.X + 6f, jug.Centre.Y, 0f, 0);

        Assert.All(level.Props.Where(prop => prop != jug), prop => Assert.Null(PropRemains.TurnFromWall(level, prop)));
        Assert.Null(PropRemains.TurnFromWall(level, inTheRoom));
    }

    // Named last in the fittings: the barrels, buckets and the urn hold what they held before the jug broke too.
    [Fact]
    public void The_jug_moves_no_silver_of_the_other_pieces_of_the_hall()
    {
        var jugless = Templates.Select(template => template == Hall ? WithoutProps(template, PropLibrary.Jug) : template).ToList();
        var (with, without) = (new LevelZero(Templates), new LevelZero(jugless));
        var silver = 0;
        for (var seed = 1; seed <= 40; seed++)
        {
            var (mine, theirs) = (with.NewRun(seed, Full).Props, without.NewRun(seed, Full).Props);

            Assert.Equal(PropLibrary.Jug, mine[^1].Prop.Kind);
            Assert.Equal(theirs.Select(piece => (piece.Prop, piece.Silver)), mine.Take(mine.Count - 1).Select(piece => (piece.Prop, piece.Silver)));
            silver += theirs.Sum(piece => piece.Silver);
        }

        Assert.True(silver > 0, "No silver without the jug - the test would prove nothing.");
    }

    [Theory]
    [MemberData(nameof(Attacks))]
    public void Every_piece_of_the_hall_breaks_and_drops_its_silver(int hall, string attack)
    {
        var built = Built(hall, Full);
        var pieces = built.Level.Props.Count;
        // Issue #1867: the jug is the sixth.
        Assert.Equal(6, pieces);

        for (var id = 0; id < pieces; id++)
        {
            Assert.True(BreaksFromSomewhere(built, id, attack), $"No {attack} breaks piece {id} ({built.Level.Props[id].Kind.Name}).");
        }
    }

    [Fact]
    public void The_props_of_the_hall_move_no_silver_no_chest_and_no_light_anywhere_else()
    {
        // The same levels once without the breakable pieces of the hall: everything else must be exactly as with them.
        var bare = Templates.Select(template => template == Hall ? WithoutProps(template) : template).ToList();
        var (with, without) = (new LevelZero(Templates), new LevelZero(bare));
        var silver = 0;
        for (var seed = 1; seed <= 40; seed++)
        {
            var (a, b) = (with.Build(seed, Full), without.Build(seed, Full));
            var (mine, theirs) = (with.NewRun(seed, Full).Props, without.NewRun(seed, Full).Props);

            // Issue #1867: six pieces of the hall now.
            Assert.Equal(theirs.Count + 6, mine.Count);
            Assert.Equal(theirs.Select(piece => (piece.Prop, piece.Silver)), mine.Take(theirs.Count).Select(piece => (piece.Prop, piece.Silver)));
            Assert.Equal(b.Level.Lights(), a.Level.Lights());
            Assert.Equal(b.Chests, a.Chests);
            Assert.Equal(b.Teleporters, a.Teleporters);
            Assert.Equal(b.Well, a.Well);
            silver += theirs.Sum(piece => piece.Silver);
        }

        Assert.True(silver > 0, "No silver outside the hall - the test would prove nothing.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Silver_broken_out_in_the_sealed_hall_flies_to_a_player_after_the_win(int hall)
    {
        var built = Built(hall, Full, withEnemies: true);
        var world = new GameWorld(built.Level, built.Seed, Full, built.Doors, built.Rooms);

        // A player inside the hall, at the piece farthest from the first one: the doors shut behind them.
        var first = built.Level.Props[0].Centre;
        var far = built.Level.Props.OrderBy(prop => Vector2.Distance(prop.Centre, first)).Last().Centre;
        var gorm = built.Level.BossPositions.Single();
        var inwards = Vector3.Normalize(new Vector3(gorm.X - far.X, 0f, gorm.Z - far.Y));
        world.Player.PlaceAt(new Vector3(far.X, 0f, far.Y) + (2f * inwards));
        RunTicks(world, PlayerInput.None, 1);
        var room = world.Rooms.Single(each => each.Kind == RoomKind.Boss);
        Assert.True(room.IsSealed, "The hall is not sealed - the test would prove nothing.");

        var piece = world.Props[0];
        world.HitAtOnce(piece, piece.HitsToBreak, Vector3.UnitZ);
        var pile = Assert.Single(world.Events.OfType<SilverDropped>());
        Assert.Equal(piece.Silver, pile.Amount);
        Assert.True(FlatDistance(world.Player.Position, pile.Position) > 6f, "The player stands by the silver - no flight to see.");

        var before = Run(world, PlayerInput.None, Second);
        Assert.DoesNotContain(before.OfType<SilverTaken>(), taken => taken.PileId == pile.PileId);

        world.Gorm!.TakeDamage(world.Gorm.Health, []);
        var after = Run(world, PlayerInput.None, 20 * Second);
        Assert.Contains(after.OfType<SilverTaken>(), taken => taken.PileId == pile.PileId && taken.Amount == pile.Amount);
    }

    [Fact]
    public void The_film_breaks_the_bucket_by_a_shot_and_then_both_barrels_by_a_blow()
    {
        var scene = MotionScenes.Find("hall-props-break")!;
        var setup = scene.Build(new PhotoStudio(Templates, Balance.Default));
        var world = setup.World;
        var (blade, pistol) = ((WeaponKind?)world.Player.Melee, (WeaponKind?)world.Player.Ranged.Kind);
        var broken = new List<(string, WeaponKind?)>();
        var piles = 0;

        setup.Film(scene.FrameEvery, _ => { }, afterTick: () =>
        {
            broken.AddRange(world.Events.OfType<PropBroken>().Select(each => (each.Prop.Kind.Name, each.Weapon)));
            piles += world.Events.OfType<SilverTaken>().Count();
        });

        Assert.Equal([("bucket", pistol), ("barrel", blade), ("barrel", blade)], broken);
        // The player walks over all three piles.
        Assert.Equal(3, piles);
    }

    // Issue #1867: the two films of the jug show it break, by the weapon their name says, and the player walk over its silver.
    [Theory]
    [InlineData("hall-jug-blow", false)]
    [InlineData("hall-jug-shot", true)]
    public void The_film_of_the_jug_breaks_it_and_walks_over_its_silver(string name, bool shot)
    {
        var scene = MotionScenes.Find(name)!;
        var setup = scene.Build(new PhotoStudio(Templates, Balance.Default));
        var world = setup.World;
        var weapon = shot ? (WeaponKind?)world.Player.Ranged.Kind : world.Player.Melee;
        var broken = new List<(string, WeaponKind?)>();
        var piles = 0;

        setup.Film(scene.FrameEvery, _ => { }, afterTick: () =>
        {
            broken.AddRange(world.Events.OfType<PropBroken>().Select(each => (each.Prop.Kind.Name, each.Weapon)));
            piles += world.Events.OfType<SilverTaken>().Count();
        });

        Assert.Equal([("jug", weapon)], broken);
        Assert.Equal(1, piles);
    }

    [Fact]
    public void A_fitting_to_break_is_read_with_its_place_and_turn()
    {
        var fittings = RoomFittingsParser.Parse("breakable urn 3 0 5 -20", "boss/test.fittings", Hall, _ => false);

        var piece = Assert.Single(Assert.Single(fittings.Groups).Pieces);

        Assert.Equal(new FittedProp(PropLibrary.Urn, new Vector3(3f, 0f, 5f), -20f), piece);
    }

    [Theory]
    [InlineData("breakable table 3 0 5 0")]
    [InlineData("breakable candle 3 0 5 0")]
    [InlineData("breakable vase 3 0 5 0")]
    [InlineData("breakable urn 3 0 5")]
    [InlineData("breakable urn 3 0 5 0 7")]
    public void A_fitting_that_cannot_break_or_is_not_round_is_refused_with_its_line(string line)
    {
        var problem = Assert.Throws<LevelFormatException>(
            () => RoomFittingsParser.Parse($"# comment\n{line}", "boss/test.fittings", Hall, _ => false));

        Assert.Contains("boss/test.fittings", problem.Message);
        Assert.Contains("line 2", problem.Message);
    }

    [Fact]
    public void A_prop_set_freely_keeps_its_picture_as_it_drops_and_turns_it_as_it_falls_aside()
    {
        var level = LevelParser.Parse("#####\n#...#\n#...#\n#...#\n#.P.#\n#####");
        var urn = new Prop(PropLibrary.Urn, 5f, 5f, 1f, 3) { Pose = new PropPose(-70f, IsMirrored: true) };

        var down = PropLanding.StraightDown(level, urn, []);
        var aside = PropLanding.Of(level, urn, Vector3.UnitZ, 0.8f, [], [], new HashSet<(int X, int Z)>());

        Assert.Equal((0f, urn.Pose), (down.Foot, down.Pose));
        Assert.NotEqual(urn.Centre, aside.Centre);
        Assert.Equal(new PropPose(20f, IsMirrored: true), aside.Pose);
    }

    // The template without the breakable pieces of its fittings, or only without those of one kind.
    private static RoomTemplate WithoutProps(RoomTemplate template, PropKind? only = null)
    {
        var fittings = template.Fittings!;
        var groups = fittings.Groups
            .Select(group => group with { Pieces = [.. group.Pieces.Where(piece => piece is not FittedProp prop || (only is not null && prop.Kind != only))] })
            .Where(group => group.Pieces.Count > 0).ToList();
        return template.WithFittings(fittings with { Groups = groups });
    }

    // Whether there is a spot from which a player breaks this piece with the attack, tick by tick, and then gets the event
    // with the weapon used and the silver of the piece at its foot.
    private static bool BreaksFromSomewhere(GeneratedLevel built, int id, string attack)
    {
        var prop = built.Level.Props[id];
        var target = new Vector3(prop.Centre.X, prop.Foot + (prop.Kind.Body.Height / 2f), prop.Centre.Y);
        foreach (var distance in (float[])[1.3f, 1.8f, 2.4f])
        {
            for (var step = 0; step < 16; step++)
            {
                var turn = step * MathF.Tau / 16f;
                var spot = new Vector3(prop.Centre.X + (MathF.Sin(turn) * distance), 0f, prop.Centre.Y + (MathF.Cos(turn) * distance));
                if (built.Level.CellAt(spot).IsSolid || CharacterCollision.Overlaps(built.Level, spot, BodySizes.Player.Radius))
                {
                    continue;
                }

                var world = new GameWorld(built.Level, built.Seed, Full);
                var events = Attack(world, spot, target, attack);
                var broken = events.OfType<PropBroken>().FirstOrDefault(each => each.PropId == id);
                if (broken is null)
                {
                    continue;
                }

                WeaponKind? used = attack switch { "blow" => world.Player.Melee, "dash" => null, _ => world.Player.Ranged.Kind };
                Assert.Equal(used, broken.Weapon);
                var foot = new Vector3(prop.Centre.X, prop.Foot, prop.Centre.Y);
                var pile = Assert.Single(events.OfType<SilverDropped>(), dropped => Vector3.Distance(dropped.Position, foot) < 0.01f);
                Assert.Equal(world.Props[id].Silver, pile.Amount);
                Assert.DoesNotContain(prop, world.Level.Props);
                return true;
            }
        }

        return false;
    }

    private static List<GameEvent> Attack(GameWorld world, Vector3 spot, Vector3 target, string attack)
    {
        if (attack == "knife")
        {
            world.Player.Equip(0, WeaponKind.ThrowingKnives);
        }

        world.Player.PlaceAt(spot);
        var events = Run(world, PlayerInput.None, Second / 2);
        // A dash goes where the player looks: level for it, at the piece for everything else.
        PhotoStudio.Face(world.Player, attack == "dash" ? target with { Y = world.Player.EyePosition.Y } : target);
        if (attack == "dash")
        {
            var forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };
            events.AddRange(Run(world, forward with { Jump = true }, 1));
            events.AddRange(Run(world, forward, 1));
            events.AddRange(Run(world, forward with { Dash = true }, 1));
            events.AddRange(Run(world, forward, SimulationClock.SecondsToTicks(world.Balance.Player.DashDuration)));
        }
        else
        {
            events.AddRange(Run(world, attack == "blow" ? PlayerInput.None with { Melee = true } : PlayerInput.None with { Shoot = true }, 1));
        }

        events.AddRange(Run(world, PlayerInput.None, Second));
        return events;
    }
}
