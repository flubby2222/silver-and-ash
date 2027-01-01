using System.Globalization;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.BotRun;

/// <summary>The command line options of mode "gorm" (issue #1877).</summary>
internal static class GormOptions
{
    public const string Usage =
        "       gorm also: [--ways stand,inplace,step,late,bot,strict (default all)] [--sets MELEE+RANGED,... (default blade+pistol,axe+pistol,whip+pistol,blade+crossbow)] [--reaction SECONDS,... (default 0,0.25,0.4)] [--parallel N (1 to 32, default 1)] [--trace]";

    // A new option is a new line here: its name, whether a value follows, and what takes it (null, or why it cannot).
    private static readonly Dictionary<string, (bool TakesValue, Func<GormMode, string, string?> Apply)> ByName = new()
    {
        ["--ways"] = (true, Ways),
        ["--sets"] = (true, Sets),
        ["--reaction"] = (true, Reactions),
        ["--parallel"] = (true, SideBySide),
        ["--trace"] = (false, (gorm, _) => { gorm.Trace = true; return null; }),
    };

    /// <summary>True if <paramref name="name"/> is an option of mode gorm, given to it.</summary>
    public static bool Claims(string mode, string name) => mode == "gorm" && ByName.ContainsKey(name);

    /// <summary>Takes the option at <paramref name="i"/> (and its value); null, or why it cannot.</summary>
    public static string? Read(GormMode gorm, string[] args, ref int i)
    {
        var name = args[i];
        var (takesValue, apply) = ByName[name];
        if (takesValue && i + 1 >= args.Length)
        {
            return $"{name} needs a value.";
        }

        return apply(gorm, takesValue ? args[++i] : "");
    }

    private static string? Ways(GormMode gorm, string value)
    {
        var ways = new List<GormWay>();
        foreach (var part in value.Split(','))
        {
            if (!Enum.TryParse<GormWay>(part, ignoreCase: true, out var way) || int.TryParse(part, out _))
            {
                return $"--ways takes stand, inplace, step, late, bot and strict, several with commas, not '{value}'.";
            }

            ways.Add(way);
        }

        gorm.Ways = [.. ways.Distinct()];
        return null;
    }

    private static string? Sets(GormMode gorm, string value)
    {
        var sets = new List<GormSet>();
        foreach (var part in value.Split(','))
        {
            var hands = part.Split('+');
            if (hands.Length != 2
                || !FightWeapons.TryParse(hands[0], out var melee) || melee.Count != 1 || Weapons.Info(melee[0]).Hand != WeaponHand.Melee
                || !FightWeapons.TryParse(hands[1], out var ranged) || ranged.Count != 1 || Weapons.Info(ranged[0]).Hand != WeaponHand.Ranged)
            {
                return $"--sets takes pairs like blade+pistol, several with commas, not '{value}'. Known: {FightWeapons.Known}.";
            }

            sets.Add(new GormSet(melee[0], ranged[0]));
        }

        gorm.Sets = [.. sets.Distinct()];
        return null;
    }

    private static string? Reactions(GormMode gorm, string value)
    {
        var seconds = new List<float>();
        foreach (var part in value.Split(','))
        {
            if (!float.TryParse(part, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var each) || each is < 0f or > 2f)
            {
                return $"--reaction takes seconds from 0 to 2, several with commas, not '{value}'.";
            }

            seconds.Add(each);
        }

        gorm.Reactions = [.. seconds.Distinct()];
        return null;
    }

    private static string? SideBySide(GormMode gorm, string value)
    {
        if (!FightOptions.TryParallel(value, out var count, out var error))
        {
            return error;
        }

        gorm.Parallel = count;
        return null;
    }
}
