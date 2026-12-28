using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The two poses of the crossbow skeleton (issue #497).</summary>
public enum CrossbowSkeletonStance
{
    /// <summary>Crossbow lowered, eyes dark.</summary>
    Rest,

    /// <summary>Crossbow raised to the shoulder, a star in each eye socket (<see cref="CounterStar"/>) - the warning before a shot.</summary>
    Announce,
}

/// <summary>
/// The crossbow skeleton (issue #497, model reworked in issue #1377, one node per bone since issue #1537): one model,
/// assets/models/crossbow_skeleton_rest.glb from tools/models/crossbow_skeleton.py. Every bone is a part with its joint as
/// pivot in the file; the file stands at rest, with its origin on the floor, looking along +Z. The announce pose is the
/// same mesh, turned by <see cref="Pose"/>. While it can be countered a star flashes before the eye sockets of
/// <see cref="Skull"/> (<see cref="CounterStar"/>, issue #1087). The other picture the generator makes, with red eyes, lies
/// next to the model still, but the game no longer loads it (<see cref="PictureFile"/>).
/// <para>
/// Names as in the table design/proben/grafik/skelett-knoten-1537/knoten.md: <c>_r</c> is the figure's right, -X;
/// <c>_l</c> is +X, the hand at the trigger, which carries the crossbow.
/// </para>
/// </summary>
public static class CrossbowSkeletonLook
{
    public const string Skull = "schaedel";
    public const string Crossbow = "armbrust";

    /// <summary>The file of the model (at rest).</summary>
    public const string FileName = "crossbow_skeleton_rest.glb";

    /// <summary>About the height of the figure, in metres (top of the skull) - for the label above it.</summary>
    public const float Height = 1.86f;

    private static readonly RigPart[] All =
    [
        new("becken", null), new("brust", "becken"), new("hals", "brust"), new(Skull, "hals"), new("kiefer", Skull),
        new("oberarm_r", "brust"), new("unterarm_r", "oberarm_r"), new("hand_r", "unterarm_r"),
        new("oberarm_l", "brust"), new("unterarm_l", "oberarm_l"), new("hand_l", "unterarm_l"),
        new(Crossbow, "hand_l"), new("sehne_r", Crossbow), new("sehne_l", Crossbow), new("bolzen", Crossbow), new("bolzenspitze", Crossbow),
        new("koecher", "brust"), new("schulterstueck", "brust"),
        new("schurz", "becken"), new("lappen_r", "becken"), new("lappen_l", "becken"),
        new("oberschenkel_r", "becken"), new("schienbein_r", "oberschenkel_r"), new("fuss_r", "schienbein_r"),
        new("oberschenkel_l", "becken"), new("schienbein_l", "oberschenkel_l"), new("fuss_l", "schienbein_l"),
    ];

    // The announce pose against the file, printed by the generator ("HALTUNG" lines): the turn of every part that moves,
    // slip of its joint in millimetres (neck and legs: those bones had another length in the accepted pose), stretch
    // (the string drawn to the nut, the bolt back to it).
    private static readonly Dictionary<string, Matrix4x4> AnnounceTurns = new()
    {
        ["hals"] = Turn(0.01766f, -0.00185f, -0.10412f, 0.99441f, slip: new(0.89f, 4.21f, 2f)),
        ["schaedel"] = Turn(0.09162f, 0.01327f, 0.10329f, 0.99033f, slip: new(0f, 4.23f, 1.94f)),
        ["kiefer"] = Turn(0.0349f, 0f, 0f, 0.99939f),
        ["oberarm_r"] = Turn(-0.12913f, -0.0158f, 0.00234f, 0.9915f),
        ["unterarm_r"] = Turn(-0.18776f, 0.19116f, 0.13215f, 0.95433f),
        ["hand_r"] = Turn(0.29999f, -0.21299f, -0.11551f, 0.92266f),
        ["oberarm_l"] = Turn(-0.244f, -0.13013f, -0.01088f, 0.96094f),
        ["unterarm_l"] = Turn(-0.26242f, 0.0615f, -0.24121f, 0.93229f),
        ["hand_l"] = Turn(0.44631f, 0.09445f, 0.28076f, 0.84443f),
        ["sehne_r"] = Turn(0f, 0.16585f, 0f, 0.98615f, stretch: new(1.0582f, 1f, 1f)),
        ["sehne_l"] = Turn(0f, -0.16585f, 0f, 0.98615f, stretch: new(1.0582f, 1f, 1f)),
        ["bolzen"] = Turn(0f, 0f, 0f, 1f, stretch: new(1f, 1f, 1.4872f)),
        ["oberschenkel_r"] = Turn(0.04199f, -0.00195f, -0.01739f, 0.99896f, slip: new(0.4f, -1.07f, 1.17f)),
        ["schienbein_r"] = Turn(-0.00621f, 0.00198f, 0.00189f, 0.99998f, slip: new(-0.7f, -4.08f, -2.04f)),
        ["fuss_r"] = Turn(-0.03582f, 0f, 0.01543f, 0.99924f, slip: new(-1.1f, -3.82f, -3.14f)),
        ["oberschenkel_l"] = Turn(-0.06355f, -0.00063f, 0.0166f, 0.99784f, slip: new(0.05f, -7.79f, 0.88f)),
        ["schienbein_l"] = Turn(0.00166f, 0.00128f, -0.00107f, 1f, slip: new(1.06f, -12.84f, 5.39f)),
        ["fuss_l"] = Turn(0.06191f, -0.00061f, -0.01545f, 0.99796f, slip: new(1.1f, -2f, 4.44f)),
    };

    private static readonly Matrix4x4[] Announce = [.. All.Select(part => AnnounceTurns.GetValueOrDefault(part.Name, Matrix4x4.Identity))];

    /// <summary>The parts of the model, in the order of the rig.</summary>
    public static IReadOnlyList<RigPart> Parts => All;

    /// <summary>The picture the generator makes for <paramref name="stance"/>. The game wears that of the rest pose always.</summary>
    public static string PictureFile(CrossbowSkeletonStance stance) => stance switch
    {
        CrossbowSkeletonStance.Rest => "crossbow_skeleton_rest.png",
        CrossbowSkeletonStance.Announce => "crossbow_skeleton_announce.png",
        _ => throw new ArgumentOutOfRangeException(nameof(stance), stance, null),
    };

    /// <summary>Writes the turn of every part (order of <see cref="Parts"/>) in <paramref name="stance"/>, for <see cref="Rig.Pose"/>.</summary>
    public static void Pose(CrossbowSkeletonStance stance, Span<Matrix4x4> turns)
    {
        if (turns.Length != All.Length)
        {
            throw new ArgumentException($"The skeleton has {All.Length} parts.", nameof(turns));
        }

        if (stance == CrossbowSkeletonStance.Announce)
        {
            Announce.CopyTo(turns);
        }
        else
        {
            turns.Fill(Matrix4x4.Identity);
        }
    }

    private static Matrix4x4 Turn(float x, float y, float z, float w, Vector3 slip = default, Vector3? stretch = null) =>
        Matrix4x4.CreateScale(stretch ?? Vector3.One)
        * Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(new(x, y, z, w)))
        * Matrix4x4.CreateTranslation(slip / 1000f);
}
