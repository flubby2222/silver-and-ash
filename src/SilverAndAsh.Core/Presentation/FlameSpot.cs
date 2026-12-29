using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The three sizes of own flame of Cleansing Flame (issue #889, trial piece #616 round 4, c2): 6x11, 5x8, 4x6 texels.</summary>
public enum FlameSize
{
    /// <summary>6 x 11 texels.</summary>
    Large,

    /// <summary>5 x 8 texels.</summary>
    Medium,

    /// <summary>4 x 6 texels.</summary>
    Small,
}

/// <summary>
/// Where one flame of Cleansing Flame stands on an enemy (issue #889): <paramref name="Foot"/> is the middle of its lower
/// edge in the world, <paramref name="Across"/> a further shift sideways along the line across the view (metres, 0 for
/// enemies that keep their side in the world), its <paramref name="Size"/>, the <paramref name="Phase"/> of its five
/// frames (so no two flames beat together) and whether it is drawn <paramref name="Mirror"/>ed.
/// </summary>
public readonly record struct FlameSpot(Vector3 Foot, float Across, FlameSize Size, int Phase, bool Mirror);

/// <summary>
/// The places of the flames of Cleansing Flame on each kind of enemy (issue #889): the trial piece sets 16 small flames on
/// the upper edges of the figure's silhouette (head, shoulders, arms, hands, feet), spread apart, none above the eyes
/// (c2, <c>effekte_r4.py</c>: it takes the edge pixels of a picture). The game has no picture to take them from, so one
/// table per kind of enemy lists such upper-edge points in the enemy's own space, read off the model seen from the front
/// (ghoul.glb, bat.glb, gorm.glb, crossbow_skeleton_rest.glb). Sizes and phases are drawn once, as in the trial piece: the highest flame, on the head, is
/// the largest.
/// </summary>
internal static class FlamePlacement
{
    // A place on the figure in its own space: to its side, forward along its facing, up from its feet (metres), and the part of
    // the body that carries it (an index of GhoulPose.Parts, see GhoulBody; the picture poses each part on its own).
    private readonly record struct Perch(float Side, float Forward, float Up, FlameSize Size, int Part = GhoulBody.NoPart);

    // The ghoul as seen from the front, crawling on all fours: its head and shoulders, the arms down to the hands on the floor,
    // the thighs; the back from behind. Head first: the highest flame is the largest.
    private static readonly Perch[] GhoulPerches =
    [
        new(0f, 0.33f, 0.95f, FlameSize.Large, GhoulBody.Head),
        new(-0.15f, 0.20f, 0.74f, FlameSize.Medium, GhoulBody.Torso),
        new(0.15f, 0.20f, 0.74f, FlameSize.Medium, GhoulBody.Torso),
        new(-0.21f, 0.12f, 0.68f, FlameSize.Small, GhoulBody.UpperArmLeft),
        new(0.21f, 0.12f, 0.68f, FlameSize.Small, GhoulBody.UpperArmRight),
        new(0f, -0.10f, 0.78f, FlameSize.Small, GhoulBody.Torso),
        new(-0.27f, 0.25f, 0.52f, FlameSize.Medium, GhoulBody.UpperArmLeft),
        new(0.27f, 0.25f, 0.52f, FlameSize.Medium, GhoulBody.UpperArmRight),
        new(-0.31f, 0.40f, 0.36f, FlameSize.Small, GhoulBody.ForearmLeft),
        new(0.31f, 0.40f, 0.36f, FlameSize.Small, GhoulBody.ForearmRight),
        new(-0.29f, 0.50f, 0.19f, FlameSize.Small, GhoulBody.ForearmLeft),
        new(0.29f, 0.50f, 0.19f, FlameSize.Small, GhoulBody.ForearmRight),
        new(-0.27f, 0.60f, 0.03f, FlameSize.Large, GhoulBody.ForearmLeft),
        new(0.25f, 0.60f, 0.03f, FlameSize.Large, GhoulBody.ForearmRight),
        new(-0.14f, 0.05f, 0.58f, FlameSize.Medium, GhoulBody.Torso),
        new(0.14f, 0.05f, 0.58f, FlameSize.Medium, GhoulBody.Torso),
    ];

    // The bat with its wings spread, seen from the front (it always turns to the eye): side across the view. Fewer
    // flames than on a ghoul - the whole bat is smaller than a ghoul's head and arm.
    private static readonly Perch[] BatPerches =
    [
        new(0f, 0f, 0.38f, FlameSize.Large),
        new(-0.14f, 0f, 0.31f, FlameSize.Medium),
        new(0.14f, 0f, 0.31f, FlameSize.Medium),
        new(-0.30f, 0f, 0.38f, FlameSize.Small),
        new(0.30f, 0f, 0.38f, FlameSize.Small),
        new(-0.48f, 0f, 0.42f, FlameSize.Small),
        new(0.48f, 0f, 0.42f, FlameSize.Small),
        new(0f, 0f, 0.04f, FlameSize.Small),
    ];

    // Gorm seen from the front (read off the model at 8 m): head and horns, the neck, the shoulders, the arms down to the
    // fists, the knees. His belly is in front of the line of the arms, so the flames on the torso stand further forward.
    private static readonly Perch[] GormPerches =
    [
        new(0f, 0.25f, 3.02f, FlameSize.Large),
        new(-0.30f, 0.25f, 2.75f, FlameSize.Medium),
        new(0.30f, 0.25f, 2.75f, FlameSize.Medium),
        new(-0.50f, 0.45f, 2.45f, FlameSize.Small),
        new(0.50f, 0.45f, 2.45f, FlameSize.Small),
        new(-0.85f, 0.45f, 2.30f, FlameSize.Medium),
        new(0.85f, 0.45f, 2.30f, FlameSize.Medium),
        new(-1.00f, 0.50f, 1.95f, FlameSize.Small),
        new(1.00f, 0.50f, 1.95f, FlameSize.Small),
        new(-1.05f, 0.50f, 1.55f, FlameSize.Small),
        new(1.05f, 0.50f, 1.55f, FlameSize.Small),
        new(-0.66f, 0.50f, 1.28f, FlameSize.Large),
        new(1.00f, 0.50f, 1.30f, FlameSize.Large),
        new(-0.45f, 0.30f, 0.60f, FlameSize.Medium),
        new(0.45f, 0.30f, 0.60f, FlameSize.Medium),
        new(0f, 0.55f, 2.47f, FlameSize.Small),
    ];

    // The crossbow skeleton (issue #334) seen from the front: skull, shoulders and quiver, ribs, the bent arms, the hips, knees and
    // feet. Its parts are those of CrossbowSkeletonBones, which carry the places; nothing burns on the crossbow.
    private static readonly Perch[] SkeletonPerches =
    [
        new(0f, 0.06f, 1.84f, FlameSize.Large, CrossbowSkeletonBones.Skull),
        new(-0.24f, 0.05f, 1.56f, FlameSize.Medium, CrossbowSkeletonBones.ShoulderPiece),
        new(0.23f, 0.04f, 1.52f, FlameSize.Medium, CrossbowSkeletonBones.UpperArmLeft),
        new(-0.10f, 0.08f, 1.47f, FlameSize.Small, CrossbowSkeletonBones.Chest),
        new(0.10f, 0.08f, 1.47f, FlameSize.Small, CrossbowSkeletonBones.Chest),
        new(0f, 0.10f, 1.18f, FlameSize.Small, CrossbowSkeletonBones.Chest),
        new(-0.18f, 0.24f, 1.32f, FlameSize.Medium, CrossbowSkeletonBones.ForearmRight),
        new(0.33f, 0.04f, 1.26f, FlameSize.Medium, CrossbowSkeletonBones.ForearmLeft),
        new(0.03f, 0.50f, 1.41f, FlameSize.Small, CrossbowSkeletonBones.HandRight),
        new(-0.13f, 0.04f, 1.05f, FlameSize.Small, CrossbowSkeletonBones.Hips),
        new(0.13f, 0.04f, 1.05f, FlameSize.Small, CrossbowSkeletonBones.Hips),
        new(-0.11f, 0.05f, 0.52f, FlameSize.Medium, CrossbowSkeletonBones.ShinRight),
        new(0.11f, 0.13f, 0.52f, FlameSize.Medium, CrossbowSkeletonBones.ShinLeft),
        new(-0.115f, 0.03f, 0.05f, FlameSize.Large, CrossbowSkeletonBones.FootRight),
        new(0.115f, 0.19f, 0.05f, FlameSize.Large, CrossbowSkeletonBones.FootLeft),
        new(0.06f, -0.12f, 1.62f, FlameSize.Small, CrossbowSkeletonBones.Quiver),
    ];

    // The phases of the five frames, drawn once with a fixed seed (the trial piece draws them at random too).
    private static readonly int[] Phases = [0, 2, 4, 1, 3, 3, 0, 2, 4, 1, 2, 0, 3, 1, 4, 2];

    /// <summary>The spots of the flames of <paramref name="enemy"/> where it is now - one table per kind of enemy.</summary>
    internal static IReadOnlyList<FlameSpot> Of(IEnemy enemy) => Of(enemy, null);

    /// <summary>
    /// The same for a ghoul drawn with <paramref name="gait"/> (crawling phase and weight as the picture has them, or null for none),
    /// and for a crossbow skeleton whose parts are drawn as <paramref name="bones"/> say (null: standing as in its model file).
    /// </summary>
    internal static IReadOnlyList<FlameSpot> Of(IEnemy enemy, GhoulMotion? gait, IReadOnlyList<BonePlacement>? bones = null)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        var feet = enemy.ShownPosition;
        return enemy switch
        {
            Ghoul ghoul => Place(GhoulPerches, feet, ghoul.Facing, false, GhoulBody.Of(ghoul, gait)),
            Bat => Place(BatPerches, feet, Vector3.UnitZ, true),
            Gorm gorm => Place(GormPerches, feet, gorm.Facing, false),
            CrossbowSkeleton skeleton => PlaceOn(skeleton, bones),
            _ => Place(GhoulPerches, feet, Vector3.UnitZ, false),
        };
    }

    private static FlameSpot[] PlaceOn(CrossbowSkeleton skeleton, IReadOnlyList<BonePlacement>? bones) =>
    [
        .. SkeletonPerches.Select((perch, i) => new FlameSpot(
            CrossbowSkeletonBones.OnFigure(skeleton, new(perch.Side, perch.Up, perch.Forward), perch.Part, bones),
            0f, perch.Size, Phases[i], i % 2 == 1)),
    ];

    private static FlameSpot[] Place(Perch[] perches, Vector3 feet, Vector3 facing, bool acrossView, GhoulBody? body = null)
    {
        var forward = (facing with { Y = 0f }).LengthSquared() > 1e-6f ? Vector3.Normalize(facing with { Y = 0f }) : Vector3.UnitZ;
        var right = Vector3.Cross(Vector3.UnitY, forward);
        var spots = new FlameSpot[perches.Length];
        for (var i = 0; i < perches.Length; i++)
        {
            var perch = perches[i];
            var own = new Vector3(0f, perch.Up, perch.Forward);
            var carried = body is null ? own : body.Carry(new Vector3(perch.Side, perch.Up, perch.Forward), perch.Part);
            var foot = feet + (forward * carried.Z) + new Vector3(0f, carried.Y, 0f);
            spots[i] = acrossView
                ? new FlameSpot(foot, perch.Side, perch.Size, Phases[i], i % 2 == 1)
                : new FlameSpot(foot + (right * (body is null ? perch.Side : carried.X)), 0f, perch.Size, Phases[i], i % 2 == 1);
        }

        return spots;
    }
}
