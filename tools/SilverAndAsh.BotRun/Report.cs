namespace SilverAndAsh.BotRun;

/// <summary>
/// What a bot run found: one line per finding at once (so a long run shows them early; a report that holds its lines
/// keeps them until another one takes it over, so runs side by side print in order), plus counters of what was
/// played through. Counters are printed sorted, without times, so two runs (e.g. head against main) can be diffed.
/// </summary>
internal sealed class Report(bool holdLines = false)
{
    private readonly SortedDictionary<string, int> _counts = new(StringComparer.Ordinal);
    private readonly List<string> _held = [];
    private string _section = "";

    /// <summary>The lines this report holds, in the order they were written.</summary>
    public IReadOnlyList<string> Held => _held;

    public int Findings { get; private set; }

    /// <summary>Counters from here on belong to <paramref name="mode"/>.</summary>
    public void Section(string mode) => _section = mode;

    public void Finding(string what)
    {
        Findings++;
        Count("findings");
        Write($"FINDING [{_section}] {what}");
    }

    /// <summary>A line to read that is no finding, e.g. which seed was skipped and why.</summary>
    public void Note(string what) => Write($"NOTE [{_section}] {what}");

    private void Write(string line)
    {
        if (holdLines)
        {
            _held.Add(line);
        }
        else
        {
            Console.WriteLine(line);
        }
    }

    public void Count(string what)
    {
        var key = $"{_section}: {what}";
        _counts[key] = _counts.GetValueOrDefault(key) + 1;
    }

    /// <summary>How often <paramref name="what"/> was counted in the section set last.</summary>
    public int Counted(string what) => _counts.GetValueOrDefault($"{_section}: {what}");

    /// <summary>Takes over the findings and counts of a report a run of its own wrote (issue #1404).</summary>
    public void Absorb(Report other)
    {
        other._held.ForEach(Write);
        Findings += other.Findings;
        foreach (var (what, count) in other._counts)
        {
            _counts[what] = _counts.GetValueOrDefault(what) + count;
        }
    }

    /// <summary>A finding when <paramref name="bad"/> holds; returns <paramref name="bad"/>.</summary>
    public bool Check(bool bad, string what)
    {
        if (bad)
        {
            Finding(what);
        }

        return bad;
    }

    /// <summary>Runs one scenario; an exception from the game is a finding and the next scenario still runs.</summary>
    public void Try(string context, Action scenario)
    {
        try
        {
            scenario();
        }
        catch (Exception e) when (e is not MissingCoreMember)
        {
            var cause = e is System.Reflection.TargetInvocationException { InnerException: { } inner } ? inner : e;
            Finding($"{context}: threw {cause.GetType().Name}: {cause.Message}");
        }
    }

    /// <summary>
    /// A tally of the places a mode plays round the middle of something (e.g. a portal) and the ones it skips. Skipped
    /// places are counted as "<paramref name="skipped"/> (skipped)"; <see cref="Places.Verify"/> makes it a finding if fewer
    /// than <paramref name="minPerSide"/> places were played on either side of the middle - a mode that skips every place
    /// must fail loudly, not end with "0 finding(s)" (PR #641).
    /// </summary>
    public Places Tally(string context, string skipped, int minPerSide = 1) => new(this, context, skipped, minPerSide);

    /// <summary>
    /// A tally of the places a mode skips for one known reason, counted as "<paramref name="skipped"/> (skipped)", whose
    /// number is measured (issue #688): <see cref="Exactly.Verify"/> makes it a finding unless exactly
    /// <paramref name="perSide"/> places on each side of the middle and none in the middle were skipped so. A filter that
    /// swallows more places (or fewer) than it did is seen, not hidden among other skipped places.
    /// </summary>
    public Exactly Expect(string context, string skipped, int perSide) => new(this, context, skipped, perSide);

    public sealed class Places(Report report, string context, string skipped, int minPerSide)
    {
        private readonly Sides _played = new();

        /// <summary>A place <paramref name="across"/> metres beside the middle was played (the middle itself counts for neither side).</summary>
        public void Played(float across) => _played.Add(across);

        public void Skipped() => report.Count($"{skipped} (skipped)");

        public void Verify() => report.Check(
            _played.Below < minPerSide || _played.Above < minPerSide,
            $"{context}: fewer than {minPerSide} place(s) played on a side of the middle ({_played.Below} and {_played.Above}), the rest skipped as \"{skipped}\" - the mode checks (almost) nothing");
    }

    public sealed class Exactly(Report report, string context, string skipped, int perSide)
    {
        private readonly Sides _skipped = new();

        /// <summary>A place <paramref name="across"/> metres beside the middle was skipped for this reason.</summary>
        public void Skipped(float across)
        {
            report.Count($"{skipped} (skipped)");
            _skipped.Add(across);
        }

        public void Verify()
        {
            // The count line stands there even at 0, so the number can be read and compared (issue #688).
            report._counts.TryAdd($"{report._section}: {skipped} (skipped)", 0);
            report.Check(
                _skipped.Below != perSide || _skipped.Above != perSide || _skipped.Middle != 0,
                $"{context}: {_skipped.Below}, {_skipped.Middle} and {_skipped.Above} place(s) below, in and above the middle skipped as \"{skipped}\", measured {perSide}, 0 and {perSide} - the reason skips other places than measured");
        }
    }

    // Places counted by their side of the middle; within 1 cm of it they count as the middle.
    private sealed class Sides
    {
        public int Below { get; private set; }

        public int Middle { get; private set; }

        public int Above { get; private set; }

        public void Add(float across)
        {
            if (across < -0.01f)
            {
                Below++;
            }
            else if (across > 0.01f)
            {
                Above++;
            }
            else
            {
                Middle++;
            }
        }
    }

    /// <summary>The counters and the summary line; <paramref name="played"/> names what was played.</summary>
    public void Print(string mode, string played)
    {
        Console.WriteLine();
        foreach (var (what, count) in _counts)
        {
            Console.WriteLine($"  {what}: {count}");
        }

        Console.WriteLine($"SUMMARY mode {mode}, {played}: {Findings} finding(s)");
    }
}
