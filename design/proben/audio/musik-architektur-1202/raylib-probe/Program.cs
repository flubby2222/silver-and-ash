// Mess-Versuch zu Issue #1202: Was kann Raylib-cs 8.1.0 (raylib 6) bei der Musik?
//   1. Zwei Musik-Streams, im selben Bild gestartet: laufen sie samplegenau synchron, auch nach einer Stockung?
//   2. Ein Abschnitt an den naechsten: wie gross ist die Luecke mit zwei Music-Streams (A endet, B startet)?
//   3. Ausweg: eigener AudioStream, den das Programm selbst fuellt (Abschnitte aneinander, Schichten gemischt).
//
// Ohne Fenster (kein InitWindow) und unhoerbar: Gleich nach InitAudioDevice wird die Gesamtlautstaerke auf 0 gesetzt.
// Gemessen wird am gemischten Ausgang: AttachAudioMixedProcessor bekommt jeden Block, den raylib an das Geraet gibt,
// VOR der Gesamtlautstaerke (miniaudio wendet sie erst danach an). Die Testsignale erzeugt das Programm selbst:
//   klick-links/-rechts: alle 0,5 s ein kurzer Impuls nur links bzw. nur rechts (Versatz = Abstand der Impulse);
//   abschnitt-a/-b: 2,0 s Gleichpegel 0,5 bzw. 0,3 (Luecke = Proben dazwischen mit Pegel nahe 0, Ueberlappung = 0,8).
// Die OGG-Fassungen kodiert ffmpeg (libvorbis, unsichtbar gestartet).
//
// Aufruf: dotnet run -c Release -- <ordner fuer die Testsignale>
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Raylib_cs;

namespace RaylibProbe;

internal static unsafe class Program
{
    private const int FileRate = 44100;
    private const int Trials = 10;

    private static int Main(string[] args)
    {
        if (args.Length is < 1 or > 2)
        {
            Console.Error.WriteLine("Aufruf: dotnet run -c Release -- <ordner fuer die Testsignale> [Anfang der Versuchsnummern, etwa 2]");
            return 2;
        }

        var dir = Path.GetFullPath(args[0]);
        _only = args.Length > 1 ? args[1] : string.Empty;
        Directory.CreateDirectory(dir);
        Signals.Write(dir);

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
            var rate = Capture.MeasureDeviceRate();
            Console.WriteLine(Inv($"Geraete-Abtastrate (aus dem Abstand der Klicks): {rate} Hz"));

            Report("1a Zwei Music-Streams, WAV, gleich gestartet, 6 s", () => SyncMusic(dir, "wav", stallAt: -1, rate));
            Report("1b Zwei Music-Streams, OGG, gleich gestartet, 6 s", () => SyncMusic(dir, "ogg", stallAt: -1, rate));
            Report("1c Zwei Music-Streams, OGG, 300 ms Stockung nach 3 s", () => SyncMusic(dir, "ogg", stallAt: 3.0, rate));
            Report("1d Zweiter Stream spaeter per Seek auf die Position des ersten (OGG)", () => SeekJoin(dir, rate));
            Report("2a Abschnitt A -> B, zwei Music-Streams, WAV", () => ChainMusic(dir, "wav", rate));
            Report("2b Abschnitt A -> B, zwei Music-Streams, OGG", () => ChainMusic(dir, "ogg", rate));
            Report("2c Abschnitt A -> B, zwei Music-Streams, B nach GetMusicTimePlayed(A) vorgestartet, OGG", () => ChainMusicByTime(dir, rate));
            Report("3a Abschnitt A -> B, eigener AudioStream, OGG dekodiert", () => ChainOwn(dir, "ogg", stallAt: -1, rate));
            Report("3b Abschnitt A -> B, eigener AudioStream, OGG, 300 ms Stockung 0,15 s vor der Grenze", () => ChainOwn(dir, "ogg", stallAt: 1.65, rate));
            Report("3c Zwei Schichten im eigenen AudioStream gemischt (OGG), 300 ms Stockung", () => SyncOwn(dir, rate));
            Report("4  Laenge nach dem Dekodieren (OGG, Soll 88200 Frames je 2-s-Abschnitt)", () => DecodedLengths(dir));
        }
        finally
        {
            Raylib.DetachAudioMixedProcessor(&Capture.Process);
            Raylib.CloseAudioDevice();
        }

        return 0;
    }

    private static string _only = string.Empty;

    private static void Report(string title, Func<IEnumerable<string>> measure)
    {
        if (!title.StartsWith(_only, StringComparison.Ordinal))
        {
            return;
        }

        var lines = measure();
        Console.WriteLine();
        Console.WriteLine("== " + title);
        foreach (var line in lines)
        {
            Console.WriteLine("   " + line);
        }
    }

    // --- 1: zwei Music-Streams -------------------------------------------------------------------------------------

    private static List<string> SyncMusic(string dir, string ext, double stallAt, int rate)
    {
        var offsets = new List<int>();
        var lines = new List<string>();
        var lost = 0;
        for (var trial = 0; trial < Trials; trial++)
        {
            var a = Raylib.LoadMusicStream(Path.Combine(dir, "klick-links." + ext));
            var b = Raylib.LoadMusicStream(Path.Combine(dir, "klick-rechts." + ext));
            Thread.Sleep(Random.Shared.Next(0, 40)); // anderer Stand des Geraete-Takts je Versuch
            Capture.Reset();
            Raylib.PlayMusicStream(a);
            Raylib.PlayMusicStream(b);
            RunFrames(6.0, stallAt, () =>
            {
                Raylib.UpdateMusicStream(a);
                Raylib.UpdateMusicStream(b);
            });
            Raylib.StopMusicStream(a);
            Raylib.StopMusicStream(b);
            Raylib.UnloadMusicStream(a);
            Raylib.UnloadMusicStream(b);
            var (o, missing) = Analysis.ClickOffsets(Capture.Snapshot());
            lost += missing;
            offsets.AddRange(o);
            lines.Add(Inv($"Versuch {trial + 1}: {o.Count} Klickpaare, Versatz rechts-links {Range(o)} Frames"));
        }

        lines.Add(Inv($"GESAMT: Versatz {Range(offsets)} Frames = {Ms(offsets, rate)}; Klicks ohne Partner: {lost}"));
        return lines;
    }

    private static List<string> SeekJoin(string dir, int rate)
    {
        var offsets = new List<int>();
        var lines = new List<string>();
        for (var trial = 0; trial < Trials; trial++)
        {
            var a = Raylib.LoadMusicStream(Path.Combine(dir, "klick-links.ogg"));
            var b = Raylib.LoadMusicStream(Path.Combine(dir, "klick-rechts.ogg"));
            Capture.Reset();
            Raylib.PlayMusicStream(a);
            var joined = false;
            var clock = Stopwatch.StartNew();
            RunFrames(6.0, -1, () =>
            {
                Raylib.UpdateMusicStream(a);
                if (!joined && clock.Elapsed.TotalSeconds > 2.0 + (trial * 0.013))
                {
                    Raylib.SeekMusicStream(b, Raylib.GetMusicTimePlayed(a));
                    Raylib.PlayMusicStream(b);
                    joined = true;
                }

                if (joined)
                {
                    Raylib.UpdateMusicStream(b);
                }
            });
            Raylib.UnloadMusicStream(a);
            Raylib.UnloadMusicStream(b);
            var (o, _) = Analysis.ClickOffsets(Capture.Snapshot());
            offsets.AddRange(o);
            lines.Add(Inv($"Versuch {trial + 1}: {o.Count} Klickpaare, Versatz {Range(o)} Frames"));
        }

        lines.Add(Inv($"GESAMT: Versatz {Range(offsets)} Frames = {Ms(offsets, rate)}"));
        return lines;
    }

    // --- 2: Abschnitt an Abschnitt mit zwei Music-Streams ----------------------------------------------------------

    private static List<string> ChainMusic(string dir, string ext, int rate)
    {
        var gaps = new List<int>();
        var lines = new List<string>();
        for (var trial = 0; trial < Trials; trial++)
        {
            var a = Raylib.LoadMusicStream(Path.Combine(dir, "abschnitt-a." + ext));
            var b = Raylib.LoadMusicStream(Path.Combine(dir, "abschnitt-b." + ext));
            a.Looping = false;
            b.Looping = false;
            Thread.Sleep(Random.Shared.Next(0, 40));
            Capture.Reset();
            Raylib.PlayMusicStream(a);
            var started = false;
            RunFrames(4.6, -1, () =>
            {
                Raylib.UpdateMusicStream(a);
                if (!started && !Raylib.IsMusicStreamPlaying(a))
                {
                    Raylib.PlayMusicStream(b);
                    started = true;
                }

                if (started)
                {
                    Raylib.UpdateMusicStream(b);
                }
            });
            Raylib.UnloadMusicStream(a);
            Raylib.UnloadMusicStream(b);
            var seam = Analysis.Seam(Capture.Snapshot());
            gaps.Add(seam.Gap);
            lines.Add(Inv($"Versuch {trial + 1}: {seam}"));
        }

        lines.Add(Inv($"GESAMT: Luecke {Range(gaps)} Frames = {Ms(gaps, rate)}"));
        return lines;
    }

    // B is started as soon as A's reported play time is within half a frame of its end.
    private static List<string> ChainMusicByTime(string dir, int rate)
    {
        var gaps = new List<int>();
        var overlaps = new List<int>();
        var lines = new List<string>();
        for (var trial = 0; trial < Trials; trial++)
        {
            var a = Raylib.LoadMusicStream(Path.Combine(dir, "abschnitt-a.ogg"));
            var b = Raylib.LoadMusicStream(Path.Combine(dir, "abschnitt-b.ogg"));
            a.Looping = false;
            b.Looping = false;
            var length = Raylib.GetMusicTimeLength(a);
            Thread.Sleep(Random.Shared.Next(0, 40));
            Capture.Reset();
            Raylib.PlayMusicStream(a);
            var started = false;
            RunFrames(4.6, -1, () =>
            {
                Raylib.UpdateMusicStream(a);
                if (!started && Raylib.GetMusicTimePlayed(a) >= length - 0.008f)
                {
                    Raylib.PlayMusicStream(b);
                    started = true;
                }

                if (started)
                {
                    Raylib.UpdateMusicStream(b);
                }
            });
            Raylib.UnloadMusicStream(a);
            Raylib.UnloadMusicStream(b);
            var seam = Analysis.Seam(Capture.Snapshot());
            gaps.Add(seam.Gap);
            overlaps.Add(seam.Overlap);
            lines.Add(Inv($"Versuch {trial + 1}: {seam}"));
        }

        lines.Add(Inv($"GESAMT: Luecke {Range(gaps)} Frames = {Ms(gaps, rate)}; Ueberlappung {Range(overlaps)} Frames = {Ms(overlaps, rate)}"));
        return lines;
    }

    // --- 3: eigener AudioStream -------------------------------------------------------------------------------------

    // Feeds `source` (interleaved stereo float at 44,1 kHz) into one AudioStream, block by block, as a game would.
    private static void PlayOwn(float[] source, double seconds, double stallAt)
    {
        const int block = 4096;
        Raylib.SetAudioStreamBufferSizeDefault(block);
        var stream = Raylib.LoadAudioStream(FileRate, 32, 2);
        var cursor = 0;
        var chunk = new float[block * 2];
        void Feed()
        {
            while (Raylib.IsAudioStreamProcessed(stream))
            {
                Array.Clear(chunk);
                var n = Math.Min(chunk.Length, source.Length - cursor);
                if (n > 0)
                {
                    Array.Copy(source, cursor, chunk, 0, n);
                    cursor += n;
                }

                fixed (float* p = chunk)
                {
                    Raylib.UpdateAudioStream(stream, p, block);
                }
            }
        }

        // Fill only after PlayAudioStream: blocks queued before it were lost in a first try (8192 frames).
        Capture.Reset();
        Raylib.PlayAudioStream(stream);
        Feed();
        RunFrames(seconds, stallAt, Feed);
        Raylib.StopAudioStream(stream);
        Raylib.UnloadAudioStream(stream);
    }

    private static List<string> ChainOwn(string dir, string ext, double stallAt, int rate)
    {
        var a = Decode(Path.Combine(dir, "abschnitt-a." + ext));
        var b = Decode(Path.Combine(dir, "abschnitt-b." + ext));
        var gaps = new List<int>();
        var lines = new List<string>();
        for (var trial = 0; trial < Trials; trial++)
        {
            Thread.Sleep(Random.Shared.Next(0, 40));
            PlayOwn([.. a, .. b], 4.6, stallAt);
            var seam = Analysis.Seam(Capture.Snapshot());
            gaps.Add(seam.Gap);
            lines.Add(Inv($"Versuch {trial + 1}: {seam}"));
        }

        lines.Add(Inv($"GESAMT: Luecke {Range(gaps)} Frames = {Ms(gaps, rate)}"));
        return lines;
    }

    private static List<string> SyncOwn(string dir, int rate)
    {
        var a = Decode(Path.Combine(dir, "klick-links.ogg"));
        var b = Decode(Path.Combine(dir, "klick-rechts.ogg"));
        var mix = new float[Math.Min(a.Length, b.Length)];
        for (var i = 0; i < mix.Length; i++)
        {
            mix[i] = a[i] + b[i];
        }

        var offsets = new List<int>();
        var lines = new List<string>();
        for (var trial = 0; trial < 3; trial++)
        {
            PlayOwn(mix, 6.0, 3.0);
            var (o, missing) = Analysis.ClickOffsets(Capture.Snapshot());
            offsets.AddRange(o);
            lines.Add(Inv($"Versuch {trial + 1}: {o.Count} Klickpaare, Versatz {Range(o)} Frames, ohne Partner {missing}"));
        }

        lines.Add(Inv($"GESAMT: Versatz {Range(offsets)} Frames = {Ms(offsets, rate)}"));
        return lines;
    }

    private static List<string> DecodedLengths(string dir)
    {
        var lines = new List<string>();
        foreach (var name in new[] { "abschnitt-a.ogg", "abschnitt-b.ogg" })
        {
            var music = Raylib.LoadMusicStream(Path.Combine(dir, name));
            var wave = Decode(Path.Combine(dir, name));
            lines.Add(Inv($"{name}: Music.FrameCount {music.FrameCount}, LoadWave {wave.Length / 2} Frames"));
            Raylib.UnloadMusicStream(music);
        }

        return lines;
    }

    private static float[] Decode(string path)
    {
        var wave = Raylib.LoadWave(path);
        Raylib.WaveFormat(ref wave, FileRate, 32, 2);
        var samples = Raylib.LoadWaveSamples(wave);
        var result = new float[wave.FrameCount * 2];
        new Span<float>(samples, result.Length).CopyTo(result);
        Raylib.UnloadWaveSamples(samples);
        Raylib.UnloadWave(wave);
        return result;
    }

    // One "game loop": `frame` about 60 times a second for `seconds`; at `stallAt` one frame takes 300 ms.
    private static void RunFrames(double seconds, double stallAt, Action frame)
    {
        var clock = Stopwatch.StartNew();
        var stalled = stallAt < 0;
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            frame();
            if (!stalled && clock.Elapsed.TotalSeconds >= stallAt)
            {
                Thread.Sleep(300);
                stalled = true;
            }

            Thread.Sleep(16);
        }
    }

    private static string Range(List<int> values) =>
        values.Count == 0 ? "keine Werte" : Inv($"{values.Min()} bis {values.Max()}");

    private static string Ms(List<int> values, int rate) =>
        values.Count == 0 ? "-" : Inv($"{values.Min() * 1000.0 / rate:0.00} bis {values.Max() * 1000.0 / rate:0.00} ms");

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Records what raylib mixes for the device (stereo float), from the last <see cref="Reset"/> on.</summary>
internal static unsafe class Capture
{
    private static readonly float[] Buffer = GC.AllocateArray<float>(48000 * 2 * 20, pinned: true);
    private static int _length;
    private static long _framesTotal;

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

        Interlocked.Add(ref _framesTotal, frames);
    }

    public static void Reset() => Volatile.Write(ref _length, 0);

    public static float[] Snapshot() => Buffer.AsSpan(0, Volatile.Read(ref _length)).ToArray();

    // The device rate from two clicks 0.5 s apart in the left file.
    public static int MeasureDeviceRate()
    {
        var a = Raylib.LoadMusicStream("klick-links.wav");
        Reset();
        Raylib.PlayMusicStream(a);
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < 2.0)
        {
            Raylib.UpdateMusicStream(a);
            Thread.Sleep(16);
        }

        Raylib.UnloadMusicStream(a);
        var peaks = Analysis.Peaks(Snapshot(), 0);
        return peaks.Count < 2 ? 0 : (peaks[1] - peaks[0]) * 2;
    }
}

internal static class Analysis
{
    // Click positions (frame index) in one channel: a value over 0.3, refined to the local maximum.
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

    // For each left click the nearest right click (within 0.2 s): offset right minus left in frames.
    public static (List<int> Offsets, int Missing) ClickOffsets(float[] stereo)
    {
        var left = Peaks(stereo, 0);
        var right = Peaks(stereo, 1);
        var offsets = new List<int>();
        var missing = 0;
        foreach (var l in left)
        {
            var nearest = right.Count == 0 ? int.MaxValue : right.MinBy(r => Math.Abs(r - l));
            if (Math.Abs(nearest - l) < 9600)
            {
                offsets.Add(nearest - l);
            }
            else
            {
                missing++;
            }
        }

        missing += Math.Max(0, right.Count - offsets.Count);
        return (offsets, missing);
    }

    public readonly record struct SeamResult(int Gap, int Overlap, int LastA, int FirstB, int Dropout = 0)
    {
        public override string ToString() =>
            string.Create(CultureInfo.InvariantCulture, $"Luecke {Gap} Frames (A zuletzt bei Frame {LastA}, B ab Frame {FirstB}), Ueberlappung {Overlap} Frames, Aussetzer {Dropout} Frames");
    }

    // Section A holds a constant level, section B a lower one (left channel). raylib scales both by its pan gain
    // (about 0.71 at centre), so the levels are read from the capture itself: A at 0.45 s, B 0.45 s after A ended.
    // Gap = frames between A and B that are near silence; overlap = frames louder than A (both playing at once).
    public static SeamResult Seam(float[] stereo)
    {
        var frames = stereo.Length / 2;
        const int probe = 20000;
        if (frames < probe)
        {
            return new SeamResult(-1, 0, -1, -1);
        }

        var levelA = stereo[probe * 2];
        int lastA = -1, overlap = 0;
        for (var i = 0; i < frames; i++)
        {
            var x = stereo[i * 2];
            if (MathF.Abs(x - levelA) < 0.1f * levelA)
            {
                lastA = i;
            }

            if (x > levelA * 1.2f)
            {
                overlap++;
            }
        }

        if (lastA < 0 || lastA + probe >= frames)
        {
            return new SeamResult(-1, overlap, lastA, -1);
        }

        // The files hold 0.5 and 0.3: B has 0.6 times the level of A after the same gain.
        var levelB = levelA * 0.6f;
        var firstB = -1;
        var gap = 0;
        for (var i = lastA + 1; i < frames; i++)
        {
            var x = stereo[i * 2];
            if (MathF.Abs(x - levelB) < 0.1f * levelB)
            {
                firstB = i;
                break;
            }

            if (MathF.Abs(x) < 0.05f * levelA)
            {
                gap++;
            }
        }

        // Dropouts: silent frames anywhere from the start of A to the last frame of B, besides the gap.
        var lastB = firstB;
        for (var i = frames - 1; firstB >= 0 && i > firstB; i--)
        {
            if (MathF.Abs(stereo[i * 2] - levelB) < 0.1f * levelB)
            {
                lastB = i;
                break;
            }
        }

        var silent = 0;
        for (var i = 0; i <= lastB; i++)
        {
            if (MathF.Abs(stereo[i * 2]) < 0.05f * levelA)
            {
                silent++;
            }
        }

        return new SeamResult(firstB < 0 ? -1 : gap, overlap, lastA, firstB, Math.Max(0, silent - gap));
    }
}

internal static class Signals
{
    private const int Rate = 44100;

    public static void Write(string dir)
    {
        Directory.SetCurrentDirectory(dir);
        WriteWav("klick-links.wav", Clicks(left: true));
        WriteWav("klick-rechts.wav", Clicks(left: false));
        WriteWav("abschnitt-a.wav", Level(0.5f));
        WriteWav("abschnitt-b.wav", Level(0.3f));
        foreach (var name in new[] { "klick-links", "klick-rechts", "abschnitt-a", "abschnitt-b" })
        {
            Ogg(name);
        }
    }

    // 8 s, every 0.5 s (from 0.25 s) a 32-sample Hann pulse of 0.8 on one channel.
    private static float[] Clicks(bool left)
    {
        var x = new float[Rate * 8 * 2];
        for (var k = 0; k < 16; k++)
        {
            var start = (int)((0.25 + (k * 0.5)) * Rate);
            for (var j = 0; j < 32; j++)
            {
                var v = 0.8f * (0.5f - (0.5f * MathF.Cos(2f * MathF.PI * j / 31f)));
                x[((start + j) * 2) + (left ? 0 : 1)] = v;
            }
        }

        return x;
    }

    // 2.0 s (88 200 frames) of a constant level on both channels.
    private static float[] Level(float v)
    {
        var x = new float[Rate * 2 * 2];
        Array.Fill(x, v);
        return x;
    }

    private static void WriteWav(string path, float[] stereo)
    {
        using var w = new BinaryWriter(File.Create(path));
        var bytes = stereo.Length * 2;
        w.Write("RIFF"u8);
        w.Write(36 + bytes);
        w.Write("WAVEfmt "u8);
        w.Write(16);
        w.Write((short)1);
        w.Write((short)2);
        w.Write(Rate);
        w.Write(Rate * 4);
        w.Write((short)4);
        w.Write((short)16);
        w.Write("data"u8);
        w.Write(bytes);
        foreach (var v in stereo)
        {
            w.Write((short)Math.Clamp(MathF.Round(v * 32768f), -32768f, 32767f));
        }
    }

    private static void Ogg(string name)
    {
        var info = new ProcessStartInfo("ffmpeg")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
        };
        foreach (var arg in new[] { "-y", "-loglevel", "error", "-i", name + ".wav", "-c:a", "libvorbis", "-q:a", "6", name + ".ogg" })
        {
            info.ArgumentList.Add(arg);
        }

        using var process = Process.Start(info)!;
        var error = process.StandardError.ReadToEnd();
        if (!process.WaitForExit(60_000) || process.ExitCode != 0)
        {
            throw new InvalidOperationException("ffmpeg: " + error);
        }
    }
}
