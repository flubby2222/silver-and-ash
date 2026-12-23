using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The parts of the chest model (assets/models/chest.glb, issue #1338) and how they move (<see cref="ChestOpening"/>). In
/// the file the front with the lock looks towards +z, the lid hangs on a hinge along the back edge, and the chest is closed.
/// </summary>
public static class ChestPose
{
    public const string Base = "base";
    public const string Lid = "lid";
    public const string Lock = "lock";
    public const string Padlock = "padlock";
    public const string Hasp = "hasp";

    /// <summary>The glowing plane inside the chest (for the reveal of the contents, issue #1309) - not drawn yet.</summary>
    public const string Glow = "glow";

    /// <summary>An open chest: the lid lifted this far around its hinge (degrees, see <see cref="Rig.Lift"/>) - over the back edge.</summary>
    public const float OpenLidDegrees = ChestOpening.OpenLidDegrees;

    /// <summary>
    /// The parts in the order of the model file: the lid and the lock parts hang on the base. The lock is the escutcheon
    /// that stays; the padlock and the hasp are the parts that move off when a locked chest unlatches.
    /// </summary>
    public static IReadOnlyList<RigPart> Parts { get; } =
    [
        new(Base, null),
        new(Glow, Base),
        new(Lid, Base),
        new(Lock, Base),
        new(Padlock, Base),
        new(Hasp, Base),
    ];

    /// <summary>
    /// The turn of the whole chest around the vertical axis (radians, for <c>Matrix4x4.CreateRotationY</c>) so that its
    /// front looks the way <paramref name="front"/> says (issue #209).
    /// </summary>
    public static float Yaw(ChestFront front) => front switch
    {
        ChestFront.MinusZ => MathF.PI,
        ChestFront.PlusX => MathF.PI / 2f,
        ChestFront.MinusX => -MathF.PI / 2f,
        _ => 0f,
    };

    /// <summary>How far the lid is lifted (degrees): closed 0, open <see cref="OpenLidDegrees"/>.</summary>
    public static float LidDegrees(bool isOpen) => isOpen ? OpenLidDegrees : 0f;
}
