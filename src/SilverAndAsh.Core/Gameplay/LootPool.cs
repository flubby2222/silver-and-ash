namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The equipment still to be found in a run (decision records 0006 and 0008): every weapon and item lies in it once,
/// and whatever is drawn leaves it - so there are no doubles. It belongs to the world, not to a player: in co-op all
/// players find from the same pool.
/// <para>
/// A draw asks for a least tier (the tier of a chest's contents) and always gives at least that - and never more than a
/// highest tier, if one is given (an unlocked chest never gives Vampiric, issue #1306). With a small chance it tries one
/// tier higher first - a bonus, never a new floor: if that tier is used up, the draw goes back to the least tier. A tier
/// without any equipment in the game (Legendary for now, issue #1305) does not count: the bonus goes on to the next tier
/// up that has some (<see cref="ItemTiers.NextFilledAbove"/>). It is
/// an item or a weapon by their shares (<see cref="LootBalance"/>). If that kind is used up in a tier, the other kind
/// of the same tier is taken; if the whole least tier is used up, the next higher one; only if everything from the
/// least tier up is used up, there is nothing - the caller then gives extra silver instead. A chest asks for more
/// (<c>orLower</c>, issue #1568): it never stays empty while there is anything it may give, so then the next lower tier
/// with a piece is taken.
/// </para>
/// <para>
/// A piece Sirius' Relief gives (<see cref="DrawGift"/>, issue #438) comes on top of the level's loot: it is gone from
/// the pool, but a later draw still counts its place and only steps past it. So the chests and Gorm give what they would
/// have given without the throw - unless it would have been that very piece.
/// </para>
/// <para>
/// All chance comes from the pool's own generator, started from the world's seed (online co-op rule 3): the same seed
/// gives the same loot, and a draw never shifts what silver, keys or fights roll.
/// </para>
/// </summary>
public sealed class LootPool
{
    private readonly List<Equipment> _left;
    private readonly HashSet<Equipment> _given = [];   // gifts of Sirius' Relief: gone, but still in _left to keep the places
    private readonly LootBalance _values;
    private readonly Random _random;

    /// <summary>
    /// A full pool with the values <paramref name="values"/> and its generator started from <paramref name="seed"/>,
    /// without <paramref name="alreadyInRun"/> (e.g. the weapons every player starts with).
    /// </summary>
    public LootPool(int seed, LootBalance values, IEnumerable<Equipment>? alreadyInRun = null)
    {
        ArgumentNullException.ThrowIfNull(values);
        _values = values;
        _random = SeedStreams.Start(SeedStream.Equipment, seed);
        _left = [.. Equipment.All];
        foreach (var taken in alreadyInRun ?? [])
        {
            Take(taken);
        }
    }

    /// <summary>The equipment still in the pool, in the order of <see cref="Equipment.All"/>.</summary>
    public IReadOnlyList<Equipment> Left => _left.Where(IsFree).ToList().AsReadOnly();

    /// <summary>True while anything is left to draw; unlike <see cref="Left"/> without building a list.</summary>
    public bool AnyLeft => _left.Exists(IsFree);

    /// <summary>True while <paramref name="equipment"/> can still be drawn.</summary>
    public bool Contains(Equipment equipment) => _left.Contains(equipment) && IsFree(equipment);

    /// <summary>
    /// True with <paramref name="chance"/> (0 = never, 1 = always), rolled with the pool's own generator - e.g. whether a
    /// chest holds equipment at all. Kept here so that loot decisions never use the world's other generators.
    /// </summary>
    public bool Roll(float chance) => _random.NextDouble() < chance;

    /// <summary>
    /// Draws one piece of at least <paramref name="leastTier"/> and takes it out of the pool - or returns null if
    /// nothing from that tier up is left (a chest then stays open and empty). Without <paramref name="mayRise"/> the
    /// draw never tries the higher tier (the boss, whose tier is already rolled, decision record 0008). With
    /// <paramref name="item"/> the kind is not rolled but given (true = an item, false = a weapon; Gorm, issue #974) -
    /// if that kind is used up in a tier, the other kind of that tier is taken as always. With <paramref name="exact"/>
    /// the given kind is searched through all tiers from the least tier up before the other kind is taken - the loot
    /// guarantee of a level (issue #1042); only if that kind is used up from the least tier up does the other come.
    /// Nothing above <paramref name="highestTier"/> is ever given - neither by the rise nor because the tiers below are
    /// used up (issue #1306: Vampiric only from a locked chest); null then, as for an empty pool. With
    /// <paramref name="orLower"/> the draw does not give up there but goes down from the least tier (issue #1568, chests):
    /// the highest tier below it that still has a piece.
    /// </summary>
    public Equipment? Draw(
        ItemTier leastTier, bool mayRise = true, bool? item = null, bool exact = false, ItemTier highestTier = ItemTier.Vampiric, bool orLower = false)
    {
        // Both rolls come first and always, so how full the pool is never changes how many numbers a draw uses - nor
        // whether the kind is given.
        var higher = _random.NextDouble() < _values.HigherTierChance && mayRise;
        var rolledItem = _random.NextDouble() < _values.ItemShare;
        var wantItem = item ?? rolledItem;

        // The higher tier is a bonus: only that one tier is tried, then the search starts again at the least tier. An empty
        // tier in between is passed over, so the bonus never stops at a tier that cannot give anything (issue #1305).
        if (higher && ItemTiers.NextFilledAbove(leastTier) is { } up && up <= highestTier && TakeFrom(up, wantItem, exact) is { } bonus)
        {
            return bonus;
        }

        if (exact && TakeExact(leastTier, highestTier, wantItem) is { } given)
        {
            return given;
        }

        for (var tier = leastTier; tier <= highestTier; tier++)
        {
            if (TakeFrom(tier, wantItem, exact: false) is { } drawn)
            {
                return drawn;
            }
        }

        return orLower ? TakeBelow(leastTier, wantItem) : null;
    }

    /// <summary>
    /// Takes the gift of Sirius' Relief out of the pool (issue #438): a piece of <paramref name="tier"/>, an item if
    /// <paramref name="item"/> and a weapon otherwise, or the other kind of that tier; if the tier is empty the next lower
    /// one, and only if there is nothing below, the lowest one above - null for an empty pool alone. The piece is chosen
    /// with <paramref name="random"/>, the well's own generator, so the pool's own one does not move.
    /// </summary>
    public Equipment? DrawGift(ItemTier tier, bool item, Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var lowerFirst = Enum.GetValues<ItemTier>().Where(other => other <= tier).OrderDescending()
            .Concat(Enum.GetValues<ItemTier>().Where(other => other > tier).Order());
        foreach (var next in lowerFirst)
        {
            var wanted = Free(InTier(next, item));
            var choice = wanted.Count > 0 ? wanted : Free(InTier(next, !item));
            if (choice.Count > 0)
            {
                var gift = choice[random.Next(choice.Count)];
                _given.Add(gift);
                return gift;
            }
        }

        return null;
    }

    private bool IsFree(Equipment equipment) => !_given.Contains(equipment);

    private List<Equipment> Free(List<Equipment> pieces) => pieces.Where(IsFree).ToList();

    /// <summary>Takes a piece from the highest tier below <paramref name="leastTier"/> that has one (the wanted kind first), else null.</summary>
    private Equipment? TakeBelow(ItemTier leastTier, bool wantItem)
    {
        for (var tier = leastTier - 1; tier >= ItemTier.Common; tier--)
        {
            if (TakeFrom(tier, wantItem, exact: false) is { } drawn)
            {
                return drawn;
            }
        }

        return null;
    }

    /// <summary>Takes a piece of the wanted kind from <paramref name="tier"/>, else of the other kind, else null.</summary>
    private Equipment? TakeFrom(ItemTier tier, bool wantItem, bool exact)
    {
        var wanted = InTier(tier, wantItem);
        var choice = wanted.Exists(IsFree) || exact ? wanted : InTier(tier, !wantItem);
        if (!choice.Exists(IsFree))
        {
            return null;
        }

        // Rolled over all places, gifts of Sirius' Relief included (see the class); a gift passes the draw on to the next.
        var place = _random.Next(choice.Count);
        while (!IsFree(choice[place]))
        {
            place = (place + 1) % choice.Count;
        }

        var drawn = choice[place];
        _left.Remove(drawn);
        return drawn;
    }

    /// <summary>Takes a piece of exactly the wanted kind from the lowest tier from <paramref name="leastTier"/> up to <paramref name="highestTier"/> that has one, else null.</summary>
    private Equipment? TakeExact(ItemTier leastTier, ItemTier highestTier, bool wantItem)
    {
        for (var tier = leastTier; tier <= highestTier; tier++)
        {
            if (TakeFrom(tier, wantItem, exact: true) is { } drawn)
            {
                return drawn;
            }
        }

        return null;
    }

    /// <summary>
    /// Takes <paramref name="equipment"/> out of the pool without chance (the weapons a run starts with; later the
    /// merchant's wares, which chests and the boss never give). Returns false if it was not in the pool.
    /// </summary>
    public bool Take(Equipment equipment)
    {
        ArgumentNullException.ThrowIfNull(equipment);
        return IsFree(equipment) && _left.Remove(equipment);
    }

    /// <summary>
    /// Puts <paramref name="equipment"/> back into the pool, so it can be found again - the Ashen Heart once it broke
    /// (decision record 0008). Returns false if it was still in the pool.
    /// </summary>
    public bool PutBack(Equipment equipment)
    {
        ArgumentNullException.ThrowIfNull(equipment);
        if (_given.Remove(equipment))
        {
            return true;   // a gift never left its place
        }

        if (_left.Contains(equipment))
        {
            return false;
        }

        // Back at its place in the list, so the order (and with it every later draw) only depends on what is left.
        var place = _left.Count(left => IndexOf(left) < IndexOf(equipment));
        _left.Insert(place, equipment);
        return true;
    }

    private List<Equipment> InTier(ItemTier tier, bool items) =>
        _left.Where(left => left.Tier == tier && left.IsWeapon != items).ToList();

    private static int IndexOf(Equipment equipment)
    {
        for (var i = 0; i < Equipment.All.Count; i++)
        {
            if (Equipment.All[i] == equipment)
            {
                return i;
            }
        }

        throw new ArgumentException($"{equipment} is no equipment of the game.", nameof(equipment));
    }
}
