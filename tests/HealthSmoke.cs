using System;
using System.IO;
using DeltaTweakKit;

static class HealthSmoke
{
    static void Main()
    {
        string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "health_smoke.log");
        var lines = new System.Collections.Generic.List<string>();
        lines.Add("体检时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

        foreach (var item in HealthCheck.RunAll())
            lines.Add(HealthCheck.FormatLine(item));

        File.WriteAllLines(logPath, lines.ToArray());
        foreach (var line in lines) Console.WriteLine(line);
        Console.WriteLine("已写入 " + logPath);
    }
}
