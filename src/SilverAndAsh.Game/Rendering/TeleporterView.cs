using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The teleporters of the level (issues #480 and #1575, see <see cref="TeleporterLook"/>): the model of what each one shows
/// (<see cref="GameWorld.StateOf"/>), the mirror glass of a found one shining by itself, and the flames in its bowls
/// (<see cref="TeleporterFlames"/>). Between two states the picture passes over some ticks (issue #1808,
/// <see cref="TeleporterOpenings"/>, <see cref="TeleporterStagePictures"/>). Pure presentation - which state a teleporter
/// is in decides Core. Without its model a placeholder stands in (a flat dais and a small crystal).
/// </summary>
internal sealed class TeleporterView : IDisposable
{
    private static readonly Color Stone = new(110, 106, 104, 255);
    private static readonly Color CrystalDark = new(70, 74, 90, 255);
    private static readonly Color CrystalBright = new(170, 220, 240, 255);

    private readonly IReadOnlyDictionary<TeleporterState, TexturedModel?> _models;
    private readonly TeleporterStagePictures? _between;
    private readonly Matrix4x4[] _turns = new Matrix4x4[TeleporterLook.Parts.Count];
    private readonly Matrix4x4[] _frames = new Matrix4x4[TeleporterLook.Parts.Count];

    private TeleporterView(IReadOnlyDictionary<TeleporterState, TexturedModel?> models)
    {
        _models = models;
        _between = models[TeleporterState.Dormant] is { } blind && models[TeleporterState.Active] is { } clear && models[TeleporterState.InUse] is { } way
            ? TeleporterStagePictures.Make(blind, clear, way)
            : null;
    }

    /// <summary>Loads the models from <paramref name="directory"/>. A missing or broken one: a warning in the log and the placeholder. Needs the window.</summary>
    public static TeleporterView Load(string directory, FileLog? log) => new(Enum.GetValues<TeleporterState>().ToDictionary(
        state => state,
        state => TexturedModel.TryLoad(Path.Combine(directory, TeleporterLook.FileName(state)), TeleporterLook.Parts, log)));

    /// <summary>
    /// Draws every teleporter of <paramref name="world"/> that <paramref name="view"/> may see, seen from
    /// <paramref name="eye"/>. Call between BeginFigures and EndFigures. <paramref name="openings"/> learns the state of
    /// every teleporter, seen or not.
    /// </summary>
    public void Draw(GameWorld world, TeleporterOpenings openings, ViewCone view, LevelShader shader, Vector3 eye)
    {
        foreach (var teleporter in world.Teleporters)
        {
            var state = world.StateOf(teleporter);
            openings.Observe(teleporter.Id, state, world.Ticks);
            if (view.MaySee(teleporter.Position + new Vector3(0f, TeleporterLook.HalfHeight, 0f), TeleporterLook.BoundingRadius))
            {
                // Without the pictures in between, the models change at once, as they are.
                var stage = _between is null ? TeleporterOpenings.StageFor(state) : openings.StageOf(teleporter.Id, world.Ticks);
                Draw(teleporter, stage, shader);
                DrawFlames(teleporter, stage, world.Ticks, eye, shader);
            }
        }
    }

    public void Dispose()
    {
        _between?.Dispose();
        foreach (var model in _models.Values)
        {
            model?.Dispose();
        }
    }

    private void Draw(Teleporter teleporter, int stage, LevelShader shader)
    {
        // Turned to its facing (issue #565); zero leaves it as in the file.
        var place = ModelPlacement.Place(teleporter.Position, teleporter.Facing);

        // At the three stages of the states their own models; in between the found one with a picture of the stage.
        var state = stage <= 0 ? TeleporterState.Dormant : stage >= TeleporterOpenings.Open ? TeleporterState.InUse : TeleporterState.Active;
        var between = stage > 0 && stage < TeleporterOpenings.Open && stage != TeleporterOpenings.Clear;
        if (_models[state] is not { } model)
        {
            DrawPlaceholder(place, state != TeleporterState.Dormant);
            return;
        }

        // Nothing moves in the file: every part stands where it is.
        var parts = TeleporterLook.Parts;
        _turns.AsSpan().Fill(Matrix4x4.Identity);
        model.Rig.Pose(_turns, place, _frames);
        for (var i = 0; i < parts.Count; i++)
        {
            var glows = TeleporterLook.Glows(parts[i].Name, state);
            var shine = !glows ? 0f : between ? TeleporterOpeningLook.Shine(stage) : TeleporterLook.Glow;
            if (glows)
            {
                shader.SetGlow(shine);
            }

            if (between)
            {
                model.DrawPartWith(i, _frames[i], _between!.For(stage), shine);
            }
            else
            {
                model.DrawPart(i, _frames[i], unlit: glows);
            }

            if (glows)
            {
                shader.SetGlow(0f);
            }
        }
    }

    // The cold flames over the bowls: unlit like the other flames, only the fog covers them; boxes facing the eye.
    private static void DrawFlames(Teleporter teleporter, int stage, long ticks, Vector3 eye, LevelShader shader)
    {
        var boxes = TeleporterFlames.Of(teleporter.Position, teleporter.Facing, stage, ticks, eye);
        if (boxes.Count == 0)
        {
            return;
        }

        shader.SetGlow(1f);
        foreach (var box in boxes)
        {
            var turn = Matrix4x4.CreateRotationY(MathF.Atan2(-box.Across.Z, box.Across.X));
            ShadedBox.DrawGlowing(
                turn * Matrix4x4.CreateTranslation(box.Centre), new Vector3(box.Length, box.HeightOrTexel, box.Texel),
                StatusView.Colour(box.Colour));
        }

        shader.SetGlow(0f);
    }

    // The dais and a small crystal.
    private static void DrawPlaceholder(Matrix4x4 place, bool unlocked)
    {
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 0.1f, 0f) * place, new Vector3(1.6f, 0.2f, 1.6f), Stone);
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, 2.1f, 0f) * place, new Vector3(0.3f, 0.6f, 0.3f), unlocked ? CrystalBright : CrystalDark);
    }
}
