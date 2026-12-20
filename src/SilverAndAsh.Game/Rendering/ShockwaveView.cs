using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The shock wave of Gorm's hammer (issue #299): the designer's ring of breaking stone, assets/models/shock_wave.glb -
/// stone plates thrown up along the edge with a pale broken lip at their foot, a dark furrow and dust behind them, placed
/// by <see cref="ShockwaveLook"/> so that the front of the lip runs exactly on the edge of the wave's hit zone. Without the model
/// (missing or broken: a warning in the log) the plain ring of pale boxes it had before. Between BeginFigures and
/// EndFigures; nothing while there is no wave or once Gorm is dead.
/// </summary>
internal sealed class ShockwaveView : IDisposable
{
    private readonly TexturedModel? _model;
    private readonly List<ShockwavePiece> _pieces = [];

    private ShockwaveView(TexturedModel? model) => _model = model;

    /// <summary>Loads the model from <paramref name="modelsDirectory"/>; without it the view draws the plain ring.</summary>
    public static ShockwaveView Load(string modelsDirectory, FileLog? log) =>
        new(TexturedModel.TryLoad(Path.Combine(modelsDirectory, ShockwaveLook.FileName), ShockwaveLook.Parts, log));

    public void Draw(Gorm gorm)
    {
        ArgumentNullException.ThrowIfNull(gorm);
        if (gorm.IsDead)
        {
            return;
        }

        // The hammer's wave and, issue #1253, the small one of a crash into a wall: the same stones, a smaller ring.
        DrawWave(gorm.Shockwave);
        DrawWave(gorm.CrashWave);
    }

    private void DrawWave((Vector3 Origin, float Radius)? wave)
    {
        if (wave is not { } ring)
        {
            return;
        }

        if (_model is null)
        {
            GormFloorEffects.WaveRing(ring.Origin, ring.Radius);
            return;
        }

        ShockwaveLook.Place(ring.Origin, ring.Radius, _pieces);
        foreach (var piece in _pieces)
        {
            _model.DrawPart(piece.Part, piece.Frame);
        }
    }

    public void Dispose() => _model?.Dispose();
}
