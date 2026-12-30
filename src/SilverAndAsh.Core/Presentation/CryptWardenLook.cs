using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The two poses of the crypt warden (issue #530).</summary>
public enum CryptWardenStance
{
    /// <summary>Pole propped up, eye dull.</summary>
    Rest,

    /// <summary>Upper body twisted, pole raised for the blow, a star in the eye (<see cref="CounterStar"/>) - the warning before the attack.</summary>
    Announce,
}

/// <summary>
/// The crypt warden (issue #1331; model "R6" of issue #1325, overhauled in issue #1445, accepted 2026-12-23, built in by
/// issue #1455): one model, assets/models/warden_r7.glb (made by tools/models/warden_r7.py;
/// since issue #1802 with an open wound in the back, its weak spot, see <see cref="CryptWardenWoundLook"/>),
/// 18 parts with their pivots in the file (torso, head, eyes, tabard, both legs in three parts, both arms in three parts,
/// the pole and the lantern on it). The figure stands with its origin on the floor, looking along +Z. Where the parts stand
/// is <see cref="CryptWardenSwing"/>'s business (the accepted blow, issue #1026); while it can be countered a star
/// flashes before the part <see cref="Eyes"/> (<see cref="CounterStar"/>, issue #1087).
/// Only the look: the enemy's rules belong to issue #335.
/// </summary>
public static class CryptWardenLook
{
    public const string Torso = "torso";
    public const string Head = "head";
    public const string Eyes = "eyes";
    public const string Tabard = "tabard";

    /// <summary>The file of the model.</summary>
    public const string FileName = "warden_r7.glb";

    /// <summary>The picture of the model, which carries it inside; beside it for the pictures made from it. It is still that of the figure before the wound (issue #1802).</summary>
    public const string PictureFile = "warden_r6.png";

    /// <summary>The picture next to the model with the blood-red eye (tools/models/warden_r6_auge.py): for the part <see cref="Eyes"/>. The game shows the star instead since issue #1087; the picture stays with the model.</summary>
    public const string AnnouncePictureFile = "warden_r6_announce.png";

    /// <summary>
    /// Height of the highest point in any pose, in metres: the top of the lantern at rest (2.46 m). The head ends lower,
    /// at 2.2 m. For the label above the figure.
    /// </summary>
    public const float Height = 2.46f;

    /// <summary>
    /// Radius of a sphere around the middle of the figure at half height (<see cref="Height"/> / 2 above its origin) that
    /// holds every point of every pose of the blow - the lantern swung wide reaches farthest. For the view cone.
    /// </summary>
    public const float BoundingRadius = 2.6f;

    private static readonly RigPart[] All =
    [
        new(Torso, null), new(Head, Torso), new(Eyes, Head), new(Tabard, Torso),
        new("thigh_l", null), new("shin_l", "thigh_l"), new("foot_l", "shin_l"),
        new("thigh_r", null), new("shin_r", "thigh_r"), new("foot_r", "shin_r"),
        new("upper_arm_l", Torso), new("forearm_l", "upper_arm_l"), new("hand_l", "forearm_l"),
        new("upper_arm_r", Torso), new("forearm_r", "upper_arm_r"), new("hand_r", "forearm_r"),
        new("pole", "hand_r"), new("lantern", "pole"),
    ];

    /// <summary>The film tick of <see cref="CryptWardenSwing"/> that <paramref name="stance"/> shows: the guard, or the furthest twist before the blow.</summary>
    public static float SwingTickOf(CryptWardenStance stance) =>
        stance == CryptWardenStance.Announce ? CryptWardenSwing.WidestTick : 0f;

    /// <summary>The parts of the model, in the order of the rig (and of <see cref="CryptWardenSwing.Pose"/>).</summary>
    public static IReadOnlyList<RigPart> Parts => All;
}
