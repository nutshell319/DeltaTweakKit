using System;
using GPUNameSwitch;

static class DetectSmoke
{
    static void Main()
    {
        var gpus = GpuDetector.DetectNvidia();
        Console.WriteLine("检测到 NVIDIA 显卡数量: " + gpus.Count);
        foreach (var g in gpus)
        {
            Console.WriteLine("名称: " + g.Name);
            Console.WriteLine("注册表: HKLM\\" + g.RegistrySubPath);
        }
        Environment.Exit(gpus.Count > 0 ? 0 : 1);
    }
}