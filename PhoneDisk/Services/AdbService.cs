using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace PhoneDisk.Services
{
    public class AdbDevice
    {
        public string Serial { get; set; }
        public string State { get; set; }
    }

    public class DeviceInfo
    {
        public string Manufacturer { get; set; }
        public string Model { get; set; }
        public string AndroidVersion { get; set; }
    }

    public class StorageInfo
    {
        public bool Ok { get; set; }
        public long Total { get; set; }
        public long Used { get; set; }
        public long Free { get; set; }
    }

    // Работа с телефоном через ADB. Ничего не меняет на телефоне — только читает.
    public class AdbService
    {
        readonly string _adbPath = FindAdb();

        // Windows 7 (версия 6.1) не умеет запускать новый adb — для неё берём старую версию
        static string FindAdb()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string normal = Path.Combine(baseDir, "adb", "adb.exe");
            string legacy = Path.Combine(baseDir, "adb-legacy", "adb.exe");
            bool oldWindows = Environment.OSVersion.Version < new Version(6, 2);
            if (oldWindows && File.Exists(legacy)) return legacy;
            return normal;
        }

        public bool IsAvailable { get { return File.Exists(_adbPath); } }

        string Run(string args, int timeoutMs = 15000)
        {
            try
            {
                var psi = new ProcessStartInfo(_adbPath, args)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8
                };
                using (var p = Process.Start(psi))
                {
                    var outTask = p.StandardOutput.ReadToEndAsync();
                    p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        return "";
                    }
                    if (!outTask.Wait(3000)) return "";
                    return outTask.Result ?? "";
                }
            }
            catch
            {
                return "";
            }
        }

        public List<AdbDevice> GetDevices()
        {
            var list = new List<AdbDevice>();
            string text = Run("devices");
            foreach (var raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("List of") || line.StartsWith("*")) continue;
                var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2)
                    list.Add(new AdbDevice { Serial = parts[0], State = parts[1] });
            }
            return list;
        }

        string Prop(string serial, string name)
        {
            return Run("-s " + serial + " shell getprop " + name).Trim();
        }

        public DeviceInfo GetInfo(string serial)
        {
            return new DeviceInfo
            {
                Manufacturer = Prop(serial, "ro.product.manufacturer"),
                Model = Prop(serial, "ro.product.model"),
                AndroidVersion = Prop(serial, "ro.build.version.release")
            };
        }

        public StorageInfo GetStorage(string serial)
        {
            foreach (var path in new[] { "/sdcard", "/storage/emulated", "/data" })
            {
                string text = Run("-s " + serial + " shell df -k " + path);
                var lines = text.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (lines.Length < 2) continue;
                var t = lines[lines.Length - 1].Split(new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                int n = t.Length;
                if (n < 6) continue;
                long total, used, avail;
                if (long.TryParse(t[n - 5], out total) && long.TryParse(t[n - 4], out used) && long.TryParse(t[n - 3], out avail))
                    return new StorageInfo { Ok = true, Total = total * 1024, Used = used * 1024, Free = avail * 1024 };
            }
            return new StorageInfo { Ok = false };
        }
    }
}
