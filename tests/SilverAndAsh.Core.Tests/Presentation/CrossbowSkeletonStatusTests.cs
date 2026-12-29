using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Flames and rime on the crossbow skeleton (issue #334): they sit on its bones as the picture has them, also while it walks,
/// spans and runs away - not where the model file has them at rest.
/// </summary>
public class CrossbowSkeletonStatusTests
{
    // The foot of a flame may stand this far from the nearest corner of the figure (m): the bones have few corners.
    private const float Near = 0.09f;

    [Fact]
    public void The_flames_and_the_rime_stay_on_the_bones_while_it_shoots_and_runs_away()
    {
        var film = new CrossbowSkeletonFilm(20, 20, new Vector3(20f, 0f, 20f), new Vector3(20f, 0f, 13f)).Go(200).Go(200, chase: 5f);
        Assert.Contains(film.Frames, frame => frame.State == CrossbowSkeletonState.Evading);
        Assert.Contains(film.Frames, frame => frame.WindUp > 0.5f);

        foreach (var (frame, index) in film.Frames.Select((frame, index) => (frame, index)).Where(each => each.index % 10 == 0))
        {
            var corners = frame.Bones.SelectMany((bone, part) => CrossbowSkeletonFilm.Corners[part].Select(bone.Of)).ToList();
            float ToFigure(Vector3 point) => corners.Min(corner => Vector3.Distance(corner, point));

            var flames = FlamePlacement.Of(film.Skeleton, null, frame.Bones);
            Assert.Equal(16, flames.Count);
            Assert.All(flames, (flame, i) => Assert.True(
                ToFigure(flame.Foot) < Near, $"Frame {index} ({frame.State}): flame {i} is {ToFigure(flame.Foot):0.000} m from the figure."));

            var cores = FrostCore.Of(film.Skeleton, null, frame.Bones);
            Assert.Equal(3, cores.Count);
            Assert.All(cores, core => Assert.True(
                ToFigure(core.From) < core.Radius + Near && ToFigure(core.To) < core.Radius + Near, $"Frame {index} ({frame.State}): rime beside the figure."));
        }
    }

    [Fact]
    public void Without_bones_the_places_turn_with_it()
    {
        // The skull at rest is 6 cm in front of its middle: to the east if it looks east.
        var east = new CrossbowSkeleton(1, new Vector3(5f, 0f, 7f), Vector3.UnitX);

        var flame = FlamePlacement.Of(east)[0].Foot;
        var skull = FrostCore.Of(east)[0].From;

        Assert.Equal(5.06f, flame.X, 3);
        Assert.Equal(7f, flame.Z, 3);
        Assert.Equal(5.06f, skull.X, 3);
        Assert.Equal(7f, skull.Z, 3);
    }

    [Fact]
    public void The_readout_takes_the_bones_it_is_given()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\n.\n.").WithEnemies([], [], skeletonCells: [(0, 4)]));
        var skeleton = world.CrossbowSkeletons[0];
        Assert.True(world.ApplyStatus(skeleton, StatusKind.GraveChill, world.Player));
        Assert.True(world.ApplyStatus(skeleton, StatusKind.CleansingFlame, world.Player));
        RunTicks(world, PlayerInput.None, 5);
        var motion = new CrossbowSkeletonMotion(Balance.Default.CrossbowSkeleton, CrossbowSkeletonFilm.Fall);
        motion.Tick(skeleton);
        var bones = motion.Bones;

        var drawn = Assert.Single(EnemyStatusReadout.Of(world, _ => null, _ => bones));

        Assert.Equal(FlamePlacement.Of(skeleton, null, bones), drawn.FlameSpots);
        Assert.Equal(FrostCore.Of(skeleton, null, bones), drawn.Cores);
        Assert.NotEqual(FlamePlacement.Of(skeleton), drawn.FlameSpots);
    }
}
