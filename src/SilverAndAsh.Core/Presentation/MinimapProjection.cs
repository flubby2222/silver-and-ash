using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// From the cells of the level to the raster pixels of the minimap and back: the player stands in the middle, the axes
/// say which way the picture looks.
/// </summary>
/// <param name="Axes">The directions of the level that point right and down.</param>
/// <param name="Centre">The point of the level in the middle of the map, in cells.</param>
/// <param name="PixelsPerCell">Raster pixels of one cell.</param>
/// <param name="Raster">Width and height of the map in raster pixels.</param>
public readonly record struct MinimapProjection(MinimapAxes Axes, Vector2 Centre, float PixelsPerCell, int Raster)
{
    /// <summary>The middle of the map in raster pixels.</summary>
    public Vector2 Middle => new(Raster / 2f);

    /// <summary>
    /// The projection of <paramref name="data"/> in <paramref name="place"/>. The player's place is rounded to whole
    /// raster pixels along the axes of the picture, so walking straight moves the map by whole pixels and no line of it
    /// changes its width on the way.
    /// </summary>
    public static MinimapProjection Of(MinimapData data, MinimapPlace place, bool rotating)
    {
        ArgumentNullException.ThrowIfNull(data);
        var axes = MinimapAxes.For(data.YawRadians, rotating);
        var pixels = place.PixelsPerCell;
        var along = axes.ToMap(data.Player) * pixels;
        var whole = new Vector2(
            MathF.Round(along.X, MidpointRounding.AwayFromZero), MathF.Round(along.Y, MidpointRounding.AwayFromZero));
        return new MinimapProjection(axes, axes.ToWorld(whole / pixels), pixels, place.Raster);
    }

    /// <summary>Where the point <paramref name="cells"/> of the level lies on the map, in raster pixels.</summary>
    public Vector2 ToRaster(Vector2 cells) => Middle + (Axes.ToMap(cells - Centre) * PixelsPerCell);

    /// <summary>The point of the level under <paramref name="raster"/>.</summary>
    public Vector2 ToCells(Vector2 raster) => Centre + Axes.ToWorld((raster - Middle) / PixelsPerCell);
}
