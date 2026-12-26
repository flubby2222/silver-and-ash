using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>Where a foot of the crossbow skeleton is, in the figure's space: its ankle, turned round and with the toes down (degrees).</summary>
public readonly record struct SkeletonFoot(Vector3 Ankle, float Yaw, float Pitch);

/// <summary>
/// From a <see cref="SkeletonPosture"/> to the 27 parts of the model (issue #334; the joints are those of issue #1537,
/// design/proben/grafik/skelett-knoten-1537/knoten.md): the crossbow is placed first and the arms reach for it, the feet
/// are where they stand and the legs reach for them. Bones never change their length.
/// </summary>
public static class CrossbowSkeletonBones
{
    // The parts in the order of CrossbowSkeletonLook.Parts.
    internal const int Hips = 0, Chest = 1, Neck = 2, Skull = 3, Jaw = 4;
    internal const int UpperArmRight = 5, ForearmRight = 6, HandRight = 7, UpperArmLeft = 8, ForearmLeft = 9, HandLeft = 10;
    internal const int Crossbow = 11, StringRight = 12, StringLeft = 13, Bolt = 14, BoltTip = 15, Quiver = 16, ShoulderPiece = 17;
    internal const int Apron = 18, FlapRight = 19, FlapLeft = 20;
    internal const int ThighRight = 21, ShinRight = 22, FootRight = 23, ThighLeft = 24, ShinLeft = 25, FootLeft = 26;

    /// <summary>The joints as in the model file, in metres (a test compares them with it).</summary>
    public static IReadOnlyList<Vector3> Pivots { get; } =
    [
        new(0f, 0.955f, 0f), new(0f, 0.985f, -0.03f), new(0f, 1.49f, -0.045f), new(0f, 1.7022f, 0.0477f), new(0f, 1.7169f, 0.0708f),
        new(-0.21f, 1.5f, 0.03f), new(-0.1872f, 1.3101f, 0.2345f), new(-0.011f, 1.305f, 0.452f),
        new(0.21f, 1.5f, 0.03f), new(0.3445f, 1.2544f, 0.0293f), new(0.091f, 1.292f, 0.142f),
        new(0.055f, 1.34f, 0.23f), new(-0.465f, 1.43f, 0.55f), new(0.575f, 1.43f, 0.55f), new(0.055f, 1.432f, 0.96f), new(0.055f, 1.43f, 0.95f),
        new(0.105f, 1.5f, -0.112f), new(-0.212f, 1.512f, 0.03f),
        new(0f, 1.04f, 0.098f), new(-0.167f, 1.04f, 0.05f), new(0.167f, 1.04f, 0.05f),
        new(-0.072f, 0.955f, 0f), new(-0.11f, 0.51f, 0.02f), new(-0.11f, 0.09f, -0.06f),
        new(0.072f, 0.955f, 0f), new(0.11f, 0.51f, 0.1f), new(0.11f, 0.09f, 0.1f),
    ];

    /// <summary>
    /// Where <paramref name="point"/> of the model at rest is in the world on <paramref name="skeleton"/>, carried by its part
    /// <paramref name="part"/> as <paramref name="bones"/> have it - or, without them, on the model at rest where it stands.
    /// </summary>
    internal static Vector3 OnFigure(CrossbowSkeleton skeleton, Vector3 point, int part, IReadOnlyList<BonePlacement>? bones) => bones is null
        ? skeleton.ShownPosition + Vector3.Transform(point, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(skeleton.Facing.X, skeleton.Facing.Z)))
        : bones[part].Of(point - Pivots[part]);

    /// <summary>The butt of the crossbow at rest: the origin of its own space.</summary>
    internal static readonly Vector3 Butt = new(0.055f, 1.4f, 0.03f);

    /// <summary>To which side the elbows bend at rest.</summary>
    internal static readonly Vector3 LeftElbow = new(1f, -0.7f, -0.3f);

    internal static readonly Vector3 RightElbow = new(-0.7f, -0.8f, -0.1f);

    /// <summary>So far the middle of the string goes back from straight to the nut, in metres.</summary>
    internal const float StringWay = 0.18f;

    // Half the width of the string, and how much longer the bolt is than the piece the file shows (it lies back to the nut).
    private const float HalfString = 0.52f;
    private const float BoltStretch = 1.4872f;

    // The neck takes this share of the head's turn, the skull the rest.
    private const float NeckShare = 0.4f;

    /// <summary>A part of a body moved from the model at rest to where it is: turned by <paramref name="Turn"/> round the origin, then moved.</summary>
    internal readonly record struct Move(Quaternion Turn, Vector3 Shift)
    {
        public static Move Around(Vector3 joint, Quaternion turn, Vector3 shift = default) => new(turn, joint - Vector3.Transform(joint, turn) + shift);

        public Vector3 Of(Vector3 point) => Vector3.Transform(point, Turn) + Shift;

        /// <summary>First <paramref name="inner"/>, then this one.</summary>
        public Move After(Move inner) => new(Turn * inner.Turn, Of(inner.Shift));

        public BonePlacement Placed(Vector3 pivot, Vector3? stretch = null) => new(Turn, Of(pivot), stretch ?? Vector3.One);
    }

    /// <summary>Bent forward (X), round (Y), sideways (Z), in degrees.</summary>
    internal static Quaternion Turned(Vector3 degrees) =>
        Quaternion.CreateFromYawPitchRoll(Rad(degrees.Y), Rad(degrees.X), Rad(degrees.Z));

    /// <summary>
    /// Places every part of the model in the figure's space. The cloth and the quiver hang as at rest; the bolt lies on the crossbow.
    /// Returns by how many metres an arm or a leg was too short for its goal (0: everything reached).
    /// </summary>
    public static float Solve(in SkeletonPosture posture, SkeletonFoot left, SkeletonFoot right, Span<BonePlacement> bones)
    {
        if (bones.Length != Pivots.Count)
        {
            throw new ArgumentException($"The skeleton has {Pivots.Count} parts.", nameof(bones));
        }

        var hips = Move.Around(Pivots[Hips], Turned(posture.HipTurn), OverTheFeet(posture, left.Ankle, right.Ankle));
        var chest = hips.After(Move.Around(Pivots[Chest], Turned(posture.ChestTurn)));
        PlaceTrunk(posture, hips, chest, bones);

        var crossbow = WithinReach(posture, CrossbowOf(posture, chest), chest);
        PlaceCrossbow(posture, crossbow, bones);

        var leftHand = LeftHandOf(posture, crossbow, chest);
        var rightHand = crossbow.After(new Move(Quaternion.Identity, posture.SlipRight));
        var missing = PlaceArm(chest, leftHand, posture.LeftElbow, LeftElbow, UpperArmLeft, bones);
        missing = MathF.Max(missing, PlaceArm(chest, rightHand, posture.RightElbow, RightElbow, UpperArmRight, bones));
        missing = MathF.Max(missing, PlaceLeg(hips, left, posture.HipTurn.Y, ThighLeft, bones));
        return MathF.Max(missing, PlaceLeg(hips, right, posture.HipTurn.Y, ThighRight, bones));
    }

    private static void PlaceTrunk(in SkeletonPosture posture, Move hips, Move chest, Span<BonePlacement> bones)
    {
        var head = Turned(posture.HeadTurn);
        var neckTurn = Quaternion.Slerp(Quaternion.Identity, head, NeckShare);
        var neck = chest.After(Move.Around(Pivots[Neck], neckTurn));
        var skull = neck.After(Move.Around(Pivots[Skull], Quaternion.Conjugate(neckTurn) * head));
        var jaw = skull.After(Move.Around(Pivots[Jaw], Turned(new Vector3(posture.Jaw, 0f, 0f))));
        bones[Hips] = hips.Placed(Pivots[Hips]);
        bones[Chest] = chest.Placed(Pivots[Chest]);
        bones[Neck] = neck.Placed(Pivots[Neck]);
        bones[Skull] = skull.Placed(Pivots[Skull]);
        bones[Jaw] = jaw.Placed(Pivots[Jaw]);
        bones[Quiver] = chest.Placed(Pivots[Quiver]);
        bones[ShoulderPiece] = chest.Placed(Pivots[ShoulderPiece]);
        foreach (var cloth in (ReadOnlySpan<int>)[Apron, FlapRight, FlapLeft])
        {
            bones[cloth] = hips.Placed(Pivots[cloth]);
        }
    }

    // Moves the crossbow (and a hand that holds it) from rest to the posture.
    internal static Move CrossbowOf(in SkeletonPosture posture, Move chest)
    {
        var turn = Turned(posture.StockTurn with { X = -posture.StockTurn.X });
        var butt = posture.Stock;
        if (posture.StockWithChest > 0f)
        {
            butt = Vector3.Lerp(butt, chest.Of(butt), posture.StockWithChest);
            turn = Quaternion.Slerp(turn, chest.Turn * turn, posture.StockWithChest);
        }

        return new Move(turn, butt - Vector3.Transform(Butt, turn));
    }

    // At rest the legs are nearly straight: with the feet farther apart the hips have to come down until both reach.
    private static Vector3 OverTheFeet(in SkeletonPosture posture, Vector3 left, Vector3 right)
    {
        var lower = 0f;
        foreach (var (thigh, ankle) in (ReadOnlySpan<(int, Vector3)>)[(ThighLeft, left), (ThighRight, right)])
        {
            var hip = Move.Around(Pivots[Hips], Turned(posture.HipTurn), posture.Hip).Of(Pivots[thigh]);
            var longest = (Vector3.Distance(Pivots[thigh], Pivots[thigh + 1]) + Vector3.Distance(Pivots[thigh + 1], Pivots[thigh + 2])) * 0.999f;
            var aside = new Vector2(hip.X - ankle.X, hip.Z - ankle.Z).Length();
            lower = MathF.Max(lower, hip.Y - ankle.Y - MathF.Sqrt(MathF.Max(0f, (longest * longest) - (aside * aside))));
        }

        return posture.Hip - new Vector3(0f, lower, 0f);
    }

    // The hands never let go of the crossbow: where an arm is too short for it, the crossbow comes along.
    private static Move WithinReach(in SkeletonPosture posture, Move crossbow, Move chest)
    {
        for (var round = 0; round < 6; round++)
        {
            var right = TooFar(chest, crossbow.Of(Pivots[HandRight] + posture.SlipRight), UpperArmRight);
            crossbow = crossbow with { Shift = crossbow.Shift - right };
            var left = TooFar(chest, crossbow.Of(Pivots[HandLeft] + posture.SlipLeft), UpperArmLeft) * MathF.Max(0f, 1f - posture.LeftFree);
            crossbow = crossbow with { Shift = crossbow.Shift - left };
        }

        return crossbow;
    }

    // What is missing from the end of the stretched arm to the wrist's goal.
    private static Vector3 TooFar(Move chest, Vector3 wrist, int upperArm)
    {
        var way = wrist - chest.Of(Pivots[upperArm]);
        var distance = way.Length();
        var longest = (Vector3.Distance(Pivots[upperArm], Pivots[upperArm + 1]) + Vector3.Distance(Pivots[upperArm + 1], Pivots[upperArm + 2])) * 0.999f;
        return distance > longest ? way * ((distance - longest) / distance) : Vector3.Zero;
    }

    private static void PlaceCrossbow(in SkeletonPosture posture, Move crossbow, Span<BonePlacement> bones)
    {
        bones[Crossbow] = crossbow.Placed(Pivots[Crossbow]);

        // Each half of the string turns round its bow tip and gets as long as the way to the middle is.
        var back = StringWay * posture.Draw;
        var turn = MathF.Atan2(back, HalfString);
        var length = new Vector3(1f / MathF.Cos(turn), 1f, 1f);
        bones[StringRight] = new(crossbow.Turn * Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn), crossbow.Of(Pivots[StringRight]), length);
        bones[StringLeft] = new(crossbow.Turn * Quaternion.CreateFromAxisAngle(Vector3.UnitY, -turn), crossbow.Of(Pivots[StringLeft]), length);
        bones[Bolt] = crossbow.Placed(Pivots[Bolt], new Vector3(1f, 1f, BoltStretch));
        bones[BoltTip] = crossbow.Placed(Pivots[BoltTip]);
    }

    private static Move LeftHandOf(in SkeletonPosture posture, Move crossbow, Move chest)
    {
        var holding = crossbow.After(new Move(Quaternion.Identity, posture.SlipLeft));
        var share = posture.LeftFree;
        if (share <= 0f)
        {
            return holding;
        }

        var wrist = Pivots[HandLeft];
        var freeTurn = Turned(posture.LeftHandTurn);

        // On a bow outwards and forwards: close past the shoulder the elbow would flip over.
        var bow = Vector3.Transform(new Vector3(0.13f, -0.02f, 0.17f), chest.Turn) * MathF.Sin(MathF.PI * MathF.Min(share, 1f));
        var place = Vector3.Lerp(holding.Of(wrist), posture.LeftHand, share) + bow;
        var turn = Quaternion.Slerp(holding.Turn, freeTurn, share);
        return new Move(turn, place - Vector3.Transform(wrist, turn));
    }

    // Upper arm, forearm and hand stand one after the other in the list. The hand stays on the forearm if the arm is too short.
    private static float PlaceArm(Move chest, Move hand, Vector3 bend, Vector3 bendAtRest, int upperArm, Span<BonePlacement> bones)
    {
        var (shoulder0, elbow0, wrist0) = (Pivots[upperArm], Pivots[upperArm + 1], Pivots[upperArm + 2]);
        var shoulder = chest.Of(shoulder0);
        var side = Vector3.Transform(bend, chest.Turn);
        var (elbow, wrist, missing) = Reach(
            shoulder, hand.Of(wrist0), side, Vector3.Distance(shoulder0, elbow0), Vector3.Distance(elbow0, wrist0));
        bones[upperArm] = new(Limb(elbow0 - shoulder0, bendAtRest, elbow - shoulder, side), shoulder);
        bones[upperArm + 1] = new(Limb(wrist0 - elbow0, bendAtRest, wrist - elbow, side), elbow);
        bones[upperArm + 2] = new(hand.Turn, wrist);
        return missing;
    }

    private static float PlaceLeg(Move hips, SkeletonFoot foot, float hipYaw, int thigh, Span<BonePlacement> bones)
    {
        var (hip0, knee0, ankle0) = (Pivots[thigh], Pivots[thigh + 1], Pivots[thigh + 2]);
        var hip = hips.Of(hip0);
        var forward0 = knee0 - ((hip0 + ankle0) / 2f);

        // The knee points forward and follows a foot that is turned only so far - else it would flip backwards in a turn.
        var forward = Vector3.Transform(forward0, Turned(new Vector3(0f, (26f * MathF.Sin(Rad(foot.Yaw))) + (hipYaw * 0.5f), 0f)));
        var (knee, ankle, missing) = Reach(hip, foot.Ankle, forward, Vector3.Distance(hip0, knee0), Vector3.Distance(knee0, ankle0));
        bones[thigh] = new(Limb(knee0 - hip0, forward0, knee - hip, forward), hip);
        bones[thigh + 1] = new(Limb(ankle0 - knee0, forward0, ankle - knee, forward), knee);
        bones[thigh + 2] = new(Turned(new Vector3(foot.Pitch, foot.Yaw, 0f)), ankle);
        return missing;
    }

    // The joint between two bones of these lengths that lead from `from` to `to`, bent to `side`; the end if they are too short.
    private static (Vector3 Joint, Vector3 End, float Missing) Reach(Vector3 from, Vector3 to, Vector3 side, float first, float second)
    {
        var way = to - from;
        var distance = way.Length();
        var along = way / distance;
        var longest = (first + second) * 0.9995f;
        var missing = MathF.Max(0f, distance - longest);
        distance = Math.Clamp(distance, MathF.Abs(first - second) + 0.001f, longest);
        var x = ((first * first) - (second * second) + (distance * distance)) / (2f * distance);
        var height = MathF.Sqrt(MathF.Max((first * first) - (x * x), 0f));
        var bend = Vector3.Normalize(side - (along * Vector3.Dot(side, along)));
        return (from + (along * x) + (bend * height), from + (along * distance), missing);
    }

    // The turn that leads a bone from its direction at rest to the one it has now, with its bending side to the bending side.
    private static Quaternion Limb(Vector3 along0, Vector3 side0, Vector3 along, Vector3 side) =>
        Quaternion.Normalize(Basis(along, side) * Quaternion.Conjugate(Basis(along0, side0)));

    private static Quaternion Basis(Vector3 along, Vector3 side)
    {
        var x = Vector3.Normalize(along);
        var y = Vector3.Normalize(side - (x * Vector3.Dot(side, x)));
        var z = Vector3.Cross(x, y);
        return Quaternion.CreateFromRotationMatrix(new Matrix4x4(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f));
    }

    private static float Rad(float degrees) => degrees * MathF.PI / 180f;
}
