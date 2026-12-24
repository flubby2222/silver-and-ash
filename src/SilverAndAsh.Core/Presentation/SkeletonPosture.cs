using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// A posture of the crossbow skeleton (issue #334), before arms and legs are solved for it (<see cref="CrossbowSkeletonBones"/>):
/// metres in the figure's space (Y up, looking along +Z, its right hand at -X), angles in degrees. As a sum with another one
/// (<c>+</c>) it is a change; the default value changes nothing.
/// </summary>
public readonly record struct SkeletonPosture
{
    /// <summary>The hips moved from where they are at rest.</summary>
    public Vector3 Hip { get; init; }

    /// <summary>The hips turned: bent forward, round, sideways.</summary>
    public Vector3 HipTurn { get; init; }

    /// <summary>The chest turned against the hips.</summary>
    public Vector3 ChestTurn { get; init; }

    /// <summary>The skull turned against the chest; neck and skull share it.</summary>
    public Vector3 HeadTurn { get; init; }

    /// <summary>The jaw opened.</summary>
    public float Jaw { get; init; }

    /// <summary>The butt of the crossbow.</summary>
    public Vector3 Stock { get; init; }

    /// <summary>The crossbow raised, round, rolled.</summary>
    public Vector3 StockTurn { get; init; }

    /// <summary>1: the crossbow goes along with the chest; 0: it stays where it is in the figure's space.</summary>
    public float StockWithChest { get; init; }

    /// <summary>The left hand (at the trigger) slid along the crossbow, in the crossbow's own directions.</summary>
    public Vector3 SlipLeft { get; init; }

    /// <summary>The right hand (in front) slid along the crossbow.</summary>
    public Vector3 SlipRight { get; init; }

    /// <summary>1: the left hand lets go of the crossbow and is at <see cref="LeftHand"/>.</summary>
    public float LeftFree { get; init; }

    /// <summary>Where the free left hand is.</summary>
    public Vector3 LeftHand { get; init; }

    /// <summary>The free left hand turned.</summary>
    public Vector3 LeftHandTurn { get; init; }

    /// <summary>To which side the left elbow bends.</summary>
    public Vector3 LeftElbow { get; init; }

    /// <summary>To which side the right elbow bends.</summary>
    public Vector3 RightElbow { get; init; }

    /// <summary>The string: 0 straight, 1 drawn to the nut.</summary>
    public float Draw { get; init; }

    public static SkeletonPosture operator +(SkeletonPosture a, SkeletonPosture b) => Combine(a, b, 1f, 1f);

    /// <summary>From <paramref name="a"/> (0) to <paramref name="b"/> (1).</summary>
    public static SkeletonPosture Mix(SkeletonPosture a, SkeletonPosture b, float share) => Combine(a, b, 1f - share, share);

    private static SkeletonPosture Combine(SkeletonPosture a, SkeletonPosture b, float s, float t) => new()
    {
        Hip = (a.Hip * s) + (b.Hip * t),
        HipTurn = (a.HipTurn * s) + (b.HipTurn * t),
        ChestTurn = (a.ChestTurn * s) + (b.ChestTurn * t),
        HeadTurn = (a.HeadTurn * s) + (b.HeadTurn * t),
        Jaw = (a.Jaw * s) + (b.Jaw * t),
        Stock = (a.Stock * s) + (b.Stock * t),
        StockTurn = (a.StockTurn * s) + (b.StockTurn * t),
        StockWithChest = (a.StockWithChest * s) + (b.StockWithChest * t),
        SlipLeft = (a.SlipLeft * s) + (b.SlipLeft * t),
        SlipRight = (a.SlipRight * s) + (b.SlipRight * t),
        LeftFree = (a.LeftFree * s) + (b.LeftFree * t),
        LeftHand = (a.LeftHand * s) + (b.LeftHand * t),
        LeftHandTurn = (a.LeftHandTurn * s) + (b.LeftHandTurn * t),
        LeftElbow = (a.LeftElbow * s) + (b.LeftElbow * t),
        RightElbow = (a.RightElbow * s) + (b.RightElbow * t),
        Draw = (a.Draw * s) + (b.Draw * t),
    };
}
