using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The motion of a throw into Sirius' Relief (issue #438, the approved picture 90), in ticks (60 a second) from the throw:
/// pure numbers, no drawing. The times that are rules - when the piece rests and can be taken, when the water stops and the
/// basin is dry - are <see cref="WellThrowTiming"/>; this builds on them.
/// </summary>
public static class WellRise
{
    /// <summary>Second ring of a miss.</summary>
    public const int MissRingSecond = 34;

    /// <summary>Ticks the veil of the spring needs to run down after the spouts broke off.</summary>
    public const int VeilTicks = 14;

    /// <summary>Ticks the piece needs out of the water.</summary>
    public const int RiseTicks = 34;

    /// <summary>Water surface of the basin, in metres above the floor (from the model).</summary>
    public const float Surface = 0.755f;

    /// <summary>How far the basin water sinks: below the floor of the basin.</summary>
    public const float BasinDepth = 0.41f;

    public const float BowlDepth = 0.06f;

    /// <summary>Distance of the point the piece comes up at from the middle of the well.</summary>
    public const float EmergeRadius = 0.50f;

    /// <summary>Lowest point of the piece when it is out of the water, above the rim (0.81 m).</summary>
    public const float ClearHeight = 0.90f;

    /// <summary>Half the footprint of a standing piece that passes between bowl and basin wall: from the middle outwards, and along the wall.</summary>
    public const float FitDepth = 0.088f;

    /// <summary>The same for a piece so low that it stays under the upper bowl: it has the room down to the column.</summary>
    public const float FitDepthLow = 0.13f;

    public const float LowPiece = 0.25f;

    public const float FitWidth = 0.25f;

    // The poses are searched in steps of ten degrees.
    private const float PoseStep = MathF.PI / 18f;

    /// <summary>Share of the glide after which the piece starts to lay itself down: it is clear of the bowl by then.</summary>
    public const float LayFrom = 0.5f;

    /// <summary>The stage whose colour the light shows: the last ring that has arrived, at least 1.</summary>
    public static int LightStage(ItemTier tier, float t) =>
        Math.Clamp(1 + (int)MathF.Floor((t - WellThrowTiming.LightStart - WellThrowTiming.RingTicks) / WellThrowTiming.StageGap), 1, WellThrowTiming.Stages(tier));

    /// <summary>0 to 1: how strong the light in the water is. It swells with every ring and leaves with the piece.</summary>
    public static float Light(ItemTier tier, float t)
    {
        if (t < WellThrowTiming.LightStart)
        {
            return 0f;
        }

        var stages = WellThrowTiming.Stages(tier);
        var arrived = 0f;
        for (var stage = 1; stage <= stages; stage++)
        {
            arrived += Smooth((t - WellThrowTiming.StageStart(stage) - (WellThrowTiming.RingTicks * 0.6f)) / 8f);
        }

        var swell = 0.25f * Smooth((t - WellThrowTiming.LightStart) / 10f) + (0.75f * arrived / stages);
        var leave = 1f - Smooth((t - WellThrowTiming.SurfaceTick(tier) - 14f) / 40f);
        return swell * leave;
    }

    /// <summary>
    /// How far jet <paramref name="jet"/> (0..3) has fallen at <paramref name="t"/> since it broke off at
    /// <paramref name="breakTick"/>, in metres (free fall); the two pairs of opposite jets break three ticks apart.
    /// </summary>
    public static float JetDrop(int breakTick, float t, int jet)
    {
        var seconds = MathF.Max(0f, t - breakTick - (jet % 2 == 0 ? 0 : 3)) / SimulationClock.TicksPerSecond;
        return 0.5f * 9.81f * seconds * seconds;
    }

    /// <summary>1 while the veil of the spring stands, 0 once it has run down.</summary>
    public static float Veil(int breakTick, float t) => 1f - Smooth((t - breakTick) / VeilTicks);

    /// <summary>How far the water of the basin (and the coins on it) has sunk, in metres, from <paramref name="drainTick"/> on.</summary>
    public static float BasinDrop(int drainTick, float t) =>
        BasinDepth * Smooth((t - drainTick) / WellThrowTiming.DrainTicks);

    /// <summary>The same for the water of the upper bowl, which empties once its spring broke off.</summary>
    public static float BowlDrop(int breakTick, float t) => BowlDepth * Smooth((t - breakTick - 16f) / 30f);

    /// <summary>0..1 of the rise out of the water.</summary>
    public static float Rise(ItemTier tier, float t) => Math.Clamp((t - WellThrowTiming.SurfaceTick(tier)) / RiseTicks, 0f, 1f);

    /// <summary>
    /// Lowest point of the piece: from just under the water (<paramref name="height"/> is the piece's own) up to
    /// <see cref="ClearHeight"/> with a small overshoot like something buoyant, then on to
    /// <see cref="WellThrowTiming.RestHeight"/>.
    /// </summary>
    public static float Bottom(ItemTier tier, float t, float height)
    {
        var start = Surface - height - 0.02f;
        var p = Rise(tier, t);
        const float Back = 1.1f;
        var u = p - 1f;
        var eased = 1f + ((Back + 1f) * u * u * u) + (Back * u * u);
        var risen = start + ((ClearHeight - start) * eased);
        var glide = Glide(tier, t);
        return risen + ((WellThrowTiming.RestHeight - ClearHeight) * glide);
    }

    /// <summary>0..1 of the way from the point of coming up to the resting place.</summary>
    public static float Glide(ItemTier tier, float t) =>
        Smooth((t - WellThrowTiming.SurfaceTick(tier) - WellThrowTiming.GlideStart) / WellThrowTiming.GlideTicks);

    /// <summary>Where the coins leave the hand of a thrower whose eye is at <paramref name="eye"/> looking along <paramref name="aim"/>.</summary>
    public static Vector3 CoinStart(Vector3 eye, Vector3 aim)
    {
        var forward = Vector3.Normalize(aim);
        var yaw = MathF.Atan2(forward.X, forward.Z);
        var right = new Vector3(-MathF.Cos(yaw), 0f, MathF.Sin(yaw));
        return eye + (forward * 0.80f) + (right * 0.22f) - new Vector3(0f, 0.30f, 0f);
    }

    /// <summary>
    /// What the rise needs to know of a piece, from the corners of its lying model: stood and turned as
    /// <paramref name="pose"/> says (tipped about its local z and x axes, then turned about the upright) so that it passes
    /// between bowl and basin wall - long pieces come up upright, small ones as they lie. A piece that fits in no way comes
    /// up smaller by what is missing and grows to its size once it is over the rim. One pass over the corners: the pose was
    /// searched ahead of the game (<see cref="WellPoses"/>, <see cref="FindPose"/>).
    /// </summary>
    public static WellShape ShapeOf(IReadOnlyList<Vector3> corners, WellPose pose)
    {
        var (centre, radius) = Body(corners);
        var stood = new Vector3[corners.Count];
        var upright = Stand(corners, centre, pose, stood);
        var fit = Fit(stood, upright, pose.Turn);
        var middle = Vector3.Transform(
            new Vector3((fit.Left + fit.Right) / 2f, 0f, (fit.Near + fit.Far) / 2f), Matrix4x4.CreateRotationY(-pose.Turn * PoseStep));
        return new WellShape(
            corners, centre, pose.TipZ * PoseStep, pose.TipX * PoseStep, -middle, pose.Turn * PoseStep, upright, radius,
            fit.Deep, fit.Wide, fit.Scale);
    }

    /// <summary>
    /// The pose in which a piece fits between bowl and basin wall with the least shrinking, tipping and turning. It tries
    /// 6498 poses over all corners, 20 to 160 ms a piece: never in a running game, only for the table
    /// <see cref="WellPoses"/> (tools/well-poses.cs) and its test.
    /// </summary>
    public static WellPose FindPose(IReadOnlyList<Vector3> corners)
    {
        var (centre, _) = Body(corners);
        var stood = new Vector3[corners.Count];
        var best = float.MaxValue;
        var found = default(WellPose);
        for (var z = -9; z <= 9; z++)
        {
            for (var x = -9; x <= 9; x++)
            {
                var upright = Stand(corners, centre, new WellPose(z, x, 0), stood);
                for (var turn = 0; turn < 18; turn++)
                {
                    var pose = new WellPose(z, x, turn);
                    var cost = Cost(Fit(stood, upright, turn).Scale, pose);
                    if (cost < best)
                    {
                        (best, found) = (cost, pose);
                    }
                }
            }
        }

        return found;
    }

    /// <summary>How bad <paramref name="pose"/> is for a piece with these corners; <see cref="FindPose"/> takes the least.</summary>
    public static float CostOf(IReadOnlyList<Vector3> corners, WellPose pose)
    {
        var (centre, _) = Body(corners);
        var stood = new Vector3[corners.Count];
        var upright = Stand(corners, centre, pose, stood);
        return Cost(Fit(stood, upright, pose.Turn).Scale, pose);
    }

    private static float Cost(float scale, WellPose pose) =>
        ((1f - scale) * 20f) + (0.05f * (MathF.Abs(pose.TipZ * PoseStep) + MathF.Abs(pose.TipX * PoseStep))) + (0.002f * pose.Turn);

    // The middle of the piece's height, about which it is tipped, and how far it reaches from its upright axis.
    private static (Vector3 Centre, float Radius) Body(IReadOnlyList<Vector3> corners)
    {
        var low = corners.Min(corner => corner.Y);
        var high = corners.Max(corner => corner.Y);
        var radius = corners.Max(corner => MathF.Sqrt((corner.X * corner.X) + (corner.Z * corner.Z)));
        return (new Vector3(0f, (low + high) / 2f, 0f), radius);
    }

    // Tips the corners into <stood> as the pose says and returns how tall they stand then.
    private static float Stand(IReadOnlyList<Vector3> corners, Vector3 centre, WellPose pose, Vector3[] stood)
    {
        var stand = Tipped(centre, pose.TipZ * PoseStep, pose.TipX * PoseStep);
        for (var i = 0; i < corners.Count; i++)
        {
            stood[i] = Vector3.Transform(corners[i], stand);
        }

        return stood.Max(c => c.Y) - stood.Min(c => c.Y);
    }

    // The footprint of the stood corners, turned by <turn> steps, and how much the piece has to shrink to pass.
    private static (float Left, float Right, float Near, float Far, float Wide, float Deep, float Scale) Fit(
        Vector3[] stood, float upright, int turn)
    {
        var (sin, cos) = MathF.SinCos(turn * PoseStep);
        var (left, right, near, far) = (float.MaxValue, float.MinValue, float.MaxValue, float.MinValue);
        foreach (var corner in stood)
        {
            var along = (corner.X * cos) + (corner.Z * sin);
            var outwards = (corner.Z * cos) - (corner.X * sin);
            (left, right) = (MathF.Min(left, along), MathF.Max(right, along));
            (near, far) = (MathF.Min(near, outwards), MathF.Max(far, outwards));
        }

        var (wide, deep) = ((right - left) / 2f, (far - near) / 2f);
        var depthFit = upright > LowPiece ? FitDepth : FitDepthLow;
        var scale = MathF.Min(1f, MathF.Min(depthFit / deep, FitWidth / wide));
        return (left, right, near, far, wide, deep, scale);
    }

    /// <summary>
    /// The piece <paramref name="t"/> ticks after the throw: the matrix for its lying model and the point below it.
    /// Upright out of the water, then out over the rim while it lays itself down and takes up the loot's own turn.
    /// </summary>
    public static (Matrix4x4 Place, Vector3 Under) PiecePlace(
        WellShape shape, ItemTier tier, float t, Vector3 middle, float angle, float bob)
    {
        var surface = WellThrowTiming.SurfaceTick(tier);
        var glide = Glide(tier, t);
        var x = Math.Clamp((t - surface - WellThrowTiming.GlideStart) / WellThrowTiming.GlideTicks, 0f, 1f);
        var stood = 1f - Smooth((x - LayFrom) / (1f - LayFrom));
        var grown = shape.Scale + ((1f - shape.Scale) * Smooth((x - 0.3f) / 0.7f));
        var lay = Tipped(shape.Centre, shape.TipZ * stood, shape.TipX * stood) * Matrix4x4.CreateTranslation(shape.Shift * stood)
            * Matrix4x4.CreateScale(grown);
        var low = float.MaxValue;
        foreach (var corner in shape.Corners)
        {
            low = MathF.Min(low, Vector3.Transform(corner, lay).Y);
        }

        // A tall piece passes bowl and rim at once and keeps the middle of the gap; a low one stays under the bowl.
        var from = shape.Upright * shape.Scale > LowPiece ? 0.512f : Math.Clamp(0.57f - (shape.Depth * shape.Scale), 0.455f, 0.53f);
        var reach = from + ((RestRadius(shape.Radius) - from) * glide);
        var bottom = Bottom(tier, t, shape.Upright * shape.Scale) + (bob * glide);

        // The loot's turn comes in without a jump: its speed grows like the glide and then stays.
        var turned = (WellThrowTiming.GlideTicks * ((x * x * x) - (x * x * x * x / 2f))) + Math.Max(0f, t - WellThrowTiming.SettleTick(tier));
        var turn = TangentTurn(angle) + (shape.Yaw * (1f - glide)) + (turned / SimulationClock.TicksPerSecond * MathF.Tau / LootShimmer.TurnPeriod);
        var at = Around(middle, angle, reach, bottom - low);
        return (lay * Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(at), Around(middle, angle, reach, bottom));
    }

    private static Matrix4x4 Tipped(Vector3 centre, float tipZ, float tipX) =>
        Matrix4x4.CreateTranslation(-centre) * Matrix4x4.CreateRotationZ(tipZ) * Matrix4x4.CreateRotationX(tipX) * Matrix4x4.CreateTranslation(centre);

    /// <summary>Distance of the resting piece from the middle of the well: clear of spouts and bowl.</summary>
    public static float RestRadius(float pieceRadius) => Math.Clamp(0.70f + pieceRadius, 0.82f, 1.15f);

    /// <summary>Horizontal place around the well: angle 0 is +x.</summary>
    public static Vector3 Around(Vector3 middle, float angle, float radius, float height) =>
        middle + new Vector3(MathF.Cos(angle) * radius, height, MathF.Sin(angle) * radius);

    /// <summary>Turn about the up axis that lays the long axis of a lying model along the basin wall at <paramref name="angle"/>.</summary>
    public static float TangentTurn(float angle) => MathF.Atan2(-MathF.Cos(angle), -MathF.Sin(angle));

    public static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - (2f * x));
    }
}

/// <summary>How a piece stands while it comes up: tipped about its z and x axes and turned, in steps of ten degrees.</summary>
public readonly record struct WellPose(int TipZ, int TipX, int Turn);

/// <summary>The measures of one piece on its way out of Sirius' Relief, see <see cref="WellRise.ShapeOf"/>.</summary>
public sealed record WellShape(
    IReadOnlyList<Vector3> Corners, Vector3 Centre, float TipZ, float TipX, Vector3 Shift, float Yaw, float Upright,
    float Radius, float Depth, float Width, float Scale);
