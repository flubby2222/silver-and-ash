namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The hunter as a whole figure (issue #948, model of issue #938, reworked in issues #1411 and #1447):
/// assets/models/hunter.glb, 43 rigid parts that do not move in the file, one atlas of 128 x 128 and the pistol's own
/// picture; the pistol in its hand is the game's pistol (pistol.glb). The figure stands with its origin on the floor,
/// looking along +Z. For now only the showroom shows it, as a standing exhibit to check the look against the game; the
/// model has about 15 800 triangles, far above the budget of a normal figure (art bible), and is not reduced yet.
/// Only the look: a hunter in the game's rules (movement, hits) is not part of it. Its coat swings
/// (issue #1135, <see cref="Coat.CoatSway"/>) while it goes round its loop (<see cref="Showroom.ShowroomHunterCycle"/>).
/// </summary>
public static class HunterLook
{
    /// <summary>The model file in assets/models.</summary>
    public const string FileName = "hunter.glb";

    /// <summary>Height of the highest point (the hat), in metres; for the label above the figure.</summary>
    public const float Height = 1.88f;

    /// <summary>
    /// Radius of a sphere around the middle of the figure at half height (<see cref="Height"/> / 2 above its origin) that
    /// holds every point of the model - the pistol and the coat reach farthest. For the view cone.
    /// </summary>
    public const float BoundingRadius = 1.3f;

    private static readonly string[] Names =
    [
        "arm_l", "arm_r", "bandolier", "barrel", "belt", "body", "boot_l", "boot_r", "buckle", "charge_caps",
        "charge_straps", "charges", "coat_l", "coat_r", "cock", "collar", "cuff_1", "cuff_-1", "dagger_grip",
        "dagger_guard", "dagger_straps", "fittings", "hair_back", "hair_locks", "hair_mass", "hand_l", "hand_r",
        "hat_band", "hat_brim", "hat_crown", "head", "jabot_0", "jabot_1", "jabot_2", "leg_hose", "pelerine",
        "ruffle_1_0", "ruffle_1_1", "ruffle_-1_0", "ruffle_-1_1", "sheath", "sheath_fittings", "stock",
    ];

    private static readonly RigPart[] All = [.. Names.Select(name => new RigPart(name, null))];

    /// <summary>The parts of the model, in the order of the file; none hangs on another.</summary>
    public static IReadOnlyList<RigPart> Parts => All;
}
