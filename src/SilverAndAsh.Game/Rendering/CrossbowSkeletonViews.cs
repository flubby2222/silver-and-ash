using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// How a crossbow skeleton is drawn (issue #497, see <see cref="CrossbowSkeletonLook"/>) - swappable like the other
/// figures: the model, or boxes without its files. Pure presentation; where it stands and in which pose
/// decides Core.
/// </summary>
internal interface ICrossbowSkeletonView : IDisposable
{
    /// <summary>Draws a skeleton in <paramref name="stance"/> standing at <paramref name="position"/>, looking along <paramref name="facing"/>.</summary>
    void Draw(CrossbowSkeletonStance stance, Vector3 position, Vector3 facing);

    /// <summary>Draws a skeleton of the level (issue #334) with every part where <paramref name="bones"/> says, flashing by <paramref name="reaction"/> after a hit.</summary>
    void Draw(IReadOnlyList<BonePlacement> bones, HitReaction reaction);

    /// <summary>Draws one of its bolts with its middle at <paramref name="centre"/>, in flight or stuck, along <paramref name="direction"/>.</summary>
    void DrawBolt(Vector3 centre, Vector3 direction);
}

/// <summary>Loading the crossbow skeleton's view and drawing the showroom's skeletons.</summary>
internal static class CrossbowSkeletonViews
{
    // The figure is 1.86 m high and about 1 m across with the crossbow; from the middle at half height a little more than 1.2 m.
    private const float BoundingRadius = 1.3f;

    /// <summary>
    /// The model from <paramref name="directory"/> with the picture of the red eyes, or the placeholder if one of the
    /// files is missing or broken (a warning in the log). Needs the window.
    /// </summary>
    public static ICrossbowSkeletonView Load(string directory, FileLog? log, LevelShader shader)
    {
        var model = TexturedModel.TryLoad(
            Path.Combine(directory, CrossbowSkeletonLook.FileName), CrossbowSkeletonLook.Parts, log,
            [CrossbowSkeletonLook.PictureFile(CrossbowSkeletonStance.Announce)]);
        return model is null ? new PlaceholderCrossbowSkeletonView() : new ModelCrossbowSkeletonView(model, shader);
    }

    /// <summary>Draws every skeleton of <paramref name="skeletons"/> that <paramref name="view"/> may see. Call between BeginFigures and EndFigures.</summary>
    public static void Draw(this ICrossbowSkeletonView figure, IReadOnlyList<ExhibitCrossbowSkeleton> skeletons, ViewCone view)
    {
        foreach (var skeleton in skeletons)
        {
            if (view.MaySee(skeleton.Position + new Vector3(0f, CrossbowSkeletonLook.Height / 2f, 0f), BoundingRadius))
            {
                figure.Draw(skeleton.Stance, skeleton.Position, skeleton.Facing);
            }
        }
    }
}

/// <summary>The model in the pose of <see cref="CrossbowSkeletonLook.Pose"/>; while it announces, the skull wears the picture with the red eyes.</summary>
internal sealed class ModelCrossbowSkeletonView(TexturedModel model, LevelShader shader) : ICrossbowSkeletonView
{
    private static readonly int SkullIndex = CrossbowSkeletonLook.Parts.ToList().FindIndex(part => part.Name == CrossbowSkeletonLook.Skull);

    private readonly Matrix4x4[] _turns = new Matrix4x4[CrossbowSkeletonLook.Parts.Count];
    private readonly Matrix4x4[] _frames = new Matrix4x4[CrossbowSkeletonLook.Parts.Count];

    public void Draw(CrossbowSkeletonStance stance, Vector3 position, Vector3 facing)
    {
        CrossbowSkeletonLook.Pose(stance, _turns);
        model.Rig.Pose(_turns, ModelPlacement.Place(position, facing), _frames);
        for (var part = 0; part < _frames.Length; part++)
        {
            model.DrawPart(part, _frames[part], alternate: part == SkullIndex && stance == CrossbowSkeletonStance.Announce ? 0 : null);
        }
    }

    // The skull keeps its ordinary picture while it spans: the announcement is the movement, not red eyes (issue #334).
    public void Draw(IReadOnlyList<BonePlacement> bones, HitReaction reaction)
    {
        // The flash and its colours as the ghoul's: white, blood red for a critical hit.
        var colour = reaction.Critical ? GhoulAnimations.CriticalFlashColor : GhoulAnimations.FlashColor;
        if (reaction.Flash > 0f)
        {
            shader.SetFlash(colour, reaction.Flash);
        }

        for (var part = 0; part < bones.Count; part++)
        {
            if (bones[part].IsThere)
            {
                model.DrawPart(part, bones[part].Frame);
            }
        }

        if (reaction.Flash > 0f)
        {
            shader.SetFlash(colour, 0f);
        }
    }

    public void DrawBolt(Vector3 centre, Vector3 direction)
    {
        foreach (var part in CrossbowBolts.Parts)
        {
            model.DrawPart(part, CrossbowBolts.Place(model.Rig.Pivots[part], centre, direction).Frame);
        }
    }

    public void Dispose() => model.Dispose();
}

/// <summary>Boxes in place of the model: bones, a crossbow lowered or raised, red eyes only while announcing.</summary>
internal sealed class PlaceholderCrossbowSkeletonView : ICrossbowSkeletonView
{
    private static readonly Color Bone = new(196, 186, 160, 255);
    private static readonly Color Wood = new(92, 64, 44, 255);
    private static readonly Color Socket = new(24, 20, 20, 255);
    private static readonly Color Eye = new(170, 24, 24, 255);
    private static readonly Vector3 EyeSize = new(0.04f, 0.03f, 0.02f);

    public void Draw(CrossbowSkeletonStance stance, Vector3 position, Vector3 facing)
    {
        var body = ModelPlacement.Place(position, facing);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.45f, 0f) * body, new Vector3(0.3f, 0.9f, 0.16f), Bone);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 1.25f, 0f) * body, new Vector3(0.36f, 0.7f, 0.18f), Bone);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 1.73f, 0.02f) * body, new Vector3(0.18f, 0.24f, 0.2f), Bone);

        var announce = stance == CrossbowSkeletonStance.Announce;
        var bow = announce
            ? Matrix4x4.CreateTranslation(0.12f, 1.45f, 0.35f)
            : Matrix4x4.CreateRotationX(0.6f) * Matrix4x4.CreateTranslation(0.2f, 0.95f, 0.25f);
        ShadedBox.Draw(bow * body, new Vector3(0.08f, 0.08f, 0.7f), Wood);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0f, 0.3f) * bow * body, new Vector3(0.6f, 0.04f, 0.05f), Wood);

        foreach (var side in new[] { -1f, 1f })
        {
            var eye = Matrix4x4.CreateTranslation(0.045f * side, 1.76f, 0.125f) * body;
            if (announce)
            {
                ShadedBox.DrawGlowing(eye, EyeSize, Eye);
            }
            else
            {
                ShadedBox.Draw(eye, EyeSize, Socket);
            }
        }
    }

    // A small box at every joint: enough to see where it stands and how it moves.
    public void Draw(IReadOnlyList<BonePlacement> bones, HitReaction reaction)
    {
        var flash = reaction.Critical ? GhoulAnimations.CriticalFlashColor : GhoulAnimations.FlashColor;
        var colour = reaction.Flash > 0f ? GormFloorEffects.Blend(Bone, flash, reaction.Flash) : Bone;
        foreach (var bone in bones.Where(bone => bone.IsThere))
        {
            ShadedBox.Draw(bone.Frame, new Vector3(0.14f), colour);
        }
    }

    public void DrawBolt(Vector3 centre, Vector3 direction) =>
        ShadedBox.Draw(CrossbowBolts.Place(CrossbowBolts.Middle, centre, direction).Frame, new Vector3(0.025f, 0.025f, 0.35f), Wood);

    public void Dispose()
    {
    }
}
