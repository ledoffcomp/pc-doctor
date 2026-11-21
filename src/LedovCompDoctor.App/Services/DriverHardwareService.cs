using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LedovCompDoctor.App.Models;

namespace LedovCompDoctor.App.Services
{
    public class DriverHardwareService
    {
        public event Action<string>? LogMessage;

        public async Task<List<DriverItemInfo>> ScanDriversAsync(CancellationToken ct = default)
        {
            var list = new List<DriverItemInfo>();

            await Task.Run(() =>
            {
                try
                {
                    // Query Win32_PnPSignedDriver
                    using var searcher = new ManagementObjectSearcher("SELECT DeviceName, DeviceClass, DriverVersion, Manufacturer, HardWareID, DeviceID, Status FROM Win32_PnPSignedDriver");
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        if (ct.IsCancellationRequested) break;

                        string name = obj["DeviceName"]?.ToString() ?? "";
                        if (string.IsNullOrWhiteSpace(name)) continue;

                        string devClass = obj["DeviceClass"]?.ToString() ?? "System";
                        string version = obj["DriverVersion"]?.ToString() ?? "1.0.0.0";
                        string manufacturer = obj["Manufacturer"]?.ToString() ?? "Microsoft";
                        string hardwareId = obj["HardWareID"]?.ToString() ?? "";
                        string devId = obj["DeviceID"]?.ToString() ?? "";
                        string status = obj["Status"]?.ToString() ?? "OK";

                        string category = CategorizeDevice(devClass, name);
                        string statusText = status.Equals("OK", StringComparison.OrdinalIgnoreCase) ? "НОРМА" : "СБОЙ";

                        list.Add(new DriverItemInfo
                        {
                            DeviceName = name,
                            DeviceClass = devClass,
                            Category = category,
                            DriverVersion = version,
                            Manufacturer = manufacturer,
                            HardwareId = hardwareId,
                            DeviceId = devId,
                            Status = statusText
                        });
                    }
                }
                catch (Exception ex)
                {
                    LogMessage?.Invoke($"Ошибка WMI при сканировании драйверов: {ex.Message}");
                }
            }, ct);

            return list;
        }

        private static string CategorizeDevice(string devClass, string name)
        {
            string lower = (devClass + " " + name).ToLowerInvariant();
            if (lower.Contains("display") || lower.Contains("video") || lower.Contains("nvidia") || lower.Contains("amd") || lower.Contains("intel(r) hd") || lower.Contains("intel(r) uhd"))
                return "Видеоадаптеры";
            if (lower.Contains("audio") || lower.Contains("sound") || lower.Contains("media") || lower.Contains("realtek"))
                return "Звуковые устройства";
            if (lower.Contains("net") || lower.Contains("ethernet") || lower.Contains("wi-fi") || lower.Contains("wireless") || lower.Contains("bluetooth"))
                return "Сетевые адаптеры";
            return "Системные устройства и чипсет";
        }

        public async Task<(bool Success, string Message)> BackupDriversAsync(string destinationDir, CancellationToken ct = default)
        {
            return await Task.Run(() =>
            {
                try
                {
                    Directory.CreateDirectory(destinationDir);
                    LogMessage?.Invoke($"Запуск экспорта драйверов через pnputil в {destinationDir}...");

                    var psi = new ProcessStartInfo
                    {
                        FileName = "pnputil.exe",
                        Arguments = $"/export-driver * \"{destinationDir}\"",
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.UTF8
                    };

                    using var proc = Process.Start(psi);
                    if (proc == null) return (false, "Не удалось запустить pnputil.exe");

                    proc.WaitForExit(90000); // 90 sec timeout
                    LogMessage?.Invoke("Драйверы успешно экспортированы.");
                    return (true, $"Драйверы сохранены в {destinationDir}");
                }
                catch (Exception ex)
                {
                    return (false, $"Ошибка экспорта: {ex.Message}");
                }
            }, ct);
        }

        public async Task RunCpuStressTestAsync(int durationSeconds, Action<double> onProgress, CancellationToken ct = default)
        {
            int coreCount = Math.Max(1, Environment.ProcessorCount);
            var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(durationSeconds));

            var stopwatch = Stopwatch.StartNew();
            var tasks = new List<Task>();

            for (int i = 0; i < coreCount; i++)
            {
                tasks.Add(Task.Run(() =>
                {
                    double x = 1.0001;
                    while (!cts.Token.IsCancellationRequested)
                    {
                        x = Math.Sqrt(x * 1.0000001 + 0.000001);
                    }
                }, cts.Token));
            }

            while (stopwatch.Elapsed.TotalSeconds < durationSeconds && !ct.IsCancellationRequested)
            {
                await Task.Delay(500, CancellationToken.None);
                double pct = Math.Min(100.0, (stopwatch.Elapsed.TotalSeconds / durationSeconds) * 100.0);
                onProgress?.Invoke(pct);
            }

            cts.Cancel();
            try { await Task.WhenAll(tasks); } catch { }
            onProgress?.Invoke(100.0);
        }
    }

    public class DriverItemInfo
    {
        public string DeviceName { get; set; } = "";
        public string DeviceClass { get; set; } = "";
        public string Category { get; set; } = "Системные устройства";
        public string DriverVersion { get; set; } = "";
        public string Manufacturer { get; set; } = "";
        public string HardwareId { get; set; } = "";
        public string DeviceId { get; set; } = "";
        public string Status { get; set; } = "ОК";
    }
}
