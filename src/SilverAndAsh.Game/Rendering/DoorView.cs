using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The doors. The designer's models (assets/models/door_*.glb, issue #245, see <see cref="DoorPose"/>): a wooden double
/// door, a locked door with one iron-bound leaf and a padlock, a boss door with two heavy leaves, and the fine cracks of a
/// cracked wall. Only the stone frame stands (issue #303, see <see cref="DoorFrameLook"/>: each face of the frame from the
/// file of the wall variant of the room it faces); the leaves - with their share of the head panel, issue #429 - swing open away from the player
/// who opened the door - an iron one always into the room behind it (<see cref="DoorPose.OpensOneWay"/>) -, as far as <see cref="Door.OpenFraction"/> says, starting and stopping slowly. The padlock is
/// gone once the door is unlocked. A cracked wall is drawn as wall by the level itself; here it gets its plates (issue
/// #246, see <see cref="CrackedWallLook"/>): on each face the wall texture of that face's variant with the cracks painted
/// in, and a little debris at its foot - and once broken nothing. If a plate cannot be loaded, the fine lines of
/// door_cracked.glb stand in, and without those the placeholder (<see cref="CrackedWallLook.Choose"/>).
/// <para>
/// A kind whose model - or whose frame, in the variant of a face and in variant A - is missing or broken gets the placeholder: a closed door fills its whole doorway cell (exactly what
/// blocks you), an open one is gone. Wooden doors are brown planks with dark bands; the boss door is almost black with
/// bone-white skulls and a red glow; a locked door is dark iron with rivets and a brass padlock on both faces; the
/// cracks are a few dark lines. A barred door shows iron bars on both faces of the doorway, with or without a model -
/// unless it has a portcullis (issue #558) and <see cref="PortcullisView"/> draws that, and never the boss door, whose
/// leaves bar it (<see cref="GratePose.DrawsPlaceholderBars"/>).
/// </para>
/// <para>
/// The boss door is the boss portal (issue #568): one 6 m high pointed arch with two 1 m leaves across both cells of the
/// door, drawn once in their middle (<see cref="DoorFrameLook.CellsWide"/>). A boss door of one cell has no room for it
/// and gets the placeholder.
/// </para>
/// </summary>
internal sealed class DoorView : IDisposable
{
    private static readonly Color Wood = new(104, 70, 42, 255);
    private static readonly Color Band = new(48, 40, 36, 255);
    private static readonly Color BossDoor = new(38, 22, 24, 255);
    private static readonly Color Bone = new(214, 204, 180, 255);
    private static readonly Color RedGlow = new(200, 30, 30, 255);
    private static readonly Color Iron = new(70, 72, 80, 255);
    private static readonly Color DarkIron = new(52, 54, 60, 255);
    private static readonly Color Rivet = new(96, 98, 108, 255);
    private static readonly Color Brass = new(176, 140, 72, 255);
    private static readonly Color Crack = new(30, 26, 30, 255);

    // Room for the parts of the largest model (the cracked wall: two plates, two heaps of debris, a chunk).
    private const int MostParts = 5;

    // Every door model, open leaves and arena grate included, lies within its doorway's width, from its floor to its
    // ceiling, and at most 0.3 m in front of the wall on either face (the plates of the door frames 1/8 m, the buttresses
    // of the boss portal, issue #568, 0.3 m). Its farthest corner from the middle of the box at half height: 2.31 m for a
    // door of one cell, 3.83 m for the boss portal. A little more, for safety.
    private const float OutOfWall = 0.3f;
    private const float Safety = 0.2f;

    private static readonly int PanelFront = Index(CrackedWallLook.PanelFront);
    private static readonly int PanelBack = Index(CrackedWallLook.PanelBack);
    private static readonly int DebrisFront = Index(CrackedWallLook.DebrisFront);
    private static readonly int DebrisBack = Index(CrackedWallLook.DebrisBack);
    private static readonly int ChunkPart = Index(CrackedWallLook.Chunk);
    private static readonly int FrameFront = FrameIndex(DoorFrameLook.Front);
    private static readonly int FrameBack = FrameIndex(DoorFrameLook.Back);

    private readonly Dictionary<DoorKind, TexturedModel> _models;
    private readonly Dictionary<TextureVariant, TexturedModel> _crackedWalls;
    private readonly WallVariantModels<DoorKind> _doorFrames;
    private readonly Matrix4x4[] _turns = new Matrix4x4[MostParts];
    private readonly Matrix4x4[] _frames = new Matrix4x4[MostParts];

    private DoorView(
        Dictionary<DoorKind, TexturedModel> models,
        Dictionary<TextureVariant, TexturedModel> crackedWalls,
        WallVariantModels<DoorKind> doorFrames)
    {
        _models = models;
        _crackedWalls = crackedWalls;
        _doorFrames = doorFrames;
    }

    /// <summary>
    /// Loads one model per model kind (<see cref="DoorPose.ModelKind"/>) from <paramref name="directory"/>, and the cracked
    /// wall and the door frame of every wall variant (<see cref="CrackedWallLook.FileName"/>,
    /// <see cref="DoorFrameLook.FileName"/>). A missing or broken one: a warning in the log
    /// and the fallback for it. Needs the window.
    /// </summary>
    public static DoorView Load(string directory, FileLog? log)
    {
        var models = new Dictionary<DoorKind, TexturedModel>();
        var modelKinds = Enum.GetValues<DoorKind>().Select(DoorPose.ModelKind).Distinct().ToList();
        foreach (var kind in modelKinds)
        {
            var path = Path.Combine(directory, DoorPose.FileName(kind));
            if (TexturedModel.TryLoad(path, DoorPose.Parts(kind), log) is { } model)
            {
                models[kind] = model;
            }
        }

        var crackedWalls = new Dictionary<TextureVariant, TexturedModel>();
        foreach (var variant in SurfaceVariants.VariantsOf(SurfaceKind.Wall))
        {
            var path = Path.Combine(directory, CrackedWallLook.FileName(variant));
            if (TexturedModel.TryLoad(path, CrackedWallLook.Parts, log) is { } model)
            {
                crackedWalls[variant] = model;
            }
        }

        var doorFrames = WallVariantModels<DoorKind>.Load(
            directory, modelKinds.Where(DoorFrameLook.HasFrame), DoorFrameLook.FileName, _ => DoorFrameLook.Parts, log);
        return new DoorView(models, crackedWalls, doorFrames);
    }

    /// <summary>
    /// Draws one stone of the cracked wall of <paramref name="variant"/> (the chunk of <see cref="CrackedWallLook"/>,
    /// about <see cref="CrackedWallLook.ChunkSize"/> around its origin) at <paramref name="frame"/>, <paramref name="tint"/>
    /// darker or brighter. False if that model is not loaded: draw something else. Call between BeginFigures and EndFigures.
    /// </summary>
    public bool DrawChunk(TextureVariant variant, Matrix4x4 frame, float tint)
    {
        if (!_crackedWalls.TryGetValue(variant, out var model))
        {
            return false;
        }

        model.DrawPart(ChunkPart, frame, tint);
        return true;
    }

    /// <summary>
    /// Draws the doors <paramref name="view"/> may see; the others cost nothing (issue #245: all 25 doors of a level
    /// every frame took 5.8 ms). <paramref name="surfaces"/> and <paramref name="textures"/>: the wall variants of the
    /// level and the ones really loaded - a cracked wall shows on each face the variant the level shows there.
    /// <paramref name="gratesModelled"/>: <see cref="PortcullisView"/> draws the portcullis of a door that has one, so it
    /// gets no placeholder bars here. Call between BeginFigures and EndFigures.
    /// </summary>
    public void Draw(IReadOnlyList<Door> doors, float seconds, ViewCone view, SurfaceVariants surfaces, LevelTextures textures, bool gratesModelled)
    {
        foreach (var door in doors)
        {
            var size = door.BoxMax - door.BoxMin;
            var centre = (door.BoxMin + door.BoxMax) / 2f;

            // Facing: the passage runs along Z for north/south doors, along X for east/west ones.
            var alongX = door.Side is RoomSide.East or RoomSide.West;
            var width = alongX ? size.Z : size.X;
            var depth = alongX ? size.X : size.Z;

            // A door of several cells (issue #566) and a high one (the boss portal, #568) reach farther from their middle.
            var reach = new Vector3(width / 2f, size.Y / 2f, (depth / 2f) + OutOfWall).Length() + Safety;
            if (!view.MaySee(centre, reach))
            {
                continue;
            }

            var turn = Matrix4x4.CreateRotationY(DoorPose.Yaw(door.Kind, door.Side));

            if (door.Kind == DoorKind.Cracked)
            {
                DrawCrackedWall(door, turn, centre, size.Y, depth, surfaces, textures);
            }
            else if (Loaded(door, surfaces, textures) is var (model, front, back))
            {
                // The model stands once on the floor in the middle of the doorway, in its frame - the boss portal
                // (issue #568) across both cells of the boss door.
                var place = Place(door);
                DrawModel(model, door, place);
                DrawFrame(front, back, place);
            }
            else
            {
                DrawPlaceholder(door, turn * Matrix4x4.CreateTranslation(centre), width, size.Y, depth, seconds);
            }

            if (GratePose.DrawsPlaceholderBars(door.Kind, door.IsBarred, door.HasGrate, gratesModelled))
            {
                DrawGrate(turn * Matrix4x4.CreateTranslation(centre), width, size.Y, depth);
            }
        }
    }

    /// <summary>
    /// Puts into <paramref name="drawn"/> the triangles <see cref="Draw"/> shows of the model and the frame of
    /// <paramref name="door"/>, where they stand now - for the marks of hits (issue #1569). Nothing for a placeholder
    /// and for a cracked wall.
    /// </summary>
    public void AddDrawn(Door door, SurfaceVariants surfaces, LevelTextures textures, DrawnSurface drawn)
    {
        if (door.Kind == DoorKind.Cracked || Loaded(door, surfaces, textures) is not var (model, front, back))
        {
            return;
        }

        var place = Place(door);
        var parts = DoorPose.Parts(door.Kind);
        var frames = Pose(model, door, place);
        for (var i = 0; i < parts.Count; i++)
        {
            if (parts[i].Name != DoorPose.Lock || DoorPose.ShowsLock(door.Kind, door.IsOpen))
            {
                Add(drawn, model, i, frames[i], moves: true);
            }
        }

        _turns.AsSpan(0, DoorFrameLook.Parts.Count).Fill(Matrix4x4.Identity);
        var stone = _frames.AsSpan(0, DoorFrameLook.Parts.Count);
        front.Rig.Pose(_turns.AsSpan(0, DoorFrameLook.Parts.Count), place, stone);
        Add(drawn, front, FrameFront, stone[FrameFront], moves: false);
        back.Rig.Pose(_turns.AsSpan(0, DoorFrameLook.Parts.Count), place, stone);
        Add(drawn, back, FrameBack, stone[FrameBack], moves: false);
    }

    /// <summary>Puts part <paramref name="index"/> of <paramref name="model"/> at <paramref name="frame"/> into <paramref name="drawn"/>.</summary>
    internal static void Add(DrawnSurface drawn, TexturedModel model, int index, Matrix4x4 frame, bool moves)
    {
        var (positions, indices) = model.Geometry(index);
        drawn.Add(positions, indices.Select(corner => (int)corner), frame, moves);
    }

    // Where a door's model and frame stand: on the floor in the middle of its doorway, turned into its wall.
    private static Matrix4x4 Place(Door door)
    {
        var centre = (door.BoxMin + door.BoxMax) / 2f;
        return Matrix4x4.CreateRotationY(DoorPose.Yaw(door.Kind, door.Side)) * Matrix4x4.CreateTranslation(centre.X, door.BoxMin.Y, centre.Z);
    }

    // The model of the door and the frame of each face, or null: then the door is the placeholder.
    private (TexturedModel Model, TexturedModel Front, TexturedModel Back)? Loaded(Door door, SurfaceVariants surfaces, LevelTextures textures) =>
        _models.TryGetValue(DoorPose.ModelKind(door.Kind), out var model)
        && DoorFrameLook.Fits(door.Kind, door.Cells.Count)
        && Frames(door, surfaces, textures) is ({ } front, { } back)
            ? (model, front, back)
            : null;

    /// <summary>
    /// Draws the stone frame of a door of <paramref name="kind"/> on its own - without leaves - in the doorway cell
    /// (<paramref name="x"/>, <paramref name="z"/>) on <paramref name="side"/>, standing at <paramref name="feet"/>: each
    /// face in the variant the level draws there. For the portcullises of the showroom (issue #558: the frame code lives
    /// only here). False if a face has no frame model: then draw nothing there. Call between BeginFigures and EndFigures.
    /// </summary>
    public bool DrawFrame(DoorKind kind, int x, int z, RoomSide side, Vector3 feet, SurfaceVariants surfaces, LevelTextures textures)
    {
        var (frontWanted, backWanted) = DoorFrameLook.Variants(surfaces, kind, x, z, side);
        if (Frame(kind, textures.Resolve(SurfaceKind.Wall, frontWanted)) is not { } front
            || Frame(kind, textures.Resolve(SurfaceKind.Wall, backWanted)) is not { } back)
        {
            return false;
        }

        DrawFrame(front, back, Matrix4x4.CreateRotationY(DoorPose.Yaw(kind, side)) * Matrix4x4.CreateTranslation(feet));
        return true;
    }

    public void Dispose()
    {
        foreach (var model in _models.Values)
        {
            model.Dispose();
        }

        _doorFrames.Dispose();
    }

    // The frame model for each face: the variant the level really draws there (a missing B or C falls back to A there,
    // too), else variant A of the frame. Null for a face without any: then the whole door is the placeholder. The boss
    // portal is drawn once, so it takes the variants of the walls at its first cell: both its cells face the same two
    // rooms, and the variants follow the room (issue #603, DoorFrameLookTests: every cell shows those of the first).
    private (TexturedModel? Front, TexturedModel? Back) Frames(Door door, SurfaceVariants surfaces, LevelTextures textures)
    {
        var (front, back) = DoorFrameLook.Variants(surfaces, door.Kind, door.X, door.Z, door.Side);
        return (Frame(door.Kind, textures.Resolve(SurfaceKind.Wall, front)), Frame(door.Kind, textures.Resolve(SurfaceKind.Wall, back)));
    }

    private TexturedModel? Frame(DoorKind kind, TextureVariant wanted) => _doorFrames.Pick(DoorPose.ModelKind(kind), wanted);

    // Nothing of the frame moves: both faces stand where they are in their files.
    private void DrawFrame(TexturedModel front, TexturedModel back, Matrix4x4 place)
    {
        var turns = _turns.AsSpan(0, DoorFrameLook.Parts.Count);
        var frames = _frames.AsSpan(0, DoorFrameLook.Parts.Count);
        turns.Fill(Matrix4x4.Identity);
        front.Rig.Pose(turns, place, frames);
        front.DrawPart(FrameFront, frames[FrameFront]);
        back.Rig.Pose(turns, place, frames);
        back.DrawPart(FrameBack, frames[FrameBack]);
    }

    // A broken cracked wall leaves nothing behind. A standing one: the plates, else the lines, else the placeholder.
    private void DrawCrackedWall(
        Door door, Matrix4x4 turn, Vector3 centre, float height, float depth, SurfaceVariants surfaces, LevelTextures textures)
    {
        if (door.IsOpen)
        {
            return;
        }

        // The variant the level really draws on each face (a missing B or C falls back to A there, too).
        var (front, back) = CrackedWallLook.Variants(surfaces, door.X, door.Z, door.Side);
        front = textures.Resolve(SurfaceKind.Wall, front);
        back = textures.Resolve(SurfaceKind.Wall, back);
        var drawing = CrackedWallLook.Choose(
            _crackedWalls.ContainsKey(front),
            _crackedWalls.ContainsKey(back),
            textures.For(SurfaceKind.Wall, front) is not null && textures.For(SurfaceKind.Wall, back) is not null,
            _models.ContainsKey(DoorKind.Cracked));
        var place = turn * Matrix4x4.CreateTranslation(centre.X, door.BoxMin.Y, centre.Z);
        switch (drawing)
        {
            case CrackedWallDrawing.Panels:
                DrawPlate(_crackedWalls[front], PanelFront, DebrisFront, place);
                DrawPlate(_crackedWalls[back], PanelBack, DebrisBack, place);
                break;
            case CrackedWallDrawing.Lines:
                DrawModel(_models[DoorKind.Cracked], door, place);
                break;
            default:
                DrawCracks(turn * Matrix4x4.CreateTranslation(centre), height, depth);
                break;
        }
    }

    // Nothing of the cracked wall moves: every part stands where it is in the file.
    private void DrawPlate(TexturedModel model, int panel, int debris, Matrix4x4 place)
    {
        var turns = _turns.AsSpan(0, CrackedWallLook.Parts.Count);
        var frames = _frames.AsSpan(0, CrackedWallLook.Parts.Count);
        turns.Fill(Matrix4x4.Identity);
        model.Rig.Pose(turns, place, frames);
        model.DrawPart(panel, frames[panel]);
        model.DrawPart(debris, frames[debris]);
    }

    private static int Index(string part)
    {
        for (var i = 0; i < CrackedWallLook.Parts.Count; i++)
        {
            if (CrackedWallLook.Parts[i].Name == part)
            {
                return i;
            }
        }

        throw new ArgumentException($"The cracked wall has no part '{part}'.", nameof(part));
    }

    private static int FrameIndex(string part)
    {
        for (var i = 0; i < DoorFrameLook.Parts.Count; i++)
        {
            if (DoorFrameLook.Parts[i].Name == part)
            {
                return i;
            }
        }

        throw new ArgumentException($"The door frame has no part '{part}'.", nameof(part));
    }

    // The frames of the parts of the door model, its leaves swung as far as the door says.
    private Span<Matrix4x4> Pose(TexturedModel model, Door door, Matrix4x4 place)
    {
        var count = DoorPose.Parts(door.Kind).Count;
        var turns = _turns.AsSpan(0, count);
        var frames = _frames.AsSpan(0, count);
        DoorPose.Turns(door.Kind, door.OpenFraction, DoorPose.SwingsTowardsPlusZ(door.Kind, door.OpenedFromLowSide), turns);
        model.Rig.Pose(turns, place, frames);
        return frames;
    }

    private void DrawModel(TexturedModel model, Door door, Matrix4x4 place)
    {
        var parts = DoorPose.Parts(door.Kind);
        var frames = Pose(model, door, place);
        for (var i = 0; i < parts.Count; i++)
        {
            if (parts[i].Name == DoorPose.Lock && !DoorPose.ShowsLock(door.Kind, door.IsOpen))
            {
                continue;
            }

            model.DrawPart(i, frames[i]);
        }
    }

    private static void DrawPlaceholder(Door door, Matrix4x4 place, float width, float height, float depth, float seconds)
    {
        if (door.IsOpen)
        {
            return;
        }

        // A cracked wall never comes here: DrawCrackedWall has its own fallbacks.
        switch (door.Kind)
        {
            case DoorKind.Boss:
                DrawBossDoor(place, width, height, depth, seconds);
                break;
            case DoorKind.Iron:
                DrawIronDoor(place, width, height, depth);
                break;
            case DoorKind.Locked:
                DrawIronDoor(place, width, height, depth);
                DrawPadlock(place, height, depth);
                break;
            default:
                DrawWoodenDoor(place, width, height, depth);
                break;
        }
    }

    // Iron bars just in front of both faces of the doorway - where the blocking actually starts.
    private static void DrawGrate(Matrix4x4 place, float width, float height, float depth)
    {
        foreach (var face in new[] { -1f, 1f })
        {
            var z = face * (depth / 2f + 0.06f);
            for (var i = 0; i < 6; i++)
            {
                var x = -width / 2f + width * (i + 0.5f) / 6f;
                ShadedBox.Draw(Matrix4x4.CreateTranslation(x, 0f, z) * place, new Vector3(0.08f, height, 0.08f), Iron);
            }

            foreach (var y in new[] { -0.25f, 0.25f })
            {
                ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, y * height, z) * place, new Vector3(width, 0.1f, 0.1f), Iron);
            }
        }
    }

    // In local space the door's face is the X/Y plane, its thickness runs along Z.
    private static void DrawWoodenDoor(Matrix4x4 place, float width, float height, float depth)
    {
        ShadedBox.Draw(place, new Vector3(width, height, depth), Wood);
        foreach (var y in new[] { -0.3f, 0.3f })
        {
            ShadedBox.Draw(
                Matrix4x4.CreateTranslation(0f, y * height, 0f) * place,
                new Vector3(width * 0.98f, 0.18f, depth + 0.04f),
                Band);
        }
    }

    // A few thin dark lines just in front of both wall faces, branching from a point at chest height.
    private static void DrawCracks(Matrix4x4 place, float height, float depth)
    {
        (float X, float Y, float Length, float Angle)[] lines =
        [
            (0f, -0.1f, 0.55f, 0.35f), (0.12f, 0.2f, 0.4f, -0.5f), (-0.15f, 0.12f, 0.35f, 0.9f),
            (0.05f, -0.42f, 0.45f, -0.2f), (-0.08f, -0.7f, 0.3f, 0.6f),
        ];
        foreach (var face in new[] { -1f, 1f })
        {
            var z = face * (depth / 2f + 0.01f);
            foreach (var (x, y, length, angle) in lines)
            {
                var line = Matrix4x4.CreateRotationZ(angle) * Matrix4x4.CreateTranslation(x, y + (1.3f - height / 2f), z);
                ShadedBox.Draw(line * place, new Vector3(0.025f, length, 0.01f), Crack);
            }
        }
    }

    // Dark iron with rows of rivets.
    private static void DrawIronDoor(Matrix4x4 place, float width, float height, float depth)
    {
        ShadedBox.Draw(place, new Vector3(width, height, depth), DarkIron);
        foreach (var y in new[] { -0.4f, 0f, 0.4f })
        {
            for (var i = 0; i < 5; i++)
            {
                var x = -width / 2f + width * (i + 0.5f) / 5f;
                ShadedBox.Draw(Matrix4x4.CreateTranslation(x, y * height, 0f) * place, new Vector3(0.07f, 0.07f, depth + 0.04f), Rivet);
            }
        }
    }

    // A brass padlock at hand height on both faces.
    private static void DrawPadlock(Matrix4x4 place, float height, float depth)
    {
        // At hand height (1.1 m above the floor), below the eyes - so it does not fill the view close up.
        var lockY = 1.1f - height / 2f;
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, lockY, 0f) * place, new Vector3(0.26f, 0.24f, depth + 0.14f), Brass);        // body
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, lockY + 0.19f, 0f) * place, new Vector3(0.18f, 0.14f, depth + 0.08f), Iron); // shackle
    }

    private static void DrawBossDoor(Matrix4x4 place, float width, float height, float depth, float seconds)
    {
        ShadedBox.Draw(place, new Vector3(width, height, depth), BossDoor);

        // A slowly pulsing red seam down the middle ...
        var pulse = 0.6f + 0.4f * MathF.Sin(seconds * 2f);
        var glow = new Color((byte)(RedGlow.R * pulse), (byte)(RedGlow.G * pulse), (byte)(RedGlow.B * pulse), (byte)255);
        ShadedBox.Draw(place, new Vector3(0.12f, height * 0.9f, depth + 0.06f), glow);

        // ... and three skulls above it on both faces.
        foreach (var x in new[] { -0.55f, 0f, 0.55f })
        {
            ShadedBox.Draw(
                Matrix4x4.CreateTranslation(x, height * 0.32f, 0f) * place,
                new Vector3(0.32f, 0.36f, depth + 0.12f),
                Bone);
        }
    }
}
