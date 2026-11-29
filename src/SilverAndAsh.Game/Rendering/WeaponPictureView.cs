using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the small turning pictures of the weapons for the HUD's fields and the inventory's boxes (issue #838). Every
/// number of the look - which model, how it lies, turns, lights up and fits its tile - comes from
/// <see cref="WeaponPicture"/>; this class only draws.
/// <para>
/// How: each shown place gets a cell of one fine picture, <see cref="WeaponPicture.FineSteps"/> times finer than the
/// tile, and its model is drawn into it through the world's shader (its texture, shaded by direction, blended toward
/// the colour of its tier - no lantern, no fog). The cell is then put on the screen through a second small shader
/// (assets/shaders/weapon_picture.fs) that makes it smaller without blur. A weapon whose file did not load is not in
/// <see cref="Loaded"/> and keeps its flat sign.
/// </para>
/// </summary>
internal sealed class WeaponPictureView : IDisposable
{
    private const int Columns = 4;
    private const int CellWidth = WeaponPicture.Width * WeaponPicture.FineSteps;
    private const int CellHeight = WeaponPicture.Height * WeaponPicture.FineSteps;

    // In front of the tile, well inside the fog's start: the shader finds neither fog nor a darker lantern.
    private static readonly Vector3 Eye = new(0f, 0f, 1f);

    private readonly Dictionary<WeaponKind, Entry> _entries;
    private readonly LevelShader _shader;
    private readonly Shader _smaller;
    private readonly RenderTexture2D _fine;
    private readonly Matrix4x4[] _turns;
    private readonly Matrix4x4[] _frames;

    private WeaponPictureView(Dictionary<WeaponKind, Entry> entries, LevelShader shader, Shader smaller)
    {
        _entries = entries;
        _shader = shader;
        _smaller = smaller;
        Loaded = entries.Keys.ToHashSet();

        var rows = (WeaponPicture.InventoryPlaces + Columns - 1) / Columns;
        _fine = Raylib.LoadRenderTexture(Columns * CellWidth, rows * CellHeight);
        Raylib.SetTextureFilter(_fine.Texture, TextureFilter.Point);

        var mostParts = entries.Count == 0 ? 0 : entries.Values.Max(entry => entry.Model.Rig.Count);
        _turns = [.. Enumerable.Repeat(Matrix4x4.Identity, mostParts)];
        _frames = new Matrix4x4[mostParts];
    }

    /// <summary>The weapons whose model is there - the others keep their flat sign.</summary>
    public IReadOnlySet<WeaponKind> Loaded { get; }

    /// <summary>
    /// Loads the model of every weapon in <see cref="WeaponPicture"/>'s table from <paramref name="modelDirectory"/>
    /// and the shader from <paramref name="shaderDirectory"/>. A missing or broken model: a warning in the log and
    /// the flat sign for that weapon; without the shader, null and the flat signs for all. Needs the window.
    /// </summary>
    public static WeaponPictureView? Load(string modelDirectory, string shaderDirectory, LevelShader shader, FileLog? log)
    {
        ArgumentNullException.ThrowIfNull(shader);
        var path = Path.Combine(shaderDirectory, "weapon_picture.fs");
        if (!File.Exists(path))
        {
            log?.Warning($"Shader '{path}' is missing - the weapons keep their flat signs.");
            return null;
        }

        var smaller = Raylib.LoadShader(null, path);
        var fineSteps = Raylib.GetShaderLocation(smaller, "fineSteps");
        var coveredToSet = Raylib.GetShaderLocation(smaller, "coveredToSet");
        if (!Raylib.IsShaderValid(smaller) || fineSteps < 0 || coveredToSet < 0)
        {
            // Raylib falls back to its default shader without a word if the file does not compile.
            log?.Warning($"Shader '{path}' could not be loaded - the weapons keep their flat signs.");
            return null;
        }

        Raylib.SetShaderValue(smaller, fineSteps, WeaponPicture.FineSteps, ShaderUniformDataType.Int);
        Raylib.SetShaderValue(smaller, coveredToSet, WeaponPicture.CoveredToSet, ShaderUniformDataType.Int);

        var entries = new Dictionary<WeaponKind, Entry>();
        foreach (var kind in WeaponPicture.WithModel)
        {
            var table = WeaponPicture.ModelOf(kind)!;
            if (TexturedModel.TryLoad(Path.Combine(modelDirectory, table.File), table.Parts, log) is not { } model)
            {
                continue;
            }

            var shown = Enumerable.Range(0, model.Rig.Count).Where(part => !table.Hidden.Contains(model.Rig.Names[part])).ToArray();
            var corners = shown.SelectMany(model.RestCorners).ToList();
            entries[kind] = new Entry(model, table, WeaponPicture.Fit(table, corners), shown);
        }

        return new WeaponPictureView(entries, shader, smaller);
    }

    /// <summary>
    /// Draws the fine pictures of <paramref name="shown"/> as they stand at <paramref name="seconds"/> of game time.
    /// Call outside of 2D mode, before <see cref="Draw"/>; what was rendered before is gone.
    /// </summary>
    public void Render(IEnumerable<HudPlacedModel> shown, double seconds)
    {
        ArgumentNullException.ThrowIfNull(shown);
        Raylib.BeginTextureMode(_fine);
        Raylib.ClearBackground(Color.Blank);
        Rlgl.EnableDepthTest();

        // The tile seen straight on: x right, y up, z toward the eye.
        Rlgl.MatrixMode(MatrixMode.Projection);
        Rlgl.PushMatrix();
        Rlgl.LoadIdentity();
        Rlgl.Ortho(-WeaponPicture.HalfWidth, WeaponPicture.HalfWidth, -WeaponPicture.HalfHeight, WeaponPicture.HalfHeight, -2.0, 2.0);
        Rlgl.MatrixMode(MatrixMode.ModelView);
        Rlgl.LoadIdentity();

        _shader.SetCameraPosition(Eye);
        _shader.BeginFigures();
        _shader.SetGlow(1f);
        foreach (var picture in shown)
        {
            if (!_entries.TryGetValue(picture.Kind, out var entry) || picture.Place < 0 || picture.Place >= WeaponPicture.InventoryPlaces)
            {
                continue;
            }

            // SetFlash first: it draws what the cell before has collected, into that cell.
            var tier = TierColours.Of(Weapons.Info(picture.Kind).Tier, (float)seconds);
            _shader.SetFlash(tier, WeaponPicture.FlashOf(seconds, picture.Place));
            var (x, y) = CellOf(picture.Place);
            Rlgl.Viewport(x, y, CellWidth, CellHeight);

            var turn = WeaponPicture.TurnOf(seconds, picture.Place);
            var count = entry.Model.Rig.Count;
            for (var copy = 0; copy < entry.Table.Copies.Count; copy++)
            {
                entry.Model.Rig.Pose(_turns.AsSpan(0, count), WeaponPicture.Frame(entry.Table, entry.Fit, copy, turn), _frames.AsSpan(0, count));
                foreach (var part in entry.Shown)
                {
                    entry.Model.DrawPart(part, _frames[part]);
                }
            }
        }

        _shader.SetFlash(Color.White, 0f);
        _shader.SetGlow(0f);
        _shader.EndFigures();

        Rlgl.MatrixMode(MatrixMode.Projection);
        Rlgl.PopMatrix();
        Rlgl.MatrixMode(MatrixMode.ModelView);
        Rlgl.DisableDepthTest();
        Raylib.EndTextureMode();
    }

    /// <summary>Puts the picture rendered for <paramref name="place"/> on <paramref name="target"/>, in hard pixels of the tile.</summary>
    public void Draw(int place, Rectangle target)
    {
        var (x, y) = CellOf(place);

        // The fine picture stands on its head, as every render texture does: the negative height turns it round.
        Raylib.BeginShaderMode(_smaller);
        Raylib.DrawTexturePro(_fine.Texture, new Rectangle(x, y, CellWidth, -CellHeight), target, Vector2.Zero, 0f, Color.White);
        Raylib.EndShaderMode();
    }

    public void Dispose()
    {
        foreach (var entry in _entries.Values)
        {
            entry.Model.Dispose();
        }

        _entries.Clear();
        Raylib.UnloadRenderTexture(_fine);
        Raylib.UnloadShader(_smaller);
    }

    private static (int X, int Y) CellOf(int place) => (place % Columns * CellWidth, place / Columns * CellHeight);

    private sealed record Entry(TexturedModel Model, WeaponPictureModel Table, WeaponPictureFit Fit, int[] Shown);
}
