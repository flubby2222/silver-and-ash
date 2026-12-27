using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The modelled flames of one model (issues #1585 and #1446): its single flames, each moving on its own foot through the
/// poses of <see cref="FlameMotion"/>. The one way flames on stands and bowls are drawn, whether they belong to the
/// fittings of a room or to a prop.
/// </summary>
internal sealed class ModelFlames(TexturedModel model)
{
    /// <summary>The part of a model that shines by itself: its flames.</summary>
    public const string Part = "coals";

    private readonly IReadOnlyList<(Vector3 Foot, IReadOnlyList<int> Triangles)> _single =
        FlameMotion.Split(model.Geometry(0).Positions, model.Geometry(0).Indices);

    /// <summary>
    /// Draws them at <paramref name="placement"/> (model space to world) as they stand at <paramref name="tick"/>;
    /// <paramref name="seed"/> says from which point of the loop they run. <paramref name="mirrored"/>: the placement
    /// mirrors. Call between <see cref="LevelShader.BeginFigures"/> and EndFigures.
    /// </summary>
    public void Draw(Matrix4x4 placement, bool mirrored, long tick, int seed)
    {
        var frame = Matrix4x4.CreateTranslation(model.Rig.Pivots[0]) * placement;
        for (var flame = 0; flame < _single.Count; flame++)
        {
            var (foot, triangles) = _single[flame];
            model.DrawTriangles(0, triangles, FlameMotion.At(flame, foot, tick, seed) * frame, mirrored);
        }
    }
}
