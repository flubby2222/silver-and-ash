using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The marks of hits at doors (issue #1569): for Core a shut door is a wall across its cell, the picture shows a frame,
/// leaves and a grate set into the doorway. A mark lies on what is drawn there, or there is none. The shots are real ones of
/// the pistol; the drawn surface is made of the model files in assets/models, as the door view puts them together.
/// </summary>
public class DoorMarksTests
{
    // The player starts in cell (2,0) looking along +Z. The door stands in cell (2,3), its faces at z = 6 and z = 8 m, its
    // middle plane at z = 7 m; the doorway is x = 4..6 m.
    private const string Hall = "##P##\n#...#\n#...#\n##.##\n#...#\n#...#";
    private const float FaceZ = 6f;
    private const float PlaneZ = 7f;
    private const float MiddleX = 5f;
    private const float Ceiling = 3.5f;

    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };
    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };

    internal static GameWorld World(DoorKind kind = DoorKind.Normal, bool grate = false, Balance? balance = null) =>
        new(LevelParser.Parse(Hall), 1, balance ?? Balance.Default, [new LevelDoor(2, 3, 0, 1, RoomSide.South, kind) { HasGrate = grate }]);

    // The player stands at x/z and shoots the pistol at the target; the one impact of that tick.
    private static BulletImpact ShootAt(GameWorld world, Vector3 target, float x = MiddleX, float z = 3f)
    {
        world.Player.PlaceAt(new Vector3(x, 0f, z));
        Run(world, PlayerInput.None, 60); // the pistol's cooldown after the shot before
        Aim(world, target);
        world.Tick(Shoot);
        return Assert.Single(world.Events.OfType<BulletImpact>());
    }

    private static void Aim(GameWorld world, Vector3 target)
    {
        var aim = Vector3.Normalize(target - world.Player.EyePosition);
        var view = world.Player.View;
        view.ApplyMouse(new Vector2(view.YawRadians - MathF.Atan2(aim.X, aim.Z), view.PitchRadians - MathF.Asin(aim.Y)), 1f);
    }

    private static MarkPlace? Place(GameWorld world, BulletImpact impact) => DoorMarks.Place(impact, world.Doors, Drawn);

    // What the door view and the portcullis view draw of a door: its leaves swung as far as it says, its frame, its grate.
    internal static DrawnSurface Drawn(Door door)
    {
        var drawn = new DrawnSurface();
        if (door.Kind == DoorKind.Cracked)
        {
            return drawn; // no door model: the level draws the wall
        }

        var centre = (door.BoxMin + door.BoxMax) / 2f;
        var place = Matrix4x4.CreateRotationY(DoorPose.Yaw(door.Kind, door.Side)) * Matrix4x4.CreateTranslation(centre.X, door.BoxMin.Y, centre.Z);
        var turns = new Matrix4x4[DoorPose.Parts(door.Kind).Count];
        DoorPose.Turns(door.Kind, door.OpenFraction, DoorPose.SwingsTowardsPlusZ(door.Kind, door.OpenedFromLowSide), turns);
        Add(drawn, DoorPose.FileName(door.Kind), DoorPose.Parts(door.Kind), turns, place, true,
            name => name != DoorPose.Lock || DoorPose.ShowsLock(door.Kind, door.IsOpen));
        Add(drawn, DoorFrameLook.FileName(door.Kind, TextureVariant.A), DoorFrameLook.Parts, Still(2), place, false, _ => true);
        if (door.HasGrate)
        {
            Add(drawn, GratePose.GuideFileName(TextureVariant.A), GratePose.GuideRigParts, Still(1), place, false, _ => true);
            if (GratePose.IsDrawn(door.GrateHeight))
            {
                Add(drawn, GratePose.FileName, GratePose.Parts, Still(1), Matrix4x4.CreateTranslation(0f, door.GrateHeight, 0f) * place, true, _ => true);
            }
        }

        return drawn;
    }

    private static Matrix4x4[] Still(int parts) => Enumerable.Repeat(Matrix4x4.Identity, parts).ToArray();

    private static void Add(
        DrawnSurface drawn, string file, IReadOnlyList<RigPart> parts, Matrix4x4[] turns, Matrix4x4 place, bool moves, Func<string, bool> wanted)
    {
        var bytes = File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{file}"));
        var pivots = parts.Select(part => GlbScene.Read(bytes).Single(found => found.Name == part.Name).Pivot).ToList();
        var meshes = GlbMeshes.Read(bytes);
        var frames = new Matrix4x4[parts.Count];
        new Rig(parts, pivots).Pose(turns, place, frames);
        for (var i = 0; i < parts.Count; i++)
        {
            if (wanted(parts[i].Name))
            {
                var mesh = meshes[parts[i].Name];
                drawn.Add(mesh.Corners.Select(corner => corner - pivots[i]).ToList(), mesh.Triangles, frames[i], moves);
            }
        }
    }

    // Whether the point lies on what is drawn of the door, or on the floor, ceiling or a side of the doorway cell.
    private static bool LiesOnSomething(Door door, MarkPlace mark)
    {
        var drawn = Drawn(door);
        var onStone = drawn.Cast(mark.Point + (mark.Normal * 0.01f), -mark.Normal, 0.015f) is not null;
        var p = mark.Point;
        var onCell = MathF.Abs(p.Y - door.BoxMin.Y) < 0.002f || MathF.Abs(p.Y - door.BoxMax.Y) < 0.002f
            || MathF.Abs(p.X - door.BoxMin.X) < 0.002f || MathF.Abs(p.X - door.BoxMax.X) < 0.002f;
        return onStone || onCell;
    }

    // Issues #1569 and #1584 together: the sparks off the roaring Gorm are no mark on a door and go out with the sparks; the
    // shot into the shut portal behind the player after them lands on what is drawn of it, and its hole stays.
    [Fact]
    public void Sparks_off_the_roaring_gorm_and_a_mark_on_the_shut_portal_after_them_go_their_own_ways()
    {
        var world = GormHallWorld(balance: Balance.Default with
        {
            Gorm = Balance.Default.Gorm with { NearRange = 0f, FarRange = 0f, ChargeRange = 0f },
        });
        EnterGormHall(world);
        var portal = world.Doors[0];
        Run(world, PlayerInput.None, 2 * SimulationClock.TicksPerSecond); // the portal slams shut behind the player
        Assert.True(portal.Blocks);
        var gorm = world.Gorm!;
        gorm.BeginPhase2(new List<GameEvent>());
        var strikes = new BulletStrikes();

        Aim(world, gorm.Position + new Vector3(0f, gorm.Body.Height / 2f, 0f));
        world.Tick(Shoot);
        var off = Assert.Single(world.Events.OfType<AttackDeflected>());
        var places = world.Events.Select(gameEvent => strikes.OnEvent(gameEvent, world.Doors, Drawn)).ToList();

        Assert.All(places, Assert.Null);
        var sparks = Assert.Single(strikes.Strikes);
        Assert.True(sparks.SparksOnly);
        Assert.Equal(off.Point, sparks.Point);

        var middle = (portal.BoxMin + portal.BoxMax) / 2f;
        var impact = ShootAt(world, new Vector3(middle.X + 0.4f, 1.2f, portal.BoxMax.Z), x: middle.X, z: portal.BoxMax.Z + 4f);
        var place = strikes.OnEvent(impact, world.Doors, Drawn);

        Assert.NotNull(place);
        Assert.True(LiesOnSomething(portal, place), $"the mark hangs in the air at {place.Point}");
        Assert.NotEqual(impact.Point, place.Point);
        Assert.Equal(2, strikes.Strikes.Count);
        Assert.Same(place, strikes.Strikes[1].Place);

        for (var tick = 0; tick <= BulletStrike.EffectLastTick + 1; tick++)
        {
            strikes.Step((float)SimulationClock.SecondsPerTick);
        }

        var mark = Assert.Single(strikes.Strikes);
        Assert.Same(place, mark.Place);
        Assert.True(mark.HasHole);
    }

    // Found in the review of issue #1569: ClearRooms runs after the shooting, so the shot that kills the last enemy frees
    // the door in its own tick. The pellets that struck it while it was shut still belong on what is drawn of it.
    [Fact]
    public void Pellets_beside_the_killing_one_sit_on_the_portal_their_shot_frees()
    {
        var world = GormHallWorld(balance: Balance.Default with
        {
            Gorm = Balance.Default.Gorm with { NearRange = 0f, FarRange = 0f, ChargeRange = 0f },
        });
        EnterGormHall(world);
        var portal = world.Doors[0];
        Run(world, PlayerInput.None, 2 * SimulationClock.TicksPerSecond); // the portal slams shut behind the player
        DrawBlunderbuss(world);
        var x = (portal.BoxMin.X + portal.BoxMax.X) / 2f;
        var strikes = new BulletStrikes();

        var impacts = KillingShot(world, world.Gorm!, new Vector3(x, 0f, portal.BoxMax.Z + 2f), portal, portal.BoxMax.Z + 5f);
        var marks = impacts.Select(impact => strikes.OnEvent(impact, world.Doors, Drawn)).OfType<MarkPlace>().ToList();

        Assert.True(world.Gorm!.IsDead);
        Assert.False(portal.Blocks);
        Assert.NotEmpty(marks);
        Assert.All(marks, mark => Assert.True(LiesOnSomething(portal, mark), $"the mark hangs in the air at {mark.Point}"));

        // And none is left over in the open once the portal has swung.
        for (var tick = 0; tick < 3 * SimulationClock.TicksPerSecond; tick++)
        {
            world.Tick(PlayerInput.None);
            strikes.Step((float)SimulationClock.SecondsPerTick);
        }

        Assert.All(strikes.Strikes, strike => Assert.True(
            LiesOnSomething(portal, strike.Place!), $"the hole hangs in the air at {strike.Point}"));
    }

    [Fact]
    public void Pellets_at_an_open_leaved_door_that_their_shot_frees_do_not_hang_in_the_doorway()
    {
        var world = ArenaWithItsWallCrumbling();
        var door = world.Doors[0];
        var ghoul = Assert.Single(world.Rooms[1].Enemies);

        var impacts = KillingShot(world, ghoul, new Vector3(5f, 0f, 5f), door, 8f);
        var marks = impacts.Select(impact => Place(world, impact)).OfType<MarkPlace>().ToList();

        Assert.True(ghoul.IsDead);
        Assert.False(door.Blocks);
        Assert.All(marks, mark => Assert.True(LiesOnSomething(door, mark), $"the mark hangs in the air at {mark.Point}"));
    }

    [Fact]
    public void Pellets_at_a_cracked_wall_that_falls_with_their_shot_leave_no_mark()
    {
        var world = ArenaWithItsWallCrumbling();
        var wall = world.Doors[1];
        var ghoul = Assert.Single(world.Rooms[1].Enemies);

        var impacts = KillingShot(world, ghoul, new Vector3(5f, 0f, 11f), wall, 8f);
        var marks = impacts.Select(impact => Place(world, impact)).ToList();

        Assert.True(wall.IsOpen);
        Assert.All(marks, Assert.Null);
    }

    // The arena of issue #985: room 1 with one harmless ghoul, door 0 to the north (opened, then barred by the fight) and a
    // cracked wall to the south, struck so that it crumbles and falls with the room.
    private static GameWorld ArenaWithItsWallCrumbling()
    {
        static List<(int X, int Z)> Rows(int from, int to) =>
            Enumerable.Range(from, to - from + 1).SelectMany(z => new[] { (1, z), (2, z), (3, z) }).ToList();

        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 0, 5, 1, 0, Rows(0, 0), [], []),
            new(1, RoomKind.Combat, "arena", 0, 2, 5, 4, 1, Rows(2, 5), [(2, 4)], []),
            new(2, RoomKind.Secret, "nook", 0, 7, 5, 2, 2, Rows(7, 8), [], []),
        ];
        LevelDoor[] doors = [new(2, 1, 0, 1, RoomSide.South), new(2, 6, 1, 2, RoomSide.South, DoorKind.Cracked)];
        var harmless = Balance.Default with { Ghoul = Balance.Default.Ghoul with { AttackDamage = 0 } };
        var world = new GameWorld(
            LevelParser.Parse("#.P.#\n##.##\n#...#\n#...#\n#.G.#\n#...#\n##.##\n#...#\n#...#"), 1, harmless, doors, rooms);

        var forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };
        Run(world, PressF, 1);
        Run(world, forward, 5 * SimulationClock.TicksPerSecond, () => world.Rooms[1].IsSealed);
        Run(world, forward, 4 * SimulationClock.TicksPerSecond, () => world.Player.Position.Z > 11.4f);
        Run(world, PlayerInput.None with { Melee = true }, SimulationClock.SecondsToTicks(Balance.Default.Blade.ChargeTime) + 5);
        Run(world, PlayerInput.None, 2 * SimulationClock.TicksPerSecond);
        Assert.True(world.Doors[1].IsCrumbling, "The wall did not crumble - the test would prove nothing.");
        DrawBlunderbuss(world);
        return world;
    }

    private static void DrawBlunderbuss(GameWorld world)
    {
        world.Give(world.Player, GiveOptions.Find("blunderbuss"));
        var slot = world.Player.RangedSlots.ToList().FindIndex(held => held?.Kind == WeaponKind.Blunderbuss);
        world.Tick(PlayerInput.None with { SelectSlot = slot });
        Run(world, PlayerInput.None, 2 * SimulationClock.TicksPerSecond);
    }

    // One shot of the blunderbuss that kills `enemy`, down to its last point of health at `at`, from the player at
    // `playerZ` towards the middle of `door`: the impacts of the pellets on the shut face of that door.
    private static List<BulletImpact> KillingShot(GameWorld world, IEnemy enemy, Vector3 at, Door door, float playerZ)
    {
        var x = (door.BoxMin.X + door.BoxMax.X) / 2f;
        var face = playerZ < door.BoxMin.Z ? door.BoxMin.Z : door.BoxMax.Z;
        enemy.TakeDamage(enemy.Health - 1, []);
        enemy.PlaceAt(at);
        world.Player.PlaceAt(new Vector3(x, 0f, playerZ));
        Aim(world, new Vector3(x, 0.6f, face)); // low: a ghoul stands crouched
        Assert.True(door.Blocks);
        world.Tick(Shoot);

        var impacts = world.Events.OfType<BulletImpact>()
            .Where(impact => DoorMarks.DoorAt(world.Doors, impact.Point) == door && MathF.Abs(impact.Point.Z - face) < 0.001f)
            .ToList();
        Assert.True(impacts.Count >= 2, $"Only {impacts.Count} pellets struck the door - the test would prove little.");
        return impacts;
    }

    // Found by the tester of #1625: through an open or opening door Core ends on the side of the cell, deep behind the drawn
    // post - the mark has to sit on the post.
    [Theory]
    [InlineData(DoorKind.Normal, 10)]
    [InlineData(DoorKind.Normal, 600)]
    [InlineData(DoorKind.Locked, 10)]
    [InlineData(DoorKind.Locked, 600)]
    [InlineData(DoorKind.Iron, 10)]
    [InlineData(DoorKind.Iron, 600)]
    public void A_shot_at_the_post_of_a_door_that_opens_or_stands_open_marks_the_post(DoorKind kind, int ticksSinceItOpened)
    {
        foreach (var inFromTheJamb in (float[])[0.14f, 0.24f, 0.3f])
        {
            foreach (var y in (float[])[0.6f, 1.2f, 2.1f])
            {
                var world = World(kind);
                var door = world.Doors[0];
                OpenByHand(world, FaceZ - 1f, ticksSinceItOpened);
                world.Player.PlaceAt(new Vector3(door.BoxMin.X + 1f, 0f, FaceZ - 3f));
                Aim(world, new Vector3(door.BoxMin.X + inFromTheJamb, y, FaceZ));
                var eye = world.Player.EyePosition;
                world.Tick(Shoot);
                var impact = Assert.Single(world.Events.OfType<BulletImpact>());

                var mark = Place(world, impact)!;

                Assert.False(door.Blocks);
                Assert.True(HiddenByStone(door, eye, impact.Point), $"{inFromTheJamb}/{y}: Core's point is in sight - nothing to prove");
                Assert.False(HiddenByStone(door, eye, mark.Point), $"{inFromTheJamb}/{y}: the mark at {mark.Point} is behind the post");
                var onStone = Drawn(door).Cast(mark.Point + (mark.Normal * 0.01f), -mark.Normal, 0.02f) is { Moves: false };
                Assert.True(onStone, $"{inFromTheJamb}/{y}: the mark at {mark.Point} is on no stone");
            }
        }
    }

    // The search for stone before a hit goes neither behind a shooter who stands in the doorway, nor onto a leaf that swung
    // out before the face of the doorway: every mark is ahead of the shooter, and one before the face is on still stone.
    [Theory]
    [InlineData(DoorKind.Normal)]
    [InlineData(DoorKind.Locked)]
    [InlineData(DoorKind.Iron)]
    public void A_mark_at_an_open_door_is_never_behind_the_shooter_nor_on_a_leaf_in_front_of_it(DoorKind kind)
    {
        var pulled = 0;
        var wrong = new List<string>();
        foreach (var openedFrom in (float[])[FaceZ - 1f, FaceZ + 3f])
        {
            var world = World(kind);
            var door = world.Doors[0];
            OpenByHand(world, openedFrom, 600);
            var drawn = Drawn(door);
            foreach (var eyeX in (float[])[MiddleX - 0.6f, MiddleX, MiddleX + 0.6f])
            {
                foreach (var eyeZ in (float[])[FaceZ - 2f, FaceZ + 0.4f, FaceZ + 0.8f])
                {
                    foreach (var wall in (float[])[door.BoxMin.X, door.BoxMax.X])
                    {
                        for (var z = FaceZ + 0.5f; z < FaceZ + 2f; z += 0.2f)
                        {
                            for (var y = 0.2f; y < Ceiling; y += 0.3f)
                            {
                                var eye = new Vector3(eyeX, 1.6f, eyeZ);
                                var direction = Vector3.Normalize(new Vector3(wall, y, z) - eye);
                                var hit = Raycast.AgainstLevel(world.Level, eye, direction, 30f)!.Value;
                                var impact = new BulletImpact(hit.Point, hit.Normal) { Direction = direction };
                                if (DoorMarks.DoorAt(world.Doors, impact.Point) is null || Place(world, impact) is not { } mark
                                    || Vector3.Distance(mark.Point, impact.Point) < 0.01f)
                                {
                                    continue;
                                }

                                pulled++;
                                var onStone = drawn.Cast(mark.Point - (direction * 0.01f), direction, 0.02f) is { Moves: false };
                                var behind = Vector3.Dot(mark.Point - eye, direction) <= 0f;
                                if (onStone ? behind : mark.Point.Z < FaceZ - 0.02f)
                                {
                                    wrong.Add($"eye {eye}, at {impact.Point}: {mark.Point}");
                                }
                            }
                        }
                    }
                }
            }
        }

        Assert.True(pulled > 0, "no mark moved - the test would prove nothing");
        Assert.True(wrong.Count == 0, $"{wrong.Count} of {pulled} marks pulled to the wrong place, first {string.Join("; ", wrong.Take(4))}");
    }

    // As in the game: a player at `fromZ` presses F at the door, which swings away from them.
    private static void OpenByHand(GameWorld world, float fromZ, int ticksSince)
    {
        world.Player.AddKeys(1);
        world.Player.PlaceAt(new Vector3(MiddleX, 0f, fromZ));
        Aim(world, new Vector3(MiddleX, 1.2f, PlaneZ));
        Run(world, PressF, 1);
        Run(world, PlayerInput.None, ticksSince);
        Assert.True(world.Doors[0].IsOpen);
    }

    private static bool HiddenByStone(Door door, Vector3 eye, Vector3 point)
    {
        var way = point - eye;
        return Drawn(door).Cast(eye, Vector3.Normalize(way), way.Length() - 0.02f) is { Moves: false };
    }

    [Theory]
    [InlineData(DoorKind.Normal)]
    [InlineData(DoorKind.Locked)]
    [InlineData(DoorKind.Iron)]
    public void A_shot_at_the_middle_of_a_shut_door_marks_its_leaf(DoorKind kind)
    {
        var world = World(kind);
        var impact = ShootAt(world, new Vector3(MiddleX + 0.4f, 1.2f, FaceZ));
        Assert.Equal(FaceZ, impact.Point.Z, 0.001f); // for Core the face of the cell

        var mark = Place(world, impact);

        Assert.NotNull(mark);
        Assert.InRange(mark.Point.Z, PlaneZ - 0.2f, PlaneZ);
        Assert.True(LiesOnSomething(world.Doors[0], mark), $"the mark hangs in the air at {mark.Point}");
    }

    [Theory]
    [InlineData(DoorKind.Normal)]
    [InlineData(DoorKind.Locked)]
    [InlineData(DoorKind.Iron)]
    public void A_shot_at_the_lintel_marks_the_stone_set_back_in_the_doorway(DoorKind kind)
    {
        var world = World(kind);
        var impact = ShootAt(world, new Vector3(MiddleX, 3.2f, FaceZ));

        var mark = Place(world, impact);

        Assert.NotNull(mark);
        Assert.True(mark.Point.Z > FaceZ + 0.25f, $"the mark stays on the face, {mark.Point}");
        Assert.True(LiesOnSomething(world.Doors[0], mark), $"the mark hangs in the air at {mark.Point}");
    }

    [Fact]
    public void A_slanted_shot_keeps_its_line_to_the_mark()
    {
        var world = World();
        var impact = ShootAt(world, new Vector3(MiddleX + 0.3f, 2.2f, FaceZ), x: 3f, z: 4f);
        var mark = Place(world, impact);

        Assert.NotNull(mark);
        var along = Vector3.Dot(mark.Point - impact.Point, impact.Direction);
        Assert.True(along > 0.3f, $"the mark is not farther along the shot: {mark.Point}");
        var off = Vector3.Distance(mark.Point, impact.Point + (impact.Direction * along));
        Assert.True(off < 0.001f, $"the mark left the line of the shot by {off} m");
    }

    [Fact]
    public void A_shot_at_the_threshold_marks_the_floor_of_the_doorway()
    {
        var world = World();
        var impact = ShootAt(world, new Vector3(MiddleX, 0.05f, FaceZ), z: 4f);

        var mark = Place(world, impact);

        Assert.NotNull(mark);
        Assert.Equal(0f, mark.Point.Y, 0.001f);
        Assert.Equal(Vector3.UnitY, mark.Normal);
        Assert.InRange(mark.Point.Z, FaceZ, PlaneZ);
    }

    [Fact]
    public void A_shot_through_a_gap_of_the_grate_leaves_no_mark_and_one_at_a_bar_sits_on_it()
    {
        var world = World(grate: true);
        var door = world.Doors[0];
        door.Open(new Vector3(MiddleX, 0f, 3f));
        door.Bar();
        for (var i = 0; i < 600; i++)
        {
            door.Tick();
        }

        var marks = new List<MarkPlace?>();
        for (var x = MiddleX - 0.6f; x <= MiddleX + 0.6f; x += 0.02f)
        {
            var impact = new BulletImpact(new Vector3(x, 1.2f, FaceZ), -Vector3.UnitZ) { Direction = Vector3.UnitZ };
            marks.Add(Place(world, impact));
        }

        Assert.Contains(marks, mark => mark is null);
        var onBars = marks.OfType<MarkPlace>().Where(mark => MathF.Abs(mark.Point.Z - PlaneZ) < 0.2f).ToList();
        Assert.NotEmpty(onBars);
        Assert.All(marks.OfType<MarkPlace>(), mark => Assert.True(mark.Point.Z <= PlaneZ + DoorMarks.PastThePlane, $"{mark.Point}"));

        // The grate rises: the marks on it go with it, so they are gone.
        door.Lift();
        for (var i = 0; i < 60; i++)
        {
            door.Tick();
        }

        Assert.All(onBars, mark => Assert.False(mark.IsStillThere));
    }

    public static TheoryData<DoorKind, bool> ShutAndOpenDoors() => new()
    {
        { DoorKind.Normal, false },
        { DoorKind.Normal, true },
        { DoorKind.Locked, false },
        { DoorKind.Locked, true },
        { DoorKind.Iron, false },
        { DoorKind.Iron, true },
    };

    // Shots all over the face of the doorway, straight and slanted - posts, lintel, threshold, leaves: no mark hangs in the air.
    [Theory]
    [MemberData(nameof(ShutAndOpenDoors))]
    public void No_mark_of_any_shot_at_a_doorway_hangs_in_the_air(DoorKind kind, bool open)
    {
        var world = World(kind);
        var door = world.Doors[0];
        if (open)
        {
            door.Open(new Vector3(MiddleX, 0f, 3f));
            for (var i = 0; i < 600; i++)
            {
                door.Tick();
            }
        }

        // The open doorway is free for Core; the face is where a shut door would be, so the shot is taken on to the walls.
        var level = open ? LevelParser.Parse(Hall) : world.Level;
        var shots = 0;
        var floating = new List<string>();
        foreach (var eyeX in (float[])[MiddleX - 1.8f, MiddleX, MiddleX + 1.8f])
        {
            for (var x = MiddleX - 0.98f; x < MiddleX + 1f; x += 0.07f)
            {
                for (var y = 0.03f; y < Ceiling; y += 0.11f)
                {
                    var eye = new Vector3(eyeX, 1.6f, 3.5f);
                    var direction = Vector3.Normalize(new Vector3(x, y, FaceZ) - eye);
                    var hit = Raycast.AgainstLevel(level, eye, direction, 30f)!.Value;
                    var impact = new BulletImpact(hit.Point, hit.Normal) { Direction = direction };
                    if (DoorMarks.DoorAt(world.Doors, impact.Point) is null || Place(world, impact) is not { } mark
                        || DoorMarks.DoorAt(world.Doors, mark.Point) is null)
                    {
                        continue;
                    }

                    shots++;
                    if (!LiesOnSomething(door, mark))
                    {
                        floating.Add($"eye {eyeX} at {x:F2}/{y:F2}: {mark.Point}");
                    }
                }
            }
        }

        Assert.True(open || shots > 2000, $"only {shots} shots left a mark in the doorway");
        Assert.True(floating.Count == 0, $"{floating.Count} of {shots} marks hang in the air, first {string.Join("; ", floating.Take(5))}");
    }

    // The boss portal: 4 m wide, 6 m high, two cells.
    [Fact]
    public void No_mark_of_any_shot_at_the_shut_boss_portal_hangs_in_the_air()
    {
        var world = Gameplay.BossDoorTests.World();
        var door = world.Doors[Gameplay.BossDoorTests.BossDoor];
        var face = door.BoxMin.Z;
        var middle = (door.BoxMin.X + door.BoxMax.X) / 2f;
        var marks = 0;
        var floating = new List<string>();
        for (var x = middle - 1.95f; x < middle + 2f; x += 0.13f)
        {
            for (var y = 0.03f; y < door.BoxMax.Y; y += 0.19f)
            {
                var eye = new Vector3(middle + 0.3f, 1.6f, face - 1.5f);
                var direction = Vector3.Normalize(new Vector3(x, y, face) - eye);
                var hit = Raycast.AgainstLevel(world.Level, eye, direction, 30f)!.Value;
                var impact = new BulletImpact(hit.Point, hit.Normal) { Direction = direction };
                if (DoorMarks.DoorAt(world.Doors, impact.Point) is null || Place(world, impact) is not { } mark)
                {
                    continue;
                }

                marks++;
                if (!LiesOnSomething(door, mark))
                {
                    floating.Add($"at {x:F2}/{y:F2}: {mark.Point}");
                }
            }
        }

        Assert.True(marks > 500, $"only {marks} shots left a mark");
        Assert.True(floating.Count == 0, $"{floating.Count} of {marks} marks hang in the air, first {string.Join("; ", floating.Take(5))}");
    }

    [Fact]
    public void A_shot_beside_a_door_marks_the_wall_as_before()
    {
        var world = World();
        var impact = ShootAt(world, new Vector3(2.5f, 1.2f, FaceZ));

        var mark = Place(world, impact);

        Assert.NotNull(mark);
        Assert.Equal(impact.Point, mark.Point);
        Assert.Equal(impact.Normal, mark.Normal);
        Assert.True(mark.Supports(mark.Point + new Vector3(0.5f, 0f, 0f)));
    }

    [Fact]
    public void A_door_without_any_drawn_model_keeps_the_mark_on_its_face_until_it_opens()
    {
        var world = World();
        var impact = ShootAt(world, new Vector3(MiddleX, 1.2f, FaceZ));

        var mark = DoorMarks.Place(impact, world.Doors, _ => new DrawnSurface());

        Assert.NotNull(mark);
        Assert.Equal(impact.Point, mark.Point);
        Assert.True(mark.IsStillThere);
        Open(world);
        Assert.False(mark.IsStillThere);
    }

    [Fact]
    public void The_hole_on_a_leaf_goes_when_the_door_opens_and_one_on_the_stone_stays()
    {
        var world = World();
        var onLeaf = Place(world, ShootAt(world, new Vector3(MiddleX + 0.4f, 1.2f, FaceZ)))!;
        var onStone = Place(world, ShootAt(world, new Vector3(MiddleX, 3.2f, FaceZ)))!;
        var strikes = new BulletStrikes();
        strikes.Put(WeaponKind.Pistol, onLeaf);
        strikes.Put(WeaponKind.Pistol, onStone);
        strikes.Step(0f);
        strikes.Step(0.1f);
        Assert.Equal(2, strikes.Strikes.Count);

        Open(world);
        strikes.Step(0.1f);

        var left = Assert.Single(strikes.Strikes);
        Assert.Same(onStone, left.Place);
    }

    // A narrow ledge in the doorway: of the hole only the squares that lie on it are drawn.
    [Fact]
    public void Squares_of_a_hole_that_would_hang_over_an_edge_are_left_out()
    {
        var world = World();
        var impact = ShootAt(world, new Vector3(MiddleX, 1.2f, FaceZ));
        var z = FaceZ + 0.5f;
        var point = impact.Point + (impact.Direction * ((z - impact.Point.Z) / impact.Direction.Z));
        var ledge = DoorMarks.Place(impact, world.Doors, _ =>
        {
            var drawn = new DrawnSurface();
            Vector3[] corners =
            [
                new(point.X - 0.02f, point.Y - 0.5f, z), new(point.X + 0.02f, point.Y - 0.5f, z),
                new(point.X + 0.02f, point.Y + 0.5f, z), new(point.X - 0.02f, point.Y + 0.5f, z),
            ];
            drawn.Add(corners, [0, 1, 2, 0, 2, 3], Matrix4x4.Identity, moves: false);
            return drawn;
        })!;

        var strikes = new BulletStrikes();
        strikes.Put(WeaponKind.Pistol, ledge);
        var strike = Assert.Single(strikes.Strikes);
        strike.Step(0f);
        strike.Step(0.1f);
        var squares = new StrikeSquare[BulletStrike.HoleSquareCount];
        var count = strike.HoleSquares(squares);

        Assert.InRange(count, 1, BulletStrike.HoleSquareCount - 4);
        Assert.All(squares.Take(count), square => Assert.InRange(square.Centre.X, point.X - 0.021f, point.X + 0.021f));
    }

    [Fact]
    public void A_stake_or_a_knife_makes_no_strike()
    {
        var strikes = new BulletStrikes();

        strikes.Put(WeaponKind.StakeCrossbow, MarkPlace.AsHit(new BulletImpact(Vector3.Zero, Vector3.UnitZ)));

        Assert.Empty(strikes.Strikes);
    }

    [Fact]
    public void The_impact_of_a_shot_says_which_way_it_flew()
    {
        var world = World();

        var impact = ShootAt(world, new Vector3(MiddleX + 0.5f, 2f, FaceZ), x: 4f);

        Assert.True(Vector3.Distance(world.Player.View.Forward, impact.Direction) < 1e-4f, $"flew along {impact.Direction}");
    }

    private static void Open(GameWorld world)
    {
        world.Player.PlaceAt(new Vector3(MiddleX, 0f, FaceZ - 1f));
        world.Player.View.ApplyMouse(new Vector2(world.Player.View.YawRadians, world.Player.View.PitchRadians), 1f);
        Run(world, PressF, 1);
        Run(world, PlayerInput.None, 200);
        Assert.True(world.Doors[0].IsOpen);
    }
}
