using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>A player whom it does not see and who moves on meanwhile: whether it can get to him, and the map it goes by.</summary>
public partial class CrossbowSkeletonPodiumTests
{
    /// <summary>
    /// It stands on a podium of <paramref name="cells"/> cells beside each other (an odd number) behind a pillar. The player is on
    /// another one with a gap of one cell in it, hidden by the pillar on both sides of the gap.
    /// </summary>
    private static (GameWorld World, CrossbowSkeleton Skeleton) HallWithAGap(int cells, Vector3 player)
    {
        var (world, skeleton) = Hall(
            (ahead, beside) => ahead == -1f && beside == 1f
                ? Cell.Wall
                : Floor((ahead > 4f && beside != 1f) || (ahead == -5f && MathF.Abs(beside - 1f) < cells) ? 1f : 0f),
            At(0, -5f, 1f, 1f));
        NoticedAndThen(world, skeleton, At(0, 5f, 11f, 1f), player);
        return (world, skeleton);
    }

    /// <summary>His input along the line beside the middle of the hall, towards (1) or away from (-1) greater values.</summary>
    private static PlayerInput Along(GameWorld world, float direction, bool jump = false) =>
        PlayerInput.None with { Move = new Vector2(direction * MathF.Sign(world.Player.View.FlatRight.X), 0f), Jump = jump };

    // Above the gap he is over the floor it could get to, but he never comes down there. Going down it would stand below him for good.
    [Theory]
    [InlineData(0, 1)]
    [InlineData(20, 1)]
    [InlineData(45, 1)]
    [InlineData(90, 1)]
    [InlineData(45, 3)]
    [InlineData(20, 5)]
    public void While_he_jumps_to_and_fro_out_of_its_sight_it_stays_up_there(int rest, int cells)
    {
        var (world, skeleton) = HallWithAGap(cells, At(0, 9f, 3f, 1f));
        var (goal, waits, jumps, lowest) = (-1f, rest, 0, 1f);

        RunUpThere(world, skeleton, 60 * Second, stands: false, _ =>
        {
            var (beside, stands) = (world.Player.Position.X - Middle, world.Player.IsGrounded);
            lowest = stands ? MathF.Min(lowest, world.Player.Position.Y) : lowest;
            if (MathF.Abs(goal - beside) < 0.15f && stands)
            {
                (goal, waits, jumps) = (2f - goal, rest, jumps + 1);
            }

            if (waits-- > 0)
            {
                return PlayerInput.None;
            }

            var direction = MathF.Sign(goal - beside);
            return Along(world, direction, stands && MathF.Abs(beside - 1f) < 1.25f && MathF.Sign(1f - beside) == direction);
        });

        Assert.True(jumps > 10, $"He got over the gap only {jumps} times.");
        Assert.True(lowest > 0.999f, $"He came down to {lowest}.");
    }

    // The same hall, but he walks into the gap: from the moment he stands down there it may go down to him, as ever.
    [Fact]
    public void Once_he_has_landed_below_out_of_its_sight_it_goes_down()
    {
        var (world, skeleton) = HallWithAGap(1, At(0, 9f, 3f, 1f));
        Assert.True(RunUntil(world, Along(world, -1f), 2 * Second, _ =>
        {
            Assert.Equal(1f, skeleton.Position.Y);
            return world.Player.Position.X - Middle < 1f;
        }), "He does not get to the gap.");
        Assert.True(RunUntil(world, PlayerInput.None, Second, w => w.Player.IsGrounded && w.Player.Position.Y < 0.001f), "He does not come down.");

        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, _ => skeleton.Position.Y < 0.001f), $"It is still at {skeleton.Position}.");
    }

    // With only the edge of his podium under his feet his middle is over the floor below. He is no nearer for it.
    [Fact]
    public void Out_of_its_sight_at_the_very_edge_of_his_podium_he_is_still_out_of_reach()
    {
        var (world, skeleton) = Hall(
            (ahead, beside) => ahead == -1f && beside == 1f ? Cell.Wall : Floor(ahead > 4f || (ahead == -5f && beside == 1f) ? 1f : 0f),
            At(0, -5f, 1f, 1f));
        NoticedAndThen(world, skeleton, At(0, 5f, 11f, 1f), At(0, 3.8f, 1f, 1f));

        RunUpThere(world, skeleton, 10 * Second, stands: true);
        Assert.Equal(0f, world.Level.CellAt(world.Player.Position).FloorHeight);
        Assert.Equal(1f, world.Player.Position.Y);
    }

    // It is on its way to a place on its podium when its way is closed, only on the map of its ways as by a chest. From then
    // on it goes by the new map: not through the closed cell, and not over the edge instead.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void If_its_way_is_closed_while_it_walks_it_goes_by_the_new_map(bool closesAll)
    {
        // Its podium is two cells deep and long; a wall in front of it hides the player up to beside 6.
        var (world, _) = Hall(
            (ahead, beside) => ahead == -3f && beside < 6f ? Cell.Wall : Floor(ahead is -7f or -5f || ahead > 4f ? 1f : 0f), At(0, -5f, -3f, 1f));
        world.Player.PlaceAt(At(0, 5f, 1f, 1f));
        var (level, events, skeleton) = (world.EnemyLevel, new List<GameEvent>(), new CrossbowSkeleton(100, At(0, -5f, -3f, 1f)));
        var (x, z) = Level.ToGrid(At(0, -5f, 3f).X, At(0, -5f, 3f).Z);
        var closed = level.WithEnemies([], []).WithCells(closesAll ? [(x, z, Cell.Wall), (x, z - 1, Cell.Wall)] : [(x, z, Cell.Wall)]);
        skeleton.TakeDamage(1, events); // now it knows of him

        var (start, paths) = (skeleton.Position, level);
        for (var tick = 0; tick < 20 * Second; tick++)
        {
            var isClosed = FlatDistance(start, skeleton.Position) > 1.5f;
            paths = isClosed ? closed : paths;
            skeleton.Act(level, world.Players, [world.Player.Body], events, paths);
            skeleton.Tick(events);
            Assert.True(skeleton.Position.Y == 1f, $"Tick {tick}: it left its podium at {skeleton.Position}.");
            Assert.False(paths.CellAt(skeleton.Position).IsSolid, $"Tick {tick}: it went into the closed cell at {skeleton.Position}.");
        }

        Assert.Same(closed, paths);
        Assert.Equal(!closesAll, events.Any(e => e is CrossbowSkeletonShot));
    }
}
