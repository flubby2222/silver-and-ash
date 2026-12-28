using System.Numerics;
using System.Runtime.InteropServices;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The fixed lights of a level for the level shader (issue #1409), in two textures on texture units of their own: which
/// cells are wall and which lights reach each (<see cref="RoomLightGrid"/>), and the lights as they shine this tick. The
/// units lie above those of raylib's drawing (0..4) and of a model's maps (0..11), so nothing else replaces them.
/// </summary>
internal sealed unsafe class RoomLightTextures : IDisposable
{
    public const int CellsUnit = 14;
    public const int SourcesUnit = 15;

    private const int TexelsPerCell = 3;
    private const int TexelsPerLight = 2;

    private Level? _level;
    private uint _cells;
    private uint _sources;
    private int _lightCount;

    /// <summary>Puts the lights of <paramref name="level"/> at <paramref name="tick"/> on the units; false if it has none.</summary>
    public bool Bind(Level level, long tick)
    {
        var lights = level.Lights();
        if (lights.Count == 0)
        {
            return false;
        }

        if (!ReferenceEquals(level, _level))
        {
            if (_level is null || !RoomLightGrid.HoldsFor(_level, level))
            {
                Build(level);
            }

            _level = level;
        }

        var sources = RoomLighting.Sources(lights, tick);
        var texels = new Vector4[sources.Count * TexelsPerLight];
        for (var i = 0; i < sources.Count; i++)
        {
            texels[i * TexelsPerLight] = sources[i].Place;
            texels[(i * TexelsPerLight) + 1] = sources[i].Colour;
        }

        fixed (Vector4* data = texels)
        {
            Rlgl.UpdateTexture(_sources, 0, 0, TexelsPerLight, _lightCount, PixelFormat.UncompressedR32G32B32A32, data);
        }

        Put(CellsUnit, _cells);
        Put(SourcesUnit, _sources);
        Rlgl.ActiveTextureSlot(0);
        return true;
    }

    public void Dispose()
    {
        if (_level is not null)
        {
            Rlgl.UnloadTexture(_cells);
            Rlgl.UnloadTexture(_sources);
            _level = null;
        }
    }

    private static void Put(int unit, uint texture)
    {
        Rlgl.ActiveTextureSlot(unit);
        Rlgl.EnableTexture(texture);
    }

    // A new level (a door opened, a wall broke): the cells and the number of lights may differ.
    private void Build(Level level)
    {
        Dispose();
        var grid = RoomLightGrid.Of(level);
        var width = grid.Width * TexelsPerCell;
        var texels = new Color[width * grid.Depth];
        for (var z = 0; z < grid.Depth; z++)
        {
            for (var x = 0; x < grid.Width; x++)
            {
                var at = (z * width) + (x * TexelsPerCell);
                texels[at] = new Color(grid.IsSolid(x, z) ? 255 : 0, 0, 0, 255);
                var bytes = MemoryMarshal.AsBytes(texels.AsSpan(at + 1, TexelsPerCell - 1));
                var lights = grid.LightsAt(x, z);
                for (var i = 0; i < lights.Count; i++)
                {
                    bytes[i] = (byte)(lights[i] + 1);
                }
            }
        }

        _lightCount = level.Lights().Count;
        fixed (Color* data = texels)
        {
            _cells = Rlgl.LoadTexture(data, width, grid.Depth, PixelFormat.UncompressedR8G8B8A8, 1);
        }

        var empty = new Vector4[TexelsPerLight * _lightCount];
        fixed (Vector4* data = empty)
        {
            _sources = Rlgl.LoadTexture(data, TexelsPerLight, _lightCount, PixelFormat.UncompressedR32G32B32A32, 1);
        }

        _level = level;
    }
}
