using System.Numerics;
using System.Text;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The death of the crypt warden (issue #1546, accepted probe #1264, version B of round 2: down on his heels, hanging on
/// his staff), worked out beforehand by tools/models/warden_death.py and read from a file: a sample every tick with the
/// place of the pivot and the turn of each of the 18 parts. After the last sample he holds still.
/// </summary>
public sealed class CryptWardenDeathTable : IWardenFall
{
    /// <summary>Name of the file next to the models.</summary>
    public const string FileName = "warden_death.bin";

    private const string Magic = "WDT1";

    private readonly (Vector3 Place, Quaternion Turn)[][] _samples;

    private CryptWardenDeathTable((Vector3 Place, Quaternion Turn)[][] samples) => _samples = samples;

    /// <summary>How many samples there are, one per tick; sample 0 is the warden at rest.</summary>
    public int Samples => _samples.Length;

    /// <summary>
    /// Loads the table at <paramref name="path"/> (assets/models/warden_death.bin). Missing or broken - or not the file of
    /// the checksum list next to it - it writes a warning to the log and returns null; a dead warden then vanishes at once.
    /// </summary>
    public static CryptWardenDeathTable? TryLoad(string path, FileLog? log)
    {
        ArgumentNullException.ThrowIfNull(path);
        try
        {
            var list = Path.Combine(Path.GetDirectoryName(path) ?? ".", ModelChecksums.FileName);
            if (ModelChecksums.Parse(File.ReadAllText(list)).Check(path) is { } mismatch)
            {
                log?.Warning($"Crypt warden death '{path}': {mismatch} - a dead warden vanishes.");
                return null;
            }

            using var file = new MemoryStream(File.ReadAllBytes(path));
            var table = Read(file);
            log?.Info($"Crypt warden death '{path}' matches the checksum list: {table.Samples} ticks.");
            return table;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            log?.Warning($"Crypt warden death '{path}' could not be read ({exception.Message}) - a dead warden vanishes.");
            return null;
        }
    }

    /// <summary>Reads the table from the start of <paramref name="stream"/> to its end.</summary>
    /// <exception cref="EndOfStreamException">The file ends too early.</exception>
    /// <exception cref="InvalidDataException">Not this format, other parts than the warden's, no sample, or bytes are left over.</exception>
    public static CryptWardenDeathTable Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, Encoding.ASCII);
        if (new string(reader.ReadChars(Magic.Length)) != Magic)
        {
            throw new InvalidDataException("Not a table of the warden's death.");
        }

        var (parts, count) = (reader.ReadInt32(), reader.ReadInt32());
        if (parts != CryptWardenLook.Parts.Count || count is < 1 or > 10_000)
        {
            throw new InvalidDataException($"{parts} parts and {count} ticks do not fit the warden.");
        }

        foreach (var part in CryptWardenLook.Parts)
        {
            var name = new string(reader.ReadChars(reader.ReadByte()));
            if (name != part.Name)
            {
                throw new InvalidDataException($"Part '{name}' where '{part.Name}' belongs.");
            }
        }

        var samples = new (Vector3, Quaternion)[count][];
        for (var tick = 0; tick < count; tick++)
        {
            samples[tick] = new (Vector3, Quaternion)[parts];
            for (var part = 0; part < parts; part++)
            {
                var place = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                var turn = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                samples[tick][part] = (place, turn);
            }
        }

        return reader.Read(new byte[1]) == 0
            ? new CryptWardenDeathTable(samples)
            : throw new InvalidDataException("Bytes are left over after the last tick.");
    }

    /// <summary>
    /// The frames of the parts <paramref name="ticks"/> ticks after death (between two samples: blended), in the order of
    /// <see cref="CryptWardenLook.Parts"/>: corner relative to its pivot -> figure space (the floor at the origin, looking
    /// along +Z), as <see cref="CryptWardenSwing.Pose"/> gives them.
    /// </summary>
    public void Frames(float ticks, Span<Matrix4x4> frames)
    {
        if (frames.Length != CryptWardenLook.Parts.Count)
        {
            throw new ArgumentException($"The warden has {CryptWardenLook.Parts.Count} parts.", nameof(frames));
        }

        var at = Math.Clamp(ticks, 0f, Samples - 1);
        var before = (int)at;
        var after = Math.Min(before + 1, Samples - 1);
        for (var part = 0; part < frames.Length; part++)
        {
            var (from, to) = (_samples[before][part], _samples[after][part]);
            var frame = Matrix4x4.CreateFromQuaternion(Quaternion.Slerp(from.Turn, to.Turn, at - before));
            frame.Translation = Vector3.Lerp(from.Place, to.Place, at - before);
            frames[part] = frame;
        }
    }
}
