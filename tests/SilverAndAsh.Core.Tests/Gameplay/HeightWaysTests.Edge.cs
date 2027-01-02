using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

// At a high edge: the player's middle hangs over the floor below, or no way leads up to him at all.
public partial class HeightWaysTests
{
    private const float WardenRadius = BodySizes.CryptWarden.Radius;

    // The floor under the player's middle is the low one: a way to there ends below him.
    [Theory]
    [InlineData(Ground.Ledge, 2f, 10.25f, 14.57f, 21.11f, 15.08f)]
    [InlineData(Ground.Podium, 2f, 11.94f, 14.09f, 15.54f, 4.73f)]
    public void To_a_player_right_at_the_edge_the_warden_takes_the_steps(Ground ground, float high, float playerX, float playerZ, float x, float z)
    {
        var (world, warden) = Hall(ground, high, Walker.CryptWarden, new Vector3(x, 0f, z), new Vector3(playerX, high, playerZ));
        Assert.Equal(0f, world.Level.CellAt(world.Player.Position).FloorHeight);
        var highest = 0f;

        Assert.True(RunUntil(world, PlayerInput.None, 45 * Second, _ =>
        {
            highest = MathF.Max(highest, warden.Body.Position.Y);
            return world.Events.Any(e => e is PlayerHit);
        }));
        Assert.Equal(high, highest, 0.01f);
    }

    private static CryptWarden WaitsBelow(GameWorld world, Vector3 place)
    {
        var warden = Assert.Single(world.CryptWardens);
        RunTicks(world, PlayerInput.None, 20 * Second);
        Assert.True(FlatDistance(warden.Position, place) < 0.15f, $"It went to {warden.Position}, not to {place}.");
        return warden;
    }

    [Theory]
    [InlineData(Ground.BareLedge, 4f, 11f, 10f + WardenRadius, 11f)]
    [InlineData(Ground.BarePodium, 11f, 9.5f, 11f, 8f - WardenRadius)]
    public void Where_no_way_leads_up_to_him_the_warden_waits_as_near_as_it_gets_and_looks_at_him(
        Ground ground, float playerX, float playerZ, float placeX, float placeZ)
    {
        var (world, _) = Hall(ground, 2.5f, Walker.CryptWarden, new Vector3(13f, 0f, 3f), new Vector3(playerX, 2.5f, playerZ));
        var warden = WaitsBelow(world, new Vector3(placeX, 0f, placeZ));

        var stands = warden.Position;
        for (var tick = 0; tick < 5 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.Equal(stands, warden.Position);
            Assert.Equal(EnemySteering.FacingTowards(stands, world.Player.Position, default), warden.Facing);
        }
    }

    [Fact]
    public void From_below_the_warden_strikes_a_player_near_enough_to_the_edge()
    {
        var (world, warden) = Hall(Ground.BareLedge, 1f, Walker.CryptWarden, new Vector3(20f, 0f, 13f), new Vector3(9.3f, 1f, 11f));

        ComesAndHits(world, warden, seconds: 15);
        Assert.Equal(0f, warden.Body.Position.Y);
    }

    // Small steps of the player do not make it set out; a longer way it follows in one go, not by fits and starts.
    [Fact]
    public void Below_the_player_the_warden_follows_him_along_the_edge_in_one_go()
    {
        var (world, _) = Hall(Ground.BareLedge, 2.5f, Walker.CryptWarden, new Vector3(13f, 0f, 9f), new Vector3(4f, 2.5f, 9f));
        var warden = WaitsBelow(world, new Vector3(10f + WardenRadius, 0f, 9f));
        var stands = warden.Position;

        world.Player.PlaceAt(new Vector3(4f, 2.5f, 9.3f));
        RunTicks(world, PlayerInput.None, Second);
        Assert.Equal(stands, warden.Position);

        var (starts, before, walked) = (0, stands, false);
        world.Player.PlaceAt(new Vector3(4f, 2.5f, 15f));
        for (var tick = 0; tick < 6 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
            var walks = warden.Position != before;
            starts += walks && !walked ? 1 : 0;
            (walked, before) = (walks, warden.Position);
        }

        Assert.Equal(1, starts);
        Assert.Equal(15f, warden.Position.Z, 0.15f);
    }

    [Fact]
    public void Once_the_player_comes_down_the_waiting_warden_goes_for_him()
    {
        var (world, _) = Hall(Ground.BareLedge, 2.5f, Walker.CryptWarden, new Vector3(13f, 0f, 9f), new Vector3(4f, 2.5f, 9f));
        var warden = WaitsBelow(world, new Vector3(10f + WardenRadius, 0f, 9f));

        world.Player.PlaceAt(new Vector3(18f, 0f, 15f));
        ComesAndHits(world, warden, seconds: 15);
    }

    // Each in a cell of its own: on the same place they would push each other about without end.
    [Fact]
    public void Two_wardens_below_a_player_wait_side_by_side_and_stand_still()
    {
        var world = HallWith(Ground.BareLedge, 2.5f, Walker.CryptWarden, [(10, 3), (10, 6)], new Vector3(8f, 2.5f, 11f));
        Assert.All(world.CryptWardens, warden => warden.TakeDamage(0, []));
        RunTicks(world, PlayerInput.None, 20 * Second);

        var stand = world.CryptWardens.Select(warden => warden.Position).ToList();
        Assert.Equal(2, stand.Select(place => Level.ToGrid(place.X, place.Z)).Distinct().Count());
        Assert.All(stand, place => Assert.True(FlatDistance(place, new Vector3(10f, 0f, 11f)) < 3f, $"One waits at {place}."));
        for (var tick = 0; tick < 5 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.Equal(stand, world.CryptWardens.Select(warden => warden.Position));
        }
    }

    // He steps back into the next cell: its own place is still the nearest, and that it waits there itself does not count.
    [Fact]
    public void When_the_player_steps_back_from_the_edge_the_warden_keeps_its_place()
    {
        var (world, _) = Hall(Ground.BareLedge, 2.5f, Walker.CryptWarden, new Vector3(13f, 0f, 3f), new Vector3(8.5f, 2.5f, 11f));
        var stands = WaitsBelow(world, new Vector3(10f + WardenRadius, 0f, 11f)).Position;

        world.Player.PlaceAt(new Vector3(7f, 2.5f, 11f));
        RunTicks(world, PlayerInput.None, 3 * Second);

        Assert.Equal(stands, world.CryptWardens[0].Position);
    }
}
