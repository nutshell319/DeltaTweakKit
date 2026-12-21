using System;
using System.Windows.Forms;
using DeltaTweakKit;

static class IccSmoke
{
    static void Main()
    {
        string device = Screen.PrimaryScreen.DeviceName;
        Console.WriteLine("主显示器设备名: " + device);
        string current;
        bool ok = IccOps.TryGetDefaultProfile(device, out current);
        Console.WriteLine(ok ? "当前默认 ICC: " + current : "读取默认 ICC 失败");
        Console.WriteLine("系统色彩目录: " + IccOps.ColorDirectory);
        Environment.Exit(0);
    }
}