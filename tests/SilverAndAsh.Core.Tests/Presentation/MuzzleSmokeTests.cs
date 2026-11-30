using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #853: the smoke of a pistol shot stands in the world where it was left - whoever walks, jumps or turns afterwards.
/// The tests run the real motion scenes tick by tick (shot, then thirty ticks of walking or a sidestep and a quarter turn)
/// and read the world places of the smoke squares tick by tick, with the muzzle in the view as the weapon view draws it.
/// </summary>
public class MuzzleSmokeTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    // The muzzle in the view's space and the barrel's direction on the screen, as the weapon view draws them at rest.
    private static readonly Vector3 MuzzleInView = new(0.12f, -0.07f, 0.466f);
    private static readonly Vector2 AlongOnScreen = new(-0.8821f, 0.4711f);

    private static ShotFired Shot(Vector3 origin, Vector3 direction, bool consecrated = false, WeaponKind weapon = WeaponKind.Pistol) =>
        new(0, origin, direction, consecrated, weapon);

    // The squares of a smoke cloud, copied: every tick of its life, then the world places of the squares.
    private sealed record Run(List<Vector3[]> Centres, Vector3 ShotEye, Vector3 EndEye, Vector3 ShotForward, Vector3 EndForward);

    // Runs a motion scene as the game does, with the smoke fed by the shot event, and keeps the places of the squares of
    // every tick of the first cloud (tick 0 is the shot's own tick).
    private static Run Film(string sceneName)
    {
        var setup = MotionScenes.Find(sceneName)!.Build(new PhotoStudio(Templates, Balance.Default));
        var world = setup.World;
        var smoke = new MuzzleSmoke();
        var run = new Run([], Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.Zero);
        var centres = run.Centres;
        var shotEye = Vector3.Zero;
        var shotForward = Vector3.Zero;
        var fired = false;
        setup.Run(afterTick: () =>
        {
            var shot = world.Events.OfType<ShotFired>().FirstOrDefault();
            if (shot is not null && !fired)
            {
                fired = true;
                shotEye = shot.Origin;
                shotForward = shot.Direction;
                smoke.Fire(shot, MuzzleInView, AlongOnScreen, WeaponPose.ShrinkTowardsEye);
            }
            else
            {
                smoke.Step(SimulationClock.SecondsPerTick);
            }

            if (smoke.Clouds.Count > 0)
            {
                Span<WorldSquare> squares = stackalloc WorldSquare[MuzzleBlast.PuffCount];
                var count = smoke.Clouds[0].Squares(squares);
                centres.Add(squares[..count].ToArray().Select(square => square.Centre).ToArray());
            }
        });
        return new Run(centres, shotEye, world.Player.EyePosition, shotForward, world.Player.View.Forward);
    }

    [Theory]
    [InlineData("pistol-shot-walk")]
    [InlineData("pistol-shot-turn")]
    public void The_smoke_stands_where_it_was_left_while_the_player_walks_and_turns(string scene)
    {
        var still = Film("pistol-shot");
        var moved = Film(scene);

        // The player really went on: walking forward several metres, or turning by about a quarter turn.
        Assert.True(
            Vector3.Distance(moved.ShotEye, moved.EndEye) > 1.5f || Vector3.Dot(moved.ShotForward, moved.EndForward) < 0.3f,
            "the player has not moved far enough for this test to mean anything");

        // The same squares at the same places in the world, tick by tick, as with a player who stood still.
        Assert.Equal(still.Centres.Count, moved.Centres.Count);
        Assert.Equal(MuzzleBlast.LastTick + 1, moved.Centres.Count);
        for (var tick = 0; tick < moved.Centres.Count; tick++)
        {
            Assert.Equal(still.Centres[tick].Length, moved.Centres[tick].Length);
            for (var square = 0; square < moved.Centres[tick].Length; square++)
            {
                Assert.Equal(still.Centres[tick][square].X, moved.Centres[tick][square].X, 4);
                Assert.Equal(still.Centres[tick][square].Y, moved.Centres[tick][square].Y, 4);
                Assert.Equal(still.Centres[tick][square].Z, moved.Centres[tick][square].Z, 4);
            }
        }

        // And they stand at the shot, not at the player: within the reach of the cloud of the eyes at the shot, always.
        foreach (var centres in moved.Centres)
        {
            foreach (var centre in centres)
            {
                Assert.True(Vector3.Distance(centre, moved.ShotEye) < 0.8f, "a square of the smoke is far from the place of the shot");
            }
        }
    }

    [Fact]
    public void A_shot_with_the_nose_at_a_wall_leaves_the_smoke_in_front_of_the_wall()
    {
        // The real run: the player turns to the side wall, walks into it (the body stops 0.35 m from it) and fires.
        var setup = MotionScenes.Find("pistol-shot-wall")!.Build(new PhotoStudio(Templates, Balance.Default));
        var world = setup.World;
        var smoke = new MuzzleSmoke();
        ShotFired? fired = null;
        var depths = new List<float>();
        setup.Run(afterTick: () =>
        {
            var shot = world.Events.OfType<ShotFired>().FirstOrDefault();
            if (shot is not null && fired is null)
            {
                fired = shot;
                smoke.Fire(shot, MuzzleInView, AlongOnScreen, WeaponPose.ShrinkTowardsEye);
            }
            else
            {
                smoke.Step(SimulationClock.SecondsPerTick);
            }

            if (fired is not null && smoke.Clouds.Count > 0)
            {
                Span<WorldSquare> squares = stackalloc WorldSquare[MuzzleBlast.PuffCount];
                var count = smoke.Clouds[0].Squares(squares);
                var forward = Vector3.Normalize(fired.Direction);
                for (var index = 0; index < count; index++)
                {
                    depths.Add(Vector3.Dot(squares[index].Centre - fired.Origin, forward));
                }
            }
        });

        Assert.NotNull(fired);
        var wall = Raycast.AgainstLevel(world.Level, fired.Origin, Vector3.Normalize(fired.Direction), 5f);
        Assert.NotNull(wall);
        Assert.InRange(wall.Value.Distance, 0.3f, 0.45f);   // really with the nose at the wall

        Assert.All(depths, depth => Assert.True(depth < wall.Value.Distance, $"a square stands {depth} m ahead, the wall {wall.Value.Distance} m"));
    }

    [Fact]
    public void A_slanting_barrel_puts_each_square_at_its_own_along_side_and_rise()
    {
        // Looking towards +x, the barrel slants up and to the left on the screen (the pistol's own picture). A square with a
        // side and a rise must stand at origin + along*a + across*s + up*r, with the axes as the picture gives them.
        var smoke = new MuzzleSmoke();
        smoke.Fire(Shot(new Vector3(3f, 1f, 2f), Vector3.UnitX), MuzzleInView, AlongOnScreen);
        var cloud = smoke.Clouds[0];
        for (var step = 0; step < 20; step++)
        {
            smoke.Step(SimulationClock.SecondsPerTick);
        }

        // Screen right is +z, up is +y: along = right*x + up*y, across = right*-y + up*x.
        Assert.Equal(new Vector3(0f, AlongOnScreen.Y, AlongOnScreen.X), cloud.Along);
        Assert.Equal(new Vector3(0f, AlongOnScreen.X, -AlongOnScreen.Y), cloud.Across);
        Assert.Equal(Vector3.UnitY, cloud.Up);

        Span<WorldSquare> squares = stackalloc WorldSquare[MuzzleBlast.PuffCount];
        Span<BlastSquare> local = stackalloc BlastSquare[MuzzleBlast.PuffCount];
        var count = cloud.Squares(squares);
        MuzzleBlast.Puffs(cloud.Tick, local);
        Assert.True(count > 0);
        var seenSide = false;
        var seenRise = false;
        for (var index = 0; index < count; index++)
        {
            seenSide |= MathF.Abs(local[index].Side) > 0.001f;
            seenRise |= MathF.Abs(local[index].Rise) > 0.001f;
            var expected = cloud.Origin
                + new Vector3(0f, AlongOnScreen.Y, AlongOnScreen.X) * local[index].Along
                + new Vector3(0f, AlongOnScreen.X, -AlongOnScreen.Y) * local[index].Side
                + Vector3.UnitY * local[index].Rise;
            Assert.Equal(expected.X, squares[index].Centre.X, 4);
            Assert.Equal(expected.Y, squares[index].Centre.Y, 4);
            Assert.Equal(expected.Z, squares[index].Centre.Z, 4);
        }

        Assert.True(seenSide && seenRise, "this tick has no square with a side and a rise, the test would prove nothing");
    }

    [Fact]
    public void A_cloud_made_with_a_scale_is_shrunk_towards_the_eyes()
    {
        var smoke = new MuzzleSmoke();
        var eyes = new Vector3(3f, 1f, 2f);
        smoke.Fire(Shot(eyes, Vector3.UnitX), MuzzleInView, AlongOnScreen, 0.5f);

        // Half as far ahead of the eyes as the muzzle of the picture is.
        Assert.Equal(eyes.X + (0.466f * 0.5f), smoke.Clouds[0].Origin.X, 5);
        Span<WorldSquare> squares = stackalloc WorldSquare[MuzzleBlast.PuffCount];
        Span<BlastSquare> local = stackalloc BlastSquare[MuzzleBlast.PuffCount];
        smoke.Clouds[0].Squares(squares);
        MuzzleBlast.Puffs(0, local);
        Assert.Equal(local[0].Size * 0.5f, squares[0].Size, 6);
    }

    [Fact]
    public void The_walking_player_is_left_behind_by_the_smoke()
    {
        var moved = Film("pistol-shot-walk");

        // At the end the player has walked on, but the squares are still where the shot was: the eyes are further from them
        // than they were at the shot.
        var last = moved.Centres[^1];
        var nearest = last.Min(centre => Vector3.Distance(centre, moved.EndEye));
        var atShot = last.Min(centre => Vector3.Distance(centre, moved.ShotEye));
        Assert.True(nearest > atShot + 1f, "the smoke has been carried along with the player");
    }

    [Fact]
    public void A_square_is_set_at_the_muzzle_from_the_shots_eyes_and_direction()
    {
        // Looking towards +x: the screen's right is +z, up is +y. The barrel runs straight up on the screen.
        var smoke = new MuzzleSmoke();
        smoke.Fire(Shot(new Vector3(3f, 1f, 2f), Vector3.UnitX), new Vector3(0.12f, -0.07f, 0.466f), new Vector2(0f, 1f));
        Span<WorldSquare> squares = stackalloc WorldSquare[MuzzleBlast.PuffCount];
        var count = smoke.Clouds[0].Squares(squares);

        Assert.True(count > 0);
        var cloud = smoke.Clouds[0];
        Assert.Equal(new Vector3(3f + 0.466f, 1f - 0.07f, 2f + 0.12f), cloud.Origin);
        Assert.Equal(Vector3.UnitY, cloud.Along);
        Assert.Equal(new Vector3(0f, 0f, -1f), cloud.Across);

        // The square that is there from the first tick sits 0.010864 m along the barrel from the muzzle (MuzzleBlastTests).
        Span<BlastSquare> local = stackalloc BlastSquare[MuzzleBlast.PuffCount];
        MuzzleBlast.Puffs(0, local);
        var expected = cloud.Origin + (Vector3.UnitY * local[0].Along) + (new Vector3(0f, 0f, -1f) * local[0].Side) + (Vector3.UnitY * local[0].Rise);
        Assert.Equal(expected.X, squares[0].Centre.X, 5);
        Assert.Equal(expected.Y, squares[0].Centre.Y, 5);
        Assert.Equal(expected.Z, squares[0].Centre.Z, 5);
    }

    [Fact]
    public void Two_shots_at_two_places_leave_two_clouds_at_two_places()
    {
        var smoke = new MuzzleSmoke();
        var firstAt = new Vector3(3f, 1f, 2f);
        var secondAt = new Vector3(-6f, 1f, 9f);
        smoke.Fire(Shot(firstAt, Vector3.UnitZ), MuzzleInView, AlongOnScreen);
        for (var tick = 0; tick < 10; tick++)
        {
            smoke.Step(SimulationClock.SecondsPerTick);
        }

        smoke.Fire(Shot(secondAt, -Vector3.UnitX), MuzzleInView, AlongOnScreen);
        for (var tick = 0; tick < 5; tick++)
        {
            smoke.Step(SimulationClock.SecondsPerTick);
        }

        Assert.Equal(2, smoke.Clouds.Count);
        Assert.NotEqual(smoke.Clouds[0].Tick, smoke.Clouds[1].Tick);
        Span<WorldSquare> squares = stackalloc WorldSquare[MuzzleBlast.PuffCount];
        foreach (var (cloud, eyes) in new[] { (smoke.Clouds[0], firstAt), (smoke.Clouds[1], secondAt) })
        {
            var count = cloud.Squares(squares);
            Assert.True(count > 0);
            for (var index = 0; index < count; index++)
            {
                Assert.True(Vector3.Distance(squares[index].Centre, eyes) < 0.8f, "a cloud has not stayed at its own shot");
            }
        }

        Assert.True(Vector3.Distance(smoke.Clouds[0].Origin, smoke.Clouds[1].Origin) > 10f);
    }

    [Fact]
    public void At_most_six_clouds_stand_and_a_new_shot_takes_the_place_of_the_oldest()
    {
        var smoke = new MuzzleSmoke();
        for (var shot = 0; shot < MuzzleSmoke.MaxClouds + 2; shot++)
        {
            smoke.Fire(Shot(new Vector3(shot * 10f, 1f, 0f), Vector3.UnitZ), MuzzleInView, AlongOnScreen);
        }

        Assert.Equal(MuzzleSmoke.MaxClouds, smoke.Clouds.Count);
        Assert.Equal(6, MuzzleSmoke.MaxClouds);

        // The two oldest are gone: the cloud that is oldest now was made by shot number 2.
        Assert.InRange(smoke.Clouds[0].Origin.X, 20f - 1f, 20f + 1f);
        Assert.InRange(smoke.Clouds[^1].Origin.X, 70f - 1f, 70f + 1f);
    }

    [Fact]
    public void A_cloud_thins_away_after_its_last_tick_and_is_taken_away()
    {
        var smoke = new MuzzleSmoke();
        smoke.Fire(Shot(Vector3.Zero, Vector3.UnitZ), MuzzleInView, AlongOnScreen);
        Assert.Equal(0, smoke.Clouds[0].Tick);

        for (var step = 0; step < MuzzleBlast.LastTick; step++)
        {
            smoke.Step(SimulationClock.SecondsPerTick);
        }

        Assert.Single(smoke.Clouds);
        Assert.Equal(MuzzleBlast.LastTick, smoke.Clouds[0].Tick);

        smoke.Step(SimulationClock.SecondsPerTick);
        Assert.Empty(smoke.Clouds);
    }

    // Issue #878: the rifle and the blunderbuss make the blast and smoke now (the rows were "no smoke" until then, as the issue
    // of the blast #853 left them for this one); they are tested in LongWeaponRecoilTests.
    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.StakeCrossbow)]
    [InlineData(WeaponKind.ThrowingKnives)]
    public void Shots_of_other_weapons_leave_no_smoke(WeaponKind weapon)
    {
        var smoke = new MuzzleSmoke();
        smoke.Fire(Shot(Vector3.Zero, Vector3.UnitZ, weapon: weapon), MuzzleInView, AlongOnScreen);

        Assert.Empty(smoke.Clouds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_cloud_knows_whether_its_shot_was_consecrated(bool consecrated)
    {
        var smoke = new MuzzleSmoke();
        smoke.Fire(Shot(Vector3.Zero, Vector3.UnitZ, consecrated), MuzzleInView, AlongOnScreen);

        Assert.Equal(consecrated, smoke.Clouds[0].Consecrated);
    }

    [Fact]
    public void Looking_straight_up_or_down_still_gives_a_cloud_at_the_muzzle()
    {
        // Straight up the cross product with "up" vanishes: a fixed right takes over, the cloud still stands at the eyes.
        var smoke = new MuzzleSmoke();
        smoke.Fire(Shot(new Vector3(1f, 2f, 3f), Vector3.UnitY), MuzzleInView, AlongOnScreen);

        Assert.Single(smoke.Clouds);
        Assert.True(Vector3.Distance(smoke.Clouds[0].Origin, new Vector3(1f, 2f, 3f)) < 0.7f);
        Assert.False(float.IsNaN(smoke.Clouds[0].Origin.X));
    }
}
