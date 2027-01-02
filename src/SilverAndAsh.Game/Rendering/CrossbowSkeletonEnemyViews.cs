using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The crossbow skeletons of a run's level (issue #334) as the picture shows them: their movements, their hit flashes and
/// their bolts. All of it is worked out in Core (<see cref="CrossbowSkeletonMotions"/>, <see cref="CrossbowBolts"/>); here
/// it is only fed and drawn.
/// </summary>
internal sealed class CrossbowSkeletonEnemyViews(Balance balance, FileLog? log)
{
    // In a fall apart the pieces roll up to two metres away.
    private const float BoundingRadius = 2.2f;

    public CrossbowSkeletonMotions Motions { get; } = new(balance.CrossbowSkeleton, LoadFall(log));

    public CrossbowBolts Bolts { get; } = new();

    /// <summary>
    /// Reads one event of the tick; what is not about a skeleton's bolt goes on to <paramref name="others"/>. The hits go to
    /// <see cref="Motions"/> when they arrive in the picture (<see cref="HeldBlows.Shown"/>).
    /// </summary>
    public void OnEvent(GameEvent gameEvent, ProjectileView others)
    {
        if (!Bolts.OnEvent(gameEvent))
        {
            others.OnEvent(gameEvent);
        }
    }

    /// <summary>Once per tick in which the world went on, after its events.</summary>
    public void Tick(GameWorld world)
    {
        Motions.Tick(world.CrossbowSkeletons);
        Bolts.Tick(world);
    }

    /// <summary>Draws the skeletons <paramref name="cone"/> may see, shaken by <paramref name="tremble"/> when hit (issue #1529), and every bolt; where the skeletons are goes into <paramref name="figures"/> (issue #1875). Call between BeginFigures and EndFigures.</summary>
    public void Draw(ICrossbowSkeletonView figure, GameWorld world, CryptWardenHealSigns healSigns, EnemyTremble tremble, ViewCone cone, float alpha, DrawnFigures figures)
    {
        foreach (var skeleton in world.CrossbowSkeletons.Where(skeleton => !skeleton.IsGone && !skeleton.Emergence.IsHidden))
        {
            if (cone.MaySee(skeleton.ShownPosition + new Vector3(0f, CrossbowSkeletonLook.Height / 2f, 0f), BoundingRadius))
            {
                figure.Draw(skeleton, Motions.BonesOf(skeleton), Motions.ReactionOf(skeleton.Id), healSigns.FlashOf(skeleton.Id), tremble.Show(skeleton), Motions.StarOf(skeleton),
                    figures.Of(skeleton.Id));
            }
        }

        foreach (var bolt in world.Projectiles.Where(projectile => projectile.Kind == ProjectileKind.CrossbowBolt))
        {
            figure.DrawBolt(Vector3.Lerp(bolt.PreviousPosition, bolt.Position, alpha), Vector3.Normalize(bolt.Velocity));
        }

        foreach (var (point, direction) in Bolts.Stuck)
        {
            figure.DrawBolt(point, direction);
        }
    }

    // Without the table (or with a broken one) a dead skeleton is simply gone, as without the model it is boxes.
    private static SkeletonFall? LoadFall(FileLog? log)
    {
        try
        {
            return SkeletonFall.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "assets", "models", SkeletonFall.FileName)));
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            log?.Warning($"Could not read '{SkeletonFall.FileName}': {exception.Message}");
            return null;
        }
    }
}
