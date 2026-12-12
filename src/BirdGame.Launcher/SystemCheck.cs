using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using BirdGame.Common;
using Microsoft.Win32;

namespace BirdGame.Launcher
{
    enum CheckStatus { Ok, Warning, Problem }

    sealed class CheckResult
    {
        public string NameKey;
        public string Value;
        public CheckStatus Status;
        public string Note;
    }

    /// <summary>
    /// Real hardware/software checks (no network): OS, .NET Framework, CPU, RAM, GPU (WMI), disk space, game files
    /// and — by starting the game with --probe-gl — the actual OpenGL version the driver provides.
    /// </summary>
    static class SystemCheck
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        class MEMORYSTATUSEX
        {
            public uint dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            public uint dwMemoryLoad;
            public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        public static string GpuName = "";
        public static ulong TotalRamMB;
        public static string GlVersion;

        public static List<CheckResult> Run(string installDir, bool probeGl)
        {
            var list = new List<CheckResult>();
            list.Add(CheckOs());
            list.Add(CheckDotNet());
            list.Add(CheckCpu());
            list.Add(CheckRam());
            list.Add(CheckGpu());
            if (probeGl) list.Add(ProbeOpenGl(installDir));
            list.Add(CheckDisk(installDir));
            list.Add(CheckFiles(installDir));
            return list;
        }

        static string Reg(string key, string value)
        {
            try { using (var k = Registry.LocalMachine.OpenSubKey(key)) return k == null ? null : Convert.ToString(k.GetValue(value)); }
            catch (Exception) { return null; }
        }

        static CheckResult CheckOs()
        {
            var v = Environment.OSVersion.Version;
            string product = Reg(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "ProductName") ?? Environment.OSVersion.VersionString;
            string build = Reg(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild");
            int buildNo; int.TryParse(build, out buildNo);
            if (buildNo >= 22000 && product.Contains("Windows 10")) product = product.Replace("Windows 10", "Windows 11");
            string sp = Environment.OSVersion.ServicePack;
            string text = product + (string.IsNullOrEmpty(sp) ? "" : " " + sp) + (Environment.Is64BitOperatingSystem ? " (64-bit)" : " (32-bit)");
            var status = CheckStatus.Ok;
            string note = null;
            if (v.Major < 6 || (v.Major == 6 && v.Minor < 1)) { status = CheckStatus.Problem; note = "Windows 7 SP1 or newer is required."; }
            else if (v.Major == 6 && v.Minor == 1 && string.IsNullOrEmpty(sp)) { status = CheckStatus.Warning; note = "Install Windows 7 Service Pack 1."; }
            return new CheckResult { NameKey = "launcher.sys_os", Value = text, Status = status, Note = note };
        }

        static CheckResult CheckDotNet()
        {
            int release = 0;
            string r = Reg(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full", "Release");
            int.TryParse(r, out release);
            string ver = release >= 533320 ? "4.8.1" : release >= 528040 ? "4.8" : release >= 461808 ? "4.7.2" : release > 0 ? "4.x (" + release + ")" : Environment.Version.ToString();
            var st = release >= 528040 || release == 0 ? CheckStatus.Ok : CheckStatus.Problem;
            return new CheckResult { NameKey = "launcher.sys_net", Value = ver, Status = st, Note = st == CheckStatus.Problem ? ".NET Framework 4.8 is required (free download from Microsoft)." : null };
        }

        static CheckResult CheckCpu()
        {
            string name = Reg(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString") ?? "Unknown";
            int cores = Environment.ProcessorCount;
            return new CheckResult { NameKey = "launcher.sys_cpu", Value = name.Trim() + " — " + cores + " threads", Status = cores >= 2 ? CheckStatus.Ok : CheckStatus.Warning, Note = cores >= 2 ? null : "A dual-core CPU or better is recommended." };
        }

        static CheckResult CheckRam()
        {
            var m = new MEMORYSTATUSEX();
            try { if (GlobalMemoryStatusEx(m)) TotalRamMB = m.ullTotalPhys / (1024 * 1024); } catch (Exception) { }
            var st = TotalRamMB == 0 ? CheckStatus.Warning : TotalRamMB >= 3500 ? CheckStatus.Ok : TotalRamMB >= 1900 ? CheckStatus.Warning : CheckStatus.Problem;
            return new CheckResult { NameKey = "launcher.sys_ram", Value = TotalRamMB > 0 ? (TotalRamMB / 1024.0).ToString("0.0") + " GB" : "?", Status = st, Note = st == CheckStatus.Ok ? null : "4 GB RAM recommended, 2 GB minimum." };
        }

        static CheckResult CheckGpu()
        {
            var names = new List<string>();
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name, DriverVersion, AdapterRAM FROM Win32_VideoController"))
                    foreach (ManagementObject o in s.Get())
                    {
                        string n = Convert.ToString(o["Name"]);
                        string drv = Convert.ToString(o["DriverVersion"]);
                        if (!string.IsNullOrEmpty(n)) names.Add(n + (string.IsNullOrEmpty(drv) ? "" : " (driver " + drv + ")"));
                    }
            }
            catch (Exception) { }
            GpuName = names.Count > 0 ? string.Join("; ", names.ToArray()) : "Unknown";
            bool basic = GpuName.IndexOf("Basic", StringComparison.OrdinalIgnoreCase) >= 0 || GpuName.IndexOf("Standard VGA", StringComparison.OrdinalIgnoreCase) >= 0;
            return new CheckResult { NameKey = "launcher.sys_gpu", Value = GpuName, Status = basic ? CheckStatus.Warning : CheckStatus.Ok, Note = basic ? "No proper GPU driver detected. Install the driver from your GPU vendor." : null };
        }

        /// <summary>Starts "BirdGame.exe --probe-gl file" which opens a hidden OpenGL 3.3 window and writes the driver's version.</summary>
        static CheckResult ProbeOpenGl(string installDir)
        {
            string exe = Path.Combine(installDir, GameInfo.GameExecutable);
            var res = new CheckResult { NameKey = "launcher.sys_gl", Value = "?", Status = CheckStatus.Warning };
            if (!File.Exists(exe)) { res.Value = "—"; res.Note = Localization.T("launcher.sys_gl_note"); return res; }
            string outFile = Path.Combine(Path.GetTempPath(), "birdgame_glprobe_" + Process.GetCurrentProcess().Id + ".txt");
            try
            {
                if (File.Exists(outFile)) File.Delete(outFile);
                var psi = new ProcessStartInfo(exe, "--probe-gl \"" + outFile + "\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = installDir };
                using (var p = Process.Start(psi))
                {
                    if (!p.WaitForExit(15000)) { try { p.Kill(); } catch (Exception) { } }
                }
                if (File.Exists(outFile))
                {
                    string[] lines = File.ReadAllLines(outFile);
                    if (lines.Length > 0 && lines[0].StartsWith("OK"))
                    {
                        GlVersion = lines.Length > 1 ? lines[1] : "";
                        res.Value = GlVersion + (lines.Length > 2 ? " — " + lines[2] : "");
                        res.Status = CheckStatus.Ok;
                    }
                    else
                    {
                        res.Value = lines.Length > 1 ? lines[1] : "OpenGL 3.3 not available";
                        res.Status = CheckStatus.Problem;
                        res.Note = Localization.T("launcher.sys_gl_note");
                    }
                    File.Delete(outFile);
                }
                else { res.Note = Localization.T("launcher.sys_gl_note"); }
            }
            catch (Exception ex) { res.Value = ex.Message; res.Note = Localization.T("launcher.sys_gl_note"); }
            return res;
        }

        static CheckResult CheckDisk(string installDir)
        {
            try
            {
                var d = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(installDir)));
                long freeMb = d.AvailableFreeSpace / (1024 * 1024);
                return new CheckResult { NameKey = "launcher.sys_disk", Value = (freeMb / 1024.0).ToString("0.0") + " GB (" + d.Name + ")", Status = freeMb > 500 ? CheckStatus.Ok : CheckStatus.Warning, Note = freeMb > 500 ? null : "Keep at least 500 MB free for saves and logs." };
            }
            catch (Exception ex) { return new CheckResult { NameKey = "launcher.sys_disk", Value = ex.Message, Status = CheckStatus.Warning }; }
        }

        static CheckResult CheckFiles(string installDir)
        {
            var missing = new List<string>();
            foreach (string f in new[] { GameInfo.GameExecutable, "glfw3.dll", "Silk.NET.OpenGL.dll", "NAudio.WinMM.dll", Path.Combine("assets", "fonts", "DejaVuSans.ttf"), Path.Combine("assets", "shaders", "lit.frag") })
                if (!File.Exists(Path.Combine(installDir, f))) missing.Add(f);
            return new CheckResult
            {
                NameKey = "launcher.sys_files",
                Value = missing.Count == 0 ? Localization.T("launcher.sys_ok") : string.Join(", ", missing.ToArray()),
                Status = missing.Count == 0 ? CheckStatus.Ok : CheckStatus.Problem,
                Note = missing.Count == 0 ? null : Localization.T("launcher.verify_repair_hint"),
            };
        }

        /// <summary>Simple hardware heuristic for the default graphics preset.</summary>
        public static GraphicsPreset RecommendPreset()
        {
            string g = (GpuName ?? "").ToLowerInvariant();
            bool integrated = g.Contains("intel") && !g.Contains("arc");
            bool modern = g.Contains("rtx") || g.Contains("gtx 1") || g.Contains("gtx 9") || g.Contains("rx ") || g.Contains("radeon pro") || g.Contains("arc");
            if (TotalRamMB > 0 && TotalRamMB < 3500) return GraphicsPreset.Low;
            if (integrated) return g.Contains("iris") || g.Contains("uhd") ? GraphicsPreset.Medium : GraphicsPreset.Low;
            if (modern) return TotalRamMB >= 12000 ? GraphicsPreset.Ultra : GraphicsPreset.High;
            return GraphicsPreset.Medium;
        }
    }
}
