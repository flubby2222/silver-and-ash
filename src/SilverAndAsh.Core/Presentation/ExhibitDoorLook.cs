using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>A door that has its model but no place in the game yet, so no <see cref="DoorKind"/> either (issue #1574).</summary>
public enum ExhibitDoorKind
{
    /// <summary>The door of a merchant: two leaves, a hatch with its slider in the right one.</summary>
    Merchant,

    /// <summary>The door of a loot room: two leaves, a bar across them with a padlock.</summary>
    Loot,

    /// <summary>A single barred leaf with a bolt and a padlock.</summary>
    Gate,
}

/// <summary>
/// The parts of the doors only the showroom shows (assets/models/door_{merchant,loot,gate}.glb, issue #1574, built by
/// tools/models/tuer_weitere.py) and how they move. File space, leaves and hinges as for <see cref="DoorPose"/>; the locks
/// sit on the file's +z side, and all of them open towards its -z. The stone around them is a door frame of the game
/// (<see cref="FrameKind"/>).
/// </summary>
public static class ExhibitDoorLook
{
    /// <summary>The bar of the loot door and the bolt of the barred door.</summary>
    public const string Bolt = "bolt";
    public const string Padlock = "padlock";

    /// <summary>The bow of the loot door's padlock.</summary>
    public const string Shackle = "shackle";

    /// <summary>The bow of the barred door's padlock.</summary>
    public const string Bail = "bail";

    /// <summary>The case the bolt of the barred door slides in.</summary>
    public const string LockCase = "lockcase";

    /// <summary>The hooks of the barred door in the stone; they stand still.</summary>
    public const string Pintle = "pintle";

    /// <summary>The barred leaf, fully open (degrees).</summary>
    public const float GateOpenDegrees = 85f;

    /// <summary>The bar of the loot door hangs down from its right end once it is free (degrees).</summary>
    public const float BarDropDegrees = 90f;

    /// <summary>How far the bolt of the barred door slides back (metres, towards the hinge).</summary>
    public const float BoltTravel = 0.13f;

    private static readonly RigPart[] MerchantParts = [new(DoorPose.LeafA, null), new(DoorPose.LeafB, null)];

    private static readonly RigPart[] LootParts =
    [
        new(DoorPose.LeafA, null), new(DoorPose.LeafB, null),
        new(Bolt, DoorPose.LeafA), new(Padlock, DoorPose.LeafA), new(Shackle, DoorPose.LeafA),
    ];

    private static readonly RigPart[] GateParts =
    [
        new(DoorPose.Leaf, null), new(Pintle, null),
        new(LockCase, DoorPose.Leaf), new(Bolt, DoorPose.Leaf), new(Bail, DoorPose.Leaf), new(Padlock, DoorPose.Leaf),
    ];

    /// <summary>The file of <paramref name="kind"/>, e.g. door_merchant.glb.</summary>
    public static string FileName(ExhibitDoorKind kind) => $"door_{kind.ToString().ToLowerInvariant()}.glb";

    /// <summary>The parts of <paramref name="kind"/> in the order of the rig; what hangs on a leaf swings with it.</summary>
    public static IReadOnlyList<RigPart> Parts(ExhibitDoorKind kind) => kind switch
    {
        ExhibitDoorKind.Merchant => MerchantParts,
        ExhibitDoorKind.Loot => LootParts,
        ExhibitDoorKind.Gate => GateParts,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <summary>
    /// The door whose stone frame <paramref name="kind"/> stands in: the wooden door's for two leaves, the iron door's -
    /// open and straight at the back - for the single barred leaf.
    /// </summary>
    public static DoorKind FrameKind(ExhibitDoorKind kind) => kind == ExhibitDoorKind.Gate ? DoorKind.Iron : DoorKind.Normal;

    /// <summary>How far the leaves of <paramref name="kind"/> turn when fully open (degrees).</summary>
    public static float OpenDegrees(ExhibitDoorKind kind) => kind == ExhibitDoorKind.Gate ? GateOpenDegrees : DoorPose.DoubleDoorOpenDegrees;

    /// <summary>Whether <paramref name="part"/> shows while the lock is <paramref name="unlocked"/> (0..1): a padlock only until it is opened.</summary>
    public static bool Shows(string part, float unlocked) => unlocked <= 0f || part is not (Padlock or Shackle or Bail);

    /// <summary>
    /// Fills <paramref name="turns"/> (order of <see cref="Parts"/>) for a door whose bolt is <paramref name="unlocked"/>
    /// back and whose leaves are <paramref name="open"/> (both 0..1, eased here), swinging towards the file's -z.
    /// </summary>
    public static void Turns(ExhibitDoorKind kind, float unlocked, float open, Span<Matrix4x4> turns)
    {
        var parts = Parts(kind);
        if (turns.Length != parts.Count)
        {
            throw new ArgumentException($"A {kind} door has {parts.Count} parts.", nameof(turns));
        }

        var swing = -OpenDegrees(kind) * MathF.PI / 180f * DoorPose.Ease(open);
        var free = DoorPose.Ease(unlocked);
        for (var i = 0; i < parts.Count; i++)
        {
            turns[i] = parts[i].Name switch
            {
                DoorPose.LeafA or DoorPose.Leaf => Matrix4x4.CreateRotationY(swing),
                DoorPose.LeafB => Matrix4x4.CreateRotationY(-swing),

                // The bar reaches from its right end towards -x: a turn by +90 degrees around z lets it hang down.
                Bolt when kind == ExhibitDoorKind.Loot => Matrix4x4.CreateRotationZ(BarDropDegrees * MathF.PI / 180f * free),
                Bolt => Matrix4x4.CreateTranslation(BoltTravel * free, 0f, 0f),
                _ => Matrix4x4.Identity,
            };
        }
    }
}
