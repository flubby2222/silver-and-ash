using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The deaths of the ghouls (issue #1264), worked out beforehand for a set of poses at death (keys) and read from a file: for each
/// style and body the same keys, for each key a sample every tick with the place of the trunk and the turn of each part
/// (72 bytes). What the pose at death has different from the key that is closest fades out at the start (<see cref="GhoulDeathPlay"/>).
/// </summary>
public sealed class GhoulDeathTable
{
    /// <summary>Samples of one fall, one per tick: from the pose at death to where nothing moves any more.</summary>
    public const int Samples = 65;

    private const int Parts = 11;
    private const float PlaceStep = 0.0001f;
    private const float TurnStep = 0.70710678f / short.MaxValue;

    private readonly Dictionary<(GhoulDeathStyle Style, bool Strong), Sample[][]> _falls = [];

    /// <summary>Part 1 to 10 hang on these; all are joined to the trunk, also the thighs.</summary>
    internal static readonly int[] Parents = [-1, 0, 1, 0, 3, 0, 5, 0, 7, 0, 9];

    /// <summary>One pose: where the trunk is, and the turn of each part relative to the one it hangs on.</summary>
    internal sealed record Sample(Vector3 Place, Quaternion[] Turns)
    {
        public Quaternion World(int part) => Parents[part] < 0 ? Turns[part] : World(Parents[part]) * Turns[part];
    }

    /// <summary>Reads assets/models/ghoul_deaths.bin.</summary>
    public static GhoulDeathTable Read(Stream stream)
    {
        using var reader = new BinaryReader(stream);
        var table = new GhoulDeathTable();
        for (var sets = (int)reader.ReadByte(); sets > 0; sets--)
        {
            var (style, strong, keys) = ((GhoulDeathStyle)reader.ReadByte(), reader.ReadByte() == 1, (int)reader.ReadByte());
            table._falls[(style, strong)] = [.. Enumerable.Range(0, keys).Select(_ => Enumerable.Range(0, Samples).Select(_ => ReadSample(reader)).ToArray())];
        }

        return table;
    }

    internal Sample[][] Falls(GhoulDeathStyle style, bool strong) => _falls[(style, strong)];

    internal static Sample SampleOf(ReadOnlySpan<Matrix4x4> frames)
    {
        var world = new Quaternion[Parts];
        var turns = new Quaternion[Parts];
        for (var i = 0; i < Parts; i++)
        {
            world[i] = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(frames[i]));
            turns[i] = i == 0 ? world[0] : Quaternion.Normalize(Quaternion.Conjugate(world[Parents[i]]) * world[i]);
        }

        return new(frames[0].Translation, turns);
    }

    private static Sample ReadSample(BinaryReader reader)
    {
        var place = new Vector3(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16()) * PlaceStep;
        var turns = new Quaternion[Parts];
        for (var i = 0; i < Parts; i++)
        {
            turns[i] = Unpack(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16());
        }

        return new(place, turns);
    }

    // The largest of the four numbers of a turn follows from the other three; which one it is, is told by the lowest bit of two of them.
    private static Quaternion Unpack(short a, short b, short c)
    {
        var most = (a & 1) | ((b & 1) << 1);
        var rest = new Vector3(a & ~1, b & ~1, c) * TurnStep;
        var large = MathF.Sqrt(MathF.Max(0f, 1f - rest.LengthSquared()));
        return Quaternion.Normalize(most switch
        {
            0 => new(large, rest.X, rest.Y, rest.Z),
            1 => new(rest.X, large, rest.Y, rest.Z),
            2 => new(rest.X, rest.Y, large, rest.Z),
            _ => new(rest.X, rest.Y, rest.Z, large),
        });
    }
}
