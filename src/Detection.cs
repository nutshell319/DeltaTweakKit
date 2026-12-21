using System;
using System.Collections.Generic;
using System.Management;

namespace GPUNameSwitch
{
    public class GpuInfo
    {
        public string Name;
        public string PnpDeviceId;
        public string RegistrySubPath;
    }

    public static class GpuDetector
    {
        public static List<GpuInfo> DetectNvidia()
        {
            var list = new List<GpuInfo>();
            using (var searcher = new ManagementObjectSearcher(
                "SELECT Name, PNPDeviceID FROM Win32_VideoController"))
            {
                foreach (ManagementObject mo in searcher.Get())
                {
                    string name = mo["Name"] as string;
                    string pnp = mo["PNPDeviceID"] as string;
                    if (name == null || pnp == null) continue;
                    if (name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (!pnp.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase)) continue;
                    var g = new GpuInfo();
                    g.Name = name;
                    g.PnpDeviceId = pnp;
                    g.RegistrySubPath = @"SYSTEM\CurrentControlSet\Enum\" + pnp;
                    list.Add(g);
                }
            }
            return list;
        }
    }
}