namespace SilverAndAsh.BotRun;

/// <summary>The command line options of mode "run" (issue #1859).</summary>
internal static class RunOptions
{
    public const string Usage =
        "       run also: [--order shortest|all (default all)] [--weapon NAME (default: blade and pistol)] [--mortal] [--parallel N (1 to 32, default 1)]";

    // A new option is a new line here: its name, whether a value follows, and what takes it (null, or why it cannot).
    private static readonly Dictionary<string, (bool TakesValue, Func<RunMode, string, string?> Apply)> ByName = new()
    {
        ["--order"] = (true, Order),
        ["--weapon"] = (true, Weapon),
        ["--mortal"] = (false, (run, _) => { run.Mortal = true; return null; }),
        ["--parallel"] = (true, SideBySide),
    };

    /// <summary>True if <paramref name="name"/> is an option of mode run, given to it.</summary>
    public static bool Claims(string mode, string name) => mode == "run" && ByName.ContainsKey(name);

    /// <summary>Takes the option at <paramref name="i"/> (and its value); null, or why it cannot.</summary>
    public static string? Read(RunMode run, string[] args, ref int i)
    {
        var name = args[i];
        var (takesValue, apply) = ByName[name];
        if (takesValue && i + 1 >= args.Length)
        {
            return $"{name} needs a value.";
        }

        return apply(run, takesValue ? args[++i] : "");
    }

    private static string? Order(RunMode run, string value)
    {
        if (!Enum.TryParse<RunOrder>(value, ignoreCase: true, out var order) || int.TryParse(value, out _))
        {
            return $"--order takes 'shortest' or 'all', not '{value}'.";
        }

        run.Order = order;
        return null;
    }

    private static string? Weapon(RunMode run, string value)
    {
        if (!FightWeapons.TryParse(value, out var kinds) || kinds.Count != 1)
        {
            return $"--weapon of mode run takes one weapon the bot knows, not '{value}'. Known: {FightWeapons.Known}.";
        }

        run.Weapon = kinds[0];
        return null;
    }

    private static string? SideBySide(RunMode run, string value)
    {
        if (!FightOptions.TryParallel(value, out var count, out var error))
        {
            return error;
        }

        run.Parallel = count;
        return null;
    }
}
