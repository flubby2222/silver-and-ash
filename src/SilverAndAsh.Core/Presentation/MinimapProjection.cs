using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// From the cells of the level to the raster pixels of the minimap and back: the player stands in the middle, the axes
/// say which way the picture looks.
/// <para>
/// The map moves by whole raster pixels: its top left corner always lies on a whole pixel of the level
/// (<see cref="Origin"/> minus <see cref="Middle"/>), so a pixel of the level is asked about with the very same numbers in
/// every picture that shows it, and its middle lies half a pixel inside, whether the map is an even or an odd number of
/// pixels wide. So walking straight only slides the map, and no line of it changes its width on the way.
/// </para>
/// </summary>
/// <param name="Axes">The directions of the level that point right and down.</param>
/// <param name="Origin">The point in the middle of the map, in raster pixels along the axes of the picture.</param>
/// <param name="PixelsPerCell">Raster pixels of one cell.</param>
/// <param name="Raster">Width and height of the map in raster pixels.</param>
public readonly record struct MinimapProjection(MinimapAxes Axes, Vector2 Origin, float PixelsPerCell, int Raster)
{
    /// <summary>The middle of the map in raster pixels.</summary>
    public Vector2 Middle => new(Raster / 2f);

    /// <summary>
    /// The projection of <paramref name="data"/> in <paramref name="place"/>: the player's place in the middle, rounded so
    /// that the map moves by whole raster pixels.
    /// </summary>
    public static MinimapProjection Of(MinimapData data, MinimapPlace place, bool rotating)
    {
        ArgumentNullException.ThrowIfNull(data);
        var axes = MinimapAxes.For(data.YawRadians, rotating);
        var pixels = place.PixelsPerCell;
        var half = place.Raster / 2f;
        var corner = (axes.ToMap(data.Player) * pixels) - new Vector2(half);
        var whole = new Vector2(
            MathF.Round(corner.X, MidpointRounding.AwayFromZero), MathF.Round(corner.Y, MidpointRounding.AwayFromZero));
        return new MinimapProjection(axes, whole + new Vector2(half), pixels, place.Raster);
    }

    /// <summary>Where the point <paramref name="cells"/> of the level lies on the map, in raster pixels.</summary>
    public Vector2 ToRaster(Vector2 cells) => Middle + ((Axes.ToMap(cells) * PixelsPerCell) - Origin);

    /// <summary>
    /// The point of the level under <paramref name="raster"/>, in raster pixels of the level: cells times
    /// <see cref="PixelsPerCell"/>.
    /// </summary>
    public Vector2 ToLevelPixels(Vector2 raster) => Axes.ToWorld(Origin + (raster - Middle));
}
