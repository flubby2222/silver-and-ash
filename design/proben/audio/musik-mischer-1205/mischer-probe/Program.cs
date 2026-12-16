// Mess-Versuch zu Issue #1205: Der echte Mischer (MusicEngine) und die echte Raylib-Huelle (MusicStream) am Geraet.
//
// Ohne Fenster (kein InitWindow) und unhoerbar: Gleich nach InitAudioDevice wird die Gesamtlautstaerke auf 0 gesetzt.
// Gemessen wird am gemischten Ausgang: AttachAudioMixedProcessor bekommt jeden Block, den raylib an das Geraet gibt,
// VOR der Gesamtlautstaerke und NACH der Lautstaerke des Streams. Jeder Aufruf des Prozessors wird mit der Uhr
// (Stopwatch) und der Zahl der bis dahin gelieferten Frames vermerkt. Was nach dem Prozessor kommt (Geraetepuffer,
// Wandler, Lautsprecher), sieht dieser Versuch nicht: die echte Latenz bis zum Ohr bleibt offen.
//
// Aufruf: dotnet run -c Release -- [Versuchsnummer 1 bis 5 oder leer fuer alle]
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Raylib_cs;
using SilverAndAsh.Game.Audio;
using SilverAndAsh.Game.Audio.Mixer;

namespace MischerProbe;

internal static unsafe class Program
{
    private static readonly object Run = new();

    private static int Main(string[] args)
    {
        var only = args.Length > 0 ? args[0] : string.Empty;
        Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
        Raylib.InitAudioDevice();
        Raylib.SetMasterVolume(0f);
        if (!Raylib.IsAudioDeviceReady())
        {
            Console.WriteLine("Kein Audiogeraet - keine Messung.");
            return 1;
        }

        Raylib.AttachAudioMixedProcessor(&Capture.Process);
        try
        {
            foreach (var rate in new[] { 44100, 48000 })
            {
                Console.WriteLine();
                Console.WriteLine(Inv($"######## Stream mit {rate} Hz ########"));
                if (only is "" or "1")
                {
                    Layers(rate);
                }

                if (only is "" or "2")
                {
                    Stall(rate, follow: true);
                    Stall(rate, follow: false);
                }

                if (only is "3")
                {
                    break;
                }
            }

            if (only is "" or "3")
            {
                Pause();
            }

            if (only is "" or "4")
            {
                VolumeLatency();
            }
        }
        finally
        {
            Raylib.DetachAudioMixedProcessor(&Capture.Process);
            Raylib.CloseAudioDevice();
        }

        return 0;
    }

    // --- 1: Schichten und Pufferstand ----------------------------------------------------------------------------

    private static void Layers(int rate)
    {
        using var stream = MusicStream.Open(rate)!;
        var plan = ClickPlan(rate, sections: false);
        var queued = new List<double>();
        var written = 0L;
        var t0 = 0L;
        var devRate = 0.0;
        stream.BlockWritten = _ =>
        {
            // Frames, die der Strom schon gespielt hat: Geraete-Frames seit dem Start, auf die Rate des Stroms umgerechnet.
            var played = (Capture.FramesTotal - t0) * rate / (devRate > 0 ? devRate : rate);
            queued.Add(written - played);
            written += MusicStream.BlockFrames;
        };

        Capture.Reset();
        devRate = Capture.DeviceRate(rate);
        t0 = Capture.FramesTotal;
        Capture.Reset();
        stream.Start(plan, null);
        stream.SetVolume(1f);
        Loop(6.0, () => stream.Pump());
        stream.Stop();

        var capture = Capture.Snapshot();
        var offsets = ClickOffsets(capture);
        Console.WriteLine();
        Console.WriteLine(Inv($"== 1 Schichten ohne Taktuhr, {rate} Hz, 6 s"));
        Console.WriteLine(Inv($"   Geraete-Abtastrate (Frames je Sekunde am Prozessor): {devRate:0}; Aufrufe des Prozessors: {Capture.CallRange()}"));
        Console.WriteLine(Inv($"   Klickpaare {offsets.Count}, Versatz rechts - links (Geraete-Frames): {Range(offsets)}"));
        var steady = queued.Skip(2).ToList();
        Console.WriteLine(Inv($"   Puffer beim Lesen der Meldung (Frames des Stroms, nach den ersten zwei Bloecken): {steady.Min():0} bis {steady.Max():0}, Mittel {steady.Average():0}, Bloecke {queued.Count}"));
    }

    // --- 2: Stockung, mit und ohne Nachfuehren ------------------------------------------------------------------

    private static void Stall(int rate, bool follow)
    {
        using var stream = MusicStream.Open(rate)!;
        var plan = ClickPlan(rate, sections: false);
        var clock = Stopwatch.StartNew();
        CoreReading? Reading()
        {
            var ticks = clock.Elapsed.TotalSeconds * 60.0;
            return follow ? new CoreReading((long)ticks, (float)(ticks - Math.Floor(ticks)), Run) : null;
        }

        Capture.Reset();
        clock.Restart();
        stream.Start(plan, Reading());
        stream.SetVolume(1f);
        var stalled = false;
        Loop(8.0, () =>
        {
            stream.Engine.Follow(Reading());
            stream.Pump();
            if (!stalled && clock.Elapsed.TotalSeconds >= 3.0)
            {
                Thread.Sleep(300);
                stalled = true;
            }
        });
        var jumps = stream.Engine.Jumps;
        stream.Stop();

        // Die Uhr lief bei Start auf 0 und der erste Klick liegt im Inhalt bei 0 s: der Klick k soll bei k * 0,5 s erklingen.
        var heard = Capture.PeakTimes(0);
        var offsetsMs = heard.Select((wall, k) => (At: k * 0.5, Ms: (wall - (k * 0.5)) * 1000.0)).ToList();
        var before = offsetsMs.Where(o => o.At < 2.9).Select(o => o.Ms).DefaultIfEmpty(double.NaN).Average();
        var after = offsetsMs.Where(o => o.At >= 6.0).Select(o => o.Ms).DefaultIfEmpty(double.NaN).Average();
        var list = string.Join(", ", offsetsMs.Select(o => o.Ms.ToString("0", CultureInfo.InvariantCulture)));
        Console.WriteLine();
        Console.WriteLine(Inv($"== 2 Stockung 300 ms nach 3 s, {rate} Hz, Nachfuehren {(follow ? "an" : "aus")}"));
        Console.WriteLine(Inv($"   Spruenge des Mischers: {jumps}"));
        Console.WriteLine($"   Versatz Hoerzeit - Soll (ms, Zeit des Prozessor-Aufrufs, ohne Geraete-Latenz) je Klick: {list}");
        Console.WriteLine(Inv($"   vor der Stockung (Klicks vor 2,9 s): Mittel {before:0.0} ms; nach dem Aufholen (ab 6 s): Mittel {after:0.0} ms; Unterschied {after - before:0.0} ms"));
    }

    // --- 3: Pause ---------------------------------------------------------------------------------------------------

    private static void Pause()
    {
        using var stream = MusicStream.Open()!;
        var frames = MusicStream.SampleRate * 4;
        var samples = new short[frames * 2];
        const int Period = 4000;
        for (var i = 0; i < frames; i++)
        {
            var value = (short)(((i % Period) / (double)Period * 0.8 + 0.1) * short.MaxValue);
            samples[i * 2] = value;
            samples[(i * 2) + 1] = value;
        }

        var plan = new MixPlan([new MixSegment(0, new PcmClip(samples), null, 0, frames, true)]);
        Capture.Reset();
        stream.Start(plan, null);
        stream.SetVolume(1f);
        stream.SetVolume(1f);
        var paused = false;
        var resumed = false;
        var clock = Stopwatch.StartNew();
        Loop(4.0, () =>
        {
            if (!paused && clock.Elapsed.TotalSeconds >= 1.5)
            {
                stream.Pause(true);
                paused = true;
            }
            else if (paused && !resumed && clock.Elapsed.TotalSeconds >= 2.5)
            {
                stream.Pause(false);
                resumed = true;
            }

            stream.Pump();
        });
        stream.Stop();

        var capture = Capture.Snapshot();
        var (breaks, silent) = RampBreaks(capture, 0.8 / Period);
        Console.WriteLine();
        Console.WriteLine("== 3 Pause 1 s (PauseAudioStream / ResumeAudioStream, Mischer wird in der Pause nicht gefragt)");
        Console.WriteLine(Inv($"   Stille im Mitschnitt: {silent} Frames; Spruenge im Sägezahn (Inhalt nicht lückenlos weiter): {breaks}"));
        Console.WriteLine(breaks == 0 ? "   -> der Puffer bleibt erhalten, die Musik geht an derselben Stelle weiter." : "   -> der Puffer ging verloren oder der Inhalt sprang.");
    }

    // --- 4: Lautstaerke des Stroms ----------------------------------------------------------------------------------

    private static void VolumeLatency()
    {
        using var stream = MusicStream.Open()!;
        var plan = new MixPlan([new MixSegment(0, PcmClip.Constant(MusicStream.SampleRate, 0.5f, 0.5f), null, 0, MusicStream.SampleRate, true)]);
        var delays = new List<double>();
        var full = new List<double>();
        for (var trial = 0; trial < 10; trial++)
        {
            Capture.Reset();
            stream.Start(plan, null);
        stream.SetVolume(1f);
            stream.SetVolume(1f);
            Loop(0.6, () => stream.Pump());
            var callAt = Capture.FramesTotal;
            Capture.Mark();
            stream.SetVolume(0f);
            Loop(0.4, () => stream.Pump());
            stream.Stop();
            var capture = Capture.Snapshot();
            var from = (int)(Capture.MarkFrames);
            int? first = null;
            int? zero = null;
            for (var i = from; i < capture.Length / 2; i++)
            {
                var level = Math.Abs(capture[i * 2]);
                if (first is null && level < 0.45f)
                {
                    first = i - from;
                }

                if (zero is null && level < 0.005f)
                {
                    zero = i - from;
                    break;
                }
            }

            if (first is { } f && zero is { } z)
            {
                delays.Add(f * 1000.0 / Capture.RateGuess);
                full.Add(z * 1000.0 / Capture.RateGuess);
            }

            _ = callAt;
        }

        Console.WriteLine();
        Console.WriteLine("== 4 SetAudioStreamVolume(0) bei laufendem Strom, 10 Versuche (Zeit im Mitschnitt vom Aufruf an)");
        var drop = delays.DefaultIfEmpty(double.NaN).ToList();
        var silence = full.DefaultIfEmpty(double.NaN).ToList();
        Console.WriteLine(Inv($"   Versuche mit Wirkung: {delays.Count}; erste Absenkung unter 0,45: {drop.Min():0.0} bis {drop.Max():0.0} ms; Stille: {silence.Min():0.0} bis {silence.Max():0.0} ms"));
    }

    // --- Helfer -------------------------------------------------------------------------------------------------------

    /// <summary>Alle 0,5 s ein Klick: in der Basis links, in der Schicht rechts, alles in einem Abschnitt, der sich wiederholt.</summary>
    private static MixPlan ClickPlan(int rate, bool sections)
    {
        var frames = rate * 2;
        var segment = new MixSegment(0, PcmClip.Clicks(frames, rate / 2, 0), PcmClip.Clicks(frames, rate / 2, 1), 0, frames, true, GridTicks: 60, LayerStart: 1f);
        return new MixPlan(sections ? [segment] : [segment]);
    }

    private static void Loop(double seconds, Action frame)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            frame();
            Thread.Sleep(16);
        }
    }

    private static List<int> ClickOffsets(float[] capture)
    {
        var left = Capture.Peaks(capture, 0);
        var right = Capture.Peaks(capture, 1);
        var offsets = new List<int>();
        foreach (var l in left)
        {
            var near = right.Where(r => Math.Abs(r - l) < 2000).Select(r => r - l).ToList();
            if (near.Count > 0)
            {
                offsets.Add(near[0]);
            }
        }

        return offsets;
    }

    private static (int Breaks, int Silent) RampBreaks(float[] capture, double step)
    {
        var breaks = 0;
        var silent = 0;
        float? last = null;
        for (var i = 0; i < capture.Length / 2; i++)
        {
            var value = capture[i * 2];
            if (Math.Abs(value) < 0.001f)
            {
                silent++;
                continue;
            }

            if (last is { } before && value - before > 6 * step && value > before)
            {
                breaks++;
            }

            last = value;
        }

        return (breaks, silent);
    }

    private static string Range(List<int> values) =>
        values.Count == 0 ? "keine Werte" : Inv($"{values.Min()} bis {values.Max()}");

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Zeichnet auf, was raylib fuer das Geraet mischt (Stereo, float), mit der Uhrzeit jedes Aufrufs.</summary>
internal static unsafe class Capture
{
    private static readonly float[] Buffer = GC.AllocateArray<float>(48000 * 2 * 30, pinned: true);
    private static readonly long[] CallFrames = new long[200000];
    private static readonly long[] CallTicks = new long[200000];
    private static readonly int[] CallSizes = new int[200000];
    private static int _length;
    private static int _calls;
    private static long _framesTotal;
    private static int _mark;
    private static long _startTick;

    public static long FramesTotal => Interlocked.Read(ref _framesTotal);

    public static long MarkFrames => _mark;

    public static double RateGuess { get; private set; } = 48000;

    public static double StartWall => 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    public static void Process(void* data, uint frames)
    {
        var floats = (float*)data;
        var n = (int)frames * 2;
        var start = Volatile.Read(ref _length);
        var room = Math.Min(n, Buffer.Length - start);
        if (room > 0)
        {
            new Span<float>(floats, room).CopyTo(Buffer.AsSpan(start));
            Volatile.Write(ref _length, start + room);
        }

        var total = Interlocked.Add(ref _framesTotal, frames);
        var call = _calls;
        if (call < CallFrames.Length)
        {
            CallFrames[call] = total;
            CallTicks[call] = Stopwatch.GetTimestamp();
            CallSizes[call] = (int)frames;
            _calls = call + 1;
        }
    }

    public static void Reset()
    {
        Volatile.Write(ref _length, 0);
        _calls = 0;
        _startTick = Stopwatch.GetTimestamp();
    }

    public static void Mark() => _mark = Volatile.Read(ref _length) / 2;

    public static float[] Snapshot() => Buffer.AsSpan(0, Volatile.Read(ref _length)).ToArray();

    public static string CallRange()
    {
        var sizes = CallSizes.Take(Math.Min(_calls, CallSizes.Length)).Where(s => s > 0).ToList();
        return sizes.Count == 0 ? "keine" : $"{sizes.Min()} bis {sizes.Max()} Frames";
    }

    /// <summary>Die Geraete-Abtastrate: Frames je Sekunde, die der Prozessor ueber eine Sekunde geliefert bekommt.</summary>
    public static double DeviceRate(int streamRate)
    {
        var frames0 = FramesTotal;
        var t0 = Stopwatch.GetTimestamp();
        Thread.Sleep(1000);
        var rate = (FramesTotal - frames0) / Stopwatch.GetElapsedTime(t0).TotalSeconds;
        RateGuess = rate;
        return rate;
    }

    /// <summary>
    /// Die Zeiten (Sekunden seit <see cref="Reset"/>) der Spitzen im Kanal, aus der Uhrzeit des Aufrufs, in dem sie ankamen,
    /// zurueckgerechnet ueber die Frames im Aufruf (der Aufruf endet "jetzt").
    /// </summary>
    public static List<double> PeakTimes(int channel)
    {
        var capture = Snapshot();
        var peaks = Peaks(capture, channel);
        var times = new List<double>();
        var calls = Math.Min(_calls, CallFrames.Length);
        var framesBefore = 0L;
        var callIndex = 0;
        // Frame-Nummer (im Mitschnitt) -> Aufruf, der ihn lieferte.
        var ends = new long[calls];
        for (var c = 0; c < calls; c++)
        {
            framesBefore += CallSizes[c];
            ends[c] = framesBefore;
        }

        foreach (var peak in peaks)
        {
            while (callIndex < calls - 1 && ends[callIndex] <= peak)
            {
                callIndex++;
            }

            var inCall = ends[callIndex] - peak;
            var wall = ((CallTicks[callIndex] - _startTick) / (double)Stopwatch.Frequency) - (inCall / RateGuess);
            times.Add(wall);
        }

        return times;
    }

    public static List<int> Peaks(float[] stereo, int channel)
    {
        var peaks = new List<int>();
        var frames = stereo.Length / 2;
        for (var i = 0; i < frames; i++)
        {
            if (stereo[(i * 2) + channel] <= 0.3f)
            {
                continue;
            }

            var best = i;
            for (var j = i; j < Math.Min(frames, i + 64); j++)
            {
                if (stereo[(j * 2) + channel] > stereo[(best * 2) + channel])
                {
                    best = j;
                }
            }

            peaks.Add(best);
            i += 4000;
        }

        return peaks;
    }
}
