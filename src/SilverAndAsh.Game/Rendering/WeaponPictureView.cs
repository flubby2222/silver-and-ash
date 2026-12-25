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
    private const int Columns = 6;

    // Every cell holds the finest picture there is; a smaller one uses its lower left corner.
    private const int CellWidth = PiecePictures.LargestWidth * WeaponPicture.FineSteps;
    private const int CellHeight = PiecePictures.LargestHeight * WeaponPicture.FineSteps;

    // The cells: the weapon places of the HUD and the inventory, the window of the inventory, the pieces in their
    // niches or fields.
    private const int WindowCell = WeaponPicture.InventoryPlaces;
    private const int FirstPieceCell = WindowCell + 1;

    // In front of the tile, well inside the fog's start: the shader finds neither fog nor a darker lantern.
    private static readonly Vector3 Eye = new(0f, 0f, 1f);

    private readonly Dictionary<WeaponKind, Entry> _entries;
    private readonly Dictionary<PicturePiece, Entry> _pieces;
    private readonly int _bright;
    private readonly Dictionary<int, (int Width, int Height, float Bright)> _rendered = [];
    private readonly LevelShader _shader;
    private readonly Shader _smaller;
    private readonly RenderTexture2D _fine;
    private readonly Matrix4x4[] _turns;
    private readonly Matrix4x4[] _frames;

    private WeaponPictureView(
        Dictionary<WeaponKind, Entry> entries, Dictionary<PicturePiece, Entry> pieces, LevelShader shader, Shader smaller)
    {
        _entries = entries;
        _pieces = pieces;
        LoadedPieces = pieces.Keys.ToHashSet();
        _bright = Raylib.GetShaderLocation(smaller, "bright");
        _shader = shader;
        _smaller = smaller;
        Loaded = entries.Keys.ToHashSet();

        var rows = (FirstPieceCell + PiecePictures.All.Count() + Columns - 1) / Columns;
        _fine = Raylib.LoadRenderTexture(Columns * CellWidth, rows * CellHeight);
        Raylib.SetTextureFilter(_fine.Texture, TextureFilter.Point);

        var mostParts = entries.Values.Concat(pieces.Values).Select(entry => entry.Model.Rig.Count).DefaultIfEmpty(0).Max();
        _turns = [.. Enumerable.Repeat(Matrix4x4.Identity, mostParts)];
        _frames = new Matrix4x4[mostParts];
    }

    /// <summary>The weapons whose model is there - the others keep their flat sign.</summary>
    public IReadOnlySet<WeaponKind> Loaded { get; }

    /// <summary>The items, coin and key whose model is there (issue #1632) - the others keep their flat sign.</summary>
    public IReadOnlySet<PicturePiece> LoadedPieces { get; }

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

        var pieces = new Dictionary<PicturePiece, Entry>();
        foreach (var piece in PiecePictures.All)
        {
            var table = PiecePictures.Of(piece).Model;
            if (TexturedModel.TryLoad(Path.Combine(modelDirectory, table.File), table.Parts, log) is { } model)
            {
                pieces[piece] = new Entry(model, table, WeaponPicture.Fit(table, model.RestCorners(0).ToList()), [0]);
            }
        }

        return new WeaponPictureView(entries, pieces, shader, smaller);
    }

    /// <summary>
    /// Draws the fine pictures of <paramref name="shown"/> as they stand at <paramref name="seconds"/> of game time.
    /// Call outside of 2D mode, before <see cref="Draw"/>; what was rendered before is gone.
    /// </summary>
    public void Render(
        IEnumerable<HudPlacedModel> shown, double seconds, IEnumerable<HudPlacedPiece>? pieces = null,
        WeaponKind? inWindow = null, PicturePiece? pieceInWindow = null)
    {
        ArgumentNullException.ThrowIfNull(shown);
        _rendered.Clear();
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
        DrawPieces(pieces ?? [], seconds);
        DrawInWindow(inWindow, pieceInWindow, seconds);
        foreach (var picture in shown)
        {
            if (!_entries.TryGetValue(picture.Kind, out var entry) || picture.Place < 0 || picture.Place >= WeaponPicture.InventoryPlaces)
            {
                continue;
            }

            DrawWeapon(picture.Kind, entry, picture.Place, picture.Place, WeaponPicture.Width, WeaponPicture.Height, seconds);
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
    public void Draw(int place, Rectangle target) => DrawCell(place, target);

    /// <summary>Puts the picture rendered for <paramref name="piece"/> on <paramref name="target"/>.</summary>
    public void Draw(PicturePiece piece, Rectangle target) => DrawCell(FirstPieceCell + (int)piece, target);

    /// <summary>Puts the large picture rendered for the window of the inventory on <paramref name="target"/>.</summary>
    public void DrawWindow(Rectangle target) => DrawCell(WindowCell, target);

    public void Dispose()
    {
        foreach (var entry in _entries.Values.Concat(_pieces.Values))
        {
            entry.Model.Dispose();
        }

        _entries.Clear();
        _pieces.Clear();
        Raylib.UnloadRenderTexture(_fine);
        Raylib.UnloadShader(_smaller);
    }

    private void DrawWeapon(
        WeaponKind kind, Entry entry, int cell, int place, int width, int height, double seconds)
    {
        var tier = TierColours.Of(Weapons.Info(kind).Tier, (float)seconds);
        Draw(entry, cell, width, height, 1f, WeaponPicture.TurnOf(seconds, place), tier, WeaponPicture.FlashOf(seconds, place));
    }

    // Each piece as large as the tile it is shown on, so the pixels of its picture are those of the canvas.
    private void DrawPieces(IEnumerable<HudPlacedPiece> pieces, double seconds)
    {
        foreach (var (piece, area) in pieces.Select(placed => (placed.Piece, placed.Area)).DistinctBy(placed => placed.Piece))
        {
            DrawPiece(piece, FirstPieceCell + (int)piece,
                Math.Min(area.Width, PiecePictures.LargestWidth), Math.Min(area.Height, PiecePictures.LargestHeight), seconds);
        }
    }

    private void DrawInWindow(WeaponKind? weapon, PicturePiece? piece, double seconds)
    {
        if (weapon is { } kind && _entries.TryGetValue(kind, out var entry))
        {
            DrawWeapon(kind, entry, WindowCell, 0, PiecePictures.LargestWidth, PiecePictures.LargestHeight, seconds);
        }
        else if (piece is { } shown)
        {
            DrawPiece(shown, WindowCell, PiecePictures.LargestWidth, PiecePictures.LargestHeight, seconds);
        }
    }

    private void DrawPiece(PicturePiece piece, int cell, int width, int height, double seconds)
    {
        if (_pieces.TryGetValue(piece, out var entry))
        {
            Draw(entry, cell, width, height, PiecePictures.Of(piece).Bright, PiecePictures.TurnOf(piece, seconds), Color.White, 0f);
        }
    }

    private void Draw(Entry entry, int cell, int width, int height, float bright, float turn, Color flash, float amount)
    {
        // SetFlash first: it draws what the cell before has collected, into that cell.
        _shader.SetFlash(flash, amount);
        var (x, y) = CellOf(cell);
        Rlgl.Viewport(x, y, width * WeaponPicture.FineSteps, height * WeaponPicture.FineSteps);
        _rendered[cell] = (width, height, bright);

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

    private void DrawCell(int cell, Rectangle target)
    {
        if (!_rendered.TryGetValue(cell, out var picture))
        {
            return;
        }

        var (x, y) = CellOf(cell);
        var (width, height) = (picture.Width * WeaponPicture.FineSteps, picture.Height * WeaponPicture.FineSteps);

        // The fine picture stands on its head, as every render texture does: the negative height turns it round, and
        // what was drawn at the lower left of the cell lies at the start of its rows.
        Raylib.BeginShaderMode(_smaller);
        Raylib.SetShaderValue(_smaller, _bright, picture.Bright, ShaderUniformDataType.Float);
        Raylib.DrawTexturePro(_fine.Texture, new Rectangle(x, y, width, -height), target, Vector2.Zero, 0f, Color.White);
        Raylib.EndShaderMode();
    }

    private static (int X, int Y) CellOf(int place) => (place % Columns * CellWidth, place / Columns * CellHeight);

    private sealed record Entry(TexturedModel Model, WeaponPictureModel Table, WeaponPictureFit Fit, int[] Shown);
}
