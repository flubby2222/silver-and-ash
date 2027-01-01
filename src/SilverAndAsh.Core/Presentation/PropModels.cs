namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The model files of the props (issue #1443): for each model name of the prop table (<c>PropKind.Model</c>) the whole
/// one, its broken one with the same parts, and those parts. A new prop is a new line.
/// </summary>
public static class PropModels
{
    private sealed record Entry(string Model, bool Breaks, IReadOnlyList<RigPart> Parts)
    {
        public bool Damaged { get; init; }
    }

    private static readonly IReadOnlyList<Entry> Entries =
    [
        Of("fass", "hoops", "lid", "staves"),
        Of("kuerbis", "body", "stem"),
        Of("kistenstapel", "crate_1", "crate_2", "crate_3"),
        Of("tisch", "clutter", "frame", "top"),
        Of("stuhl", "back", "legs", "seat"),
        Of("eimer", "handle", "hoops", "staves"),
        Of("urne", "body", "lid"),
        Of("kerzenstaender", "candles", "stand") with { Breaks = false },
        Of("wand_ketten", "body", "chain") with { Breaks = false },
        Of("kerkerkette", "body", "chain") with { Breaks = false },
        Of("strohbett", "body", "straw", "blanket") with { Breaks = false },
        Of("eisenkaefig", "body") with { Breaks = false },
        Of("haengekette", "body", "mount") with { Breaks = false },
        Of("gittertuer", "body") with { Breaks = false },
        Of("betbank", "body") with { Damaged = true },
        Of("grabkreuz", "body", "mound") with { Breaks = false },
        Of("teppich", "body") with { Breaks = false },
        Of("tonkrug", "body"),
        Of("kerzengruppe", "candles", "holder", "wax") with { Breaks = false },
        Of("schutthaufen", "crumbs", "rubble") with { Breaks = false },
    ];

    /// <summary>Every model of a prop, by name.</summary>
    public static IReadOnlyList<string> Models { get; } = [.. Entries.Select(entry => entry.Model)];

    /// <summary>True if <paramref name="model"/> has a broken file beside the whole one.</summary>
    public static bool HasBroken(string model) => Find(model).Breaks;

    /// <summary>True if <paramref name="model"/> has a damaged file too: what stands after a hit it survived (issue #1531).</summary>
    public static bool HasDamaged(string model) => Find(model).Damaged;

    /// <summary>The parts of <paramref name="model"/>, the same in the whole, the damaged and the broken file.</summary>
    public static IReadOnlyList<RigPart> Parts(string model) => Find(model).Parts;

    /// <summary>The file of <paramref name="model"/> in assets/models, whole or broken.</summary>
    public static string FileName(string model, bool broken) => $"prop_{model}{(broken ? "_broken" : string.Empty)}.glb";

    /// <summary>The damaged file of <paramref name="model"/> in assets/models (<see cref="HasDamaged"/>).</summary>
    public static string DamagedFileName(string model) => $"prop_{model}_damaged.glb";

    private static Entry Find(string model) => Entries.FirstOrDefault(entry => entry.Model == model)
        ?? throw new ArgumentException($"There is no prop model '{model}'.", nameof(model));

    private static Entry Of(string model, params string[] parts) => new(model, true, [.. parts.Select(part => new RigPart(part, null))]);
}
