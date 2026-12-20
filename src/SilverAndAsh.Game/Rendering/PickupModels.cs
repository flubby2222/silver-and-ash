using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The models of the pieces lying in the level (issue #1323): blood vial, cartridges, key, silver, as
/// <see cref="PickupLook"/>'s table lists them. A piece whose file did not load is not here; <see cref="PickupView"/>
/// draws its boxes then.
/// </summary>
internal sealed class PickupModels : IDisposable
{
    private readonly Dictionary<PickupPiece, TexturedModel> _models = [];

    private PickupModels()
    {
    }

    /// <summary>A set without any model: every piece is drawn as its boxes.</summary>
    public static PickupModels None() => new();

    /// <summary>The model of <paramref name="piece"/>, or false for the boxes.</summary>
    public bool TryGet(PickupPiece piece, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out TexturedModel? model) =>
        _models.TryGetValue(piece, out model);

    /// <summary>
    /// Loads every model of <see cref="PickupLook"/> from <paramref name="directory"/>. A missing or broken file: a warning
    /// in the log and the boxes for that piece. Needs the window.
    /// </summary>
    public static PickupModels Load(string directory, FileLog? log)
    {
        var models = new PickupModels();
        foreach (var piece in PickupLook.All)
        {
            if (TexturedModel.TryLoad(Path.Combine(directory, PickupLook.Of(piece).File), PickupLook.PartsOf(piece), log) is { } model)
            {
                models._models[piece] = model;
            }
        }

        return models;
    }

    public void Dispose()
    {
        foreach (var model in _models.Values)
        {
            model.Dispose();
        }

        _models.Clear();
    }
}
