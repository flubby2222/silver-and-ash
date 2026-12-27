using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// The solid part of a model of the fittings (issue #1585): it stands in the way like a prop (<see cref="Prop"/>, which
/// answers everything), but is none of <see cref="Level.Props"/> - it never breaks, and whoever draws the props does not
/// draw it. With a <see cref="FittedBody.Stone"/> it answers shots from that, as a teleporter does from its mirrors: a
/// bullet hole or a knife sits on the stone that is drawn, not on the wider body people walk round (issue #1532).
/// </summary>
public sealed record FittingSolid : ILevelSolid
{
    private readonly DrawnStone? _stone;
    private readonly Matrix4x4 _placement;
    private readonly Matrix4x4 _toStone;

    private FittingSolid(Prop shape, DrawnStone? stone, Matrix4x4 placement)
    {
        (Shape, _stone, _placement) = (shape, stone, placement);
        Matrix4x4.Invert(placement, out _toStone);
        Extent = stone is null ? shape.Ground : Around(shape.Ground, stone, placement);
    }

    /// <summary>The prop that stands in the way in its place.</summary>
    public Prop Shape { get; }

    /// <summary>The solid of <paramref name="model"/> (its place in level metres), or null if nothing of it is solid.</summary>
    public static FittingSolid? Of(FittedModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (model.Body is not { } body)
        {
            return null;
        }

        var size = body.Max - body.Min;
        var middle = (body.Min + body.Max) / 2f;
        var centre = Vector3.Transform(new Vector3(middle.X, 0f, middle.Y), model.Placement);
        var turns = (int)MathF.Round(model.Degrees / 90f) & 3;
        var height = body.Top - body.Bottom;
        var form = body.IsRound ? PropBody.Round(size.X / 2f, height) : PropBody.Box(size.X, size.Y, height);
        var kind = new PropKind(model.Model, model.Model, form, PropAlignment.Free, PropMaterial.Stone) { Breaks = false };
        return new FittingSolid(new Prop(kind, centre.X, centre.Z, model.Position.Y + body.Bottom, turns), body.Stone, model.Placement);
    }

    private ILevelSolid Solid => Shape;

    /// <summary>True if a shot ends at <paramref name="point"/>: in the drawn stone, or in the body if there is none.</summary>
    public bool Contains(Vector3 point) => _stone?.Contains(Vector3.Transform(point, _toStone)) ?? Shape.Contains(point);

    /// <summary>True if <paramref name="point"/> lies in the body: who sees whom does not hang on a groove between two shafts.</summary>
    public bool HidesAt(Vector3 point) => Shape.HidesAt(point);

    /// <inheritdoc/>
    public Vector3? SideNormal(Vector3 free, Vector3 blocked)
    {
        if (_stone is null)
        {
            return Shape.SideNormal(free, blocked);
        }

        return Contains(blocked)
            ? Vector3.Normalize(Vector3.TransformNormal(_stone.NormalAt(Vector3.Transform(blocked, _toStone)), _placement))
            : null;
    }

    /// <inheritdoc/>
    public bool PushOut(ref Vector3 position, ref Vector3 velocity, float radius, float height, float stepHeight) =>
        Shape.PushOut(ref position, ref velocity, radius, height, stepHeight);

    /// <inheritdoc/>
    public bool Overlaps(Vector3 position, float radius, float height, float stepHeight) =>
        Shape.Overlaps(position, radius, height, stepHeight);

    /// <inheritdoc/>
    public bool Covers(Vector2 point, float halfWidth, float gap) => Shape.Covers(point, halfWidth, gap);

    /// <inheritdoc/>
    public GroundCircle? WayRound => Shape.WayRound;

    /// <inheritdoc/>
    public GroundBox? WayRoundBox(float feet, float height, float stepHeight) => Shape.WayRoundBox(feet, height, stepHeight);

    /// <inheritdoc/>
    public bool BlocksStraightWay(Vector2 point) => Shape.BlocksStraightWay(point);

    /// <inheritdoc/>
    public bool StopsAtEveryHeight => Shape.StopsAtEveryHeight;

    /// <inheritdoc/>
    public float TopUnder(Vector3 position, float radius, float stepHeight) => Shape.TopUnder(position, radius, stepHeight);

    /// <inheritdoc/>
    public float BottomOver(Vector3 position, float radius, float height) => Shape.BottomOver(position, radius, height);

    /// <summary>Around the body and all of the drawn stone, whose rubble and cornices reach farther out, with the last step of a ray before it.</summary>
    public GroundBox? Extent { get; }

    /// <summary>True near the drawn stone: the splinters of a broken pillar are thinner than a ray's step.</summary>
    public bool HasThinEdgesNear(Vector3 point, float distance)
    {
        if (_stone is null)
        {
            return Solid.HasThinEdgesNear(point, distance);
        }

        // Not outside of Extent, as ILevelSolid.Extent asks for.
        var near = Vector3.Transform(point, _toStone);
        var reach = MathF.Min(distance, Raycast.StepLength);
        return Vector3.Clamp(near, _stone.Min - new Vector3(reach), _stone.Max + new Vector3(reach)) == near;
    }

    // The box on the ground that holds the body and the four corners of the box HasThinEdgesNear asks, wherever the model is turned.
    private static GroundBox Around(GroundBox body, DrawnStone stone, Matrix4x4 placement)
    {
        var (min, max) = (body.Min, body.Max);
        var (low, high) = (stone.Min - new Vector3(Raycast.StepLength), stone.Max + new Vector3(Raycast.StepLength));
        foreach (var (x, z) in ((float, float)[])[(low.X, low.Z), (low.X, high.Z), (high.X, low.Z), (high.X, high.Z)])
        {
            var corner = Vector3.Transform(new Vector3(x, 0f, z), placement);
            min = Vector2.Min(min, new Vector2(corner.X, corner.Z));
            max = Vector2.Max(max, new Vector2(corner.X, corner.Z));
        }

        return new GroundBox(min, max);
    }
}
