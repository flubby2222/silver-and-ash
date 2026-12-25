using System.Collections.Frozen;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core;

/// <summary>
/// The test option <c>--give &lt;name&gt;</c>: every run starts with this weapon or item, to try it out before it can be
/// found (issue #791 added the items). The names are those of <see cref="WeaponKind"/> and <see cref="ItemKind"/> in
/// any case, e.g. <c>club</c> or <c>leech</c>. A weapon can carry a status effect: <c>rifle:stun</c> (issue #884; names
/// in <see cref="KnownEffects"/>, in any case). The game honours it only in its debug version.
/// </summary>
public static class GiveOptions
{
    /// <summary>Every piece <c>--give</c> knows, by its name on the command line - weapons and items alike.</summary>
    private static readonly FrozenDictionary<string, Equipment> Pieces = Equipment.All.ToFrozenDictionary(
        piece => piece.Weapon?.ToString() ?? piece.Item!.Value.ToString(), StringComparer.OrdinalIgnoreCase);

    /// <summary>The known names, in lower case and in the order of <see cref="Equipment.All"/> - for the messages.</summary>
    public static string Known { get; } = string.Join(
        ", ", Equipment.All.Select(piece => (piece.Weapon?.ToString() ?? piece.Item!.Value.ToString()).ToLowerInvariant()));

    /// <summary>
    /// The effects after the colon by name: the English names of <see cref="StatusKind"/> and the short ones the game shows
    /// (<c>flame</c>, <c>chill</c>), in any case. Only the ones a found weapon can carry (<see cref="WeaponEffects.Choosable"/>).
    /// </summary>
    private static readonly FrozenDictionary<string, StatusKind> Effects = WeaponEffects.Choosable
        .SelectMany(effect => new[] { (Name: effect.ToString(), Effect: effect), (Name: WeaponEffects.NameOf(effect), Effect: effect) })
        .DistinctBy(pair => pair.Name, StringComparer.OrdinalIgnoreCase)
        .ToFrozenDictionary(pair => pair.Name, pair => pair.Effect, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The effect names in lower case, in the order of <see cref="WeaponEffects.Choosable"/> (each with its short name
    /// behind it), e.g. <c>marked, cleansingflame, flame, ...</c> - for the messages.
    /// </summary>
    public static string KnownEffects { get; } = string.Join(
        ", ",
        WeaponEffects.Choosable
            .SelectMany(effect => new[] { effect.ToString(), WeaponEffects.NameOf(effect) })
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(name => name.ToLowerInvariant()));

    /// <summary>
    /// The weapons that can carry an effect (the ones a run does not start with). Asks a world once, so the answer is the
    /// one of <see cref="WeaponEffects.CanCarry"/>.
    /// </summary>
    private static readonly FrozenSet<WeaponKind> Carriers = CarriersOfAWorld();

    /// <summary>The names of the weapons that can carry an effect, in lower case, in the order of <see cref="WeaponKind"/>.</summary>
    public static string KnownCarriers { get; } = string.Join(", ", Enum.GetValues<WeaponKind>().Where(Carriers.Contains).Select(kind => kind.ToString().ToLowerInvariant()));

    /// <summary>The piece named <paramref name="name"/>.</summary>
    /// <exception cref="ArgumentException">If no weapon or item has this name; the message names the known ones.</exception>
    public static Equipment Find(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Pieces.TryGetValue(name, out var piece) ? piece : throw new ArgumentException($"Unknown weapon '{name}'. Known: {Known}.");
    }

    /// <summary>
    /// Reads one <c>--give</c> value, <c>name</c> or <c>weapon:effect</c>, and adds the piece to <paramref name="give"/>
    /// and, with an effect, the effect to <paramref name="effects"/> (for a weapon given twice the last wins).
    /// </summary>
    /// <exception cref="ArgumentException">
    /// If the name is unknown, the effect is unknown, or the piece cannot carry one (an item, or a starting weapon); the
    /// message names what is known.
    /// </exception>
    public static void Add(string text, List<Equipment> give, Dictionary<WeaponKind, StatusKind> effects)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(give);
        ArgumentNullException.ThrowIfNull(effects);
        var colon = text.IndexOf(':', StringComparison.Ordinal);
        var name = colon < 0 ? text : text[..colon];
        var piece = Find(name);
        if (colon >= 0)
        {
            effects[CheckedCarrier(piece, name, text)] = CheckedEffect(text[(colon + 1)..], text);
        }
        else if (piece.Weapon is { } plain)
        {
            effects.Remove(plain);   // the last one given wins, also when it has no effect
        }

        give.Add(piece);
    }

    private static StatusKind CheckedEffect(string effectName, string text) =>
        Effects.TryGetValue(effectName, out var effect)
            ? effect
            : throw new ArgumentException($"Unknown effect '{effectName}' in '--give {text}'. Known: {KnownEffects}.");

    private static WeaponKind CheckedCarrier(Equipment piece, string name, string text) =>
        piece.Weapon is { } weapon && Carriers.Contains(weapon)
            ? weapon
            : throw new ArgumentException($"'{name}' cannot carry an effect in '--give {text}'. Weapons that can: {KnownCarriers}.");

    /// <summary>
    /// Gives every player of <paramref name="world"/> the pieces in <paramref name="give"/>, in their order, and returns
    /// the world. It goes through the world (<see cref="GameWorld.Give"/>, issue #483), so each piece arrives as if taken
    /// from the floor with F: an item among the items, a ranged weapon into the first free place or into the bag when all
    /// are taken. A melee weapon then goes from the bag into the hand as a left click in the inventory takes it there
    /// (<see cref="GameWorld.Wield"/>) - the one before goes into the bag. Without room a weapon swaps with the one in the
    /// hand, as on the floor (issue #1576).
    /// </summary>
    public static GameWorld GiveTo(GameWorld world, IReadOnlyList<Equipment> give, IReadOnlyDictionary<WeaponKind, StatusKind>? effects = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(give);
        foreach (var piece in give)
        {
            foreach (var player in world.Players)
            {
                GivePiece(world, player, piece);
            }

            if (piece.Weapon is { } weapon && effects is not null && effects.TryGetValue(weapon, out var effect))
            {
                world.WeaponEffects.Give(weapon, effect);
            }
        }

        return world;
    }

    private static void GivePiece(GameWorld world, Player player, Equipment piece)
    {
        world.Give(player, piece);
        if (piece.Weapon is { } weapon && Weapons.Info(weapon).Hand == WeaponHand.Melee)
        {
            world.Wield(player, weapon);
        }
    }

    private static FrozenSet<WeaponKind> CarriersOfAWorld()
    {
        var effects = new GameWorld(World.LevelParser.Parse("P")).WeaponEffects;
        return Enum.GetValues<WeaponKind>().Where(effects.CanCarry).ToFrozenSet();
    }
}
