using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The chests: there is one kind (issue #1306), so every chest has the same look - brown wood with dark bands - whatever
/// is inside; only the lock shows. The designer's model (assets/models/chest.glb: driftwood, hollow, raw wood inside, issues #1307 and #1338); if it is missing or broken, the placeholder boxes.
/// <para>
/// Both looks follow the chest's plan (issue #209): the front with the lock looks towards the middle of the room, the lid
/// opens over the back edge. A locked chest shows its lock (dark iron); on opening it unlatches, swings and drops the lock, then the lid slams open (ChestOpening); an unlocked one has only a plate and opens by its lid. An open chest stands with its
/// lid up and its dark inside showing (its contents come out when the lid is open). A chest that waits for its room rises out of the floor.
/// </para>
/// </summary>
internal sealed class ChestView : IDisposable
{
    private static readonly Color Brass = new(176, 140, 72, 255);
    private static readonly Color Inside = new(18, 14, 14, 255);

    /// <summary>The body and band colour of every chest - in the world and on the map.</summary>
    internal static readonly (Color Body, Color Band) Colours = (new Color(110, 76, 46, 255), new Color(56, 44, 36, 255));

    private const int PartBase = 0;
    private const int PartLid = 2;
    private const int PartLock = 3;
    private const int PartPadlock = 4;
    private const int PartHasp = 5;

    private readonly TexturedModel? _model;
    private readonly Matrix4x4[] _turns = new Matrix4x4[ChestPose.Parts.Count];
    private readonly Matrix4x4[] _frames = new Matrix4x4[ChestPose.Parts.Count];

    private ChestView(TexturedModel? model) => _model = model;

    /// <summary>
    /// Loads the one chest model from <paramref name="directory"/> (chest.glb). Missing or broken: a warning in the
    /// log and the placeholder. Needs the window.
    /// </summary>
    public static ChestView Load(string directory, FileLog? log) =>
        new(TexturedModel.TryLoad(Path.Combine(directory, "chest.glb"), ChestPose.Parts, log));

    /// <summary>Draws all chests that are (partly) above the floor. Call between BeginFigures and EndFigures.</summary>
    public void Draw(IReadOnlyList<Chest> chests, float seconds)
    {
        foreach (var chest in chests.Where(chest => chest.RiseFraction > 0f))
        {
            // Rising: it comes up out of the floor (the part below the floor is hidden by it). Turned so the front looks
            // where the plan says.
            var sink = (1f - EaseOut(chest.RiseFraction)) * Chest.Height;
            var place = Matrix4x4.CreateRotationY(ChestPose.Yaw(chest.Plan.Front))
                * Matrix4x4.CreateTranslation(chest.Position - new Vector3(0f, sink, 0f));

            if (_model is { } model)
            {
                DrawModel(model, chest, place);
            }
            else
            {
                DrawPlaceholder(chest, place);
            }
        }
    }

    public void Dispose()
    {
        _model?.Dispose();
    }

    // The parts follow the order of ChestPose.Parts (the glow plane, index 1, is not drawn). The lid and the lock parts
    // move by the table in ChestOpening; the lock parts are dark iron like the fittings (issue #1338).
    private void DrawModel(TexturedModel model, Chest chest, Matrix4x4 place)
    {
        var tick = chest.OpeningTicks;
        var showLock = chest.IsLocked || (chest.IsOpen && chest.HadLock && ChestOpening.LockVisible(tick));
        for (var i = 0; i < _turns.Length; i++)
        {
            _turns[i] = Matrix4x4.Identity;
        }

        _turns[PartLid] = Rig.Lift(chest.IsOpen ? ChestOpening.LidDegrees(tick, chest.HadLock) : 0f);
        if (chest.IsOpen && showLock)
        {
            _turns[PartPadlock] = ChestOpening.PadlockTurn(tick);
            _turns[PartHasp] = ChestOpening.HaspTurn(tick);
        }

        model.Rig.Pose(_turns, place, _frames);
        model.DrawPart(PartBase, _frames[PartBase]);
        model.DrawPart(PartLid, _frames[PartLid]);
        model.DrawPart(PartLock, _frames[PartLock]);
        if (showLock)
        {
            model.DrawPart(PartPadlock, _frames[PartPadlock]);
            model.DrawPart(PartHasp, _frames[PartHasp]);
        }
    }

    private static void DrawPlaceholder(Chest chest, Matrix4x4 place)
    {
        var (body, band) = Colours;

        const float BaseHeight = Chest.Height * 0.65f;
        const float LidHeight = Chest.Height - BaseHeight;
        ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, BaseHeight / 2f, 0f) * place, new Vector3(Chest.Width, BaseHeight, Chest.Depth), body);

        if (chest.IsOpen)
        {
            // Dark inside, and the lid tipped over the back edge (its own -z).
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, BaseHeight + 0.005f, 0f) * place, new Vector3(Chest.Width * 0.9f, 0.01f, Chest.Depth * 0.85f), Inside);
            var lid = Matrix4x4.CreateTranslation(0f, LidHeight / 2f, Chest.Depth / 2f)
                * Matrix4x4.CreateRotationX(-1.9f)
                * Matrix4x4.CreateTranslation(0f, BaseHeight, -Chest.Depth / 2f);
            ShadedBox.Draw(lid * place, new Vector3(Chest.Width, LidHeight, Chest.Depth), body);
        }
        else
        {
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, BaseHeight + LidHeight / 2f, 0f) * place, new Vector3(Chest.Width, LidHeight, Chest.Depth), body);
        }

        // Two bands round the chest, a little proud of it.
        foreach (var x in new[] { -0.3f, 0.3f })
        {
            ShadedBox.Draw(Matrix4x4.CreateTranslation(x, BaseHeight / 2f, 0f) * place, new Vector3(0.08f, BaseHeight + 0.02f, Chest.Depth + 0.02f), band);
        }

        if (chest.IsLocked)
        {
            // A padlock on the front.
            ShadedBox.Draw(Matrix4x4.CreateTranslation(0f, BaseHeight - 0.08f, Chest.Depth / 2f + 0.04f) * place, new Vector3(0.16f, 0.16f, 0.06f), Brass);
        }
    }

    // Fast at first, slowing down at the top.
    private static float EaseOut(float t) => 1f - (1f - t) * (1f - t);
}
