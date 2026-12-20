using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// A part of an enemy's body that is body from every side (issue #785): a rod from <paramref name="From"/> to
/// <paramref name="To"/> with <paramref name="Radius"/>, in the world. The rime flecks of Grave Chill only sit where the
/// eye sees one of these (<see cref="FrostLook.FleckAt"/>) - so none stands beside the figure, from wherever it is seen.
/// The rods lie inside the model, smaller than it: what a shot hits (<see cref="ITarget.ShotBodies"/>) is wider than
/// the figure and does not do.
/// </summary>
public readonly record struct FrostCore(Vector3 From, Vector3 To, float Radius)
{
    // A rod in the enemy's own space, as the model file has it: forward along its facing and up from its feet.
    private readonly record struct Rod(Vector2 Low, Vector2 High, float Radius, int Part = GhoulBody.NoPart);

    // The ghoul (ghoul.glb), crawling: its hunched torso rises from the hip behind its feet to the shoulders, the head
    // hangs in front. Each is carried by its part as the picture poses it (the torso turns around its pivot when it rears up for a blow).
    private static readonly Rod[] GhoulRods =
    [
        new(new(-0.22f, 0.44f), new(0.04f, 0.66f), 0.08f, GhoulBody.Torso),
        new(new(0.32f, 0.80f), new(0.32f, 0.87f), 0.04f, GhoulBody.Head),
    ];

    // The bat (bat.glb): body and head round the middle of the model, which hangs at half its height above its feet and
    // bobs 4 cm with the wing beat; it always turns to the eye, so the rod stands on its axis.
    private static readonly Rod[] BatRods = [new(new(0f, 0.13f), new(0f, 0.29f), 0.05f)];

    // Gorm (gorm.glb): the barrel of his torso between belly and chest, narrow enough to stay inside when he bends.
    private static readonly Rod[] GormRods = [new(new(0.12f, 1.4f), new(0.12f, 2.2f), 0.3f)];

    /// <summary>
    /// The rod of an enemy without a table of its own: on the axis of its body from a third to two thirds of
    /// <paramref name="height"/> above <paramref name="feet"/>, a quarter of <paramref name="radius"/> thick.
    /// </summary>
    public static FrostCore Middle(Vector3 feet, float height, float radius) =>
        new(feet + new Vector3(0f, height / 3f, 0f), feet + new Vector3(0f, height * 2f / 3f, 0f), radius / 4f);

    /// <summary>The rods of <paramref name="enemy"/> where it is now - one table per kind of enemy.</summary>
    internal static IReadOnlyList<FrostCore> Of(IEnemy enemy) => Of(enemy, null);

    /// <summary>
    /// The same with the gait of the drawing (<paramref name="gait"/>: crawling phase and weight of the ghoul as it is drawn, or null
    /// for none): a crawling ghoul is posed as the picture poses it, so the rods lie in the body as it is shown.
    /// </summary>
    internal static IReadOnlyList<FrostCore> Of(IEnemy enemy, GhoulMotion? gait)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        return enemy switch
        {
            Ghoul ghoul => Place(GhoulRods, enemy.ShownPosition, ghoul.Facing, GhoulBody.Of(MotionOf(ghoul, gait))),
            Bat => Place(BatRods, enemy.ShownPosition, Vector3.UnitZ),
            Gorm gorm => Place(GormRods, enemy.ShownPosition, gorm.Facing),
            _ => [Middle(enemy.ShownPosition, enemy.Body.Height, enemy.Body.Radius)],
        };
    }

    // The motion the picture poses a ghoul with: reared up for a blow, or crawling (phase and weight of the drawing, or none).
    internal static GhoulMotion MotionOf(Ghoul ghoul, GhoulMotion? gait) =>
        new(ghoul.WindUpProgress, 0f, gait?.CrawlPhase ?? 0f, gait?.Crawl ?? 0f);

    // What turns and lifts the whole figure while it crawls (the part of the picture's figure matrix that is the pose, not the hit).
    internal static Matrix4x4 GhoulFigure(GhoulMotion motion)
    {
        var sway = GhoulPose.Sway(motion);
        return Matrix4x4.CreateRotationY(sway.RootYaw * MathF.PI / 180f) * Matrix4x4.CreateTranslation(0f, sway.RootLift, 0f);
    }

    private static FrostCore[] Place(Rod[] rods, Vector3 feet, Vector3 facing, GhoulBody? body = null)
    {
        var forward = (facing with { Y = 0f }).LengthSquared() > 1e-6f ? Vector3.Normalize(facing with { Y = 0f }) : Vector3.UnitZ;
        var right = Vector3.Cross(Vector3.UnitY, forward);
        Vector3 World(Vector2 own, int part)
        {
            var carried = body is null ? new Vector3(0f, own.Y, own.X) : body.Carry(new Vector3(0f, own.Y, own.X), part);
            return feet + (forward * carried.Z) + (right * carried.X) + new Vector3(0f, carried.Y, 0f);
        }

        return rods.Select(rod => new FrostCore(World(rod.Low, rod.Part), World(rod.High, rod.Part), rod.Radius)).ToArray();
    }
}
