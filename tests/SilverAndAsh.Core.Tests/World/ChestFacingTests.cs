using System.Numerics;
using SilverAndAsh.Core.Course;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// The cases of the chests' fronts (issue #990) that generated levels do not show on their own: the fallbacks, and what a
/// chest turned sideways does in the world. The rule over many seeds is in <see cref="ChestPlacementTests"/>.
/// </summary>
public class ChestFacingTests
{
    // A walled hall of 5 x 5 floor cells; the chest of these cases stands in its middle (3, 3).
    private const string Hall = "#######\n#P....#\n#.....#\n#.....#\n#.....#\n#.....#\n#######";
    private const string WallSouth = "#######\n#P....#\n#.....#\n#.....#\n#..#..#\n#.....#\n#######";
    private const string WalledIn = "#######\n#P....#\n#..#..#\n#.#.#.#\n#..#..#\n#.....#\n#######";

    private static ChestFront Front(string level, int entranceX, int entranceZ) =>
        ChestFacing.FrontTowards(LevelParser.Parse(level), 3, 3, (entranceX, entranceZ));

    private static GameWorld HallWith(ChestFront front) => new(
        LevelParser.Parse(Hall), 1, Balance.Default,
        chests: [new ChestPlan(3, 3, 0, ItemTier.Common, IsLocked: false, RisesWhenCleared: false, front)]);

    private static Vector3 Ahead(ChestFront front) => front switch
    {
        ChestFront.PlusZ => Vector3.UnitZ,
        ChestFront.MinusZ => -Vector3.UnitZ,
        ChestFront.PlusX => Vector3.UnitX,
        _ => -Vector3.UnitX,
    };

    [Theory]
    [InlineData(3, 6, ChestFront.PlusZ)]
    [InlineData(3, 0, ChestFront.MinusZ)]
    [InlineData(6, 3, ChestFront.PlusX)]
    [InlineData(0, 3, ChestFront.MinusX)]
    [InlineData(6, 5, ChestFront.PlusX)]
    [InlineData(5, 6, ChestFront.PlusZ)]
    [InlineData(5, 5, ChestFront.PlusZ)]
    [InlineData(1, 1, ChestFront.MinusZ)]
    public void The_front_is_the_direction_that_points_most_to_the_entrance(int x, int z, ChestFront expected)
    {
        Assert.Equal(expected, Front(Hall, x, z));
    }

    [Theory]
    [InlineData(5, 6, ChestFront.PlusX)]
    [InlineData(1, 6, ChestFront.MinusX)]
    [InlineData(3, 6, ChestFront.PlusX)]
    [InlineData(3, 0, ChestFront.MinusZ)]
    public void With_a_wall_in_front_the_next_best_free_direction_takes_over(int x, int z, ChestFront expected)
    {
        Assert.Equal(expected, Front(WallSouth, x, z));
    }

    [Theory]
    [InlineData('1', ChestFront.PlusZ)]
    [InlineData('2', ChestFront.PlusX)]
    public void A_ledge_higher_than_a_step_counts_as_a_wall(char ahead, ChestFront expected)
    {
        Assert.Equal(expected, Front(Hall.Remove(35, 1).Insert(35, ahead.ToString()), 3, 6));
    }

    [Theory]
    [InlineData(3, 6, ChestFront.PlusZ)]
    [InlineData(6, 3, ChestFront.PlusX)]
    public void A_chest_walled_in_on_all_sides_looks_towards_the_entrance_all_the_same(int x, int z, ChestFront expected)
    {
        Assert.Equal(expected, Front(WalledIn, x, z));
    }

    // Two doors of room 0: (6, 1) is 5 steps from the start, (1, 3) lies closer as the crow flies but 14 steps away.
    // (5, 5) is floor nobody can walk to.
    private const string TwoWays = "#########\n#P......#\n#######.#\n#.......#\n#########\n#####.###";

    private static (int X, int Z) Entrance(params (int X, int Z)[] doors)
    {
        var level = LevelParser.Parse(TwoWays);
        var generated = new GeneratedLevel(0, level, [], doors.Select(cell => new LevelDoor(cell.X, cell.Z, 0, 1, RoomSide.East)).ToList());
        return ChestFacing.EntranceOf(generated, ChestFacing.WalkingSteps(level), 0);
    }

    [Fact]
    public void The_entrance_is_the_door_with_the_shortest_walk_from_the_start()
    {
        Assert.Equal((6, 1), Entrance((1, 3), (6, 1)));
        Assert.Equal((6, 1), Entrance((5, 5), (6, 1)));
    }

    [Fact]
    public void Without_a_door_that_can_be_reached_the_start_is_the_entrance()
    {
        Assert.Equal((1, 1), Entrance());
        Assert.Equal((1, 1), Entrance((5, 5)));
    }

    [Fact]
    public void In_a_room_preview_no_chest_opens_against_a_wall()
    {
        var balance = Balance.Default with { Chests = Balance.Default.Chests with { CombatRoomChance = 1f } };
        var chests = 0;
        foreach (var kind in new[] { "combat", "treasure", "secret" })
        {
            foreach (var path in Directory.GetFiles(Path.Combine(RepositoryFiles.Find("assets/rooms"), kind), "*.txt"))
            {
                for (var seed = 0; seed < 20; seed++)
                {
                    var preview = new RoomPreview(RoomPreview.Load(path)).Build(seed, balance);
                    foreach (var chest in preview.Chests!)
                    {
                        var ahead = Ahead(chest.Front);
                        Assert.False(preview.Level[chest.X + (int)ahead.X, chest.Z + (int)ahead.Z].IsSolid, $"{path}, seed {seed}");
                        chests++;
                    }
                }
            }
        }

        Assert.True(chests > 0, "No chest in any preview - nothing was looked at.");
    }

    [Fact]
    public void In_the_test_course_no_chest_opens_against_a_wall()
    {
        var world = TestCourse.NewWorld(1, Balance.Default);

        Assert.NotEmpty(world.Chests);
        Assert.All(world.Chests, chest =>
        {
            var ahead = Ahead(chest.Plan.Front);
            Assert.False(world.Level[chest.Plan.X + (int)ahead.X, chest.Plan.Z + (int)ahead.Z].IsSolid);
        });
    }

    [Theory]
    [InlineData(ChestFront.PlusZ, Chest.Width, Chest.Depth)]
    [InlineData(ChestFront.MinusZ, Chest.Width, Chest.Depth)]
    [InlineData(ChestFront.PlusX, Chest.Depth, Chest.Width)]
    [InlineData(ChestFront.MinusX, Chest.Depth, Chest.Width)]
    public void The_solid_body_turns_with_the_front(ChestFront front, float alongX, float alongZ)
    {
        var chest = HallWith(front).Chests[0];
        var half = new Vector3(alongX / 2f, 0f, alongZ / 2f);

        Assert.Equal(chest.Position - half, chest.BoxMin);
        Assert.Equal(chest.Position + half + new Vector3(0f, Chest.Height, 0f), chest.BoxMax);
        Assert.Equal(chest.BoxMin, chest.Body.Min);
        Assert.Equal(chest.BoxMax, chest.Body.Max);
    }

    [Theory]
    [InlineData(ChestFront.PlusZ)]
    [InlineData(ChestFront.MinusZ)]
    [InlineData(ChestFront.PlusX)]
    [InlineData(ChestFront.MinusX)]
    public void F_reaches_the_whole_width_of_the_front(ChestFront front)
    {
        var world = HallWith(front);
        var chest = world.Chests[0];

        // 45 cm to the side of the middle: on the 1 m wide front, but beyond the 70 cm a chest is deep.
        var side = Vector3.Cross(Vector3.UnitY, Ahead(front)) * 0.45f;
        world.Player.PlaceAt(chest.Position + (Ahead(front) * 1.2f) + side);
        PhotoStudio.Face(world.Player, chest.Position + side + new Vector3(0f, Chest.Height / 2f, 0f));

        Assert.Same(chest, world.InteractionTarget(world.Player));
    }

    [Theory]
    [InlineData(ChestFront.PlusX)]
    [InlineData(ChestFront.MinusX)]
    public void A_sideways_chest_stops_the_player_at_its_front(ChestFront front)
    {
        var world = HallWith(front);
        var chest = world.Chests[0];
        world.Player.PlaceAt(chest.Position + (Ahead(front) * 1.5f));
        PhotoStudio.Face(world.Player, chest.Position + new Vector3(0f, world.Player.EyePosition.Y, 0f));

        RunTicks(world, PlayerInput.None with { Move = new Vector2(0f, 1f) }, SimulationClock.TicksPerSecond);

        Assert.Equal((Chest.Depth / 2f) + BodySizes.Player.Radius, Vector3.Distance(chest.Position, world.Player.Position), 0.02f);
    }
}
