using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// PROBE (issue #1539, not for main): draws the opening barred gate in place of the locked door, only when the
/// environment variables SA_GATE (A or B) and SA_GATE_GLB (the split probe model) are set. The clip counts the ticks.
/// </summary>
internal static class GateProbe
{
    private const int Lead = 12;   // ticks of stillness before the key
    private static readonly RigPart[] OldParts =
        [new("leaf", null), new("lockcase", null), new("bolt", null), new("bail", null), new("padlock", null)];
    private static readonly RigPart[] NewParts = [.. OldParts, new("pintle", null)];

    // PROBE (#1547): SA_GATE_OLD=1 draws the model and the axis of #1539, for the films "before".
    private static bool Old => Environment.GetEnvironmentVariable("SA_GATE_OLD") == "1";

    private static TexturedModel? _model;

    public static int Ticks { get; set; }

    public static GateDraft? Draft => Environment.GetEnvironmentVariable("SA_GATE") switch
    {
        "A" => GateDraft.A,
        "B" => GateDraft.B,
        _ => null,
    };

    public static void Draw(GateDraft draft, Matrix4x4 place)
    {
        _model ??= TexturedModel.TryLoad(Environment.GetEnvironmentVariable("SA_GATE_GLB")!, Old ? OldParts : NewParts, null)
            ?? throw new InvalidOperationException("SA_GATE_GLB cannot be loaded.");
        var tick = Math.Max(0, Ticks - Lead);
        var leaf = Old ? GateOpening.Turned(GateOpening.AngleDegrees(draft, tick), GateOpening.SagAt(draft, tick), GateOpening.OldHinge)
            : GateOpening.Leaf(draft, tick);
        var u = Math.Clamp((tick - GateOpening.BoltTick) / (float)(GateOpening.BoltEndTick - GateOpening.BoltTick), 0f, 1f);
        Matrix4x4[] moves =
        [
            leaf, leaf, Matrix4x4.CreateTranslation(GateOpening.BoltTravel * u * u, 0f, 0f) * leaf,
            GateOpening.Bail(tick), GateOpening.Padlock(tick), Matrix4x4.Identity,
        ];
        for (var i = 0; i < (Old ? OldParts : NewParts).Length; i++)
        {
            // Model space -> world; the part is drawn from its own pivot.
            _model.DrawPart(i, Matrix4x4.CreateTranslation(_model.Rig.Pivots[i]) * moves[i] * place);
        }
    }
}
