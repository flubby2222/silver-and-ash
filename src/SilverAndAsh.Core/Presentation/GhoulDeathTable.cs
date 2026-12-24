using System.Numerics;
using SilverAndAsh.Core.Logging;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The deaths of the ghouls (issue #1264), worked out beforehand for a set of poses at death (keys) and read from a file: for each
/// style and body the same keys, for each key a sample every tick with the place of the trunk and the turn of each part
/// (72 bytes). What the pose at death has different from the key that is closest fades out at the start (<see cref="GhoulDeathPlay"/>).
/// </summary>
public sealed class GhoulDeathTable
{
    /// <summary>Name of the file next to the models.</summary>
    public const string FileName = "ghoul_deaths.bin";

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

    /// <summary>
    /// Loads the table at <paramref name="path"/> (assets/models/ghoul_deaths.bin). Missing or broken - or not the file of the checksum
    /// list next to it - it writes a warning to the log and returns null; the ghouls then die the old way (<see cref="GhoulDeaths"/>).
    /// </summary>
    public static GhoulDeathTable? TryLoad(string path, FileLog? log)
    {
        ArgumentNullException.ThrowIfNull(path);
        try
        {
            var list = Path.Combine(Path.GetDirectoryName(path) ?? ".", ModelChecksums.FileName);
            if (ModelChecksums.Parse(File.ReadAllText(list)).Check(path) is { } mismatch)
            {
                log?.Warning($"Ghoul deaths '{path}': {mismatch} - the ghouls roll onto their side instead.");
                return null;
            }

            using var file = new MemoryStream(File.ReadAllBytes(path));
            var table = Read(file);
            log?.Info($"Ghoul deaths '{path}' matches the checksum list: {table._falls.Values.Sum(falls => falls.Length)} falls.");
            return table;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            log?.Warning($"Ghoul deaths '{path}' could not be read ({exception.Message}) - the ghouls roll onto their side instead.");
            return null;
        }
    }

    /// <summary>Reads the table from the start of <paramref name="stream"/> to its end.</summary>
    /// <exception cref="EndOfStreamException">The file ends too early.</exception>
    /// <exception cref="InvalidDataException">A death or body is unknown, there twice, without a fall or missing, or bytes are left over.</exception>
    public static GhoulDeathTable Read(Stream stream)
    {
        using var reader = new BinaryReader(stream);
        var table = new GhoulDeathTable();
        for (var sets = (int)reader.ReadByte(); sets > 0; sets--)
        {
            var (style, body, keys) = ((GhoulDeathStyle)reader.ReadByte(), reader.ReadByte(), (int)reader.ReadByte());
            if (!Enum.IsDefined(style) || body > 1 || keys == 0)
            {
                throw new InvalidDataException($"No such set of falls: death {(int)style}, body {body}, {keys} falls.");
            }

            if (!table._falls.TryAdd((style, body == 1), ReadFalls(reader, keys)))
            {
                throw new InvalidDataException($"The falls of death {style}, body {body} are there twice.");
            }
        }

        if (table._falls.Count != Enum.GetValues<GhoulDeathStyle>().Length * 2)
        {
            throw new InvalidDataException($"Only {table._falls.Count} sets of falls, one per death and body is needed.");
        }

        return reader.Read(new byte[1]) == 0 ? table : throw new InvalidDataException("Bytes are left over after the last fall.");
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

    private static Sample[][] ReadFalls(BinaryReader reader, int keys)
    {
        var falls = new Sample[keys][];
        for (var key = 0; key < keys; key++)
        {
            falls[key] = new Sample[Samples];
            for (var tick = 0; tick < Samples; tick++)
            {
                falls[key][tick] = ReadSample(reader);
            }
        }

        return falls;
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
