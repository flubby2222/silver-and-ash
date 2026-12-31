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

    // How much more firmly a thing that stays holds its place than a sign on the rim, and the least any sign weighs.
    private const float Firmest = 30f;
    private const float Lightest = 1e-3f;

    // Radians before a diagonal from which the way past the north mark swings from upright to level.
    private const float CornerSwing = 0.15f;

    /// <summary>How many raster pixels wide one pixel of a sign is.</summary>
    public static int PixelSize(MinimapPlace place) =>
        Math.Max(1, (int)MathF.Round(place.PixelsPerCanvas, MidpointRounding.AwayFromZero));

    /// <summary>
    /// The signs in the order they are drawn: door marks, chests, blood vials, teleporters. Locked doors, the boss's door
    /// and teleporters outside the map stand on its rim in their direction, the other things do not show there. Those
    /// three are always seen whole: neither the frame nor the north mark lies on them (review of PR 1741), and on the
    /// rim they are spread along it so that they lie neither on each other nor on a sign inside (issue #1806).
    /// </summary>
    public static IReadOnlyList<MinimapSignPlace> Of(MinimapData data, MinimapPlace place, MinimapProjection projection)
    {
        ArgumentNullException.ThrowIfNull(data);

        // Where the middle of a sign may lie so that all of it is inside the opening of the frame; one raster pixel to spare
        // for the rounding of sign and frame onto whole pixels.
        var frame = (place.Centre - new Vector2(place.RasterLeft, place.RasterTop)) / place.Block;
        var reach = (HalfSign * PixelSize(place)) + 1f;
        var (half, diagonal) = MinimapLayout.Opening(place);
        half = MathF.Max(0f, half - reach);
        diagonal = MathF.Max(0f, diagonal - (2f * reach));
        var north = MinimapLayout.NorthDisc(place, projection.Axes);

        var wanted = Wanted(data)
            .Select(sign =>
            {
                var offset = projection.ToRaster(sign.Cells) - frame;
                var atRim = PointsTheWay(sign.Sign) && !MinimapLayout.Inside(offset, half, diagonal);
                return new Wish(sign.Sign, sign.Cells, offset, sign.Tint, atRim);
            })
            .ToArray();
        var inward = Inward(north.Middle - frame);
        var offsets = SpreadOnRim(wanted, data.Player, PixelSize(place), projection, half, diagonal);
        var signs = wanted.Select((wish, i) => new MinimapSignPlace(
            wish.Sign,
            frame + (PointsTheWay(wish.Sign) ? ClearOfNorth(offsets[i], north.Middle - frame, inward, north.Radius, reach) : offsets[i]),
            wish.Tint,
            wish.AtRim));

        // Those on the rim last, over everything inside.
        return signs.OrderBy(sign => sign.AtRim).ToList();
    }

    // The way from the north mark at `mark` into the map: straight down, up or across, whichever is nearest to the middle,
    // swinging over while the mark turns past a corner. Two signs side by side on a straight or a cut side of the frame
    // pushed this way come no closer to each other across or down.
    private static Vector2 Inward(Vector2 mark)
    {
        const float quarter = MathF.PI / 2f;
        var angle = MathF.Atan2(mark.Y, mark.X);
        var axis = MathF.Round(angle / quarter) * quarter;
        var off = angle - axis;
        var swung = Math.Clamp((MathF.Abs(off) - (quarter / 2f) + CornerSwing) / CornerSwing, 0f, 1f);
        var (sin, cos) = MathF.SinCos(axis + MathF.CopySign(swung * quarter / 2f, off));
        return new Vector2(-cos, -sin);
    }

    // `offset` moved clear of the north mark, along `inward`: as far as needed right in front of it, less and less to its
    // sides. Signs side by side on one side of the frame so stay as far apart as they were, and none jumps as it passes
    // the mark (issue #1806). Offsets from the middle of the frame.
    private static Vector2 ClearOfNorth(Vector2 offset, Vector2 mark, Vector2 inward, float radius, float reach)
    {
        var from = offset - mark;
        var deep = Vector2.Dot(from, inward);
        var aside = MathF.Abs((from.X * inward.Y) - (from.Y * inward.X));

        // Half the sign as wide as it can be seen from a slanted mark, and how deep it must stand right in front of it.
        var halfSign = reach * (MathF.Abs(inward.X) + MathF.Abs(inward.Y));
        var clear = radius + halfSign;

        // Falls by a pixel per pixel aside and stays outside the round mark all the way (hence the root of two).
        var needed = Math.Clamp((2f * halfSign) + (radius * MathF.Sqrt(2f)) - aside, 0f, clear);
        return needed > MathF.Max(0f, deep) ? offset + (inward * (needed - deep)) : offset;
    }

    // One sign before it has its place: where its thing lies, in cells and in raster pixels from the middle of the frame.
    private readonly record struct Wish(MinimapSign Sign, Vector2 Cells, Vector2 Offset, HudColor Tint, bool AtRim);

    // Every sign of `data` in its true place, in the order of the data.
    private static IEnumerable<(MinimapSign Sign, Vector2 Cells, HudColor Tint)> Wanted(MinimapData data)
    {
        foreach (var door in data.Doors)
        {
            switch (door.Mark)
            {
                case MapDoorMark.Padlock:
                    yield return (MinimapSign.Padlock, door.Middle, door.Colour);
                    break;
                case MapDoorMark.Skull:
                    yield return (MinimapSign.Skull, door.Middle, door.Colour);
                    break;
                case MapDoorMark.IronPlate:
                    yield return (MinimapSign.IronPlate, door.Middle, door.Colour);
                    break;
            }
        }

        foreach (var spot in data.Spots)
        {
            yield return (SignOf(spot.Kind), spot.Place, default);
        }
    }

    // Whether a sign stands on the rim while its place is outside the map; the other things do not show there.
    private static bool PointsTheWay(MinimapSign sign) =>
        sign is MinimapSign.Padlock or MinimapSign.Skull or MinimapSign.Teleporter or MinimapSign.SealedTeleporter;

    // The offsets from the middle of the frame with the signs that point the way spread along the rim, without a jump from
    // picture to picture (issue #1806). A sign takes part by how close its true place is to the rim: fully on and beyond
    // it, not at all from a sign's width inside. The other things near the rim stay where they are; the signs make way.
    private static Vector2[] SpreadOnRim(
        Wish[] wanted, Vector2 player, int pixel, MinimapProjection projection, float half, float diagonal)
    {
        // Wider than the sign by a root of two: the north mark may push one of two neighbours inward, at a slant.
        float apart = (Width * pixel * MathF.Sqrt(2f)) + 1f;
        var rim = new MinimapRim(half, diagonal);
        var items = new List<MinimapRim.Item>();
        var taken = new List<(int Index, float Share, float Along)>();
        for (var i = 0; i < wanted.Length; i++)
        {
            // The true direction, from the player as they stand: the whole pixels the map moves by would let two signs in
            // one line swap to and fro while walking.
            var cells = wanted[i].Cells - player;
            var offset = projection.Axes.ToMap(cells) * projection.PixelsPerCell;
            if (offset.Length() < 1f)
            {
                continue;
            }

            var onRim = MinimapLayout.OnRim(offset, half, diagonal);
            var inside = onRim.Length() - offset.Length();
            var moves = PointsTheWay(wanted[i].Sign);
            var share = Math.Clamp(moves ? 1f - (inside / apart) : 2f - (2f * MathF.Abs(inside) / apart), 0f, 1f);
            if (share <= 0f)
            {
                continue;
            }

            var weight = moves ? share : share / MathF.Max(1f - share, 1f / Firmest);
            var along = rim.Along(onRim);
            var width = apart * (moves ? MathF.Min(1f, 2f * share) : share);
            items.Add(new MinimapRim.Item(
                Math.Atan2(cells.Y, cells.X), along, width, MathF.Max(weight, Lightest), !moves));
            taken.Add((i, share, along));
        }

        var places = rim.Spread(items);
        var offsets = wanted
            .Select(wish => wish.AtRim ? MinimapLayout.OnRim(wish.Offset, half, diagonal) : wish.Offset)
            .ToArray();
        for (var k = 0; k < taken.Count; k++)
        {
            var (index, share, along) = taken[k];
            if (!items[k].Stays)
            {
                offsets[index] = wanted[index].AtRim
                    ? rim.At(places[k])
                    : wanted[index].Offset + ((rim.At(places[k]) - rim.At(along)) * MathF.Min(1f, 3f * share));
            }
        }

        return offsets;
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
