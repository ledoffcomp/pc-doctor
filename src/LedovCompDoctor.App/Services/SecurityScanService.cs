using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LedovCompDoctor.App.Helpers;
using LedovCompDoctor.App.Models;
using Microsoft.Win32;

namespace LedovCompDoctor.App.Services
{
    public class SecurityScanService
    {
        public event Action<string, double>? ProgressUpdated;

        public async Task<SecurityAuditInfo> RunSecurityScanAsync(CancellationToken cancellationToken = default)
        {
            var audit = new SecurityAuditInfo();

            await ReportProgress("Анализ реестра (x64/x86) и папок автозагрузки...", 10);
            audit.StartupItems = await Task.Run(ScanStartupEntries, cancellationToken);

            await ReportProgress("Проверка планировщика задач на сторонние задания...", 25);
            audit.NonMicrosoftTasks = await Task.Run(ScanScheduledTasks, cancellationToken);

            await ReportProgress("Анализ сторонних служб с автозапуском...", 45);
            audit.NonMicrosoftAutoServices = await Task.Run(ScanServices, cancellationToken);

            await ReportProgress("Проверка файла hosts, прокси и расширений браузеров...", 65);
            audit.HostsEntries = await Task.Run(ReadHostsFile, cancellationToken);
            audit.Proxy = await Task.Run(CheckProxySettings, cancellationToken);
            audit.BrowserExtensions = await Task.Run(ScanBrowserExtensions, cancellationToken);

            await ReportProgress("Эвристический поиск неподписанных файлов в AppData и Temp...", 80);
            audit.SuspiciousFiles = await Task.Run(ScanSuspiciousFiles, cancellationToken);

            await ReportProgress("Антивирусное сканирование AdwCleaner и проверка Defender...", 88);
            audit.Defender = await Task.Run(CheckDefenderStatus, cancellationToken);

            var adwResult = await Task.Run(TryRunAdwCleanerScan, cancellationToken);
            audit.AdwCleanerExecuted = adwResult.Executed;
            audit.AdwCleanerFindings = adwResult.Findings;

            await ReportProgress("Аудит безопасности завершён.", 100);
            return audit;
        }

        public List<StartupEntryInfo> ScanStartupEntriesPublic() => ScanStartupEntries();

        private async Task ReportProgress(string message, double percent)
        {
            ProgressUpdated?.Invoke(message, percent);
            await Task.Yield();
        }

        #region Startup Entries (x64 + WOW6432Node)
        private List<StartupEntryInfo> ScanStartupEntries()
        {
            var list = new List<StartupEntryInfo>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var registryTargets = new (RegistryHive hive, string subKey, string label, bool checkBothViews)[]
            {
                (RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", "HKCU Run", false),
                (RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\RunOnce", "HKCU RunOnce", false),
                (RegistryHive.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Run", "HKLM Run", true),
                (RegistryHive.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\RunOnce", "HKLM RunOnce", true),
                (RegistryHive.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run", "HKLM Policies Run", true),
                (RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run", "HKCU Policies Run", false)
            };

            foreach (var target in registryTargets)
            {
                var views = (Environment.Is64BitOperatingSystem && target.checkBothViews)
                    ? new[] { RegistryView.Registry64, RegistryView.Registry32 }
                    : new[] { Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Default };

                foreach (var view in views)
                {
                    try
                    {
                        using var baseKey = RegistryKey.OpenBaseKey(target.hive, view);
                        using var subKey = baseKey.OpenSubKey(target.subKey);
                        if (subKey == null) continue;

                        string locLabel = view == RegistryView.Registry32 ? $"{target.label} (x86)" : target.label;

                        foreach (var valueName in subKey.GetValueNames())
                        {
                            string cmd = subKey.GetValue(valueName)?.ToString() ?? "";
                            string dedupKey = $"{target.hive}|{target.subKey}|{valueName}|{cmd}";
                            if (!seen.Add(dedupKey)) continue;

                            list.Add(new StartupEntryInfo
                            {
                                Name = valueName,
                                Command = cmd,
                                Location = locLabel,
                                IsSuspicious = IsCommandSuspicious(cmd)
                            });
                        }
                    }
                    catch { }
                }
            }

            try
            {
                ScanStartupFolder(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Startup Folder (User)", list);
                ScanStartupFolder(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), "Startup Folder (All Users)", list);
            }
            catch { }

            return list;
        }

        private static void ScanStartupFolder(string folderPath, string label, List<StartupEntryInfo> list)
        {
            if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath)) return;
            foreach (var file in Directory.EnumerateFiles(folderPath))
            {
                string fileName = Path.GetFileName(file);
                if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;

                list.Add(new StartupEntryInfo
                {
                    Name = fileName,
                    Command = file,
                    Location = label,
                    IsSuspicious = IsFileSuspiciousExtension(file)
                });
            }
        }

        private static bool IsCommandSuspicious(string cmd)
        {
            if (string.IsNullOrWhiteSpace(cmd)) return false;
            string lower = cmd.ToLowerInvariant();
            return lower.Contains(@"appdata\local\temp") ||
                   lower.Contains(@"\temp\") ||
                   (lower.Contains("powershell") && (lower.Contains("-enc") || lower.Contains("-w hidden") || lower.Contains("bypass"))) ||
                   lower.Contains("wscript") ||
                   lower.Contains("cscript") ||
                   lower.Contains("mshta") ||
                   lower.Contains("cmd.exe /c") ||
                   lower.EndsWith(".vbs") ||
                   lower.EndsWith(".bat") ||
                   lower.EndsWith(".ps1");
        }

        private static bool IsFileSuspiciousExtension(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext is ".bat" or ".cmd" or ".vbs" or ".ps1" or ".js" or ".hta";
        }
        #endregion

        #region Scheduled Tasks
        private List<ScheduledTaskInfo> ScanScheduledTasks()
        {
            var tasks = new List<ScheduledTaskInfo>();
            try
            {
                var psi = new ProcessStartInfo("schtasks", "/query /fo CSV /v")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.GetEncoding(866)
                };
                using var p = Process.Start(psi);
                if (p != null)
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(6000);

                    using var reader = new StringReader(output);
                    string? headerLine = reader.ReadLine();
                    if (headerLine != null)
                    {
                        string? line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            if (string.IsNullOrWhiteSpace(line)) continue;
                            var parts = ParseCsvLine(line);
                            if (parts.Count >= 9)
                            {
                                string taskName = parts[1].Trim('"');
                                string state = parts[3].Trim('"');
                                string author = parts[7].Trim('"');
                                string action = parts[8].Trim('"');

                                if (taskName.StartsWith(@"\Microsoft\Windows\", StringComparison.OrdinalIgnoreCase))
                                    continue;
                                if (author.Contains("Microsoft", StringComparison.OrdinalIgnoreCase))
                                    continue;

                                tasks.Add(new ScheduledTaskInfo
                                {
                                    Name = Path.GetFileName(taskName),
                                    Path = taskName,
                                    Author = author,
                                    ActionExecutable = action,
                                    State = state
                                });

                                if (tasks.Count >= 35) break;
                            }
                        }
                    }
                }
            }
            catch { }

            return tasks;
        }

        private static List<string> ParseCsvLine(string line)
        {
            var result = new List<string>();
            bool inQuotes = false;
            var current = new StringBuilder();

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"')
                {
                    inQuotes = !inQuotes;
                    current.Append(c);
                }
                else if (c == ',' && !inQuotes)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }
            result.Add(current.ToString());
            return result;
        }
        #endregion

        #region Services
        private List<ServiceAuditInfo> ScanServices()
        {
            var list = new List<ServiceAuditInfo>();
            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Name, DisplayName, PathName, State, StartMode FROM Win32_Service WHERE StartMode = 'Auto'");
                foreach (ManagementObject mo in searcher.Get())
                {
                    string pathName = mo["PathName"]?.ToString()?.Trim() ?? "";
                    string cleanPath = ExtractExecutablePath(pathName);

                    if (cleanPath.StartsWith(Environment.SystemDirectory, StringComparison.OrdinalIgnoreCase) &&
                        (cleanPath.Contains("svchost.exe", StringComparison.OrdinalIgnoreCase) ||
                         cleanPath.Contains("services.exe", StringComparison.OrdinalIgnoreCase) ||
                         cleanPath.Contains("lsass.exe", StringComparison.OrdinalIgnoreCase) ||
                         cleanPath.Contains("spoolsv.exe", StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }

                    bool isSignedByMs = CheckIfSignedByMicrosoft(cleanPath);
                    if (!isSignedByMs)
                    {
                        list.Add(new ServiceAuditInfo
                        {
                            Name = mo["Name"]?.ToString() ?? "",
                            DisplayName = mo["DisplayName"]?.ToString() ?? "",
                            PathName = cleanPath,
                            State = mo["State"]?.ToString() ?? "",
                            StartMode = mo["StartMode"]?.ToString() ?? "",
                            IsSignedByMicrosoft = false
                        });

                        if (list.Count >= 35) break;
                    }
                }
            }
            catch { }

            return list;
        }

        private static string ExtractExecutablePath(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath)) return "";
            string trimmed = rawPath.Trim();
            if (trimmed.StartsWith("\""))
            {
                int endQuote = trimmed.IndexOf('"', 1);
                if (endQuote > 1) return trimmed.Substring(1, endQuote - 1);
            }
            int spaceIdx = trimmed.IndexOf(" -", StringComparison.Ordinal);
            if (spaceIdx > 0) return trimmed[..spaceIdx].Trim();
            spaceIdx = trimmed.IndexOf(" /", StringComparison.Ordinal);
            if (spaceIdx > 0) return trimmed[..spaceIdx].Trim();
            return trimmed;
        }

        private static bool CheckIfSignedByMicrosoft(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return false;
            try
            {
                using var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(filePath));
                string subject = cert.Subject;
                return subject.Contains("Microsoft Corporation", StringComparison.OrdinalIgnoreCase) ||
                       subject.Contains("Microsoft Windows", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static bool HasAnyDigitalSignature(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return false;
            try
            {
                using var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(filePath));
                return !string.IsNullOrWhiteSpace(cert.Subject);
            }
            catch
            {
                return false;
            }
        }
        #endregion

        #region Hosts, Proxy & Browsers (Multi-Profile + Localized Names)
        private List<string> ReadHostsFile()
        {
            var entries = new List<string>();
            try
            {
                string hostsPath = Path.Combine(Environment.SystemDirectory, @"drivers\etc\hosts");
                if (File.Exists(hostsPath))
                {
                    foreach (var line in File.ReadAllLines(hostsPath))
                    {
                        string trimmed = line.Trim();
                        if (!string.IsNullOrEmpty(trimmed) && !trimmed.StartsWith("#"))
                            entries.Add(trimmed);
                    }
                }
            }
            catch { }
            return entries;
        }

        private ProxySettingsInfo CheckProxySettings()
        {
            var proxy = new ProxySettingsInfo();
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings");
                if (key != null)
                {
                    proxy.ProxyEnabled = Convert.ToInt32(key.GetValue("ProxyEnable") ?? 0) == 1;
                    proxy.ProxyServer = key.GetValue("ProxyServer")?.ToString() ?? "";
                    proxy.AutoConfigUrl = key.GetValue("AutoConfigURL")?.ToString() ?? "";
                }
            }
            catch { }
            return proxy;
        }

        private List<BrowserExtensionInfo> ScanBrowserExtensions()
        {
            var extensions = new List<BrowserExtensionInfo>();
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            var browserUserDataDirs = new (string browser, string userDataPath)[]
            {
                ("Google Chrome", Path.Combine(localAppData, @"Google\Chrome\User Data")),
                ("Microsoft Edge", Path.Combine(localAppData, @"Microsoft\Edge\User Data")),
                ("Yandex Browser", Path.Combine(localAppData, @"Yandex\YandexBrowser\User Data"))
            };

            foreach (var b in browserUserDataDirs)
            {
                if (!Directory.Exists(b.userDataPath)) continue;
                try
                {
                    var profileDirs = Directory.EnumerateDirectories(b.userDataPath)
                        .Where(d =>
                        {
                            string n = Path.GetFileName(d);
                            return n.Equals("Default", StringComparison.OrdinalIgnoreCase) ||
                                   n.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase);
                        });

                    foreach (var profileDir in profileDirs)
                    {
                        string profileName = Path.GetFileName(profileDir);
                        string extRoot = Path.Combine(profileDir, "Extensions");
                        if (!Directory.Exists(extRoot)) continue;

                        foreach (var extDir in Directory.EnumerateDirectories(extRoot))
                        {
                            string extId = Path.GetFileName(extDir);
                            if (extId.Equals("Temp", StringComparison.OrdinalIgnoreCase)) continue;

                            foreach (var verDir in Directory.EnumerateDirectories(extDir).OrderByDescending(d => d))
                            {
                                string manifestPath = Path.Combine(verDir, "manifest.json");
                                if (!File.Exists(manifestPath)) continue;

                                string name = extId;
                                string version = Path.GetFileName(verDir);
                                try
                                {
                                    using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
                                    if (doc.RootElement.TryGetProperty("name", out var nameProp))
                                        name = nameProp.GetString() ?? extId;
                                    if (doc.RootElement.TryGetProperty("version", out var verProp))
                                        version = verProp.GetString() ?? version;

                                    if (name.StartsWith("__MSG_", StringComparison.Ordinal) && name.EndsWith("__", StringComparison.Ordinal))
                                    {
                                        string key = name.Substring(6, name.Length - 8);
                                        name = ResolveExtensionLocaleMessage(verDir, key) ?? name;
                                    }
                                }
                                catch { }

                                extensions.Add(new BrowserExtensionInfo
                                {
                                    Browser = b.browser,
                                    Profile = profileName,
                                    ExtensionId = extId,
                                    Name = name,
                                    Version = version
                                });
                                break;
                            }
                        }
                    }
                }
                catch { }
            }

            return extensions;
        }

        private static string? ResolveExtensionLocaleMessage(string extVerDir, string messageKey)
        {
            string localesDir = Path.Combine(extVerDir, "_locales");
            if (!Directory.Exists(localesDir)) return null;

            string[] preferredLocales = { "ru", "en", "en_US", "en_GB" };
            foreach (var loc in preferredLocales)
            {
                string msgFile = Path.Combine(localesDir, loc, "messages.json");
                if (!File.Exists(msgFile)) continue;

                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(msgFile));
                    foreach (var prop in doc.RootElement.EnumerateObject())
                    {
                        if (prop.Name.Equals(messageKey, StringComparison.OrdinalIgnoreCase) &&
                            prop.Value.TryGetProperty("message", out var msgProp))
                        {
                            string? resolved = msgProp.GetString();
                            if (!string.IsNullOrWhiteSpace(resolved))
                                return resolved;
                        }
                    }
                }
                catch { }
            }
            return null;
        }
        #endregion

        #region Suspicious Files
        private List<SuspiciousFileInfo> ScanSuspiciousFiles()
        {
            var list = new List<SuspiciousFileInfo>();
            var sw = Stopwatch.StartNew();
            var targets = new (string path, string locationType)[]
            {
                (Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppDataRoaming"),
                (Path.GetTempPath(), "Temp"),
                (Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\", "RootDrive")
            };

            string[] searchPatterns = { "*.exe", "*.bat", "*.vbs", "*.ps1", "*.cmd", "*.hta" };

            foreach (var target in targets)
            {
                if (!Directory.Exists(target.path) || sw.ElapsedMilliseconds > 3500) continue;
                try
                {
                    var files = new List<string>();
                    foreach (var pattern in searchPatterns)
                    {
                        try { files.AddRange(Directory.EnumerateFiles(target.path, pattern, SearchOption.TopDirectoryOnly)); }
                        catch { }
                    }

                    if (target.locationType != "RootDrive")
                    {
                        try
                        {
                            foreach (var sub in Directory.EnumerateDirectories(target.path).Take(40))
                            {
                                if (sw.ElapsedMilliseconds > 3500) break;
                                foreach (var pattern in searchPatterns)
                                {
                                    try { files.AddRange(Directory.EnumerateFiles(sub, pattern, SearchOption.TopDirectoryOnly)); }
                                    catch { }
                                }
                            }
                        }
                        catch { }
                    }

                    foreach (var file in files)
                    {
                        if (sw.ElapsedMilliseconds > 4000 || list.Count >= 25) break;
                        try
                        {
                            var fi = new FileInfo(file);
                            string ext = fi.Extension.ToLowerInvariant();
                            // Check ANY valid Authenticode signature to avoid false positives on Telegram/Discord/etc.
                            bool hasSignature = ext == ".exe" && HasAnyDigitalSignature(file);

                            bool isSuspicious = !hasSignature &&
                                (target.locationType == "Temp" || target.locationType == "RootDrive" || ext is ".vbs" or ".bat" or ".ps1" or ".cmd" or ".hta");

                            if (isSuspicious)
                            {
                                list.Add(new SuspiciousFileInfo
                                {
                                    FilePath = file,
                                    LocationType = target.locationType,
                                    FileSizeBytes = fi.Length,
                                    CreationTime = fi.CreationTime,
                                    HasDigitalSignature = hasSignature,
                                    Reason = $"Неподписанный файл/скрипт ({ext}) в {target.locationType}"
                                });
                            }
                        }
                        catch { }
                    }
                }
                catch { }
            }

            return list;
        }
        #endregion

        #region Defender & AdwCleaner
        private DefenderStatusInfo CheckDefenderStatus()
        {
            var defender = new DefenderStatusInfo();
            try
            {
                using var searcher = new ManagementObjectSearcher(@"root\SecurityCenter2", "SELECT displayName, productState FROM AntiVirusProduct");
                foreach (ManagementObject mo in searcher.Get())
                {
                    string name = mo["displayName"]?.ToString() ?? "";
                    if (name.Contains("Windows Defender", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Microsoft Defender", StringComparison.OrdinalIgnoreCase))
                    {
                        uint state = Convert.ToUInt32(mo["productState"] ?? 0);
                        // Bits 12..15: 0x10 = Enabled / Active, 0x00 or 0x01 = Disabled
                        bool rtpEnabled = ((state >> 12) & 0xF) == 0x1;
                        defender.IsActive = rtpEnabled;
                        defender.AntivirusEnabled = rtpEnabled;
                        defender.RealTimeProtectionEnabled = rtpEnabled;
                        break;
                    }
                }
            }
            catch { }

            try
            {
                var psi = new ProcessStartInfo("powershell", "-NoProfile -Command \"$s = Get-MpComputerStatus; Write-Output $s.RealTimeProtectionEnabled; Write-Output $s.AntivirusSignatureVersion\"")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var p = Process.Start(psi);
                if (p != null)
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(4000);
                    var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    if (lines.Length >= 1 && bool.TryParse(lines[0], out bool rtp))
                    {
                        defender.RealTimeProtectionEnabled = rtp;
                        defender.AntivirusEnabled = rtp;
                        defender.IsActive = rtp;
                    }
                    if (lines.Length >= 2)
                        defender.SignatureVersion = lines[1].Trim();
                }
            }
            catch { }

            return defender;
        }

        private (bool Executed, List<string> Findings) TryRunAdwCleanerScan()
        {
            var findings = new List<string>();
            string? adwPath = AdwCleanerHelper.GetExecutablePath();
            if (string.IsNullOrEmpty(adwPath) || !File.Exists(adwPath))
                return (false, findings);

            try
            {
                string tempDir = Path.Combine(Path.GetTempPath(), "AdwCleanerScan_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tempDir);

                var psi = new ProcessStartInfo(adwPath)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true
                };
                psi.ArgumentList.Add("/eula");
                psi.ArgumentList.Add("/scan");
                psi.ArgumentList.Add("/path");
                psi.ArgumentList.Add(tempDir);

                using var p = Process.Start(psi);
                if (p != null)
                {
                    p.WaitForExit(60000);
                    foreach (var logFile in Directory.EnumerateFiles(tempDir, "*.txt", SearchOption.AllDirectories))
                    {
                        foreach (var rawLine in File.ReadAllLines(logFile))
                        {
                            string line = rawLine.Trim();
                            if (string.IsNullOrWhiteSpace(line)) continue;
                            // AdwCleaner logs detected items starting with PUP., Adware., Malware., Hijacker., or containing "Found"
                            if (line.StartsWith("PUP.", StringComparison.OrdinalIgnoreCase) ||
                                line.StartsWith("Adware.", StringComparison.OrdinalIgnoreCase) ||
                                line.StartsWith("Malware.", StringComparison.OrdinalIgnoreCase) ||
                                line.StartsWith("Trojan.", StringComparison.OrdinalIgnoreCase) ||
                                line.StartsWith("Hijacker.", StringComparison.OrdinalIgnoreCase) ||
                                line.Contains("Preinstalled.", StringComparison.OrdinalIgnoreCase))
                            {
                                findings.Add(line);
                                if (findings.Count >= 30) break;
                            }
                        }
                    }
                }
                return (true, findings);
            }
            catch (Exception ex)
            {
                findings.Add("Ошибка запуска AdwCleaner: " + ex.Message);
                return (true, findings);
            }
        }
        #endregion
    }
}
