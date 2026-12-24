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
    private static readonly RigPart[] Parts =
        [new("leaf", null), new("lockcase", null), new("bolt", null), new("bail", null), new("padlock", null)];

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
        _model ??= TexturedModel.TryLoad(Environment.GetEnvironmentVariable("SA_GATE_GLB")!, Parts, null)
            ?? throw new InvalidOperationException("SA_GATE_GLB cannot be loaded.");
        var tick = Math.Max(0, Ticks - Lead);
        Matrix4x4[] moves =
        [
            GateOpening.Leaf(draft, tick), GateOpening.Leaf(draft, tick), GateOpening.Bolt(draft, tick),
            GateOpening.Bail(tick), GateOpening.Padlock(tick),
        ];
        for (var i = 0; i < moves.Length; i++)
        {
            // Model space -> world; the part is drawn from its own pivot.
            _model.DrawPart(i, Matrix4x4.CreateTranslation(_model.Rig.Pivots[i]) * moves[i] * place);
        }
    }
}
