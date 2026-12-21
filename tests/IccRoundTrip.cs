using System;
using System.IO;
using System.Windows.Forms;
using DeltaTweakKit;

// 真机往返验证：应用 sRGB 替身 -> 读回校验 -> 恢复 -> 读回校验。
// 本机没有显示器设备时应用会被拒绝，此时改为验证「拒绝后不留任何残留」。
// 会短暂改变屏幕颜色；需管理员权限运行（Start-Process -Verb RunAs）。
// 结果写入同目录 icc_roundtrip.log。
static class IccRoundTrip
{
    static void Main()
    {
        string log = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "icc_roundtrip.log");
        using (var w = new StreamWriter(log, false))
        {
            string dir = Path.Combine(Path.GetTempPath(), "icc_roundtrip");
            string src = Path.Combine(dir, "zz_roundtrip_test.icc");
            IccBackup backup = null;
            try
            {
                string device = Screen.PrimaryScreen.DeviceName;
                Directory.CreateDirectory(dir);
                File.Copy(Path.Combine(IccOps.ColorDirectory, "sRGB Color Space Profile.icm"), src, true);

                string before = IccOps.GetEffectiveProfilePath();
                w.WriteLine("device=" + device);
                w.WriteLine("source=" + src);
                w.WriteLine("before=[" + before + "]");

                backup = IccOps.CreateBackup(device, src);
                w.WriteLine("backup applied=" + backup.AppliedProfile + " copiedByUs=" + backup.CopiedByUs
                    + " prevEffective=[" + backup.PreviousEffective + "]");

                bool applied = false;
                try
                {
                    IccOps.Apply(backup, src);
                    applied = true;
                }
                catch (Exception ex)
                {
                    w.WriteLine("APPLY 被拒绝: " + ex.Message);
                }

                if (applied)
                {
                    w.WriteLine("device=" + backup.DeviceName + " scope=" + backup.Scope + " method=" + backup.Method);
                    w.WriteLine("after=[" + IccOps.GetEffectiveProfilePath() + "]");
                    bool applyOk = IccOps.IsEffectiveProfile(backup.AppliedProfile);

                    IccOps.Restore(backup);
                    w.WriteLine("restored=[" + IccOps.GetEffectiveProfilePath() + "]");
                    bool restoreOk = string.Equals(before, IccOps.GetEffectiveProfilePath(),
                            StringComparison.OrdinalIgnoreCase)
                        && !IccOps.IsEffectiveProfile(backup.AppliedProfile);

                    w.WriteLine("APPLY=" + (applyOk ? "OK" : "FAIL") + " RESTORE=" + (restoreOk ? "OK" : "FAIL"));
                }
                else
                {
                    bool clean = string.Equals(before, IccOps.GetEffectiveProfilePath(),
                            StringComparison.OrdinalIgnoreCase)
                        && !IccOps.IsEffectiveProfile(backup.AppliedProfile)
                        && !File.Exists(Path.Combine(IccOps.ColorDirectory, backup.AppliedProfile))
                        && !IccOps.HasAssociation(backup.AppliedProfile);
                    w.WriteLine("REJECTED_CLEAN=" + (clean ? "OK" : "FAIL"));
                }
            }
            catch (Exception ex)
            {
                w.WriteLine("EXCEPTION: " + ex);
                if (backup != null)
                {
                    try { IccOps.Restore(backup); w.WriteLine("已回滚"); }
                    catch (Exception ex2) { w.WriteLine("回滚失败: " + ex2.Message); }
                }
            }
            finally
            {
                try { if (File.Exists(src)) File.Delete(src); } catch { }
            }
        }
    }
}
