using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the minimap (issue #1463): the map painted by <see cref="MinimapRaster"/> under the frame of the HUD, the north
/// mark on its rim, all on whole window pixels. Where everything stands comes from <see cref="MinimapLayout"/>.
/// </summary>
internal sealed class MinimapView : IDisposable
{
    private byte[] _pixels = [];
    private Texture2D _map;

    public void Draw(HudView hud, MinimapData data, MinimapPlace place, bool rotating)
    {
        Resize(place.Raster);
        MinimapRaster.Paint(data, place, rotating, _pixels);
        Raylib.UpdateTexture(_map, _pixels);

        var side = place.Raster * place.Block;
        Raylib.DrawTexturePro(
            _map,
            new Rectangle(0f, 0f, place.Raster, place.Raster),
            new Rectangle(place.RasterLeft, place.RasterTop, side, side),
            Vector2.Zero, 0f, Color.White);
        hud.DrawPartInWindow("frame_minimap", place.Left, place.Top, place.Scale);
        var (x, y) = MinimapLayout.North(place, MinimapAxes.For(data.YawRadians, rotating));
        hud.DrawPartAround("minimap_north", x, y, place.Scale);
    }

    public void Dispose() => Resize(0);

    // The texture of the map, made anew when the window (and with it the map) changes its size.
    private void Resize(int raster)
    {
        if (_pixels.Length == raster * raster * 4)
        {
            return;
        }

        if (_pixels.Length > 0)
        {
            Raylib.UnloadTexture(_map);
        }

        _pixels = new byte[raster * raster * 4];
        if (raster == 0)
        {
            return;
        }

        var image = Raylib.GenImageColor(raster, raster, Color.Blank);
        _map = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        Raylib.SetTextureFilter(_map, TextureFilter.Point);
    }
}
