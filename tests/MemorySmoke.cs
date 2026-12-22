using System;
using System.IO;
using DeltaTweakKit;

static class MemorySmoke
{
    static void Main()
    {
        string log = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "memory_smoke.log");
        using (var w = new StreamWriter(log, false))
        {
            var before = MemoryOps.ReadMemory();
            w.WriteLine("before: total=" + MemoryOps.FormatBytes(before.TotalBytes)
                + " avail=" + MemoryOps.FormatBytes(before.AvailBytes));

            foreach (var area in MemoryOps.AllAreas())
            {
                var r = MemoryOps.Clean(area);
                w.WriteLine(MemoryOps.GetAreaName(area) + " ok=" + r.Ok
                    + " status=0x" + r.Status.ToString("X8")
                    + (string.IsNullOrEmpty(r.Detail) ? "" : " detail=" + r.Detail));
            }

            var after = MemoryOps.ReadMemory();
            w.WriteLine("after: total=" + MemoryOps.FormatBytes(after.TotalBytes)
                + " avail=" + MemoryOps.FormatBytes(after.AvailBytes));
            w.WriteLine(MemoryOps.FormatDelta(before, after));
        }
    }
}
