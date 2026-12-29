using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.World;

/// <summary>
/// Puts the props of the room templates into a generated level (issue #1443, decision of the human of 2026-12-24: the large
/// ones do not turn up at random). Where one can stand is set by hand in the template; a large one - one that blocks a way
/// or gives cover - stands there in every run, a small one (<see cref="PropSet.ChangesPerRun"/>) only in some, as the seed
/// says. Turning and mirroring a room takes its places with it.
/// </summary>
public static class PropScatter
{
    /// <summary>A copy of <paramref name="generated"/> with its props.</summary>
    public static GeneratedLevel Place(GeneratedLevel generated, PropsBalance values)
    {
        ArgumentNullException.ThrowIfNull(generated);
        ArgumentNullException.ThrowIfNull(values);

        var random = SeedStreams.Start(SeedStream.PropPlace, generated.Seed);
        var level = generated.Level;
        var props = new List<Prop>();
        foreach (var slot in generated.Rooms.SelectMany(room => room.PropSlots ?? []))
        {
            var set = PropLibrary.SetFor(slot.Symbol)
                ?? throw new InvalidOperationException($"'{slot.Symbol}' stands for no prop.");

            // One draw for every place, taken or not: whether one place is filled does not depend on the others' kinds.
            var taken = random.NextDouble() < values.SmallChance;
            if (taken || !set.ChangesPerRun)
            {
                props.AddRange(PropPlacement.InCell(level, set, slot.X, slot.Z));
            }
        }

        return props.Count == 0 ? generated : generated with { Level = level.WithProps(props) };
    }
}
