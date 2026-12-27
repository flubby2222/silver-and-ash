using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The moss, earth, soot and water of a level for the level shader (issue #1545), in two textures on texture units of
/// their own, like the lights (<see cref="RoomLightTextures"/>): what stands round each cell and which layers reach it
/// (<see cref="SurfaceLayerGrid"/>), and the layers themselves. Made anew when something changes where layers lie -
/// also when a column of Gorm's hall breaks in a fight, so it has to be quick - and not for a prop that breaks anywhere
/// (<see cref="SurfaceLayerGrid.Fits"/>).
/// </summary>
internal sealed unsafe class SurfaceLayerTextures : IDisposable
{
    public const int CellsUnit = 12;
    public const int SourcesUnit = 13;

    private const int TexelsPerCell = 4;
    private const int TexelsPerLayer = 2;

    private Level? _level;
    private SurfaceLayerGrid? _grid;
    private uint _cells;
    private uint _sources;

    /// <summary>Puts the layers of <paramref name="level"/> on the units; false if it has none.</summary>
    public bool Bind(Level level)
    {
        if (level.Layers().Count == 0)
        {
            return false;
        }

        if (!ReferenceEquals(level, _level))
        {
            if (_grid?.Fits(level) != true)
            {
                Build(level);
            }

            _level = level;
        }

        Put(CellsUnit, _cells);
        Put(SourcesUnit, _sources);
        Rlgl.ActiveTextureSlot(0);
        return true;
    }

    public void Dispose()
    {
        if (_grid is not null)
        {
            Rlgl.UnloadTexture(_cells);
            Rlgl.UnloadTexture(_sources);
            (_grid, _level) = (null, null);
        }
    }

    private static void Put(int unit, uint texture)
    {
        Rlgl.ActiveTextureSlot(unit);
        Rlgl.EnableTexture(texture);
    }

    private void Build(Level level)
    {
        Dispose();
        var grid = SurfaceLayerGrid.Of(level);
        var width = grid.Width * TexelsPerCell;
        var cells = new Vector4[width * grid.Depth];
        for (var z = 0; z < grid.Depth; z++)
        {
            for (var x = 0; x < grid.Width; x++)
            {
                if (!grid.HasLayers(x, z))
                {
                    continue;
                }

                var texels = cells.AsSpan((z * width) + (x * TexelsPerCell), TexelsPerCell);
                var (around, patches, streaks) = (grid.At(x, z), grid.PatchesAt(x, z), grid.StreaksAt(x, z));
                texels[0] = new Vector4(around.Floor, around.Packed, patches.Count, streaks.Count);
                Write(patches, texels[1..]);
                Write(streaks, texels[(TexelsPerCell - 1)..]);
            }
        }

        var sources = grid.Layers.SelectMany(layer => new[]
        {
            new Vector4(layer.Position, layer.Reach),
            new Vector4((int)layer.Kind, layer.Strength, SurfaceLayer.IsStreak(layer.Kind) ? layer.Width : layer.HeightWeight, (int)(layer.Side ?? 0)),
        }).ToArray();
        _cells = Load(cells, width, grid.Depth);
        _sources = Load(sources, TexelsPerLayer, grid.Layers.Count);
        _grid = grid;
    }

    private static void Write(IReadOnlyList<int> numbers, Span<Vector4> texels)
    {
        for (var i = 0; i < numbers.Count; i++)
        {
            texels[i / 4][i % 4] = numbers[i];
        }
    }

    private static uint Load(Vector4[] texels, int width, int height)
    {
        fixed (Vector4* data = texels)
        {
            return Rlgl.LoadTexture(data, width, height, PixelFormat.UncompressedR32G32B32A32, 1);
        }
    }
}
