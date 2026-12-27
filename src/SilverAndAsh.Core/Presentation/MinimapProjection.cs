using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// From the cells of the level to the raster pixels of the minimap and back: the player stands in the middle, the axes
/// say which way the picture looks.
/// <para>
/// The map moves by whole raster pixels: <see cref="Origin"/> is whole, so a pixel of the level is asked about with the
/// very same numbers in every picture that shows it, also where its middle lies on the edge of a cell or of a wall line.
/// So walking straight only slides the map, and no line of it changes its width on the way.
/// </para>
/// </summary>
/// <param name="Axes">The directions of the level that point right and down.</param>
/// <param name="Origin">The point in the middle of the map, in whole raster pixels along the axes of the picture.</param>
/// <param name="PixelsPerCell">Raster pixels of one cell.</param>
/// <param name="Raster">Width and height of the map in raster pixels.</param>
public readonly record struct MinimapProjection(MinimapAxes Axes, Vector2 Origin, float PixelsPerCell, int Raster)
{
    /// <summary>The middle of the map in raster pixels.</summary>
    public Vector2 Middle => new(Raster / 2f);

    /// <summary>
    /// The projection of <paramref name="data"/> in <paramref name="place"/>: the player's place, rounded to whole raster
    /// pixels, in the middle.
    /// </summary>
    public static MinimapProjection Of(MinimapData data, MinimapPlace place, bool rotating)
    {
        ArgumentNullException.ThrowIfNull(data);
        var axes = MinimapAxes.For(data.YawRadians, rotating);
        var pixels = place.PixelsPerCell;
        var along = axes.ToMap(data.Player) * pixels;
        var whole = new Vector2(
            MathF.Round(along.X, MidpointRounding.AwayFromZero), MathF.Round(along.Y, MidpointRounding.AwayFromZero));
        return new MinimapProjection(axes, whole, pixels, place.Raster);
    }

    /// <summary>Where the point <paramref name="cells"/> of the level lies on the map, in raster pixels.</summary>
    public Vector2 ToRaster(Vector2 cells) => Middle + ((Axes.ToMap(cells) * PixelsPerCell) - Origin);

    /// <summary>
    /// The point of the level under <paramref name="raster"/>, in raster pixels of the level: cells times
    /// <see cref="PixelsPerCell"/>.
    /// </summary>
    public Vector2 ToLevelPixels(Vector2 raster) => Axes.ToWorld(Origin + (raster - Middle));
}
