using System.Text;
using System.Text.Json;

namespace SilverAndAsh.Core.Discovery;

/// <summary>
/// Reads and writes <see cref="DiscoveredPieces"/> as a small JSON file next to <c>settings.json</c> (issue #1312), like
/// <see cref="SettingsFile"/> it never stops the game: a missing or broken file gives an empty list, an entry that is not a text
/// is skipped, a name this version does not know stays in the list. Writing goes to a second file first and replaces the
/// old one only when that is whole, so a failed write leaves the good file as it was.
/// </summary>
public static class DiscoveredPiecesFile
{
    private const string PiecesName = "pieces";
    private const string VersionName = "version";
    private const int Version = 1;

    /// <summary>The list in the file at <paramref name="path"/>, or an empty one if there is none or it cannot be read.</summary>
    public static DiscoveredPieces Load(string path)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !TryGetPieces(document.RootElement, out var pieces))
            {
                return new DiscoveredPieces();
            }

            return new DiscoveredPieces(pieces.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.String)
                .Select(entry => entry.GetString()!)
                .Where(name => name.Length > 0));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new DiscoveredPieces();
        }
    }

    /// <summary>
    /// Writes <paramref name="pieces"/> to <paramref name="path"/> (creating the folder if needed): alongside first, then
    /// replacing the old file. False if that was not possible - the game goes on, the list just is not kept this time.
    /// </summary>
    public static bool Save(DiscoveredPieces pieces, string path)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        var beside = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(beside, ToJson(pieces), Encoding.UTF8);
            if (File.Exists(path))
            {
                File.Replace(beside, path, null);
            }
            else
            {
                File.Move(beside, path);
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            TryDelete(beside);
            return false;
        }
    }

    private static bool TryGetPieces(JsonElement root, out JsonElement pieces)
    {
        foreach (var entry in root.EnumerateObject())
        {
            if (string.Equals(entry.Name, PiecesName, StringComparison.OrdinalIgnoreCase) && entry.Value.ValueKind == JsonValueKind.Array)
            {
                pieces = entry.Value;
                return true;
            }
        }

        pieces = default;
        return false;
    }

    private static string ToJson(DiscoveredPieces pieces)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber(VersionName, Version);
            writer.WriteStartArray(PiecesName);
            foreach (var name in pieces.Names)
            {
                writer.WriteStringValue(name);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Nothing more to do: the leftover is overwritten by the next write.
        }
    }
}
