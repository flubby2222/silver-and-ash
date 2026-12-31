using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How every piece stands while it comes up out of Sirius' Relief (issue #438). Searching a pose takes up to 160 ms
/// (<see cref="WellRise.FindPose"/>), far more than a picture has, so the poses are searched ahead of the game and kept
/// in a table (WellPoses.Table.cs). After a new or changed loot model, write the table anew:
/// <c>dotnet run tools/well-poses.cs</c>. WellPosesTests is red while the table does not fit a model.
/// </summary>
public static partial class WellPoses
{
    /// <summary>The pose of <paramref name="piece"/>; upright as it lies for a piece the table does not know.</summary>
    public static WellPose Of(Equipment piece) => Table.GetValueOrDefault(piece);

    /// <summary>True when the table has a pose of its own for <paramref name="piece"/>.</summary>
    public static bool Knows(Equipment piece) => Table.ContainsKey(piece);

    /// <summary>
    /// The corners of <paramref name="piece"/> as it lies as loot - what the game shows of its model, read from the model
    /// file - or null for a piece without a model. <paramref name="read"/> gives the meshes of a file in assets/models.
    /// For the table and its test; the game takes the corners from its loaded models.
    /// </summary>
    public static IReadOnlyList<Vector3>? CornersOf(Equipment piece, Func<string, IReadOnlyDictionary<string, GlbMesh>> read)
    {
        ArgumentNullException.ThrowIfNull(piece);
        ArgumentNullException.ThrowIfNull(read);
        if (piece.Weapon is { } weapon)
        {
            if (WeaponLoot.LieOf(weapon) is null || WeaponLoot.ModelOf(weapon) is not { } model)
            {
                return null;
            }

            var meshes = read(model.File);
            var shown = model.Parts.Where(part => !model.Hidden.Contains(part.Name)).SelectMany(part => meshes[part.Name].Corners).ToList();
            return [.. WeaponLoot.Placed(weapon, shown).SelectMany(lie => shown.Select(corner => Vector3.Transform(corner, lie)))];
        }

        var item = piece.Item!.Value;
        if (ItemLoot.LieOf(item) is not { } file)
        {
            return null;
        }

        var corners = read(file.File)[file.Part].Corners;
        var frame = ItemLoot.Frame(item, [.. corners]);
        return [.. corners.Select(corner => Vector3.Transform(corner, frame))];
    }
}
