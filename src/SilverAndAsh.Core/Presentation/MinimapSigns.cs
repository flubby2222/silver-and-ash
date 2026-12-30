using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The signs of the minimap - the shapes of the big map in a few pixels.</summary>
public enum MinimapSign
{
    Padlock,
    Skull,
    IronPlate,
    Teleporter,
    SealedTeleporter,
    Chest,
    LockedChest,
    Vial,
}

/// <summary>
/// One sign on the minimap: its middle in raster pixels, the colour of its door (the iron plate takes it) and whether it
/// stands on the rim because its place lies outside the map.
/// </summary>
public readonly record struct MinimapSignPlace(MinimapSign Sign, Vector2 Middle, HudColor Tint, bool AtRim);

/// <summary>Where the signs of the minimap stand (issue #1463).</summary>
public static class MinimapSigns
{
    // The width of a sign's pattern, in its pixels; the blood vial is narrower.
    private const int Width = 7;

    // Half the width of a sign that points somewhere with its outline, in pixels of the sign (all of them are 7 wide).
    private const float HalfSign = 4.5f;

    /// <summary>How many raster pixels wide one pixel of a sign is.</summary>
    public static int PixelSize(MinimapPlace place) =>
        Math.Max(1, (int)MathF.Round(place.PixelsPerCanvas, MidpointRounding.AwayFromZero));

    /// <summary>
    /// The signs in the order they are drawn: door marks, chests, blood vials, teleporters. Locked doors, the boss's door
    /// and teleporters outside the map stand on its rim in their direction, the other things do not show there. Those
    /// three are always seen whole: neither the frame nor the north mark lies on them (review of PR 1741), and on the
    /// rim they make way along it for each other and for the signs inside (issue #1806).
    /// </summary>
    public static IReadOnlyList<MinimapSignPlace> Of(MinimapData data, MinimapPlace place, MinimapProjection projection)
    {
        ArgumentNullException.ThrowIfNull(data);
        var signs = new List<MinimapSignPlace>();
        var pointing = new List<(MinimapSign Sign, Vector2 Offset, HudColor Tint)>();

        // Where the middle of a sign may lie so that all of it is inside the opening of the frame; one raster pixel to spare
        // for the rounding of sign and frame onto whole pixels.
        var frame = (place.Centre - new Vector2(place.RasterLeft, place.RasterTop)) / place.Block;
        var reach = (HalfSign * PixelSize(place)) + 1f;
        var (half, diagonal) = MinimapLayout.Opening(place);
        half -= reach;
        diagonal -= 2f * reach;
        var north = MinimapLayout.NorthDisc(place, projection.Axes);

        // A sign that points somewhere: in its place inside the map, else on the rim over everything inside.
        void Target(MinimapSign sign, Vector2 cells, HudColor tint)
        {
            var offset = projection.ToRaster(cells) - frame;
            if (MinimapLayout.Inside(offset, half, diagonal))
            {
                signs.Add(new MinimapSignPlace(sign, frame + ClearOfNorth(offset), tint, false));
            }
            else
            {
                pointing.Add((sign, offset, tint));
            }
        }

        // On the rim in the direction of `offset`; where a sign stands already, at the nearest free place along the rim, on
        // the side of the true direction first. Where none is free the sign stays in its direction.
        Vector2 OnFreeRim(Vector2 offset)
        {
            Vector2 At(float turn) =>
                ClearOfNorth(MinimapLayout.OnRim(Vector2.Transform(offset, Matrix3x2.CreateRotation(turn)), half, diagonal));

            var direct = At(0f);
            var step = 1f / half;
            for (var turn = 0f; turn <= MathF.PI; turn += step)
            {
                foreach (var candidate in turn == 0f ? [direct] : (ReadOnlySpan<Vector2>)[At(turn), At(-turn)])
                {
                    if (!Covers(signs, frame + candidate, PixelSize(place)))
                    {
                        return candidate;
                    }
                }
            }

            return direct;
        }

        // Towards the middle, a raster pixel at a time, until the north mark no longer lies on the sign.
        Vector2 ClearOfNorth(Vector2 offset)
        {
            while (offset.Length() > 1f)
            {
                var gap = Vector2.Abs(north.Middle - (frame + offset)) - new Vector2(reach);
                if (Vector2.Max(gap, Vector2.Zero).Length() >= north.Radius)
                {
                    break;
                }

                offset -= Vector2.Normalize(offset);
            }

            return offset;
        }

        foreach (var door in data.Doors)
        {
            switch (door.Mark)
            {
                case MapDoorMark.Padlock:
                    Target(MinimapSign.Padlock, door.Middle, door.Colour);
                    break;
                case MapDoorMark.Skull:
                    Target(MinimapSign.Skull, door.Middle, door.Colour);
                    break;
                case MapDoorMark.IronPlate:
                    signs.Add(new MinimapSignPlace(MinimapSign.IronPlate, projection.ToRaster(door.Middle), door.Colour, false));
                    break;
            }
        }

        foreach (var spot in data.Spots)
        {
            var sign = SignOf(spot.Kind);
            if (sign is MinimapSign.Teleporter or MinimapSign.SealedTeleporter)
            {
                Target(sign, spot.Place, default);
            }
            else
            {
                signs.Add(new MinimapSignPlace(sign, projection.ToRaster(spot.Place), default, false));
            }
        }

        // Last, over everything inside and clear of it.
        foreach (var (sign, offset, tint) in pointing)
        {
            signs.Add(new MinimapSignPlace(sign, frame + OnFreeRim(offset), tint, true));
        }

        return signs;
    }

    // Whether a sign with its middle at `middle` would lie on one of `signs` or crowd it: between two signs stays a line
    // of their outline, and a raster pixel more for the rounding onto whole pixels.
    private static bool Covers(List<MinimapSignPlace> signs, Vector2 middle, int pixel)
    {
        var apart = (Width * pixel) + pixel + 1;
        foreach (var other in signs)
        {
            var gap = Vector2.Abs(other.Middle - middle);
            if (gap.X < apart && gap.Y < apart)
            {
                return true;
            }
        }

        return false;
    }

    private static MinimapSign SignOf(MinimapSpotKind kind) => kind switch
    {
        MinimapSpotKind.Chest => MinimapSign.Chest,
        MinimapSpotKind.LockedChest => MinimapSign.LockedChest,
        MinimapSpotKind.Vial => MinimapSign.Vial,
        MinimapSpotKind.Teleporter => MinimapSign.Teleporter,
        MinimapSpotKind.SealedTeleporter => MinimapSign.SealedTeleporter,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown spot."),
    };
}
