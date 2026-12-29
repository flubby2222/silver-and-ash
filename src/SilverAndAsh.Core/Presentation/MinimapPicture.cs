namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The picture of one minimap, kept from one frame to the next (issue #1756): <see cref="MinimapRaster"/> paints it anew
/// only when it would look different - when the map lies elsewhere or turned in its raster, when the arrow covers other
/// pixels, or when what the map knows has changed.
/// </summary>
public sealed class MinimapPicture
{
    private List<MinimapArrowPixel> _arrow = [];
    private List<MinimapArrowPixel> _next = [];
    private MinimapData? _shown;
    private MinimapPlace _place;
    private MinimapProjection _projection;

    /// <summary>
    /// The pixels as last painted, RGBA row by row (<see cref="MinimapRaster.Paint"/>); empty before the first picture.
    /// </summary>
    public byte[] Pixels { get; private set; } = [];

    /// <summary>
    /// Brings <see cref="Pixels"/> up to <paramref name="data"/> in <paramref name="place"/>. True if they were painted
    /// anew; false if they already show it.
    /// </summary>
    public bool Show(MinimapData data, MinimapPlace place, bool rotating)
    {
        ArgumentNullException.ThrowIfNull(data);
        var projection = MinimapProjection.Of(data, place, rotating);
        MinimapRaster.ArrowPixels(MinimapRaster.Arrow(data, place, projection), _next);
        if (_shown is not null && place == _place && projection == _projection
            && data.ShowsTheSameMapAs(_shown) && SamePixels(_next, _arrow))
        {
            return false;
        }

        (_shown, _place, _projection) = (data, place, projection);
        (_arrow, _next) = (_next, _arrow);
        var length = place.Raster * place.Raster * 4;
        if (Pixels.Length != length)
        {
            Pixels = new byte[length];
        }

        MinimapRaster.Paint(data, place, rotating, Pixels, _arrow);
        return true;
    }

    // Without LINQ: this runs for every picture.
    private static bool SamePixels(List<MinimapArrowPixel> first, List<MinimapArrowPixel> second)
    {
        if (first.Count != second.Count)
        {
            return false;
        }

        for (var i = 0; i < first.Count; i++)
        {
            if (first[i] != second[i])
            {
                return false;
            }
        }

        return true;
    }
}
