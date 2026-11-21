using System;
using System.Collections.Generic;
using System.Linq;

namespace LedovCompDoctor.App.Models
{
    public enum PromptProfile
    {
        General,
        Gaming,
        OfficeAccounting
    }

    public class SystemSnapshot
    {
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public OsInfo Os { get; set; } = new();
        public HardwareInfo Hardware { get; set; } = new();
        public DiskStorageInfo Disks { get; set; } = new();
        public SecurityAuditInfo Security { get; set; } = new();
        public DeviceAuditInfo Devices { get; set; } = new();
        public PerformanceAndLogsInfo Performance { get; set; } = new();
        public BatteryInfo Battery { get; set; } = new();
        public List<BsodDumpInfo> BsodDumps { get; set; } = new();
        public List<BsodEventInfo> BsodEvents { get; set; } = new();
        public HealthScoreSummary Health { get; set; } = new();
    }

    public class HealthScoreSummary
    {
        public int Score { get; set; } = 100;
        public string Grade { get; set; } = "Отличное";
        public List<string> Deductions { get; set; } = new();
    }

    public class BatteryInfo
    {
        public bool HasBattery { get; set; }
        public int ChargePercent { get; set; }
        public string Status { get; set; } = "";
        public uint DesignCapacityMWh { get; set; }
        public uint FullChargeCapacityMWh { get; set; }
        public double? WearLevelPercent { get; set; }
    }

    public class BsodDumpInfo
    {
        public string FileName { get; set; } = "";
        public DateTime Timestamp { get; set; }
        public double SizeKB { get; set; }
    }

    public class BsodEventInfo
    {
        public DateTime Timestamp { get; set; }
        public int EventId { get; set; }
        public string Source { get; set; } = "";
        public string BugCheckCode { get; set; } = "";
        public string SuspectedDriver { get; set; } = "";
        public string ProbableCause { get; set; } = "";
        public string FixHint { get; set; } = "system";
        public string Recommendation { get; set; } = "";
        public string RawMessage { get; set; } = "";
    }

    public class BeforeAfterSummary
    {
        public DateTime CapturedAt { get; set; } = DateTime.Now;
        public double BeforeFreeCGB { get; set; }
        public double AfterFreeCGB { get; set; }
        public double BeforeTempMB { get; set; }
        public double AfterTempMB { get; set; }
        public int BeforeStartupCount { get; set; }
        public int AfterStartupCount { get; set; }
        public double BeforeRamLoadPercent { get; set; }
        public double AfterRamLoadPercent { get; set; }
        public int BeforeProblemDevices { get; set; }
        public int AfterProblemDevices { get; set; }
        public int BeforeHealthScore { get; set; }
        public int AfterHealthScore { get; set; }

        public double FreedSpaceMB => Math.Round((AfterFreeCGB - BeforeFreeCGB) * 1024.0, 0);
        public double TempReducedMB => Math.Round(Math.Max(0, BeforeTempMB - AfterTempMB), 1);
        public int StartupRemoved => Math.Max(0, BeforeStartupCount - AfterStartupCount);
    }

    public class QuarantineItem
    {
        public string SessionId { get; set; } = "";
        public string Timestamp { get; set; } = "";
        public string FileName { get; set; } = "";
        public string OriginalPath { get; set; } = "";
        public string QuarantinePath { get; set; } = "";
        public bool ExistsInQuarantine { get; set; }
        public string StatusLabel => ExistsInQuarantine ? "В карантине" : "Восстановлен / удалён";
    }

    public class OsInfo
    {
        public string OsName { get; set; } = "Windows";
        public string Caption { get => OsName; set => OsName = value; }
        public string Version { get; set; } = "";
        public string BuildNumber { get; set; } = "";
        public string DisplayVersion { get; set; } = "";
        public string Architecture { get; set; } = "x64";
        public string ComputerName { get; set; } = "";
        public string CurrentUser { get; set; } = "";
        public string Uptime { get; set; } = "";
        public double UptimeHours { get; set; }
        public string MotherboardManufacturer { get; set; } = "";
        public string MotherboardModel { get; set; } = "";
        public string BiosVersion { get; set; } = "";
        public bool UacEnabled { get; set; } = true;
        public DateTime? InstallDate { get; set; }
    }

    public class HardwareInfo
    {
        public CpuInfo Cpu { get; set; } = new();
        public RamInfo Ram { get; set; } = new();

        // Convenience Accessors
        public string CpuName => Cpu.Name;
        public int CpuCores => Cpu.NumberOfCores;
        public int CpuThreads => Cpu.NumberOfLogicalProcessors;
        public double CpuTemperatureC => Cpu.TemperatureCelsius ?? 0;
        public double TotalRamGB => Ram.TotalGigabytes;
        public double AvailableRamGB => Ram.AvailableGigabytes;
        public string MotherboardManufacturer { get; set; } = "";
        public string MotherboardProduct { get; set; } = "";
        public string BiosVersion { get; set; } = "";
    }

    public class CpuInfo
    {
        public string Name { get; set; } = "";
        public int NumberOfCores { get; set; }
        public int NumberOfLogicalProcessors { get; set; }
        public uint MaxClockSpeedMHz { get; set; }
        public double CurrentLoadPercent { get; set; }
        public double? TemperatureCelsius { get; set; }
    }

    public class RamInfo
    {
        public double TotalGigabytes { get; set; }
        public double AvailableGigabytes { get; set; }
        public double UsedGigabytes { get; set; }
        public double MemoryLoadPercent { get; set; }
        public List<RamStickInfo> Sticks { get; set; } = new();
    }

    public class RamStickInfo
    {
        public string DeviceLocator { get; set; } = "";
        public double CapacityGB { get; set; }
        public uint SpeedMHz { get; set; }
        public string Manufacturer { get; set; } = "";
        public string PartNumber { get; set; } = "";
    }

    public class SmartHealthInfo
    {
        public string DiskModel { get; set; } = "";
        public string BusType { get; set; } = "NVMe / SATA";
        public int HealthPercentage { get; set; } = 100;
        public double TemperatureC { get; set; } = 38;
        public int ReallocatedSectors { get; set; }
        public int PendingSectors { get; set; }
        public bool IsHealthy => ReallocatedSectors == 0 && PendingSectors == 0 && HealthPercentage >= 80;
        public string OverallStatus => IsHealthy ? "ОК" : "ВНИМАНИЕ";
    }

    public class DiskStorageInfo
    {
        public List<LogicalVolumeInfo> Volumes { get; set; } = new();
        public List<PhysicalDriveInfo> PhysicalDrives { get; set; } = new();
        public List<SmartHealthInfo> SmartHealth { get; set; } = new();
        public string TrimStatus { get; set; } = "Unknown";

        // Convenience Accessors
        public double SystemDriveFreeGB => Volumes.FirstOrDefault(v => v.IsSystem || v.DriveLetter.StartsWith("C", StringComparison.OrdinalIgnoreCase))?.FreeGigabytes ?? 0;
        public double JunkFilesSizeMB { get; set; }
    }

    public class LogicalVolumeInfo
    {
        public string DriveLetter { get; set; } = "";
        public string VolumeLabel { get; set; } = "";
        public string FileSystem { get; set; } = "";
        public double TotalGigabytes { get; set; }
        public double FreeGigabytes { get; set; }
        public double FreePercent { get; set; }
        public double UsedPercent => Math.Round(Math.Max(0, 100.0 - FreePercent), 1);
        public bool IsSystem { get; set; }
    }

    public class PhysicalDriveInfo
    {
        public string DeviceId { get; set; } = "";
        public string Model { get; set; } = "";
        public string MediaType { get; set; } = "Unknown";
        public double SizeGigabytes { get; set; }
        public string HealthStatus { get; set; } = "Healthy";
        public bool PredictFailure { get; set; }
        public double? TemperatureCelsius { get; set; }
        public string BusType { get; set; } = "";
    }

    public class SecurityAuditInfo
    {
        public DefenderStatusInfo Defender { get; set; } = new();
        public List<StartupEntryInfo> StartupItems { get; set; } = new();
        public List<ScheduledTaskInfo> NonMicrosoftTasks { get; set; } = new();
        public List<ServiceAuditInfo> NonMicrosoftAutoServices { get; set; } = new();
        public List<string> HostsEntries { get; set; } = new();
        public ProxySettingsInfo Proxy { get; set; } = new();
        public List<BrowserExtensionInfo> BrowserExtensions { get; set; } = new();
        public List<SuspiciousFileInfo> SuspiciousFiles { get; set; } = new();
        public List<string> AdwCleanerFindings { get; set; } = new();
        public bool AdwCleanerExecuted { get; set; }
    }

    public class DefenderStatusInfo
    {
        public bool IsActive { get; set; }
        public bool RealTimeProtectionEnabled { get; set; }
        public bool AntivirusEnabled { get; set; }
        public string EngineVersion { get; set; } = "";
        public string SignatureVersion { get; set; } = "";
        public DateTime? LastQuickScanTime { get; set; }
    }

    public class StartupEntryInfo
    {
        public string Name { get; set; } = "";
        public string ValueName { get => Name; set => Name = value; }
        public string Command { get; set; } = "";
        public string Location { get; set; } = "";
        public bool IsSuspicious { get; set; }
    }

    public class ScheduledTaskInfo
    {
        public string Name { get; set; } = "";
        public string Path { get; set; } = "";
        public string TaskPath { get => Path; set => Path = value; }
        public string ActionExecutable { get; set; } = "";
        public string ActionCommand { get => ActionExecutable; set => ActionExecutable = value; }
        public string Author { get; set; } = "";
        public string State { get; set; } = "";
    }

    public class ServiceAuditInfo
    {
        public string Name { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string PathName { get; set; } = "";
        public string State { get; set; } = "";
        public string StartMode { get; set; } = "";
        public bool IsSignedByMicrosoft { get; set; }
    }

    public class ProxySettingsInfo
    {
        public bool ProxyEnabled { get; set; }
        public string ProxyServer { get; set; } = "";
        public string AutoConfigUrl { get; set; } = "";
    }

    public class BrowserExtensionInfo
    {
        public string Browser { get; set; } = "";
        public string Profile { get; set; } = "";
        public string ExtensionId { get; set; } = "";
        public string Name { get; set; } = "";
        public string Version { get; set; } = "";
    }

    public class SuspiciousFileInfo
    {
        public string FilePath { get; set; } = "";
        public string LocationType { get; set; } = "";
        public long FileSizeBytes { get; set; }
        public DateTime CreationTime { get; set; }
        public bool HasDigitalSignature { get; set; }
        public string Reason { get; set; } = "";
    }

    public class DeviceAuditInfo
    {
        public List<DeviceProblemInfo> ProblemDevices { get; set; } = new();
        public List<DriverDetailInfo> KeyDrivers { get; set; } = new();
    }

    public class DeviceProblemInfo
    {
        public string DeviceName { get; set; } = "";
        public string HardwareId { get; set; } = "";
        public uint ErrorCode { get; set; }
        public string StatusDescription { get; set; } = "";
    }

    public class DriverDetailInfo
    {
        public string Category { get; set; } = "";
        public string DeviceName { get; set; } = "";
        public string DriverVersion { get; set; } = "";
        public string DriverDate { get; set; } = "";
        public string DriverProvider { get; set; } = "";
    }

    public class PerformanceAndLogsInfo
    {
        public List<ProcessAuditInfo> TopProcessesCpu { get; set; } = new();
        public List<ProcessAuditInfo> TopProcessesRam { get; set; } = new();
        public string ActivePowerPlan { get; set; } = "";
        public string PageFileConfig { get; set; } = "";
        public TempStorageInfo TempFiles { get; set; } = new();
        public List<EventLogErrorInfo> RecentCriticalErrors { get; set; } = new();
        public NetworkDiagnosticInfo Network { get; set; } = new();
    }

    public class ProcessAuditInfo
    {
        public string Name { get; set; } = "";
        public int Id { get; set; }
        public double CpuPercent { get; set; }
        public double WorkingSetMB { get; set; }
    }

    public class TempStorageInfo
    {
        public double UserTempMB { get; set; }
        public double WindowsTempMB { get; set; }
        public double SoftwareDistributionMB { get; set; }
        public double TotalTempMB => Math.Round(UserTempMB + WindowsTempMB + SoftwareDistributionMB, 1);
    }

    public class EventLogErrorInfo
    {
        public DateTime TimeGenerated { get; set; }
        public string LogName { get; set; } = "";
        public string Source { get; set; } = "";
        public int EventId { get; set; }
        public string Level { get; set; } = "";
        public string Message { get; set; } = "";
    }

    public class NetworkDiagnosticInfo
    {
        public string Ipv4Address { get; set; } = "";
        public string DefaultGateway { get; set; } = "";
        public List<string> DnsServers { get; set; } = new();
        public long? PingGatewayMs { get; set; }
        public long? PingPublicDnsMs { get; set; }
        public long? PingCloudflareMs { get; set; }
    }
}
