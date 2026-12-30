using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The pictures a teleporter wears while it opens or closes (issue #1808): for every stage of
/// <see cref="TeleporterOpenings"/> between two of its models one texture, put together texel by texel from the textures
/// of the three models by <see cref="TeleporterOpeningLook"/> - on the geometry of the found one, which the one in use
/// shares corner for corner. All are made when the models are loaded: a texture made in the middle of a frame left the
/// mirror white for a picture.
/// </summary>
internal sealed class TeleporterStagePictures : IDisposable
{
    // "Eisen" 7 and 6 of assets/palette/hauptpalette.json: the edge of the opening way, as bright as its door.
    private static readonly Color Edge = new(198, 205, 210, 255);
    private static readonly Color EdgeSoft = new(163, 175, 187, 255);

    private readonly int _width;
    private readonly int _height;
    private readonly byte[] _blind;
    private readonly byte[] _clear;
    private readonly byte[] _way;
    private readonly Texel[] _texels;
    private readonly Texture2D[] _made = new Texture2D[TeleporterOpenings.Open + 1];

    private TeleporterStagePictures(int width, int height, byte[] blind, byte[] clear, byte[] way, Texel[] texels)
    {
        (_width, _height) = (width, height);
        (_blind, _clear, _way, _texels) = (blind, clear, way, texels);
    }

    private enum Surface
    {
        None,
        Stone,
        Glass,
    }

    // What a texel lies on. Height and Order: see TeleporterOpeningLook.Glass. BlindToo: the dormant model has the same
    // triangle at this place of its texture (its bowls hold ash and differ).
    private readonly record struct Texel(Surface On, float Height, float Order, bool BlindToo);

    // A texel of the glass before height and order are put as shares.
    private readonly record struct OnMirror(int Index, float Up, float Order, float Stretch);

    /// <summary>The pictures for these three models, or null if their textures do not fit together.</summary>
    public static TeleporterStagePictures? Make(TexturedModel blind, TexturedModel clear, TexturedModel way)
    {
        var body = IndexOf(TeleporterLook.Body);
        var crystal = IndexOf(TeleporterLook.Crystal);
        var texture = clear.Surface(body).Texture;
        var (width, height) = (texture.Width, texture.Height);
        var others = new[] { blind.Surface(body).Texture, way.Surface(body).Texture };
        if (others.Any(other => other.Width != width || other.Height != height))
        {
            return null;
        }

        var texels = new Texel[width * height];
        var glass = new List<OnMirror>();

        var (positions, indices) = clear.Geometry(body);
        var texCoords = clear.Surface(body).TexCoords;
        var (blindPositions, blindIndices) = blind.Geometry(body);
        var blindTexCoords = blind.Surface(body).TexCoords;
        for (var first = 0; first < indices.Count; first += 3)
        {
            var same = blindIndices.Count == indices.Count && Enumerable.Range(first, 3).All(i =>
                Vector3.Distance(positions[indices[i]], blindPositions[blindIndices[i]]) < 0.001f
                && Vector2.Distance(texCoords[indices[i]], blindTexCoords[blindIndices[i]]) < 0.0001f);
            Cover(width, height, texCoords, indices, first, (index, _) => texels[index] = new Texel(Surface.Stone, 0f, 0f, same));
        }

        (positions, indices) = clear.Geometry(crystal);
        texCoords = clear.Surface(crystal).TexCoords;
        var pivot = clear.Rig.Pivots[crystal];
        for (var first = 0; first < indices.Count; first += 3)
        {
            var corner = first;
            Cover(width, height, texCoords, indices, first, (index, weights) =>
            {
                var point = pivot
                    + (positions[indices[corner]] * weights.X)
                    + (positions[indices[corner + 1]] * weights.Y)
                    + (positions[indices[corner + 2]] * weights.Z);
                var (across, up, stretch) = TeleporterOpeningLook.OnGlass(point);
                glass.Add(new OnMirror(index, up, TeleporterOpeningLook.ArchOrder(across, up, stretch), stretch));
            });
        }

        // Heights from the foot of the glass to the highest tip; each size of mirror opens fully in the same time.
        var (foot, tip) = (glass.Min(texel => texel.Up), glass.Max(texel => texel.Up));
        var farthest = glass.GroupBy(texel => texel.Stretch).ToDictionary(group => group.Key, group => group.Max(texel => texel.Order));
        foreach (var texel in glass)
        {
            texels[texel.Index] = new Texel(Surface.Glass, (texel.Up - foot) / (tip - foot), texel.Order / farthest[texel.Stretch], true);
        }

        Spread(texels, width, height);
        var pictures = new TeleporterStagePictures(width, height, Pixels(others[0]), Pixels(texture), Pixels(others[1]), texels);
        for (var stage = 1; stage < TeleporterOpenings.Open; stage++)
        {
            // At Clear the teleporter shows the model of a found one itself.
            if (stage != TeleporterOpenings.Clear)
            {
                pictures._made[stage] = pictures.Compose(stage);
            }
        }

        return pictures;
    }

    /// <summary>
    /// The texture of <paramref name="stage"/>, one between 0 and <see cref="TeleporterOpenings.Open"/> that no model shows
    /// itself (not <see cref="TeleporterOpenings.Clear"/>).
    /// </summary>
    public Texture2D For(int stage) => _made[stage];

    public void Dispose()
    {
        foreach (var texture in _made.Where(texture => texture.Id != 0))
        {
            Raylib.UnloadTexture(texture);
        }
    }

    private Texture2D Compose(int stage)
    {
        var colours = new Color[_texels.Length];
        for (var index = 0; index < colours.Length; index++)
        {
            var texel = _texels[index];
            var dot = TeleporterOpeningLook.Dot(index % _width, index / _width);
            var shows = texel.On switch
            {
                Surface.Stone => TeleporterOpeningLook.Stone(stage, dot),
                Surface.Glass => TeleporterOpeningLook.Glass(stage, texel.Height, texel.Order, dot),
                _ => TeleporterTexel.Clear,
            };
            colours[index] = shows switch
            {
                TeleporterTexel.Blind when texel.BlindToo => At(_blind, index),
                TeleporterTexel.Way => At(_way, index),
                TeleporterTexel.Edge => Edge,
                TeleporterTexel.EdgeSoft => EdgeSoft,
                _ => At(_clear, index),
            };
        }

        var image = Raylib.GenImageColor(_width, _height, Color.Black);
        var texture = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        Raylib.UpdateTexture(texture, colours);
        Raylib.SetTextureFilter(texture, TextureFilter.Point);
        return texture;
    }

    private static Color At(byte[] pixels, int index) =>
        new(pixels[index * 4], pixels[(index * 4) + 1], pixels[(index * 4) + 2], pixels[(index * 4) + 3]);

    private static byte[] Pixels(Texture2D texture)
    {
        var image = Raylib.LoadImageFromTexture(texture);
        try
        {
            return ImagePixels.Rgba(image);
        }
        finally
        {
            Raylib.UnloadImage(image);
        }
    }

    // The models were loaded with the parts of TeleporterLook, so this is their order.
    private static int IndexOf(string name) => TeleporterLook.Parts.Select(part => part.Name).ToList().IndexOf(name);

    // Calls back for every texel whose middle lies in the triangle starting at index `first`, with its weights there.
    private static void Cover(
        int width, int height, IReadOnlyList<Vector2> texCoords, IReadOnlyList<ushort> indices, int first, Action<int, Vector3> covered)
    {
        var size = new Vector2(width, height);
        var (a, b, c) = (texCoords[indices[first]] * size, texCoords[indices[first + 1]] * size, texCoords[indices[first + 2]] * size);
        var area = ((b.Y - c.Y) * (a.X - c.X)) + ((c.X - b.X) * (a.Y - c.Y));
        if (MathF.Abs(area) < 1e-6f)
        {
            return;
        }

        var low = Vector2.Max(Vector2.Min(a, Vector2.Min(b, c)), Vector2.Zero);
        var high = Vector2.Min(Vector2.Max(a, Vector2.Max(b, c)), size - Vector2.One);
        for (var y = (int)low.Y; y <= (int)high.Y; y++)
        {
            for (var x = (int)low.X; x <= (int)high.X; x++)
            {
                var (dx, dy) = (x + 0.5f - c.X, y + 0.5f - c.Y);
                var one = (((b.Y - c.Y) * dx) + ((c.X - b.X) * dy)) / area;
                var two = (((c.Y - a.Y) * dx) + ((a.X - c.X) * dy)) / area;
                var three = 1f - one - two;
                if (MathF.Min(one, MathF.Min(two, three)) >= -0.001f)
                {
                    covered((y * width) + x, new Vector3(one, two, three));
                }
            }
        }
    }

    // The graphics card may pick a texel just outside a triangle at its edge: two rings round every island take over
    // what their neighbour is.
    private static void Spread(Texel[] texels, int width, int height)
    {
        for (var pass = 0; pass < 2; pass++)
        {
            var before = (Texel[])texels.Clone();
            for (var index = 0; index < texels.Length; index++)
            {
                if (before[index].On != Surface.None)
                {
                    continue;
                }

                var (x, y) = (index % width, index / width);
                foreach (var (nx, ny) in (ReadOnlySpan<(int, int)>)[(x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)])
                {
                    if (nx >= 0 && nx < width && ny >= 0 && ny < height && before[(ny * width) + nx].On != Surface.None)
                    {
                        texels[index] = before[(ny * width) + nx];
                        break;
                    }
                }
            }
        }
    }
}
