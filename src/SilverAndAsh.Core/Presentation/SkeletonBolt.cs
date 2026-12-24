using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The bolt the crossbow skeleton handles while it spans (issue #334): none, in the left hand on the way from the quiver to
/// the crossbow, on the crossbow - and one that falls to the floor when it gives the shot up.
/// </summary>
internal sealed class SkeletonBolt
{
    private const float Gravity = 9.81f / 3600f;
    private const int LiesFor = 90;
    private const float Thickness = 0.02f;

    private (BonePlacement Shaft, BonePlacement Tip)? _held;
    private (BonePlacement Shaft, BonePlacement Tip, float Floor, int Ticks)? _falling;

    /// <summary>
    /// Places the bolt at tick <paramref name="film"/> of spanning (null: it does not span). <paramref name="bones"/> in the
    /// figure's space, with the bolt on the crossbow as <see cref="CrossbowSkeletonBones.Solve"/> leaves it.
    /// </summary>
    public void Place(float? film, Span<BonePlacement> bones, Quaternion turn, Vector3 place)
    {
        if (film is not { } t || t < CrossbowSkeletonActs.BoltInHandAt)
        {
            bones[CrossbowSkeletonBones.Bolt] = bones[CrossbowSkeletonBones.BoltTip] = BonePlacement.Absent;
            _held = null;
            return;
        }

        if (t < CrossbowSkeletonActs.BoltLiesAt)
        {
            Carry(CrossbowSkeletonActs.BoltCarried(t), bones);
        }

        _held = (bones[CrossbowSkeletonBones.Bolt].In(turn, place), bones[CrossbowSkeletonBones.BoltTip].In(turn, place));
    }

    /// <summary>It gives the shot up: the bolt it had falls to the floor at height <paramref name="floor"/>.</summary>
    public void Drop(float floor)
    {
        if (_held is var (shaft, tip))
        {
            _falling = (shaft, tip, floor, 0);
        }

        _held = null;
    }

    /// <summary>One tick on: puts the falling bolt (in the world) in place of the one that is not there.</summary>
    public void Fall(Span<BonePlacement> world)
    {
        if (_falling is not var (shaft, tip, floor, ticks))
        {
            return;
        }

        if (ticks >= LiesFor || world[CrossbowSkeletonBones.Bolt].IsThere)
        {
            _falling = null;
            return;
        }

        // It turns level while it falls; then it lies.
        var height = MathF.Max(0.001f, shaft.Place.Y - floor - Thickness);
        var down = MathF.Sqrt(2f * height / Gravity);
        var share = MathF.Min(1f, ticks / down);
        var along = Vector3.Transform(Vector3.UnitZ, shaft.Turn);
        var flat = MathF.Atan2(along.Y, new Vector2(along.X, along.Z).Length());
        var side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, along + new Vector3(0.001f, 0f, 0.001f)));
        var level = Quaternion.CreateFromAxisAngle(side, flat * share);
        var falls = new Vector3(0f, -height * share * share, 0f);
        world[CrossbowSkeletonBones.Bolt] = shaft with { Turn = level * shaft.Turn, Place = shaft.Place + falls };
        world[CrossbowSkeletonBones.BoltTip] = tip with
        {
            Turn = level * tip.Turn, Place = shaft.Place + Vector3.Transform(tip.Place - shaft.Place, level) + falls,
        };
        _falling = (shaft, tip, floor, ticks + 1);
    }

    // From the quiver (its point still down in it) to the groove of the crossbow; at the end it lies exactly there.
    private static void Carry(float share, Span<BonePlacement> bones)
    {
        var groove = bones[CrossbowSkeletonBones.BoltTip];
        var down = Vector3.Normalize(Vector3.Transform(new Vector3(0.1f, -1f, -0.15f), bones[CrossbowSkeletonBones.Chest].Turn));
        var along = Vector3.Transform(Vector3.UnitZ, groove.Turn);

        // The shortest way round from the groove to the quiver: so it only tips over and does not roll meanwhile.
        var axis = Vector3.Normalize(Vector3.Cross(along, down));
        var inQuiver = Quaternion.CreateFromAxisAngle(axis, MathF.Acos(Math.Clamp(Vector3.Dot(along, down), -1f, 1f))) * groove.Turn;
        var turn = Quaternion.Slerp(inQuiver, groove.Turn, share);
        var hand = bones[CrossbowSkeletonBones.HandLeft].Place + new Vector3(0f, 0.02f, 0f);
        var middle = Vector3.Lerp(hand, groove.Of(CrossbowBolts.Middle - CrossbowSkeletonBones.Pivots[CrossbowSkeletonBones.BoltTip]), share);
        foreach (var part in (ReadOnlySpan<int>)[CrossbowSkeletonBones.Bolt, CrossbowSkeletonBones.BoltTip])
        {
            bones[part] = bones[part] with { Turn = turn, Place = middle + Vector3.Transform(CrossbowSkeletonBones.Pivots[part] - CrossbowBolts.Middle, turn) };
        }
    }
}
