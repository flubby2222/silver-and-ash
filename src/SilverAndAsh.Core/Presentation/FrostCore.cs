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

    // The crossbow skeleton (issue #334): the skull, the spine behind the ribs, the hips - thin, there is little body on bones.
    // Each is carried by its part of CrossbowSkeletonBones.
    private static readonly (Vector3 Low, Vector3 High, float Radius, int Part)[] SkeletonRods =
    [
        (new(0f, 1.73f, 0.06f), new(0f, 1.80f, 0.06f), 0.05f, CrossbowSkeletonBones.Skull),
        (new(0f, 1.18f, 0.02f), new(0f, 1.48f, 0.02f), 0.07f, CrossbowSkeletonBones.Chest),
        (new(-0.08f, 0.99f, 0.01f), new(0.08f, 0.99f, 0.01f), 0.05f, CrossbowSkeletonBones.Hips),
    ];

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
    /// for none): a crawling ghoul is posed as the picture poses it, so the rods lie in the body as it is shown. The same for a
    /// crossbow skeleton with its parts where <paramref name="bones"/> say (null: standing as in its model file).
    /// </summary>
    internal static IReadOnlyList<FrostCore> Of(IEnemy enemy, GhoulMotion? gait, IReadOnlyList<BonePlacement>? bones = null)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        return enemy switch
        {
            Ghoul ghoul => Place(GhoulRods, enemy.ShownPosition, ghoul.Facing, GhoulBody.Of(ghoul, gait)),
            Bat => Place(BatRods, enemy.ShownPosition, Vector3.UnitZ),
            Gorm gorm => Place(GormRods, enemy.ShownPosition, gorm.Facing),
            CrossbowSkeleton skeleton => PlaceOn(skeleton, bones),
            _ => [Middle(enemy.ShownPosition, enemy.Body.Height, enemy.Body.Radius)],
        };
    }

    private static FrostCore[] PlaceOn(CrossbowSkeleton skeleton, IReadOnlyList<BonePlacement>? bones) =>
    [
        .. SkeletonRods.Select(rod => new FrostCore(
            CrossbowSkeletonBones.OnFigure(skeleton, rod.Low, rod.Part, bones),
            CrossbowSkeletonBones.OnFigure(skeleton, rod.High, rod.Part, bones), rod.Radius)),
    ];

    private static FrostCore[] Place(Rod[] rods, Vector3 feet, Vector3 facing, GhoulBody? body = null)
    {
        var forward = (facing with { Y = 0f }).LengthSquared() > 1e-6f ? Vector3.Normalize(facing with { Y = 0f }) : Vector3.UnitZ;
        var right = Vector3.Cross(Vector3.UnitY, forward);
        Vector3 World(Vector2 own, int part)
        {
            var carried = body is null ? new Vector3(0f, own.Y, own.X) : body.Carry(new Vector3(0f, own.Y, own.X), part);
            return feet + (forward * carried.Z) + (right * carried.X) + new Vector3(0f, carried.Y, 0f);
        }

        return rods.Select(rod => new FrostCore(World(rod.Low, rod.Part), World(rod.High, rod.Part), rod.Radius * (body?.Size ?? 1f))).ToArray();
    }
}
