using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The models of the weapons and items that lie on the floor as themselves (issues #825, #841, #1349): one per entry of
/// <see cref="WeaponLoot"/>'s and <see cref="ItemLoot"/>'s table, each with the place of its copies in the piece worked out once. Which weapon, how
/// long and how it lies is <see cref="WeaponLoot"/>; this class only loads. A weapon or item whose file did not load is not
/// here and lies as a bar or box.
/// </summary>
internal sealed class LootModels : IDisposable
{
    private readonly Dictionary<WeaponKind, LootModel> _models = [];
    private readonly Dictionary<ItemKind, LootModel> _items = [];

    private LootModels()
    {
    }

    /// <summary>The lying model of <paramref name="kind"/>, or false for the bar.</summary>
    public bool TryGet(WeaponKind kind, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out LootModel? model) =>
        _models.TryGetValue(kind, out model);

    /// <summary>The lying model of an item (issue #1349), or false for the box.</summary>
    public bool TryGet(ItemKind kind, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out LootModel? model) =>
        _items.TryGetValue(kind, out model);

    /// <summary>The lying model of <paramref name="piece"/>, weapon or item, or false for the bar or box.</summary>
    public bool TryGet(Equipment piece, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out LootModel? model)
    {
        ArgumentNullException.ThrowIfNull(piece);
        model = null;
        return piece.Weapon is { } weapon ? TryGet(weapon, out model) : piece.Item is { } item && TryGet(item, out model);
    }

    /// <summary>
    /// Loads the model of every weapon in <see cref="WeaponLoot"/>'s table from <paramref name="directory"/>. A missing
    /// or broken file: a warning in the log and the bar for that weapon. Needs the window.
    /// </summary>
    public static LootModels Load(string directory, FileLog? log)
    {
        var models = new LootModels();
        foreach (var kind in WeaponLoot.WithModel)
        {
            if (WeaponLoot.ModelOf(kind) is not { } table
                || TexturedModel.TryLoad(Path.Combine(directory, table.File), table.Parts, log) is not { } model)
            {
                continue;
            }

            var shown = Enumerable.Range(0, model.Rig.Count).Where(part => !table.Hidden.Contains(model.Rig.Names[part])).ToArray();
            var corners = shown.SelectMany(model.RestCorners).ToList();
            models._models[kind] = new LootModel(model, WeaponLoot.Placed(kind, corners), shown);
        }

        // The items (issue #1349): one part each, one frame; a missing file or a wrong checksum leaves the box.
        foreach (var kind in ItemLoot.WithModel)
        {
            if (ItemLoot.LieOf(kind) is not { } lie
                || TexturedModel.TryLoad(Path.Combine(directory, lie.File), [new RigPart(lie.Part, null)], log) is not { } model)
            {
                continue;
            }

            models._items[kind] = new LootModel(model, [ItemLoot.Frame(kind, model.RestCorners(0).ToList())], [0]);
        }

        return models;
    }

    public void Dispose()
    {
        foreach (var model in _models.Values.Concat(_items.Values))
        {
            model.Model.Dispose();
        }

        _models.Clear();
        _items.Clear();
    }
}

/// <summary>A weapon's model lying as loot: the file, where each copy of it stands in the piece and which of its parts show.</summary>
internal sealed record LootModel(TexturedModel Model, IReadOnlyList<Matrix4x4> Frames, int[] Shown);
