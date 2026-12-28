using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// The solid part of a model of the fittings (issue #1585): it stands in the way like a prop (<see cref="Prop"/>, which
/// answers everything), but is none of <see cref="Level.Props"/> - it never breaks, and whoever draws the props does not
/// draw it.
/// </summary>
public sealed record FittingSolid : ILevelSolid
{
    private FittingSolid(Prop shape) => Shape = shape;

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
        return new FittingSolid(new Prop(kind, centre.X, centre.Z, model.Position.Y + body.Bottom, turns));
    }

    private ILevelSolid Solid => Shape;

    /// <inheritdoc/>
    public bool Contains(Vector3 point) => Shape.Contains(point);

    /// <inheritdoc/>
    public bool HidesAt(Vector3 point) => Shape.HidesAt(point);

    /// <inheritdoc/>
    public Vector3? SideNormal(Vector3 free, Vector3 blocked) => Shape.SideNormal(free, blocked);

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

    /// <inheritdoc/>
    public GroundBox? Extent => Shape.Extent;

    /// <inheritdoc/>
    public bool HasThinEdgesNear(Vector3 point, float distance) => Solid.HasThinEdgesNear(point, distance);
}
