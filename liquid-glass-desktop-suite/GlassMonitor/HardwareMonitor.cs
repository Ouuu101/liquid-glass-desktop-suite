using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;

namespace GlassMonitor
{
    internal struct HardwareSnapshot
    {
        public float CpuUsage;   // 0..100
        public float GpuUsage;   // 0..100
        public float RamUsage;   // 0..100
        public float CpuTempC;   // NaN if unavailable
        public float GpuTempC;   // NaN if unavailable
        public float RamTempC;   // NaN if unavailable
    }

    internal sealed class HardwareMonitor
    {
        private ulong _prevIdle;
        private ulong _prevKernel;
        private ulong _prevUser;
        private bool _hasPrevCpu;

        private string _nvidiaSmiPath;
        private int _tempSource = -1; // -1=unknown, 0=none, 1=LHM, 2=OHM, 3=ACPI, 4=ThermalZonePerf
        private bool _wmiGpuFailed;

        public HardwareMonitor()
        {
            _nvidiaSmiPath = FindNvidiaSmi();
            SampleCpuUsage(); // prime baseline
        }

        public HardwareSnapshot Sample()
        {
            var snap = new HardwareSnapshot
            {
                CpuUsage = SampleCpuUsage(),
                RamUsage = SampleRamUsage(),
                GpuUsage = 0f,
                CpuTempC = float.NaN,
                GpuTempC = float.NaN,
                RamTempC = float.NaN
            };

            bool gotGpuFromNvidia = false;
            if (!string.IsNullOrEmpty(_nvidiaSmiPath))
            {
                float gpuUse, gpuTemp;
                if (TryQueryNvidiaSmi(out gpuUse, out gpuTemp))
                {
                    snap.GpuUsage = gpuUse;
                    snap.GpuTempC = gpuTemp;
                    gotGpuFromNvidia = true;
                }
            }

            if (!gotGpuFromNvidia && !_wmiGpuFailed)
            {
                float gpuUse;
                if (TryQueryWmiGpuUsage(out gpuUse))
                {
                    snap.GpuUsage = gpuUse;
                }
                else
                {
                    _wmiGpuFailed = true;
                }
            }

            QueryTemperatures(ref snap);
            return snap;
        }

        private float SampleCpuUsage()
        {
            Win32Native.FILETIME idleFt, kernelFt, userFt;
            if (!Win32Native.GetSystemTimes(out idleFt, out kernelFt, out userFt))
                return 0f;

            ulong idle = idleFt.ToUInt64();
            ulong kernel = kernelFt.ToUInt64();
            ulong user = userFt.ToUInt64();

            if (!_hasPrevCpu)
            {
                _prevIdle = idle;
                _prevKernel = kernel;
                _prevUser = user;
                _hasPrevCpu = true;
                return 0f;
            }

            ulong idleDiff = idle - _prevIdle;
            ulong kernelDiff = kernel - _prevKernel;
            ulong userDiff = user - _prevUser;

            _prevIdle = idle;
            _prevKernel = kernel;
            _prevUser = user;

            ulong total = kernelDiff + userDiff;
            if (total == 0) return 0f;

            double busy = (double)(total - idleDiff) * 100.0 / (double)total;
            if (busy < 0) busy = 0;
            if (busy > 100) busy = 100;
            return (float)busy;
        }

        private static float SampleRamUsage()
        {
            Win32Native.MEMORYSTATUSEX mem = new Win32Native.MEMORYSTATUSEX();
            mem.dwLength = (uint)Marshal.SizeOf(typeof(Win32Native.MEMORYSTATUSEX));
            if (Win32Native.GlobalMemoryStatusEx(ref mem))
            {
                return (float)mem.dwMemoryLoad;
            }
            return 0f;
        }

        private static string FindNvidiaSmi()
        {
            string[] candidates = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "nvidia-smi.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVSMI\nvidia-smi.exe")
            };
            foreach (string path in candidates)
            {
                if (File.Exists(path)) return path;
            }
            return null;
        }

        private bool TryQueryNvidiaSmi(out float usage, out float tempC)
        {
            usage = 0f;
            tempC = float.NaN;
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = _nvidiaSmiPath,
                    Arguments = "--query-gpu=utilization.gpu,temperature.gpu --format=csv,noheader,nounits",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };
                using (Process p = Process.Start(psi))
                {
                    if (p == null) return false;
                    string line = p.StandardOutput.ReadLine();
                    if (!p.WaitForExit(1200))
                    {
                        try { p.Kill(); } catch { }
                        return false;
                    }
                    if (string.IsNullOrWhiteSpace(line)) return false;
                    string[] parts = line.Split(',');
                    if (parts.Length >= 2)
                    {
                        float u, t;
                        if (float.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out u))
                            usage = Math.Max(0f, Math.Min(100f, u));
                        if (float.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out t))
                            tempC = t;
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static bool TryQueryWmiGpuUsage(out float usage)
        {
            usage = 0f;
            try
            {
                double maxEng = 0;
                using (var searcher = new ManagementObjectSearcher(
                    @"root\CIMV2",
                    "SELECT Name, UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    double sum3d = 0;
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            string name = obj["Name"] as string;
                            if (name != null && name.IndexOf("engtype_3D", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                object val = obj["UtilizationPercentage"];
                                if (val != null)
                                {
                                    double v = Convert.ToDouble(val);
                                    sum3d += v;
                                }
                            }
                        }
                    }
                    maxEng = Math.Min(100.0, sum3d);
                }
                usage = (float)maxEng;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void QueryTemperatures(ref HardwareSnapshot snap)
        {
            if (_tempSource == 0) return;

            if (_tempSource == -1)
            {
                if (TryQueryHardwareMonitorWmi(@"root\LibreHardwareMonitor", ref snap)) { _tempSource = 1; return; }
                if (TryQueryHardwareMonitorWmi(@"root\OpenHardwareMonitor", ref snap)) { _tempSource = 2; return; }
                if (TryQueryAcpiTemp(out snap.CpuTempC)) { _tempSource = 3; return; }
                if (TryQueryThermalZonePerf(out snap.CpuTempC)) { _tempSource = 4; return; }
                _tempSource = 0;
                return;
            }

            switch (_tempSource)
            {
                case 1:
                    if (!TryQueryHardwareMonitorWmi(@"root\LibreHardwareMonitor", ref snap)) _tempSource = -1;
                    break;
                case 2:
                    if (!TryQueryHardwareMonitorWmi(@"root\OpenHardwareMonitor", ref snap)) _tempSource = -1;
                    break;
                case 3:
                    TryQueryAcpiTemp(out snap.CpuTempC);
                    break;
                case 4:
                    TryQueryThermalZonePerf(out snap.CpuTempC);
                    break;
            }
        }

        private static bool TryQueryHardwareMonitorWmi(string ns, ref HardwareSnapshot snap)
        {
            try
            {
                bool foundAny = false;
                using (var searcher = new ManagementObjectSearcher(
                    ns,
                    "SELECT Name, Identifier, Value FROM Sensor WHERE SensorType='Temperature'"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            string id = (obj["Identifier"] as string ?? "").ToLowerInvariant();
                            string name = (obj["Name"] as string ?? "").ToLowerInvariant();
                            object valObj = obj["Value"];
                            if (valObj == null) continue;
                            float val = Convert.ToSingle(valObj);
                            if (val <= 0 || val > 130) continue;

                            if (id.Contains("cpu") && (name.Contains("package") || name.Contains("tctl") || name.Contains("tdie") || float.IsNaN(snap.CpuTempC)))
                            {
                                snap.CpuTempC = val;
                                foundAny = true;
                            }
                            else if (id.Contains("gpu") && float.IsNaN(snap.GpuTempC))
                            {
                                snap.GpuTempC = val;
                                foundAny = true;
                            }
                            else if ((id.Contains("ram") || id.Contains("memory") || name.Contains("dimm")) && float.IsNaN(snap.RamTempC))
                            {
                                snap.RamTempC = val;
                                foundAny = true;
                            }
                        }
                    }
                }
                return foundAny;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryQueryAcpiTemp(out float tempC)
        {
            tempC = float.NaN;
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    @"root\WMI",
                    "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    float best = float.NaN;
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            object v = obj["CurrentTemperature"];
                            if (v == null) continue;
                            float c = (Convert.ToSingle(v) / 10.0f) - 273.15f;
                            if (c > 15f && c < 120f)
                            {
                                if (float.IsNaN(best) || c > best) best = c;
                            }
                        }
                    }
                    if (!float.IsNaN(best))
                    {
                        tempC = best;
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static bool TryQueryThermalZonePerf(out float tempC)
        {
            tempC = float.NaN;
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    @"root\CIMV2",
                    "SELECT Temperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    float best = float.NaN;
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            object v = obj["Temperature"];
                            if (v == null) continue;
                            float c = Convert.ToSingle(v) - 273.15f;
                            if (c > 15f && c < 120f)
                            {
                                if (float.IsNaN(best) || c > best) best = c;
                            }
                        }
                    }
                    if (!float.IsNaN(best))
                    {
                        tempC = best;
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }
    }
}
