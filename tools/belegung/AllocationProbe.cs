// Copied into a measuring copy of SilverAndAsh.Core by tools/belegung.py (issue #661) - not part of the game. It counts
// the bytes the thread allocates inside GameWorld.Tick, per method of Core, and a checksum of where everybody stands.
using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;

/// <summary>The measuring point of one tick (<see cref="Begin"/>, <see cref="End"/>) and of one method (<see cref="Enter"/>).</summary>
public static class AllocationProbe
{
    private static readonly int AtLeast = int.Parse(Environment.GetEnvironmentVariable("BELEGUNG_GEGNER") ?? "0", CultureInfo.InvariantCulture);
    private static readonly List<long> PerTick = [];
    private static readonly long[] Own = new long[ProbeNames.All.Length + 1];
    private static readonly long[] Whole = new long[ProbeNames.All.Length + 1];
    private static readonly long[] Calls = new long[ProbeNames.All.Length + 1];
    private static readonly long[] OwnBefore = new long[ProbeNames.All.Length + 1];
    private static readonly long[] OwnInLargest = new long[ProbeNames.All.Length + 1];
    private static readonly long[] Children = new long[1024];
    private static int s_depth;
    private static bool s_counts;
    private static ulong s_checksum;
    private static long s_ticks;
    private static long s_largest;

    static AllocationProbe() => AppDomain.CurrentDomain.ProcessExit += (_, _) => Write();

    /// <summary>Right before the tick; the value goes to <see cref="End"/>.</summary>
    public static long Begin(GameWorld world)
    {
        s_counts = world.Enemies.Count(enemy => !enemy.IsDead && !enemy.IsHidden) >= AtLeast;
        s_depth = 0;
        Children[0] = 0;
        return GC.GetAllocatedBytesForCurrentThread();
    }

    /// <summary>Right after the tick.</summary>
    public static void End(GameWorld world, long begun)
    {
        var bytes = GC.GetAllocatedBytesForCurrentThread() - begun;
        if (s_counts)
        {
            PerTick.Add(bytes);
            for (var id = 0; bytes > s_largest && id < Own.Length; id++)
            {
                OwnInLargest[id] = Own[id] - OwnBefore[id];
            }

            s_largest = Math.Max(s_largest, bytes);
            Own.CopyTo(OwnBefore, 0);
        }

        s_counts = false;
        s_ticks++;
        var hash = new Hash();
        hash.Add(world.Ticks);
        foreach (var player in world.Players)
        {
            hash.Add(player.Position);
            hash.Add(player.Health);
        }

        foreach (var target in world.Targets)
        {
            hash.Add(target.Id);
            hash.Add(target.Body.Position);
            hash.Add(target.IsHittable ? 1 : 0);
        }

        hash.Add(world.Events.Count);
        s_checksum = (s_checksum * 1_000_003) + hash.Value;
    }

    /// <summary>First line of every method in the measuring copy.</summary>
    public static Scope Enter(int id) => new(id);

    private static void Write()
    {
        if (Environment.GetEnvironmentVariable("BELEGUNG_AUSGABE") is not { } file)
        {
            return;
        }

        PerTick.Sort();
        double count = Math.Max(1, PerTick.Count);
        var lines = new List<string>
        {
            string.Create(CultureInfo.InvariantCulture, $"checksum\t{s_checksum:x16}\t{s_ticks}"),
            string.Create(CultureInfo.InvariantCulture,
                $"ticks\t{PerTick.Count}\t{PerTick.Sum() / count:0.0}\t{(PerTick.Count == 0 ? 0 : PerTick[PerTick.Count / 2])}\t{(PerTick.Count == 0 ? 0 : PerTick[^1])}"),
        };
        for (var id = 0; id < ProbeNames.All.Length; id++)
        {
            if (Calls[id] > 0)
            {
                lines.Add(string.Create(CultureInfo.InvariantCulture,
                    $"method\t{Own[id] / count:0.00}\t{Whole[id] / count:0.00}\t{Calls[id] / count:0.000}\t{OwnInLargest[id]}\t{ProbeNames.All[id]}"));
            }
        }

        File.WriteAllLines(file, lines);
    }

    /// <summary>One call of a method: what it allocates itself, without the methods it calls.</summary>
    public readonly ref struct Scope
    {
        private readonly int _id;
        private readonly long _begun;

        internal Scope(int id)
        {
            _id = s_counts ? id : -1;
            if (_id >= 0)
            {
                Children[++s_depth] = 0;
                _begun = GC.GetAllocatedBytesForCurrentThread();
            }
        }

        /// <summary>The end of the call.</summary>
        public void Dispose()
        {
            if (_id < 0)
            {
                return;
            }

            var bytes = GC.GetAllocatedBytesForCurrentThread() - _begun;
            Own[_id] += bytes - Children[s_depth];
            Whole[_id] += bytes;
            Calls[_id]++;
            Children[--s_depth] += bytes;
        }
    }

    private struct Hash
    {
        public ulong Value { get; private set; }

        public void Add(long number) => Value = (Value ^ (ulong)number) * 1099511628211;

        public void Add(Vector3 point)
        {
            Add(BitConverter.SingleToInt32Bits(point.X));
            Add(BitConverter.SingleToInt32Bits(point.Y));
            Add(BitConverter.SingleToInt32Bits(point.Z));
        }
    }
}
