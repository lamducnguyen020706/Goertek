using System.Diagnostics;
using Ptcc;
internal static class Soak
{
    public static void Run(string root, TimeProvider clock, DateOnly begin)
    {
        var process = Process.GetCurrentProcess(); var watch = Stopwatch.StartNew();
        long min = long.MaxValue, max = 0; int loops = 0; var cpu = process.TotalProcessorTime;
        using var station = new Station(root, clock);
        while (watch.Elapsed < TimeSpan.FromSeconds(60))
        {
            station.Tick(); if (!station.Sync()) throw new IOException(station.SyncMessage);
            _ = station.Slots(begin, begin.AddMonths(4)); process.Refresh();
            min = Math.Min(min, process.WorkingSet64); max = Math.Max(max, process.WorkingSet64);
            loops++; Thread.Sleep(1000);
        }
        process.Refresh(); Console.WriteLine($"SOAK seconds={watch.Elapsed.TotalSeconds:F1} cycles={loops} slots={station.Slots(begin, begin.AddMonths(4)).Count} working_set_MiB={min / 1048576.0:F1}..{max / 1048576.0:F1} cpu_seconds={(process.TotalProcessorTime - cpu).TotalSeconds:F2}");
    }
}
