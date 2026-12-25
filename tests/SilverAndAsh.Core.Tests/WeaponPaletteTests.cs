using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests;

/// <summary>
/// Weapons use only the colours of assets/palette/waffenpalette.json (issue #1476, Art Bible "Farben" rule 10): read is
/// every texel the triangles of a weapon model cover, from the picture inside the .glb - the one the game draws. Hands
/// and sleeves do not count. A weapon that does not keep the rule yet stands in <see cref="NotYet"/> by name.
/// </summary>
public class WeaponPaletteTests
{
    private const string PalettePath = "assets/palette/waffenpalette.json";

    // Every model that shows a weapon: in the hand, lying as loot and on the card. Hands and sleeves are files of their
    // own (*_hand.glb of the melee weapons and the pistol, melee_fist.glb, fist_sleeve.glb) and are not listed.
    private static readonly string[] Weapons =
    [
        "blade_fist.glb", "blade_whole.glb",
        "pistol.glb", "pistol_drop.glb",
        "rifle.glb", "blunderbuss.glb",
        "stake_crossbow_loaded.glb", "stake_crossbow_relaxed.glb", "crossbow_drop.glb",
        "club.glb", "club_drop.glb",
        "hunters_axe.glb", "axe_drop.glb",
        "whip_rest.glb", "whip_strike.glb", "whip_drop.glb",
        "throwing_knife.glb", "throwing_knife_hand.glb",
    ];

    // Weapons made before the weapon palette, each with the share of its covered texels in other colours on 2026-12-25.
    // Nothing new goes in here; a weapon leaves the list as soon as its texture keeps the rule.
    private static readonly string[] NotYet =
    [
        "blade_fist.glb", // 100 %, #1657
        "blade_whole.glb", // 100 %, #1657
        "pistol.glb", // 11.5 %
        "pistol_drop.glb", // 11.5 %
        "stake_crossbow_loaded.glb", // 100 %, accepted as it is: bluish
        "stake_crossbow_relaxed.glb", // 100 %
        "crossbow_drop.glb", // 100 %
        "club.glb", // 100 %
        "club_drop.glb", // 100 %
        "hunters_axe.glb", // 100 %
        "axe_drop.glb", // 100 %
        "whip_rest.glb", // 100 %
        "whip_strike.glb", // 100 %
        "whip_drop.glb", // 100 %
        "throwing_knife.glb", // 100 %
        "throwing_knife_hand.glb", // 100 %
    ];

    // The hand of the silver blade is in the same part as the blade: its faces each take one point of this row of the
    // picture (HANDZEILE in design/proben/animation/klinge-ausholen-1583/skripte/hand.py).
    private const float BladeHandRow = 1f - (124f / 128f);

    public static TheoryData<string> WeaponFiles => new(Weapons);

    [Theory]
    [MemberData(nameof(WeaponFiles))]
    public void A_weapon_uses_only_the_weapon_palette_unless_it_is_named_as_not_yet(string file)
    {
        var (foreign, covered, colours) = ForeignTexels(file);

        if (NotYet.Contains(file))
        {
            Assert.True(foreign > 0, $"{file} keeps the weapon palette by now: take it off the list NotYet.");
        }
        else
        {
            Assert.True(foreign == 0, $"{file}: {100.0 * foreign / covered:0.0} % of {covered} texels are not in {PalettePath}, most often {colours}.");
        }
    }

    [Fact]
    public void Every_picture_of_every_weapon_in_the_game_is_checked()
    {
        foreach (var kind in Enum.GetValues<WeaponKind>())
        {
            var files = FilesOf(kind).ToList();

            Assert.NotEmpty(files);
            Assert.All(files, file => Assert.Contains(file, Weapons));
        }

        var loot = Directory.GetFiles(Path.GetDirectoryName(RepositoryFiles.Find("assets/models/pistol.glb"))!, "*_drop*.glb");
        Assert.All(loot, path => Assert.Contains(Path.GetFileName(path), Weapons));
        Assert.All(NotYet, file => Assert.Contains(file, Weapons));
    }

    private static IEnumerable<string> FilesOf(WeaponKind kind)
    {
        var melee = WeaponPose.MeleeModel(kind);
        string?[] files =
        [
            WeaponPicture.ModelOf(kind)?.File,
            WeaponLoot.ModelOf(kind)?.File,
            melee?.Weapon,
            melee?.StrikeWeapon,
            LongWeaponPose.Hold(kind)?.File,
            .. kind == WeaponKind.StakeCrossbow ? [StakeCrossbowPose.LoadedFile, StakeCrossbowPose.RelaxedFile] : Array.Empty<string>(),
            .. kind == WeaponKind.ThrowingKnives ? [ThrowingKnivesPose.KnifeFile, ThrowingKnivesPose.HandFile] : Array.Empty<string>(),
        ];
        return files.OfType<string>();
    }

    private static HashSet<(byte, byte, byte)> Palette()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(RepositoryFiles.Find(PalettePath)));
        return json.RootElement.GetProperty("reihen").EnumerateArray()
            .SelectMany(row => row.GetProperty("farben").EnumerateArray())
            .Select(colour => (colour[0].GetByte(), colour[1].GetByte(), colour[2].GetByte()))
            .ToHashSet();
    }

    private static (int Foreign, int Covered, string Colours) ForeignTexels(string file)
    {
        var glb = File.ReadAllBytes(RepositoryFiles.Find("assets/models/" + file));
        var jsonLength = BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(12));
        using var json = JsonDocument.Parse(glb.AsMemory(20, jsonLength));
        var root = json.RootElement;
        var binary = 20 + jsonLength + 8;
        var palette = Palette();

        var (width, height, rgba) = TestPng.Read(PictureIn(glb, root, binary));
        var covered = new HashSet<int>();
        foreach (var primitive in root.GetProperty("meshes").EnumerateArray().SelectMany(mesh => mesh.GetProperty("primitives").EnumerateArray()))
        {
            var uvs = TexCoords(glb, root, binary, primitive.GetProperty("attributes").GetProperty("TEXCOORD_0").GetInt32());
            var indices = Indices(glb, root, binary, primitive.GetProperty("indices").GetInt32());
            for (var i = 0; i < indices.Length; i += 3)
            {
                var (a, b, c) = (uvs[indices[i]], uvs[indices[i + 1]], uvs[indices[i + 2]]);
                if (file == "blade_fist.glb" && a == b && b == c && MathF.Abs(a.Y - BladeHandRow) < 1e-4f)
                {
                    continue;
                }

                var size = new Vector2(width, height);
                Cover(covered, a * size, b * size, c * size, width, height);
            }
        }

        Assert.NotEmpty(covered);
        var foreign = covered.Select(at => (rgba[at * 4], rgba[(at * 4) + 1], rgba[(at * 4) + 2])).Where(colour => !palette.Contains(colour)).ToList();
        var most = foreign.GroupBy(colour => colour).OrderByDescending(group => group.Count()).Take(12)
            .Select(group => $"{group.Key.Item1:x2}{group.Key.Item2:x2}{group.Key.Item3:x2} ({group.Count()})");
        return (foreign.Count, covered.Count, string.Join(", ", most));
    }

    // The texels whose middle lies in the triangle; a triangle too thin to hold one takes the texel at its own middle.
    private static void Cover(HashSet<int> covered, Vector2 a, Vector2 b, Vector2 c, int width, int height)
    {
        static float Side(Vector2 from, Vector2 to, Vector2 p) => ((to.X - from.X) * (p.Y - from.Y)) - ((to.Y - from.Y) * (p.X - from.X));

        var area = Side(a, b, c);
        var found = false;
        var min = Vector2.Min(a, Vector2.Min(b, c));
        var max = Vector2.Max(a, Vector2.Max(b, c));
        for (var y = (int)MathF.Floor(min.Y); y <= (int)MathF.Floor(max.Y) && MathF.Abs(area) > 1e-6f; y++)
        {
            for (var x = (int)MathF.Floor(min.X); x <= (int)MathF.Floor(max.X); x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                if (Side(a, b, p) / area >= 0f && Side(b, c, p) / area >= 0f && Side(c, a, p) / area >= 0f)
                {
                    covered.Add((Math.Clamp(y, 0, height - 1) * width) + Math.Clamp(x, 0, width - 1));
                    found = true;
                }
            }
        }

        if (!found)
        {
            var middle = (a + b + c) / 3f;
            covered.Add((Math.Clamp((int)middle.Y, 0, height - 1) * width) + Math.Clamp((int)middle.X, 0, width - 1));
        }
    }

    private static byte[] PictureIn(byte[] glb, JsonElement root, int binary)
    {
        var image = Assert.Single(root.GetProperty("images").EnumerateArray());
        var view = root.GetProperty("bufferViews")[image.GetProperty("bufferView").GetInt32()];
        return glb.AsSpan(binary + Offset(view), view.GetProperty("byteLength").GetInt32()).ToArray();
    }

    private static Vector2[] TexCoords(byte[] glb, JsonElement root, int binary, int index)
    {
        var accessor = root.GetProperty("accessors")[index];
        Assert.Equal(5126, accessor.GetProperty("componentType").GetInt32());
        var view = root.GetProperty("bufferViews")[accessor.GetProperty("bufferView").GetInt32()];
        var start = binary + Offset(view) + Offset(accessor);
        var stride = view.TryGetProperty("byteStride", out var s) ? s.GetInt32() : 8;
        var uvs = new Vector2[accessor.GetProperty("count").GetInt32()];
        for (var i = 0; i < uvs.Length; i++)
        {
            var at = glb.AsSpan(start + (i * stride));
            uvs[i] = new Vector2(BinaryPrimitives.ReadSingleLittleEndian(at), BinaryPrimitives.ReadSingleLittleEndian(at[4..]));
        }

        return uvs;
    }

    private static int[] Indices(byte[] glb, JsonElement root, int binary, int index)
    {
        var accessor = root.GetProperty("accessors")[index];
        var view = root.GetProperty("bufferViews")[accessor.GetProperty("bufferView").GetInt32()];
        var start = binary + Offset(view) + Offset(accessor);
        var wide = accessor.GetProperty("componentType").GetInt32() == 5125;
        var indices = new int[accessor.GetProperty("count").GetInt32()];
        for (var i = 0; i < indices.Length; i++)
        {
            var at = glb.AsSpan(start + (i * (wide ? 4 : 2)));
            indices[i] = wide ? (int)BinaryPrimitives.ReadUInt32LittleEndian(at) : BinaryPrimitives.ReadUInt16LittleEndian(at);
        }

        return indices;
    }

    private static int Offset(JsonElement element) => element.TryGetProperty("byteOffset", out var at) ? at.GetInt32() : 0;
}
