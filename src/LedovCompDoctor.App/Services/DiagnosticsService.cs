using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using LedovCompDoctor.App.Models;

namespace LedovCompDoctor.App.Services
{
    public class DiagnosticsService
    {
        public event Action<string, double>? ProgressUpdated;

        public async Task<SystemSnapshot> CollectFullSnapshotAsync(CancellationToken cancellationToken = default)
        {
            var snapshot = new SystemSnapshot();

            await ReportProgress("Сбор информации об операционной системе...", 10);
            snapshot.Os = await Task.Run(CollectOsInfo, cancellationToken);

            await ReportProgress("Диагностика процессора, памяти и батареи...", 28);
            snapshot.Hardware = await Task.Run(CollectHardwareInfo, cancellationToken);
            snapshot.Battery = await Task.Run(CollectBatteryInfo, cancellationToken);

            await ReportProgress("Анализ дисков, S.M.A.R.T. и статуса TRIM...", 48);
            snapshot.Disks = await Task.Run(CollectDiskStorageInfo, cancellationToken);

            await ReportProgress("Проверка устройств, драйверов и дампов BSOD...", 68);
            snapshot.Devices = await Task.Run(CollectDeviceAuditInfo, cancellationToken);
            snapshot.BsodDumps = await Task.Run(CollectBsodDumps, cancellationToken);
            snapshot.BsodEvents = await Task.Run(CollectBsodEvents, cancellationToken);

            await ReportProgress("Анализ процессов (CPU/RAM), журнала ошибок и сети...", 86);
            snapshot.Performance = await Task.Run(CollectPerformanceAndLogsInfo, cancellationToken);

            await ReportProgress("Диагностика оборудования и системы завершена.", 100);
            return snapshot;
        }

        public static HealthScoreSummary CalculateHealthScore(SystemSnapshot s)
        {
            int score = 100;
            var deductions = new List<string>();

            if (s.Disks.PhysicalDrives.Any(d => d.PredictFailure || !d.HealthStatus.Equals("Healthy", StringComparison.OrdinalIgnoreCase)))
            {
                score -= 30;
                deductions.Add("-30: Предупреждение или сбой S.M.A.R.T. на накопителе");
            }

            var sysVol = s.Disks.Volumes.FirstOrDefault(v => v.IsSystem) ?? s.Disks.Volumes.FirstOrDefault();
            if (sysVol != null)
            {
                if (sysVol.FreePercent < 10)
                {
                    score -= 18;
                    deductions.Add($"-18: Критически мало места на {sysVol.DriveLetter}: ({sysVol.FreePercent}%)");
                }
                else if (sysVol.FreePercent < 20)
                {
                    score -= 8;
                    deductions.Add($"-8: Мало свободного места на {sysVol.DriveLetter}: ({sysVol.FreePercent}%)");
                }
            }

            if (s.Hardware.Cpu.TemperatureCelsius is > 80)
            {
                score -= 18;
                deductions.Add($"-18: Перегрев CPU ({s.Hardware.Cpu.TemperatureCelsius:F1} °C)");
            }
            else if (s.Hardware.Cpu.TemperatureCelsius is > 70)
            {
                score -= 8;
                deductions.Add($"-8: Повышенная температура CPU ({s.Hardware.Cpu.TemperatureCelsius:F1} °C)");
            }

            if (s.Security.SuspiciousFiles.Count > 0)
            {
                int penalty = Math.Min(20, s.Security.SuspiciousFiles.Count * 5);
                score -= penalty;
                deductions.Add($"-{penalty}: Обнаружены подозрительные файлы ({s.Security.SuspiciousFiles.Count} шт.)");
            }

            if (!s.Security.Defender.RealTimeProtectionEnabled)
            {
                score -= 12;
                deductions.Add("-12: Защита Microsoft Defender в реальном времени отключена");
            }

            if (s.Security.StartupItems.Count > 12)
            {
                score -= 8;
                deductions.Add($"-8: Перегружена автозагрузка ({s.Security.StartupItems.Count} элементов)");
            }

            if (s.Performance.TempFiles.TotalTempMB > 2048)
            {
                score -= 8;
                deductions.Add($"-8: Большой объём временных файлов ({s.Performance.TempFiles.TotalTempMB:F0} МБ)");
            }
            else if (s.Performance.TempFiles.TotalTempMB > 512)
            {
                score -= 4;
                deductions.Add($"-4: Накоплен кэш и временные файлы ({s.Performance.TempFiles.TotalTempMB:F0} МБ)");
            }

            if (s.Devices.ProblemDevices.Count > 0)
            {
                int penalty = Math.Min(15, s.Devices.ProblemDevices.Count * 5);
                score -= penalty;
                deductions.Add($"-{penalty}: Проблемы с драйверами/устройствами ({s.Devices.ProblemDevices.Count} шт.)");
            }

            if (s.BsodDumps.Count > 0 || s.BsodEvents.Count > 0)
            {
                score -= 12;
                deductions.Add($"-12: Зафиксированы синие экраны BSOD за 30 дней ({s.BsodDumps.Count} дамп.)");
            }

            if (s.Battery.HasBattery && s.Battery.WearLevelPercent is > 35)
            {
                score -= 6;
                deductions.Add($"-6: Высокий износ батареи ноутбука ({s.Battery.WearLevelPercent:F0}%)");
            }

            score = Math.Clamp(score, 0, 100);
            string grade = score switch
            {
                >= 85 => "Отличное",
                >= 65 => "Хорошее",
                >= 45 => "Требует внимания",
                _ => "Критическое"
            };

            return new HealthScoreSummary
            {
                Score = score,
                Grade = grade,
                Deductions = deductions
            };
        }

        public async Task<BeforeAfterSummary> CapturePostActionComparisonAsync(
            SystemSnapshot before,
            SecurityScanService securityService,
            CancellationToken cancellationToken = default)
        {
            return await Task.Run(() =>
            {
                var afterVolumes = CollectLogicalVolumes();
                var afterTemp = CollectTempStorageInfo();
                var afterRam = CollectRamUsageOnly();
                var afterStartup = securityService.ScanStartupEntriesPublic();
                var afterProblems = CollectProblemDevicesOnly();

                var beforeSys = before.Disks.Volumes.FirstOrDefault(v => v.IsSystem) ?? before.Disks.Volumes.FirstOrDefault();
                var afterSys = afterVolumes.FirstOrDefault(v => v.IsSystem) ?? afterVolumes.FirstOrDefault();

                // Build a lightweight post-snapshot to recalculate health score
                var postSnapshot = new SystemSnapshot
                {
                    Hardware = new HardwareInfo
                    {
                        Cpu = before.Hardware.Cpu,
                        Ram = new RamInfo
                        {
                            TotalGigabytes = before.Hardware.Ram.TotalGigabytes,
                            MemoryLoadPercent = afterRam
                        }
                    },
                    Disks = new DiskStorageInfo
                    {
                        PhysicalDrives = before.Disks.PhysicalDrives,
                        Volumes = afterVolumes,
                        TrimStatus = before.Disks.TrimStatus
                    },
                    Security = new SecurityAuditInfo
                    {
                        Defender = before.Security.Defender,
                        StartupItems = afterStartup,
                        SuspiciousFiles = before.Security.SuspiciousFiles.Where(f => File.Exists(f.FilePath)).ToList()
                    },
                    Devices = new DeviceAuditInfo { ProblemDevices = afterProblems },
                    Performance = new PerformanceAndLogsInfo { TempFiles = afterTemp },
                    Battery = before.Battery,
                    BsodDumps = before.BsodDumps
                };

                var postHealth = CalculateHealthScore(postSnapshot);

                return new BeforeAfterSummary
                {
                    CapturedAt = DateTime.Now,
                    BeforeFreeCGB = beforeSys?.FreeGigabytes ?? 0,
                    AfterFreeCGB = afterSys?.FreeGigabytes ?? 0,
                    BeforeTempMB = before.Performance.TempFiles.TotalTempMB,
                    AfterTempMB = afterTemp.TotalTempMB,
                    BeforeStartupCount = before.Security.StartupItems.Count,
                    AfterStartupCount = afterStartup.Count,
                    BeforeRamLoadPercent = before.Hardware.Ram.MemoryLoadPercent,
                    AfterRamLoadPercent = afterRam,
                    BeforeProblemDevices = before.Devices.ProblemDevices.Count,
                    AfterProblemDevices = afterProblems.Count,
                    BeforeHealthScore = before.Health.Score,
                    AfterHealthScore = postHealth.Score
                };
            }, cancellationToken);
        }

        private async Task ReportProgress(string message, double percent)
        {
            ProgressUpdated?.Invoke(message, percent);
            await Task.Yield();
        }

        #region OS Info
        private OsInfo CollectOsInfo()
        {
            var info = new OsInfo
            {
                ComputerName = Environment.MachineName,
                CurrentUser = Environment.UserName,
                Architecture = Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit"
            };

            var uptimeSpan = TimeSpan.FromMilliseconds(Environment.TickCount64);
            info.UptimeHours = Math.Round(uptimeSpan.TotalHours, 1);
            info.Uptime = $"{uptimeSpan.Days} дн. {uptimeSpan.Hours} ч. {uptimeSpan.Minutes} мин.";

            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Caption, Version, BuildNumber, InstallDate FROM Win32_OperatingSystem");
                foreach (ManagementObject mo in searcher.Get())
                {
                    info.OsName = mo["Caption"]?.ToString()?.Trim() ?? "Windows";
                    info.Version = mo["Version"]?.ToString() ?? "";
                    info.BuildNumber = mo["BuildNumber"]?.ToString() ?? "";

                    if (mo["InstallDate"] != null)
                    {
                        try { info.InstallDate = ManagementDateTimeConverter.ToDateTime(mo["InstallDate"].ToString()!); }
                        catch { }
                    }
                    break;
                }
            }
            catch { }

            try
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                if (key != null)
                {
                    var displayVersion = key.GetValue("DisplayVersion")?.ToString() ?? key.GetValue("ReleaseId")?.ToString();
                    if (!string.IsNullOrEmpty(displayVersion))
                        info.DisplayVersion = displayVersion;
                }
            }
            catch { }

            try
            {
                using var baseBoardSearcher = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard");
                foreach (ManagementObject mo in baseBoardSearcher.Get())
                {
                    info.MotherboardManufacturer = mo["Manufacturer"]?.ToString()?.Trim() ?? "";
                    info.MotherboardModel = mo["Product"]?.ToString()?.Trim() ?? "";
                    break;
                }
            }
            catch { }

            try
            {
                using var biosSearcher = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion FROM Win32_BIOS");
                foreach (ManagementObject mo in biosSearcher.Get())
                {
                    info.BiosVersion = mo["SMBIOSBIOSVersion"]?.ToString()?.Trim() ?? "";
                    break;
                }
            }
            catch { }

            return info;
        }
        #endregion

        #region Hardware & Battery Info
        private HardwareInfo CollectHardwareInfo()
        {
            var hardware = new HardwareInfo();

            try
            {
                using var cpuSearcher = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, LoadPercentage FROM Win32_Processor");
                foreach (ManagementObject mo in cpuSearcher.Get())
                {
                    hardware.Cpu.Name = mo["Name"]?.ToString()?.Trim() ?? "Неизвестный CPU";
                    hardware.Cpu.NumberOfCores = Convert.ToInt32(mo["NumberOfCores"] ?? 0);
                    hardware.Cpu.NumberOfLogicalProcessors = Convert.ToInt32(mo["NumberOfLogicalProcessors"] ?? 0);
                    hardware.Cpu.MaxClockSpeedMHz = Convert.ToUInt32(mo["MaxClockSpeed"] ?? 0);
                    hardware.Cpu.CurrentLoadPercent = Convert.ToDouble(mo["LoadPercentage"] ?? 0);
                    break;
                }
            }
            catch { }

            try
            {
                using var thermalSearcher = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
                foreach (ManagementObject mo in thermalSearcher.Get())
                {
                    if (mo["CurrentTemperature"] != null)
                    {
                        double kelvinTenths = Convert.ToDouble(mo["CurrentTemperature"]);
                        double celsius = Math.Round((kelvinTenths - 2732) / 10.0, 1);
                        if (celsius > 10 && celsius < 125)
                        {
                            hardware.Cpu.TemperatureCelsius = celsius;
                            break;
                        }
                    }
                }
            }
            catch
            {
                hardware.Cpu.TemperatureCelsius = null;
            }

            try
            {
                using var memSearcher = new ManagementObjectSearcher("SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem");
                foreach (ManagementObject mo in memSearcher.Get())
                {
                    double totalKB = Convert.ToDouble(mo["TotalVisibleMemorySize"] ?? 0);
                    double freeKB = Convert.ToDouble(mo["FreePhysicalMemory"] ?? 0);
                    hardware.Ram.TotalGigabytes = Math.Round(totalKB / (1024 * 1024), 2);
                    hardware.Ram.AvailableGigabytes = Math.Round(freeKB / (1024 * 1024), 2);
                    hardware.Ram.UsedGigabytes = Math.Round(hardware.Ram.TotalGigabytes - hardware.Ram.AvailableGigabytes, 2);
                    if (hardware.Ram.TotalGigabytes > 0)
                        hardware.Ram.MemoryLoadPercent = Math.Round((hardware.Ram.UsedGigabytes / hardware.Ram.TotalGigabytes) * 100, 1);
                    break;
                }
            }
            catch { }

            try
            {
                using var stickSearcher = new ManagementObjectSearcher("SELECT DeviceLocator, Capacity, Speed, Manufacturer, PartNumber FROM Win32_PhysicalMemory");
                foreach (ManagementObject mo in stickSearcher.Get())
                {
                    double capacityBytes = Convert.ToDouble(mo["Capacity"] ?? 0);
                    hardware.Ram.Sticks.Add(new RamStickInfo
                    {
                        DeviceLocator = mo["DeviceLocator"]?.ToString() ?? "",
                        CapacityGB = Math.Round(capacityBytes / (1024 * 1024 * 1024), 1),
                        SpeedMHz = Convert.ToUInt32(mo["Speed"] ?? 0),
                        Manufacturer = mo["Manufacturer"]?.ToString()?.Trim() ?? "",
                        PartNumber = mo["PartNumber"]?.ToString()?.Trim() ?? ""
                    });
                }
            }
            catch { }

            return hardware;
        }

        private static double CollectRamUsageOnly()
        {
            try
            {
                using var memSearcher = new ManagementObjectSearcher("SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem");
                foreach (ManagementObject mo in memSearcher.Get())
                {
                    double totalKB = Convert.ToDouble(mo["TotalVisibleMemorySize"] ?? 0);
                    double freeKB = Convert.ToDouble(mo["FreePhysicalMemory"] ?? 0);
                    if (totalKB > 0)
                        return Math.Round(((totalKB - freeKB) / totalKB) * 100.0, 1);
                }
            }
            catch { }
            return 0;
        }

        private static BatteryInfo CollectBatteryInfo()
        {
            var bat = new BatteryInfo();
            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT EstimatedChargeRemaining, BatteryStatus FROM Win32_Battery");
                foreach (ManagementObject mo in searcher.Get())
                {
                    bat.HasBattery = true;
                    bat.ChargePercent = Convert.ToInt32(mo["EstimatedChargeRemaining"] ?? 0);
                    int statusCode = Convert.ToInt32(mo["BatteryStatus"] ?? 0);
                    bat.Status = statusCode switch
                    {
                        1 => "От батареи",
                        2 => "От сети / Заряжается",
                        3 => "Полностью заряжена",
                        _ => "Активна"
                    };
                    break;
                }

                if (bat.HasBattery)
                {
                    using var staticSearcher = new ManagementObjectSearcher(@"root\WMI", "SELECT DesignedCapacity FROM BatteryStaticData");
                    foreach (ManagementObject mo in staticSearcher.Get())
                    {
                        bat.DesignCapacityMWh = Convert.ToUInt32(mo["DesignedCapacity"] ?? 0);
                        break;
                    }

                    using var fullSearcher = new ManagementObjectSearcher(@"root\WMI", "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity");
                    foreach (ManagementObject mo in fullSearcher.Get())
                    {
                        bat.FullChargeCapacityMWh = Convert.ToUInt32(mo["FullChargedCapacity"] ?? 0);
                        break;
                    }

                    if (bat.DesignCapacityMWh > 0 && bat.FullChargeCapacityMWh > 0)
                    {
                        double wear = (1.0 - ((double)bat.FullChargeCapacityMWh / bat.DesignCapacityMWh)) * 100.0;
                        bat.WearLevelPercent = Math.Round(Math.Clamp(wear, 0, 100), 1);
                    }
                }
            }
            catch { }

            return bat;
        }
        #endregion

        #region Disk Storage Info
        private DiskStorageInfo CollectDiskStorageInfo()
        {
            var diskInfo = new DiskStorageInfo
            {
                Volumes = CollectLogicalVolumes()
            };

            var smartFailures = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using var smartSearcher = new ManagementObjectSearcher(@"root\WMI", "SELECT InstanceName, PredictFailure FROM MSStorageDriver_FailurePredictStatus");
                foreach (ManagementObject mo in smartSearcher.Get())
                {
                    string instanceName = mo["InstanceName"]?.ToString() ?? "";
                    bool predictFailure = Convert.ToBoolean(mo["PredictFailure"] ?? false);
                    smartFailures[instanceName] = predictFailure;
                }
            }
            catch { }

            bool collectedFromStorage = false;
            try
            {
                using var storageSearcher = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT DeviceId, FriendlyName, MediaType, HealthStatus, Size, BusType FROM MSFT_PhysicalDisk");
                foreach (ManagementObject mo in storageSearcher.Get())
                {
                    double sizeGB = Math.Round(Convert.ToDouble(mo["Size"] ?? 0) / (1024 * 1024 * 1024), 1);
                    int mediaTypeVal = Convert.ToInt32(mo["MediaType"] ?? 0);
                    int healthVal = Convert.ToInt32(mo["HealthStatus"] ?? 0);
                    int busTypeVal = Convert.ToInt32(mo["BusType"] ?? 0);

                    string mediaType = mediaTypeVal switch
                    {
                        3 => "HDD",
                        4 => "SSD",
                        5 => "SCM",
                        _ => busTypeVal == 17 ? "NVMe SSD" : "Unknown"
                    };

                    if (busTypeVal == 17 && mediaType == "SSD")
                        mediaType = "NVMe SSD";

                    string health = healthVal switch
                    {
                        0 => "Healthy",
                        1 => "Warning",
                        2 => "Unhealthy",
                        _ => "Unknown"
                    };

                    diskInfo.PhysicalDrives.Add(new PhysicalDriveInfo
                    {
                        DeviceId = mo["DeviceId"]?.ToString() ?? "",
                        Model = mo["FriendlyName"]?.ToString()?.Trim() ?? "Physical Disk",
                        MediaType = mediaType,
                        SizeGigabytes = sizeGB,
                        HealthStatus = health,
                        PredictFailure = healthVal != 0,
                        BusType = busTypeVal == 17 ? "NVMe" : (busTypeVal == 11 ? "SATA" : "Storage")
                    });
                    collectedFromStorage = true;
                }
            }
            catch { }

            if (!collectedFromStorage || diskInfo.PhysicalDrives.Count == 0)
            {
                try
                {
                    using var diskDriveSearcher = new ManagementObjectSearcher("SELECT DeviceID, Model, InterfaceType, Size, Status FROM Win32_DiskDrive");
                    foreach (ManagementObject mo in diskDriveSearcher.Get())
                    {
                        double sizeGB = Math.Round(Convert.ToDouble(mo["Size"] ?? 0) / (1024 * 1024 * 1024), 1);
                        string status = mo["Status"]?.ToString() ?? "OK";
                        string model = mo["Model"]?.ToString()?.Trim() ?? "";

                        string mediaType = "HDD";
                        if (model.Contains("SSD", StringComparison.OrdinalIgnoreCase) || model.Contains("NVMe", StringComparison.OrdinalIgnoreCase))
                            mediaType = model.Contains("NVMe", StringComparison.OrdinalIgnoreCase) ? "NVMe SSD" : "SSD";

                        bool predictFailure = smartFailures.Values.Any(v => v);

                        diskInfo.PhysicalDrives.Add(new PhysicalDriveInfo
                        {
                            DeviceId = mo["DeviceID"]?.ToString() ?? "",
                            Model = model,
                            MediaType = mediaType,
                            SizeGigabytes = sizeGB,
                            HealthStatus = status.Equals("OK", StringComparison.OrdinalIgnoreCase) ? "Healthy" : "Warning",
                            PredictFailure = predictFailure,
                            BusType = mo["InterfaceType"]?.ToString() ?? ""
                        });
                    }
                }
                catch { }
            }

            try
            {
                var psi = new ProcessStartInfo("fsutil", "behavior query DisableDeleteNotify")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var p = Process.Start(psi);
                if (p != null)
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(3000);
                    if (output.Contains("DisableDeleteNotify = 0", StringComparison.OrdinalIgnoreCase))
                        diskInfo.TrimStatus = "TRIM включён (DisableDeleteNotify = 0)";
                    else if (output.Contains("DisableDeleteNotify = 1", StringComparison.OrdinalIgnoreCase))
                        diskInfo.TrimStatus = "TRIM отключён (DisableDeleteNotify = 1)";
                    else
                        diskInfo.TrimStatus = output.Trim().Replace("\r", " ").Replace("\n", " ");
                }
            }
            catch
            {
                diskInfo.TrimStatus = "Не удалось определить (fsutil error)";
            }

            return diskInfo;
        }

        private static List<LogicalVolumeInfo> CollectLogicalVolumes()
        {
            var volumes = new List<LogicalVolumeInfo>();
            try
            {
                var drives = DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed);
                string systemDriveLetter = Path.GetPathRoot(Environment.SystemDirectory)?.TrimEnd('\\') ?? "C:";

                foreach (var d in drives)
                {
                    double totalGB = Math.Round((double)d.TotalSize / (1024 * 1024 * 1024), 1);
                    double freeGB = Math.Round((double)d.AvailableFreeSpace / (1024 * 1024 * 1024), 1);
                    double freePercent = totalGB > 0 ? Math.Round((freeGB / totalGB) * 100, 1) : 0;

                    volumes.Add(new LogicalVolumeInfo
                    {
                        DriveLetter = d.Name.TrimEnd('\\'),
                        VolumeLabel = d.VolumeLabel,
                        FileSystem = d.DriveFormat,
                        TotalGigabytes = totalGB,
                        FreeGigabytes = freeGB,
                        FreePercent = freePercent,
                        IsSystem = string.Equals(d.Name.TrimEnd('\\'), systemDriveLetter, StringComparison.OrdinalIgnoreCase)
                    });
                }
            }
            catch { }

            return volumes;
        }
        #endregion

        #region Device, Driver & BSOD Audit
        private DeviceAuditInfo CollectDeviceAuditInfo()
        {
            var audit = new DeviceAuditInfo
            {
                ProblemDevices = CollectProblemDevicesOnly()
            };

            try
            {
                using var gpuSearcher = new ManagementObjectSearcher("SELECT Caption, DriverVersion, DriverDate FROM Win32_VideoController");
                foreach (ManagementObject mo in gpuSearcher.Get())
                {
                    string dateStr = FormatWmiDate(mo["DriverDate"]?.ToString() ?? "");
                    audit.KeyDrivers.Add(new DriverDetailInfo
                    {
                        Category = "Видеоадаптер (GPU)",
                        DeviceName = mo["Caption"]?.ToString() ?? "",
                        DriverVersion = mo["DriverVersion"]?.ToString() ?? "",
                        DriverDate = dateStr
                    });
                }
            }
            catch { }

            try
            {
                using var netSearcher = new ManagementObjectSearcher("SELECT Name, DriverVersion, DriverDate, Manufacturer FROM Win32_PnPSignedDriver WHERE DeviceClass = 'NET'");
                foreach (ManagementObject mo in netSearcher.Get())
                {
                    string name = mo["Name"]?.ToString() ?? "";
                    if (name.Contains("Virtual", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("WAN Miniport", StringComparison.OrdinalIgnoreCase))
                        continue;

                    audit.KeyDrivers.Add(new DriverDetailInfo
                    {
                        Category = "Сетевой адаптер",
                        DeviceName = name,
                        DriverVersion = mo["DriverVersion"]?.ToString() ?? "",
                        DriverDate = FormatWmiDate(mo["DriverDate"]?.ToString() ?? ""),
                        DriverProvider = mo["Manufacturer"]?.ToString() ?? ""
                    });

                    if (audit.KeyDrivers.Count(d => d.Category == "Сетевой адаптер") >= 3)
                        break;
                }
            }
            catch { }

            return audit;
        }

        private static List<DeviceProblemInfo> CollectProblemDevicesOnly()
        {
            var list = new List<DeviceProblemInfo>();
            try
            {
                using var pnpSearcher = new ManagementObjectSearcher("SELECT Name, DeviceID, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0");
                foreach (ManagementObject mo in pnpSearcher.Get())
                {
                    uint errorCode = Convert.ToUInt32(mo["ConfigManagerErrorCode"] ?? 0);
                    list.Add(new DeviceProblemInfo
                    {
                        DeviceName = mo["Name"]?.ToString() ?? "Неизвестное устройство",
                        HardwareId = mo["DeviceID"]?.ToString() ?? "",
                        ErrorCode = errorCode,
                        StatusDescription = GetPnpErrorDescription(errorCode)
                    });
                }
            }
            catch { }
            return list;
        }

        private static List<BsodDumpInfo> CollectBsodDumps()
        {
            var list = new List<BsodDumpInfo>();
            try
            {
                string dumpDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Minidump");
                if (!Directory.Exists(dumpDir)) return list;

                DateTime cutoff = DateTime.Now.AddDays(-30);
                foreach (var file in Directory.EnumerateFiles(dumpDir, "*.dmp"))
                {
                    try
                    {
                        var fi = new FileInfo(file);
                        if (fi.LastWriteTime >= cutoff)
                        {
                            list.Add(new BsodDumpInfo
                            {
                                FileName = fi.Name,
                                Timestamp = fi.LastWriteTime,
                                SizeKB = Math.Round(fi.Length / 1024.0, 1)
                            });
                        }
                    }
                    catch { }
                }

                list = list.OrderByDescending(d => d.Timestamp).Take(10).ToList();
            }
            catch { }
            return list;
        }


        private static List<BsodEventInfo> CollectBsodEvents()
        {
            var list = new List<BsodEventInfo>();
            try
            {
                var cutoff = DateTime.Now.AddDays(-30);
                var hexRegex = new Regex(@"0x[0-9a-fA-F]{4,8}", RegexOptions.Compiled);
                var sysRegex = new Regex(@"\b([a-zA-Z0-9_-]+\.sys)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

                using var eventLog = new EventLog("System");
                var entries = eventLog.Entries;
                int checkedCount = 0;
                for (int i = entries.Count - 1; i >= 0 && checkedCount < 2500; i--)
                {
                    checkedCount++;
                    var entry = entries[i];
                    if (entry.TimeGenerated < cutoff) break;

                    int evtId = (int)(entry.InstanceId & 0xFFFF);
                    bool isBugCheck = (evtId == 1001 && (entry.Source.Contains("BugCheck", StringComparison.OrdinalIgnoreCase) || entry.Source.Contains("WER", StringComparison.OrdinalIgnoreCase)))
                                      || (evtId == 41 && entry.Source.Contains("Kernel-Power", StringComparison.OrdinalIgnoreCase));

                    if (!isBugCheck) continue;

                    string msg = (entry.Message ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
                    string code = hexRegex.Match(msg).Success ? hexRegex.Match(msg).Value : (evtId == 41 ? "Kernel-Power 41" : "BugCheck 1001");
                    string driver = sysRegex.Match(msg).Success ? sysRegex.Match(msg).Groups[1].Value : "";

                    var (cause, hint, rec) = LocalAutoFixEngine.ExplainBugCheck(code, evtId, msg);

                    list.Add(new BsodEventInfo
                    {
                        Timestamp = entry.TimeGenerated,
                        EventId = evtId,
                        Source = entry.Source,
                        BugCheckCode = code,
                        SuspectedDriver = driver,
                        ProbableCause = cause,
                        FixHint = hint,
                        Recommendation = rec,
                        RawMessage = msg.Length > 260 ? msg[..260] + "..." : msg
                    });

                    if (list.Count >= 10) break;
                }
            }
            catch { }
            return list;
        }

        private static string FormatWmiDate(string dateStr)
        {
            if (dateStr.Length >= 8)
                return $"{dateStr[..4]}-{dateStr.Substring(4, 2)}-{dateStr.Substring(6, 2)}";
            return dateStr;
        }

        private static string GetPnpErrorDescription(uint code) => code switch
        {
            1 => "Устройство настроено неправильно (Code 1)",
            10 => "Запуск этого устройства невозможен (Code 10)",
            14 => "Требуется перезагрузка компьютера (Code 14)",
            18 => "Необходимо переустановить драйвер (Code 18)",
            22 => "Устройство отключено пользователем (Code 22)",
            28 => "Для устройства не установлены драйверы (Code 28)",
            31 => "Windows не может загрузить драйвер (Code 31)",
            43 => "Устройство остановлено из-за неполадок (Code 43)",
            _ => $"Ошибка драйвера/устройства (Code {code})"
        };
        #endregion

        #region Performance and Logs
        private PerformanceAndLogsInfo CollectPerformanceAndLogsInfo()
        {
            var perf = new PerformanceAndLogsInfo();

            // Sample processes cleanly with proper Dispose() to prevent handle leaks
            Process[]? processes = null;
            try
            {
                processes = Process.GetProcesses();
                var cpuStart = new Dictionary<int, (string Name, TimeSpan CpuTime, double RamMB)>();
                foreach (var p in processes)
                {
                    try
                    {
                        if (p.Id == 0) continue;
                        double ramMB = Math.Round(p.WorkingSet64 / (1024.0 * 1024.0), 1);
                        cpuStart[p.Id] = (p.ProcessName, p.TotalProcessorTime, ramMB);
                    }
                    catch { }
                }

                perf.TopProcessesRam = cpuStart
                    .OrderByDescending(kv => kv.Value.RamMB)
                    .Take(10)
                    .Select(kv => new ProcessAuditInfo
                    {
                        Id = kv.Key,
                        Name = kv.Value.Name,
                        WorkingSetMB = kv.Value.RamMB
                    })
                    .ToList();

                // Short 450ms delta for real Top CPU processes
                var sw = Stopwatch.StartNew();
                Thread.Sleep(450);
                double elapsedMs = Math.Max(1, sw.Elapsed.TotalMilliseconds);
                int cores = Math.Max(1, Environment.ProcessorCount);

                var cpuList = new List<ProcessAuditInfo>();
                foreach (var p in processes)
                {
                    if (!cpuStart.TryGetValue(p.Id, out var prev)) continue;
                    try
                    {
                        double deltaMs = (p.TotalProcessorTime - prev.CpuTime).TotalMilliseconds;
                        double pct = Math.Round((deltaMs / (elapsedMs * cores)) * 100.0, 1);
                        if (pct > 0.1)
                        {
                            cpuList.Add(new ProcessAuditInfo
                            {
                                Id = p.Id,
                                Name = prev.Name,
                                CpuPercent = Math.Min(100, pct),
                                WorkingSetMB = prev.RamMB
                            });
                        }
                    }
                    catch { }
                }

                perf.TopProcessesCpu = cpuList
                    .OrderByDescending(x => x.CpuPercent)
                    .Take(8)
                    .ToList();
            }
            catch { }
            finally
            {
                if (processes != null)
                {
                    foreach (var p in processes)
                    {
                        try { p.Dispose(); } catch { }
                    }
                }
            }

            // Active Power Plan
            try
            {
                var psi = new ProcessStartInfo("powercfg", "/getactivescheme")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = System.Text.Encoding.GetEncoding(866)
                };
                using var p = Process.Start(psi);
                if (p != null)
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(3000);
                    perf.ActivePowerPlan = output.Trim().Replace("\r", "").Replace("\n", " ");
                }
            }
            catch
            {
                perf.ActivePowerPlan = "Не удалось определить";
            }

            perf.TempFiles = CollectTempStorageInfo();

            // Recent Event Log Errors (Last 48 hours)
            try
            {
                var cutoffTime = DateTime.Now.AddHours(-48);
                var logsToCheck = new[] { "System", "Application" };

                foreach (var logName in logsToCheck)
                {
                    try
                    {
                        using var eventLog = new EventLog(logName);
                        var entries = eventLog.Entries;
                        int count = entries.Count;
                        int checkedCount = 0;

                        for (int i = count - 1; i >= 0 && checkedCount < 600; i--)
                        {
                            checkedCount++;
                            var entry = entries[i];
                            if (entry.TimeGenerated < cutoffTime)
                                break;

                            if (entry.EntryType == EventLogEntryType.Error || entry.EntryType == EventLogEntryType.Warning)
                            {
                                string msg = entry.Message ?? "";
                                if (msg.Length > 200) msg = msg[..200] + "...";

                                perf.RecentCriticalErrors.Add(new EventLogErrorInfo
                                {
                                    LogName = logName,
                                    TimeGenerated = entry.TimeGenerated,
                                    Source = entry.Source,
                                    EventId = (int)(entry.InstanceId & 0xFFFF),
                                    Level = entry.EntryType.ToString(),
                                    Message = msg.Replace("\r", " ").Replace("\n", " ").Trim()
                                });

                                if (perf.RecentCriticalErrors.Count >= 25)
                                    break;
                            }
                        }
                    }
                    catch { }

                    if (perf.RecentCriticalErrors.Count >= 25)
                        break;
                }
            }
            catch { }

            // Network Diagnostics
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus == OperationalStatus.Up &&
                        ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    {
                        var ipProps = ni.GetIPProperties();
                        var ipv4 = ipProps.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork);
                        if (ipv4 != null)
                            perf.Network.Ipv4Address = ipv4.Address.ToString();

                        var gateway = ipProps.GatewayAddresses.FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork);
                        if (gateway != null)
                            perf.Network.DefaultGateway = gateway.Address.ToString();

                        foreach (var dns in ipProps.DnsAddresses.Where(d => d.AddressFamily == AddressFamily.InterNetwork))
                            perf.Network.DnsServers.Add(dns.ToString());

                        if (!string.IsNullOrEmpty(perf.Network.Ipv4Address))
                            break;
                    }
                }

                using var ping = new Ping();
                if (!string.IsNullOrEmpty(perf.Network.DefaultGateway))
                {
                    try
                    {
                        var reply = ping.Send(perf.Network.DefaultGateway, 1000);
                        if (reply.Status == IPStatus.Success)
                            perf.Network.PingGatewayMs = reply.RoundtripTime;
                    }
                    catch { }
                }

                try
                {
                    var replyGoogle = ping.Send("8.8.8.8", 1200);
                    if (replyGoogle.Status == IPStatus.Success)
                        perf.Network.PingPublicDnsMs = replyGoogle.RoundtripTime;
                }
                catch { }

                try
                {
                    var replyCf = ping.Send("1.1.1.1", 1200);
                    if (replyCf.Status == IPStatus.Success)
                        perf.Network.PingCloudflareMs = replyCf.RoundtripTime;
                }
                catch { }
            }
            catch { }

            return perf;
        }

        private static TempStorageInfo CollectTempStorageInfo()
        {
            var temp = new TempStorageInfo();
            try
            {
                string userTemp = Path.GetTempPath();
                string winTemp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp");
                string softDist = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SoftwareDistribution", "Download");

                temp.UserTempMB = Math.Round(GetDirectorySizeMB(userTemp, 2500), 1);
                temp.WindowsTempMB = Math.Round(GetDirectorySizeMB(winTemp, 2500), 1);
                temp.SoftwareDistributionMB = Math.Round(GetDirectorySizeMB(softDist, 2500), 1);
            }
            catch { }
            return temp;
        }

        private static double GetDirectorySizeMB(string path, int timeoutMs)
        {
            if (!Directory.Exists(path)) return 0;
            var sw = Stopwatch.StartNew();
            long totalBytes = 0;
            try
            {
                var di = new DirectoryInfo(path);
                foreach (var file in di.EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    if (sw.ElapsedMilliseconds > timeoutMs) break;
                    try { totalBytes += file.Length; } catch { }
                }
            }
            catch { }
            return totalBytes / (1024.0 * 1024.0);
        }
        #endregion
    }
}
