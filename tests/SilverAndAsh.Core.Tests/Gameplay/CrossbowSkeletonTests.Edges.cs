using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>Narrow edges the other tests of the crossbow skeleton leave open (issue #1771), each tick by tick.</summary>
public partial class CrossbowSkeletonTests
{
    // A ledge in front of the skeleton, a little below its crossbow. The player stands so high that the bolt flies level.
    [Theory]
    [InlineData(1.5f, true)]
    [InlineData(0.5f, false)] // the middle of the bolt would get over it, its lower edge would not
    public void It_shoots_over_a_ledge_only_if_the_whole_bolt_gets_over_it(float radiiBelowTheCrossbow, bool shoots)
    {
        var flat = Hall(8, 7);
        var raised = BodySizes.CrossbowSkeleton.MuzzleHeight - CrossbowBoltLine.Goal(new Player(flat, new Random(0))).Y;
        var ledge = new Cell(false, BodySizes.CrossbowSkeleton.MuzzleHeight - (radiiBelowTheCrossbow * Values.BoltRadius), 3.5f);
        var level = flat.WithCells(
            from x in Enumerable.Range(0, 8)
            from z in Enumerable.Range(0, 6)
            select (x, z, z >= 4 ? ledge : new Cell(false, raised, 3.5f)));
        var stage = new Stage(level, new Vector3(7f, 0f, 13f), new Vector3(7f, raised, 5f));

        for (var tick = 0; tick < 300; tick++)
        {
            stage.Tick();
        }

        Assert.Equal(shoots, stage.Events.Any(e => e is CrossbowSkeletonShot));
    }

    // Each of its turns to the other side of the look at the player is the first that helps in one of these rooms: the walls,
    // where they and the player stand, and the step aside it then takes. (-90 degrees: CrossbowSkeletonPlaceTests.)
    // The rooms were searched for, and hold for today's order of the turns, step lengths and balancing (BoltRadius and
    // ApproachRange among it). If a row turns red after a wanted change of one of these, search a new room for the same
    // direction; do not change the angle or drop the row.
    [Theory]
    [InlineData("1,5;1,3", 9.5f, 5f, 1.5f, 9.5f, -115f, 0.4f)]
    [InlineData("2,2;4,2", 14f, 8f, 6.5f, 5.5f, -65f, 0.8f)]
    [InlineData("5,6;2,3;3,5;3,2", 3f, 14.5f, 8.5f, 6f, -140f, 0.4f)]
    [InlineData("6,5;3,4;5,4", 3f, 2.5f, 9.5f, 9.5f, -40f, 0.8f)]
    [InlineData("4,3;2,2;2,6;3,2;6,6", 9.5f, 3f, 11.5f, 14f, -165f, 0.8f)]
    [InlineData("3,5;5,4;6,2", 6.5f, 9.5f, 13.5f, 6.5f, -15f, 1.8f)]
    public void Where_that_turn_is_the_first_to_help_it_steps_aside_that_way(
        string walls, float playerX, float playerZ, float x, float z, float degrees, float step)
    {
        var solid = walls.Split(';').ToHashSet();
        var level = Hall(8, 8, (column, row) => solid.Contains($"{column},{row}") ? '#' : '.');
        var (from, player) = (new Vector3(x, 0f, z), new Vector3(playerX, 0f, playerZ));
        var stage = new Stage(level, from, player);
        var look = Vector3.Normalize(player - from);
        var expected = from + (Vector3.Transform(look, Matrix4x4.CreateRotationY(degrees * MathF.PI / 180f)) * step);

        var place = Assert.NotNull(ShootingPlace.Find(
            new ShootingPlace.Search(level, level, stage.Players, stage.Players[0], [], Values), from));
        Assert.True(Vector3.Distance(expected, place.Point) < 0.001f, $"It would go to {place.Point} instead of {expected}.");

        stage.Until(CrossbowSkeletonState.Announcing);
        Assert.True(FlatDistance(stage.Skeleton.Position, expected) < 0.1f, $"It spans at {stage.Skeleton.Position}, not at {expected}.");
    }

    // Backed against a wall, and two in its way: the one way out is the widest of its turns from straight away.
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void Backed_against_a_wall_it_slips_out_at_its_widest_turn(int side)
    {
        var at = new Vector3(10f, 0f, 20f - 0.45f);
        var stage = new Stage(Hall(10, 10), at, at - new Vector3(0f, 0f, 1.7f));
        stage.Others.Add(new CylinderBody(at + (Along(side * 75f) * 1.6f), 0.4f, 1.8f));
        stage.Others.Add(new CylinderBody(at + (Along(-side * 105f) * 1.2f), 0.4f, 1.8f));

        for (var tick = 0; tick < 30; tick++)
        {
            stage.Tick();
        }

        Assert.True(side * (stage.Skeleton.Position.X - at.X) > 0.3f, $"It is still at {stage.Skeleton.Position}, {stage.Skeleton.State}.");
    }

    // A corridor one cell wide; beside it only window sills, over which it sees but its bolt does not pass. The player
    // stands at the end of the one slot without a sill, in column `slot`: only from the corridor before it does a bolt get there.
    private static Level Slot(int slot, bool alongZ = false)
    {
        var floor = BodySizes.CrossbowSkeleton.MuzzleHeight - (Values.BoltRadius / 2f);
        var sill = new Cell(false, floor, floor + BodySizes.CrossbowSkeleton.Height - 0.4f);
        var (width, depth) = alongZ ? (4, 8) : (8, 4);
        return Hall(width, depth).WithCells(
            from along in Enumerable.Range(0, 8)
            from across in Enumerable.Range(1, 3)
            where along != slot
            select (alongZ ? across : along, alongZ ? along : across, sill));
    }

    // The middle of a cell of that corridor or slot.
    private static Vector3 InSlot(int along, int across, bool alongZ = false)
    {
        var (a, b) = ((along * Level.CellSize) + 1f, (across * Level.CellSize) + 1f);
        return alongZ ? new Vector3(b, 0f, a) : new Vector3(a, 0f, b);
    }

    // Six cells to the far side, along either axis: the very edge of the field it searches. It starts at the far end of its
    // cell and the player a little off the middle of theirs, so that it is within ApproachRange and looks for a place at once.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void It_finds_a_place_six_cells_away(bool alongZ)
    {
        var (on, beside) = alongZ ? (Vector3.UnitZ, Vector3.UnitX) : (Vector3.UnitX, Vector3.UnitZ);
        var from = InSlot(1, 0, alongZ) + (on * 0.9f);
        var stage = new Stage(Slot(7, alongZ), from, InSlot(7, 3, alongZ) - ((on + beside) * 0.6f));

        stage.Until(CrossbowSkeletonState.Announcing, 900);

        Assert.True(FlatDistance(stage.Skeleton.Position, InSlot(7, 0, alongZ)) < 0.5f, $"It spans at {stage.Skeleton.Position}.");
    }

    // Somebody stands on the only place. As soon as they are gone it still waits for its next search.
    [Fact]
    public void Without_a_place_it_searches_again_only_after_the_repath_time()
    {
        var stage = new Stage(Slot(6), InSlot(2, 0), InSlot(6, 3));
        stage.Others.Add(new CylinderBody(InSlot(6, 0), BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height));
        stage.Tick();
        stage.Tick(); // it sees them and searches in vain
        stage.Others.Clear();
        var from = stage.Skeleton.Position;

        var waited = 0;
        for (; stage.Skeleton.Position == from; waited++)
        {
            Assert.True(waited < 300, "It never goes.");
            stage.Tick();
        }

        var repath = SimulationClock.SecondsToTicks(Values.RepathTime);
        Assert.InRange(waited, repath - 1, repath + 1);
    }

    // Chilled it walks slower, and slower still while it slides past somebody: it is not held up by that.
    [Fact]
    public void Chilled_it_slides_past_somebody_who_half_blocks_its_way()
    {
        var stage = new Stage(Slot(6), InSlot(2, 0), InSlot(6, 3));
        stage.Skeleton.Status.Apply(StatusKind.GraveChill, 2000, 0);
        var from = stage.Skeleton.Position;
        while (stage.Skeleton.Position.X < from.X + 1f)
        {
            stage.Tick();
            Assert.True(stage.Skeleton.StateTicks < 300, "It never goes.");
        }

        // So far to the side that the chilled slide counts as moving only if the chill is reckoned with (0.18 to 0.30 m do).
        var other = stage.Skeleton.Position + new Vector3(0.9f, 0f, 0.24f);
        stage.Others.Add(new CylinderBody(other, BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height));

        stage.Until(CrossbowSkeletonState.Announcing);
        Assert.True(FlatDistance(stage.Skeleton.Position, InSlot(6, 0)) < 0.5f, $"It spans at {stage.Skeleton.Position}.");
    }

    // Its step sound hangs on this event (issue #1559): one in every tick in which a foot of its gait comes down, and in no other.
    [Fact]
    public void It_says_a_step_only_when_a_foot_comes_down()
    {
        var stage = new Stage(Hall(), new Vector3(20f, 0f, 30f), new Vector3(20f, 0f, 30f - Values.ApproachRange - 2f));
        var steps = new List<CrossbowSkeletonStepped>();

        // It walks up; then the player comes near and it runs.
        WalkUntil(() => steps.Count(step => !step.Running) >= 4);
        stage.Players[0].PlaceAt(stage.Skeleton.Position - new Vector3(0f, 0f, 3f));
        WalkUntil(() => steps.Count(step => step.Running) >= 4);

        void WalkUntil(Func<bool> enough)
        {
            for (var tick = 0; !enough(); tick++)
            {
                Assert.True(tick < 600, "It never took that many steps.");
                var now = stage.Tick().OfType<CrossbowSkeletonStepped>().ToList();
                var down = CrossbowSkeletonGait.FootComesDown(stage.Skeleton.GaitTicks, stage.Skeleton.IsRunning);
                Assert.Equal(down ? 1 : 0, now.Count);
                steps.AddRange(now);
            }
        }
    }

    // The sounds of a skeleton are heard from where it is (issues #491, #1559): every event of its own says so.
    [Fact]
    public void Every_event_of_its_own_says_where_it_stands()
    {
        var stage = new Stage(Hall(), new Vector3(20f, 0f, 30f), new Vector3(20f, 0f, 30f - Values.ApproachRange - 2f));
        var seen = new HashSet<Type>();

        // It walks up, spans and shoots; while it spans again the player comes near: it breaks off, turns and runs.
        TickUntil(() => seen.Contains(typeof(CrossbowSkeletonShot)));
        TickUntil(() => stage.Skeleton.State == CrossbowSkeletonState.Announcing);
        stage.Players[0].PlaceAt(stage.Skeleton.Position - new Vector3(0f, 0f, 3f));
        seen.Remove(typeof(CrossbowSkeletonStepped));
        TickUntil(() => seen.Contains(typeof(CrossbowSkeletonTurnedToFlee)) && seen.Contains(typeof(CrossbowSkeletonStepped)));
        var blows = new List<GameEvent>();
        stage.Skeleton.TakeDamage(stage.Skeleton.Health, blows);
        Check(blows, stage.Skeleton.Position);

        Assert.Superset(
            new HashSet<Type>
            {
                typeof(CrossbowSkeletonStepped), typeof(CrossbowSkeletonWindUp), typeof(CrossbowSkeletonShot),
                typeof(CrossbowSkeletonBrokeOff), typeof(CrossbowSkeletonTurnedToFlee), typeof(CrossbowSkeletonHit),
                typeof(CrossbowSkeletonDied),
            },
            seen);

        void TickUntil(Func<bool> done)
        {
            for (var tick = 0; !done(); tick++)
            {
                Assert.True(tick < 900, "It never happened.");

                // What happens in a tick happens before it has moved on.
                var before = stage.Skeleton.Position;
                Check(stage.Tick(), before);
            }
        }

        void Check(List<GameEvent> events, Vector3 at) => Assert.All(events, told =>
        {
            Assert.Equal(at, told.Place);
            seen.Add(told.GetType());
        });
    }
}
