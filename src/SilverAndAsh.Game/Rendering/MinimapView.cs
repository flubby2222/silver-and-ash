using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the minimap (issue #1463): the map of its <see cref="MinimapPicture"/> under the frame of the HUD, the north
/// mark on its rim, all on whole window pixels. Where everything stands comes from <see cref="MinimapLayout"/>.
/// </summary>
internal sealed class MinimapView : IDisposable
{
    private readonly MinimapPicture _picture = new();
    private Texture2D _map;
    private int _raster;

    public void Draw(HudView hud, MinimapData data, MinimapPlace place, bool rotating)
    {
        Resize(place.Raster);
        if (_picture.Show(data, place, rotating))
        {
            // The texture still holds the last picture: only a new one goes to the graphics card.
            Raylib.UpdateTexture(_map, _picture.Pixels);
        }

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
        if (_raster == raster)
        {
            return;
        }

        if (_raster > 0)
        {
            Raylib.UnloadTexture(_map);
        }

        // A new raster is a new place, so the picture is painted into the new texture.
        _raster = raster;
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
