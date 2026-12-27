using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the models and flames of a level's fixed fittings (issue #1585, <see cref="PlacedFittings.Models"/>). None of the
/// models ever moves, so they go to the graphics card once per level, like the level itself (<see cref="LevelRenderer"/>):
/// one mesh for each picture, with the brightness of every corner in its colour. Only the flames are worked out anew in
/// each frame. Niches and pillars of the fittings go the same way: their own views only say where they stand. Wall pieces
/// (tiles) are drawn by their own view.
/// </summary>
internal sealed class RoomFittingsView : IDisposable
{
    // Parts of this name shine themselves: embers and flames.
    private const string Shining = "coals";

    private readonly string _directory;
    private readonly FileLog? _log;
    private readonly Shader _shader;
    private readonly Dictionary<(string Name, bool IsStone), TexturedModel?> _models = [];
    private readonly List<Batch> _batches = [];
    private readonly List<Flames> _flames = [];

    /// <param name="directory">The folder of the models.</param>
    /// <param name="shader">The shader of the level. The view uses it but does not own it.</param>
    /// <param name="log">Where missing or broken models are noted; the rest of the fittings is drawn without them.</param>
    public RoomFittingsView(string directory, Shader shader, FileLog? log)
    {
        _directory = directory;
        _shader = shader;
        _log = log;
    }

    /// <summary>
    /// Draws <paramref name="fittings"/> from now on; the old meshes are freed. <paramref name="inTheWalls"/>: their niches
    /// and pillars, as the views of those would draw them. <paramref name="fileOf"/>: the file each model is drawn from
    /// (<see cref="MasonryLook.FileOf"/>). Needs the window.
    /// </summary>
    public void Rebuild(PlacedFittings fittings, Func<FittedModel, string> fileOf, IEnumerable<StillPiece> inTheWalls)
    {
        Unload();
        foreach (var (model, number) in fittings.Models.Select((model, number) => (model, number)).Where(each => each.model.Kind == FittedModelKind.Flame))
        {
            if (Model(model, fileOf(model)) is { } flames)
            {
                _flames.Add(new Flames(flames, model, number));
            }
        }

        // Stone apart from things: the layers on the stone (moss, earth, soot, water) leave things alone.
        var pieces = fittings.Models
            .Where(model => model.Kind != FittedModelKind.Flame)
            .Select(piece => (Piece: piece, Model: Model(piece, fileOf(piece))))
            .Where(each => each.Model is not null)
            .SelectMany(each => each.Model!.Rig.Names.Select((_, part) => Piece.Of(each.Piece, each.Model!, part)))
            .Concat(inTheWalls.Select(piece => new Piece(piece, IsStone: true, IsMirrored: false)));
        foreach (var group in pieces.GroupBy(piece => (piece.Texture.Id, piece.IsStone)))
        {
            _batches.AddRange(Batch.Build([.. group], group.Key.IsStone, _shader));
        }
    }

    /// <summary>Draws the stone of the fittings, as far as <paramref name="view"/> may see it. Call outside of BeginFigures, like the level.</summary>
    public void DrawStone(ViewCone view) => Draw(view, isStone: true);

    /// <summary>Draws the things that stand about, as far as <paramref name="view"/> may see them. Call outside of BeginFigures.</summary>
    public void DrawProps(ViewCone view) => Draw(view, isStone: false);

    private void Draw(ViewCone view, bool isStone)
    {
        foreach (var batch in _batches.Where(batch => batch.IsStone == isStone && view.MaySee(batch.Middle, batch.Radius)))
        {
            Raylib.DrawModel(batch.Model, Vector3.Zero, 1f, Color.White);
        }
    }

    /// <summary>Draws the flames as they stand at <paramref name="tick"/>. Call between BeginFigures and EndFigures.</summary>
    public void DrawFlames(ViewCone view, long tick)
    {
        foreach (var flames in _flames.Where(flames => view.MaySee(flames.Placed.Position, Flames.Reach)))
        {
            flames.Draw(tick);
        }
    }

    public void Dispose()
    {
        Unload();
        foreach (var model in _models.Values)
        {
            model?.Dispose();
        }
    }

    // Each model once, all parts of its file - as stone (FittedModelKind.Stone), which carries moss, earth, soot and water,
    // and as a thing apart, which stays clean.
    private TexturedModel? Model(FittedModel placed, string file)
    {
        var key = (file, IsStone: placed.Kind == FittedModelKind.Stone);
        if (!_models.TryGetValue(key, out var model))
        {
            var path = Path.Combine(_directory, $"{file}.glb");
            _models[key] = model = PartsOf(path) is { } parts ? TexturedModel.TryLoad(path, parts, _log, stone: key.IsStone) : null;
        }

        return model;
    }

    private List<RigPart>? PartsOf(string path)
    {
        try
        {
            return [.. GlbScene.Read(File.ReadAllBytes(path)).Select(part => new RigPart(part.Name, null))];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _log?.Warning($"Model '{path}' could not be read ({exception.Message}) - it is not drawn.");
            return null;
        }
    }

    private void Unload()
    {
        foreach (var batch in _batches)
        {
            Raylib.UnloadModel(batch.Model);
        }

        _batches.Clear();
        _flames.Clear();
    }

    // One part of one model where it stands. Mirrored: its frame turns it inside out.
    private sealed record Piece(StillPiece Still, bool IsStone, bool IsMirrored)
    {
        public TexturedModel Model => Still.Model;

        public int Part => Still.Part;

        public Texture2D Texture => Model.Surface(Part).Texture;

        public bool Shines => Model.Rig.Names[Part] == Shining;

        public static Piece Of(FittedModel placed, TexturedModel model, int part) => new(
            new StillPiece(model, part, Matrix4x4.CreateTranslation(model.Rig.Pivots[part]) * placed.Placement),
            placed.Kind == FittedModelKind.Stone,
            placed.IsMirrored);
    }

    // Pieces with the same picture as one mesh in world space, and the sphere round it.
    private sealed record Batch(Model Model, bool IsStone, Vector3 Middle, float Radius)
    {
        // As many meshes as it takes: one holds as many corners as its indices can name.
        public static IEnumerable<Batch> Build(IReadOnlyList<Piece> pieces, bool isStone, Shader shader)
        {
            var waiting = new List<Piece>();
            var corners = 0;
            foreach (var piece in pieces)
            {
                var count = piece.Model.CornerCount(piece.Part);
                if (corners + count > ushort.MaxValue)
                {
                    yield return Upload(waiting, isStone, shader);
                    waiting.Clear();
                    corners = 0;
                }

                waiting.Add(piece);
                corners += count;
            }

            yield return Upload(waiting, isStone, shader);
        }

        private static Batch Upload(List<Piece> pieces, bool isStone, Shader shader)
        {
            var mesh = new Mesh(
                pieces.Sum(piece => piece.Model.CornerCount(piece.Part)), pieces.Sum(piece => piece.Model.Geometry(piece.Part).Indices.Count / 3));
            mesh.AllocVertices();
            mesh.AllocNormals();
            mesh.AllocTexCoords();
            mesh.AllocColors();
            mesh.AllocIndices();
            var (corner, index) = (0, 0);
            foreach (var piece in pieces)
            {
                Fill(piece, mesh, ref corner, ref index);
            }

            var bounds = Raylib.GetMeshBoundingBox(mesh);
            Raylib.UploadMesh(ref mesh, false);
            var model = Raylib.LoadModelFromMesh(mesh);
            ref var material = ref model.MaterialsAsSpan()[0];
            material.Shader = shader;
            Raylib.SetMaterialTexture(ref material, MaterialMapIndex.Albedo, pieces[0].Texture);
            return new Batch(model, isStone, (bounds.Min + bounds.Max) / 2f, Vector3.Distance(bounds.Min, bounds.Max) / 2f);
        }

        private static void Fill(Piece piece, Mesh mesh, ref int corner, ref int index)
        {
            var first = corner;
            var frame = piece.Still.Frame;
            var (normals, texCoords, _) = piece.Model.Surface(piece.Part);
            var (positions, indices) = piece.Model.Geometry(piece.Part);
            for (var i = 0; i < positions.Count; i++, corner++)
            {
                var normal = Vector3.TransformNormal(normals[i], frame);
                var brightness = piece.Shines ? 1f : TexturedModel.BrightnessOf(normal);
                var level = (byte)Math.Clamp(MathF.Round(brightness * 255f), 0f, 255f);
                mesh.VerticesAs<Vector3>()[corner] = Vector3.Transform(positions[i], frame);
                mesh.NormalsAs<Vector3>()[corner] = normal;
                mesh.TexCoordsAs<Vector2>()[corner] = texCoords[i];
                mesh.ColorsAs<Color>()[corner] = new Color(level, level, level, (byte)255);
            }

            // A mirrored triangle runs the other way round and would show its back.
            var (second, third) = piece.IsMirrored ? (2, 1) : (1, 2);
            for (var t = 0; t < indices.Count; t += 3, index += 3)
            {
                mesh.IndicesAs<ushort>()[index] = (ushort)(first + indices[t]);
                mesh.IndicesAs<ushort>()[index + 1] = (ushort)(first + indices[t + second]);
                mesh.IndicesAs<ushort>()[index + 2] = (ushort)(first + indices[t + third]);
            }
        }
    }

    // The flames of one placed model, each on its own foot.
    private sealed class Flames(TexturedModel model, FittedModel placed, int number)
    {
        // A sphere this wide round the foot of the model holds every flame there is, in metres.
        public const float Reach = 2f;

        private const int PhaseStep = 37;

        private readonly IReadOnlyList<(Vector3 Foot, IReadOnlyList<int> Triangles)> _single =
            FlameMotion.Split(model.Geometry(0).Positions, model.Geometry(0).Indices);

        public FittedModel Placed => placed;

        public void Draw(long tick)
        {
            var frame = Matrix4x4.CreateTranslation(model.Rig.Pivots[0]) * placed.Placement;
            for (var flame = 0; flame < _single.Count; flame++)
            {
                var (foot, triangles) = _single[flame];
                model.DrawTriangles(0, triangles, FlameMotion.At(flame, foot, tick, number * PhaseStep) * frame, placed.IsMirrored);
            }
        }
    }
}
