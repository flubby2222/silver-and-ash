using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.BotRun;

/// <summary>The command line options of mode "fight" that take a value, beyond the older ones (issue #1404).</summary>
internal static class FightOptions
{
    /// <summary>The most runs side by side <c>--parallel</c> takes.</summary>
    public const int MostParallel = 32;

    public const string Usage =
        "       fight also: [--reaction SECONDS[,SECONDS with --room]] [--room all|combat/NAME,...] [--melee NAME] [--ranged NAME] [--depth 0..1 (0 = nearest room, without crossbow skeletons; they start about 0.4)] [--parallel N (with --room; default 1)]";

    // A new option is a new line here: its name, and what takes its value (null, or the message why it cannot).
    public static IReadOnlyDictionary<string, Func<FightMode, string, string?>> ByName { get; } =
        new Dictionary<string, Func<FightMode, string, string?>>
        {
            ["--reaction"] = Reaction,
            ["--room"] = (fight, value) => { fight.Rooms.Choice = value; return null; },
            ["--melee"] = (fight, value) => Weapon("--melee", value, WeaponHand.Melee, kind => fight.Rooms.Melee = kind, fight),
            ["--ranged"] = (fight, value) => Weapon("--ranged", value, WeaponHand.Ranged, kind => fight.Rooms.Ranged = kind, fight),
            ["--depth"] = Depth,
            ["--parallel"] = SideBySide,
        };

    /// <summary>
    /// The message if <paramref name="option"/>, one of <see cref="ByName"/>, is given to another mode than fight, which
    /// would not read it, else null.
    /// </summary>
    public static string? Misplaced(string mode, string? option) =>
        option is null || mode == "fight" ? null : $"{option} goes with mode fight only, not with '{mode}'.";

    /// <summary>The message if the options given do not fit together, else null.</summary>
    public static string? Check(FightMode fight)
    {
        if (!fight.Rooms.Active)
        {
            return fight.Rooms.HasRoomOptions ? "--melee, --ranged, --depth and --parallel go with --room only."
                : fight.Reactions.Count > 1 ? "Several --reaction values go with --room only."
                : null;
        }

        return fight.BothHands || !ReferenceEquals(fight.Weapons, FightWeapons.All)
            ? "--room plays all three ways itself: name the weapons with --melee and --ranged, not --weapon or --both-hands."
            : null;
    }

    private static string? Reaction(FightMode fight, string value)
    {
        var seconds = new List<float>();
        foreach (var part in value.Split(','))
        {
            if (!TryNumber(part, 0f, 2f, out var each))
            {
                return $"--reaction takes seconds from 0 to 2, several with commas, not '{value}'.";
            }

            seconds.Add(each);
        }

        fight.Reactions = [.. seconds.Distinct()];
        return null;
    }

    private static string? Weapon(string option, string value, WeaponHand hand, Action<WeaponKind> set, FightMode fight)
    {
        if (!FightWeapons.TryParse(value, out var kinds) || kinds.Count != 1 || Weapons.Info(kinds[0]).Hand != hand)
        {
            return $"{option} takes one {hand.ToString().ToLowerInvariant()} weapon the bot knows, not '{value}'. Known: {FightWeapons.Known}.";
        }

        set(kinds[0]);
        fight.Rooms.HasRoomOptions = true;
        return null;
    }

    private static string? Depth(FightMode fight, string value)
    {
        if (!TryNumber(value, 0f, 1f, out var depth))
        {
            return $"--depth takes a number from 0 (nearest combat room) to 1 (farthest), not '{value}'.";
        }

        fight.Rooms.Depth = depth;
        fight.Rooms.HasRoomOptions = true;
        return null;
    }

    private static string? SideBySide(FightMode fight, string value)
    {
        if (!TryParallel(value, out var count, out var error))
        {
            return error;
        }

        fight.Rooms.Parallel = count;
        fight.Rooms.HasRoomOptions = true;
        return null;
    }

    /// <summary>Reads the value of <c>--parallel</c>, of mode fight and mode furnished alike.</summary>
    public static bool TryParallel(string value, out int count, out string? error)
    {
        var ok = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out count) && count >= 1 && count <= MostParallel;
        error = ok ? null : $"--parallel takes a whole number from 1 to {MostParallel}, not '{value}'.";
        return ok;
    }

    private static bool TryNumber(string text, float least, float most, out float number) =>
        float.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out number)
        && number >= least && number <= most;
}
