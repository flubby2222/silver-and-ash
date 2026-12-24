using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How the crossbow skeleton falls apart (issue #1264, version A, for the parts of issue #1537): a table made once with real
/// rigid bodies (assets/models/crossbow_skeleton_fall.tod), read here tick by tick. In the figure's space.
/// </summary>
public sealed class SkeletonFall
{
    /// <summary>The name of the file next to the model.</summary>
    public const string FileName = "crossbow_skeleton_fall.tod";

    private readonly BonePlacement[] _placements;
    private readonly int _parts;

    private SkeletonFall(BonePlacement[] placements, int parts)
    {
        _placements = placements;
        _parts = parts;
        Ticks = placements.Length / parts;
    }

    /// <summary>How many ticks the fall takes; after that everything lies.</summary>
    public int Ticks { get; }

    /// <summary>Where part <paramref name="part"/> (order of <see cref="CrossbowSkeletonLook.Parts"/>) is at <paramref name="tick"/>.</summary>
    public BonePlacement At(int tick, int part) => _placements[(Math.Clamp(tick, 0, Ticks - 1) * _parts) + part];

    /// <summary>Reads the table.</summary>
    /// <exception cref="InvalidDataException">If it is no such table, or not one for the parts of the skeleton.</exception>
    public static SkeletonFall Read(ReadOnlySpan<byte> file)
    {
        try
        {
            return ReadTable(file);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            throw new InvalidDataException("The table of the falling skeleton ends too early.", exception);
        }
    }

    // "TOD1", bodies, ticks, per body its joint at rest, then the names of the parts, then per tick and body place and turn.
    private static SkeletonFall ReadTable(ReadOnlySpan<byte> file)
    {
        if (!file[..4].SequenceEqual("TOD1"u8))
        {
            throw new InvalidDataException("This is no table of a falling figure.");
        }

        var bodies = BinaryPrimitives.ReadInt32LittleEndian(file[4..]);
        var ticks = BinaryPrimitives.ReadInt32LittleEndian(file[8..]);
        var at = 12 + (bodies * 12);
        var named = BinaryPrimitives.ReadInt32LittleEndian(file[at..]);
        at += 4;
        var names = new List<string>();
        for (var i = 0; i < named; i++)
        {
            var length = BinaryPrimitives.ReadInt32LittleEndian(file[at..]);
            names.Add(Encoding.UTF8.GetString(file.Slice(at + 4, length)));
            var corners = BinaryPrimitives.ReadInt32LittleEndian(file[(at + 4 + length)..]);
            at += 8 + length + corners;
        }

        if (bodies != CrossbowSkeletonLook.Parts.Count || ticks < 1 || !names.Order().SequenceEqual(CrossbowSkeletonLook.Parts.Select(part => part.Name).Order()))
        {
            throw new InvalidDataException("The table of the falling skeleton is not for the parts of its model.");
        }

        var placements = new BonePlacement[ticks * bodies];
        for (var i = 0; i < placements.Length; i++, at += 28)
        {
            var row = file.Slice(at, 28);
            placements[i] = new BonePlacement(
                Quaternion.Normalize(new Quaternion(Float(row, 3), Float(row, 4), Float(row, 5), Float(row, 6))), new Vector3(Float(row, 0), Float(row, 1), Float(row, 2)));
        }

        return new SkeletonFall(placements, bodies);
    }

    private static float Float(ReadOnlySpan<byte> row, int index) => BinaryPrimitives.ReadSingleLittleEndian(row[(4 * index)..]);
}
