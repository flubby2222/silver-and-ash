using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace SilverAndAsh.Core.Tests;

/// <summary>
/// The new textures of rifle, blunderbuss and stake crossbow (issue #1476): the colours the human accepted for weapons
/// are known to tools/models/textur_pruefen.py, but only when it is told that it looks at a weapon; and the picture
/// inside each .glb - the one the game draws - is the picture in assets/models.
/// </summary>
public class WeaponTextureTests
{
    [Theory]
    [InlineData("rifle")]
    [InlineData("blunderbuss")]
    public void A_long_weapons_texture_uses_weapon_colours_which_count_for_weapons_only(string name)
    {
        var picture = RepositoryFiles.Find($"assets/models/{name}.png");

        var asWeapon = Check(picture, "--groesse", "128", "--waffe");
        var asAnything = Check(picture, "--groesse", "128");

        Assert.True(asWeapon.ExitCode == 0, asWeapon.Output);
        Assert.True(asAnything.ExitCode == 1, asAnything.Output);
        Assert.Contains("ausserhalb der Palette", asAnything.Output);
    }

    [Theory]
    [InlineData("Rifle")]
    [InlineData("Blunderbuss")]
    [InlineData("StakeCrossbow")]
    public void A_weapon_card_passes_the_checker_as_a_card_which_lets_the_outline_and_the_clear_ground_through(string name)
    {
        var card = RepositoryFiles.Find($"assets/hud/karten/{name}.png");

        var asCard = Check(card, "--karte");
        var asWeapon = Check(card, "--waffe");

        Assert.True(asCard.ExitCode == 0, asCard.Output);
        Assert.True(asWeapon.ExitCode == 1, asWeapon.Output);
    }

    [Fact]
    public void A_colour_of_neither_palette_nor_weapon_rows_fails_for_a_weapon_too()
    {
        var folder = Directory.CreateTempSubdirectory("silverash-texture-test-").FullName;
        try
        {
            var picture = Path.Combine(folder, "two_colours.png");

            // Brass of the weapon rows beside a green that no row has.
            WritePng(picture, [154, 120, 71, 0, 255, 0]);
            var result = Check(picture, "--waffe");

            Assert.True(result.ExitCode == 1, result.Output);
            Assert.Contains("1 Farben ausserhalb der Palette: (0, 255, 0)", result.Output);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("rifle", "rifle")]
    [InlineData("blunderbuss", "blunderbuss")]
    [InlineData("stake_crossbow_loaded", "stake_crossbow")]
    [InlineData("stake_crossbow_relaxed", "stake_crossbow")]
    public void The_picture_inside_a_weapon_model_is_the_picture_beside_it(string model, string picture)
    {
        var glb = File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{model}.glb"));
        var expected = File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{picture}.png"));

        Assert.Equal(expected, EmbeddedPicture(glb));
    }

    private static byte[] EmbeddedPicture(byte[] glb)
    {
        var jsonLength = BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(12));
        using var json = JsonDocument.Parse(glb.AsMemory(20, jsonLength));
        var root = json.RootElement;
        var image = Assert.Single(root.GetProperty("images").EnumerateArray());
        var view = root.GetProperty("bufferViews")[image.GetProperty("bufferView").GetInt32()];
        var offset = view.TryGetProperty("byteOffset", out var at) ? at.GetInt32() : 0;
        var binary = 20 + jsonLength + 8;
        return glb.AsSpan(binary + offset, view.GetProperty("byteLength").GetInt32()).ToArray();
    }

    // One row of RGB pixels. The checker does not read the chunk checksums, so they stay zero.
    private static void WritePng(string path, byte[] rgb)
    {
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, rgb.Length / 3);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), 1);
        header[8] = 8;
        header[9] = 2;

        using var packed = new MemoryStream();
        using (var zlib = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.WriteByte(0);
            zlib.Write(rgb);
        }

        using var file = File.Create(path);
        file.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        foreach (var (type, data) in new[] { ("IHDR", header), ("IDAT", packed.ToArray()), ("IEND", Array.Empty<byte>()) })
        {
            var length = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
            file.Write(length);
            file.Write(Encoding.ASCII.GetBytes(type));
            file.Write(data);
            file.Write(new byte[4]);
        }
    }

    private static (int ExitCode, string Output) Check(string picture, params string[] options)
    {
        var script = RepositoryFiles.Find("tools/models/textur_pruefen.py");
        var start = new ProcessStartInfo(OperatingSystem.IsWindows() ? "python" : "python3")
        {
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        start.Environment["PYTHONIOENCODING"] = "utf-8";
        start.ArgumentList.Add(script);
        start.ArgumentList.Add(picture);
        foreach (var option in options)
        {
            start.ArgumentList.Add(option);
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        Assert.True(process.WaitForExit(TimeSpan.FromMinutes(1)), "textur_pruefen.py did not finish within a minute.");
        return (process.ExitCode, output.Result);
    }
}
