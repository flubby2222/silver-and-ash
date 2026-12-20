using System.Globalization;
using System.Text;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Game.Audio.Mixer;

/// <summary>The text file beside the recording: what it is, the time of every seam in the file, and what the walk did.</summary>
internal static class MarksText
{
    /// <summary>The marks of <paramref name="plan"/> (a seam is where a segment begins) and <paramref name="events"/>.</summary>
    public static string Of(IReadOnlyList<(long Tick, string Text)> events, MixPlan plan, MusicClips clips, RenderOptions options, long ticks)
    {
        var text = new StringBuilder();
        text.AppendLine("# Mitschnitt zu Issue 1254 (Bossmusik-Ablauf) - Zeitmarken");
        text.AppendLine(CultureInfo.InvariantCulture, $"# Länge {Time(ticks)}, Lautstärke: Master-Regler {options.Master:0.0#} (wie im Spiel), nichts abgespielt, offline gerendert.");
        text.AppendLine("# Gerendert über denselben Weg wie im Spiel: Weltplan (GameWorld.Music) -> MusicPlanAdapter -> MixRenderer.");
        text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"# Jedes Stück spielt mit seiner Lautstärke aus dem Weltplan (Issue 1294), die Bossmusik mit music.bossVolume {options.Music.BossVolume:0.0#}."));
        text.AppendLine("# Zeilen: Zeit<TAB>Art<TAB>Text. NAHT = hier beginnt ein neuer Abschnitt oder ein neues Stück (Eingang für tools/audio/naht_pruefen.py), EREIGNIS = was die Spielfigur tut.");
        text.AppendLine("# Zeit\tArt\tText");
        var rows = events.Select(e => (e.Tick, Line: $"{Time(e.Tick)}\tEREIGNIS\t{e.Text}")).ToList();
        for (var i = 1; i < plan.Segments.Count; i++)
        {
            var from = plan.Segments[i - 1];
            var to = plan.Segments[i];
            var fade = to.CrossFadeTicks > 0 ? $" (Überblendung {to.CrossFadeTicks / 60.0:0.0#} s)" : string.Empty;
            rows.Add((to.StartTick, $"{Time(to.StartTick)}\tNAHT\t{Name(from, clips)} -> {Name(to, clips)}{fade}"));
        }

        foreach (var row in rows.OrderBy(r => r.Tick).Select(r => r.Line))
        {
            text.AppendLine(row);
        }

        return text.ToString();
    }

    private static string Time(long ticks)
    {
        var seconds = ticks / 60.0;
        return string.Create(CultureInfo.InvariantCulture, $"{(int)(seconds / 60)}:{seconds % 60:00.000}");
    }

    private static string Name(MixSegment segment, MusicClips clips)
    {
        var track = clips.TrackOf(segment.Base);
        var piece = MusicPieces.InRun.GetValueOrDefault(track);
        // Percussion and phase 2 are the same bars; the one that loops is phase 2.
        var section = piece?.Sections.FirstOrDefault(s =>
            s.Loops == segment.Loops
            && (s.FirstBar - 1) * piece.TicksPerBar * Renderer.FramesPerTick == segment.FirstFrame
            && s.Bars * piece.TicksPerBar * Renderer.FramesPerTick == segment.Frames);
        return section is null ? track.ToString() : $"{track}/{section.Name}";
    }
}
