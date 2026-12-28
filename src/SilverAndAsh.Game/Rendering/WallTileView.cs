using System.Numerics;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The wall pieces of a level (issue #1543, see <see cref="WallTileLook"/>): one model per module, with a picture for each
/// other wall variant, drawn on the texture the level really draws behind it. Pure presentation - which piece stands where
/// Core decides. A piece one of whose models did not load is left out, and the wall there is drawn without its hole
/// (<see cref="AsDrawn"/>).
/// </summary>
internal sealed class WallTileView : IDisposable
{
    private readonly Dictionary<string, TexturedModel> _models;
    private IReadOnlyList<WallTile> _drawn = [];
    private Level? _level;

    private WallTileView(Dictionary<string, TexturedModel> models)
    {
        _models = models;
    }

    /// <summary>Loads every module from <paramref name="directory"/>; a missing or broken one is a warning in the log. Needs the window.</summary>
    public static WallTileView Load(string directory, FileLog? log)
    {
        var models = new Dictionary<string, TexturedModel>();
        foreach (var module in WallTileLook.Modules)
        {
            var path = Path.Combine(directory, WallTileLook.FileName(module));
            if (TexturedModel.TryLoad(path, WallTileLook.Parts, log, WallTileLook.Pictures(module), stone: true) is { } model)
            {
                models[module] = model;
            }
        }

        return new WallTileView(models);
    }

    /// <summary>
    /// <paramref name="level"/> with the holes of those <paramref name="tiles"/> this view can draw, which
    /// <see cref="Draw"/> then draws.
    /// </summary>
    public Level AsDrawn(Level level, IReadOnlyList<WallTile> tiles)
    {
        _drawn = [.. tiles.Where(tile => tile.Shape.Modules.All(_models.ContainsKey))];
        _level = WallTileLook.WithHoles(level, _drawn);
        return _level;
    }

    /// <summary>
    /// Draws the pieces of the last <see cref="AsDrawn"/> that <paramref name="view"/> may see, each on the wall picture of
    /// its cell. Call between BeginFigures and EndFigures.
    /// </summary>
    public void Draw(ViewCone view, SurfaceVariants surfaces, LevelTextures textures)
    {
        if (_level is not { } level)
        {
            return;
        }

        foreach (var tile in _drawn)
        {
            var (position, facing) = WallTileLook.Place(level, tile);
            var shape = tile.Shape;
            var half = (shape.Top - shape.Bottom) / 2f;
            if (!view.MaySee(position + new Vector3(0f, shape.Bottom + half, 0f), half + (Level.CellSize / 2f)))
            {
                continue;
            }

            var variant = textures.Resolve(SurfaceKind.Wall, surfaces.At(tile.X, tile.Z, SurfaceKind.Wall));
            var frame = ModelPlacement.Place(position, facing);
            foreach (var module in shape.Modules)
            {
                _models[module].DrawPart(0, frame, alternate: WallTileLook.Alternate(variant));
            }
        }
    }

    /// <summary>
    /// Puts into <paramref name="drawn"/> the triangles <see cref="Draw"/> shows of <paramref name="tile"/> in
    /// <paramref name="level"/> - for the marks of hits (issue #1629). Nothing for a piece one of whose models did not load.
    /// </summary>
    public void AddDrawn(WallTile tile, Level level, DrawnSurface drawn)
    {
        if (!tile.Shape.Modules.All(_models.ContainsKey))
        {
            return;
        }

        var (position, facing) = WallTileLook.Place(level, tile);
        var frame = ModelPlacement.Place(position, facing);
        foreach (var module in tile.Shape.Modules)
        {
            DoorView.Add(drawn, _models[module], 0, frame, moves: false);
        }
    }

    public void Dispose()
    {
        foreach (var model in _models.Values)
        {
            model.Dispose();
        }
    }
}
