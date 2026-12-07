using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using LedovCompDoctor.App.Helpers;
using LedovCompDoctor.App.Models;
using Microsoft.Win32;

namespace LedovCompDoctor.App.Services
{
    public class PlanExecutor
    {
        public event Action<string>? LogMessage;
        public event Action<int, int, string>? ActionProgressUpdated;

        private readonly Func<CancellationToken, Task<bool>>? _restorePointOverride;
        private readonly Func<AiAction, string, string, SystemSnapshot?, CancellationToken, Task<ExecutionResult>>? _singleActionOverride;

        public PlanExecutor() { }

        internal PlanExecutor(
            Func<CancellationToken, Task<bool>>? restorePointOverride,
            Func<AiAction, string, string, SystemSnapshot?, CancellationToken, Task<ExecutionResult>>? singleActionOverride = null)
        {
            _restorePointOverride = restorePointOverride;
            _singleActionOverride = singleActionOverride;
        }

        internal static bool IsProtectedService(string? serviceName) =>
            !string.IsNullOrWhiteSpace(serviceName) && ProtectedServices.Contains(serviceName.Trim());

        private static readonly Regex SafePackageIdRegex = new(@"^[a-zA-Z0-9][a-zA-Z0-9._-]{1,120}$", RegexOptions.Compiled);
        private static readonly Regex SafeServiceNameRegex = new(@"^[a-zA-Z0-9._\-\s]{1,120}$", RegexOptions.Compiled);
        private static readonly Regex SafeTaskPathRegex = new(@"^[a-zA-Z0-9\\/_.\-\s\(\)А-Яа-яЁё]{1,220}$", RegexOptions.Compiled);

        private static readonly HashSet<string> ProtectedServices = new(StringComparer.OrdinalIgnoreCase)
        {
            "RpcSs", "DcomLaunch", "RpcEptMapper", "Winmgmt", "EventLog", "PlugPlay",
            "LanmanWorkstation", "LanmanServer", "TermService", "Dhcp", "Dnscache",
            "CryptSvc", "BrokerInfrastructure", "LSM", "CoreMessagingRegistrar",
            "SystemEventsBroker", "TimeBrokerSvc", "gpsvc", "ProfSvc", "SamSs",
            "SecurityHealthService", "WinDefend", "MpsSvc", "BFE", "mpsdrv",
            "TrustedInstaller", "wuauserv", "VSS", "AudioSrv", "Audiosrv"
        };

        public async Task<bool> ExecutePlanAsync(
            List<AiAction> actions,
            bool createRestorePoint,
            bool exportDrivers,
            SystemSnapshot? snapshot = null,
            CancellationToken cancellationToken = default)
        {
            string sessionTimestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string backupDir = Path.Combine(QuarantineService.BackupsRootDir, sessionTimestamp);
            string quarantineDir = Path.Combine(QuarantineService.QuarantineRootDir, sessionTimestamp);

            Log($"=== НАЧАЛО ВЫПОЛНЕНИЯ ПЛАНА ЛЕЧЕНИЯ И ОПТИМИЗАЦИИ ===");
            Log($"Сессия: {sessionTimestamp}");

            var selectedActions = actions.Where(a => a.IsSelected).ToList();
            int total = selectedActions.Count;
            Log($"Выбрано действий для выполнения: {total}");

            if (total == 0)
            {
                Log("Нет выбранных действий для выполнения.");
                return true;
            }

            if (createRestorePoint)
            {
                bool restoreCreated = await (_restorePointOverride != null
                    ? _restorePointOverride(cancellationToken)
                    : CreateRestorePointAsync(cancellationToken));

                if (!restoreCreated)
                {
                    Log("✗ ОСТАНОВКА ПЛАНА: Не удалось создать точку восстановления Windows. Изменения системы отменены.");
                    foreach (var act in selectedActions)
                    {
                        act.ExecutionStatus = "Отменено";
                        act.ExecutionLog = "Отменено: не удалось создать точку восстановления системы.";
                    }
                    return false;
                }
            }

            if (exportDrivers)
                await ExportDriversAsync(backupDir, cancellationToken);

            for (int i = 0; i < total; i++)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    Log("⚠ Выполнение плана прервано пользователем.");
                    break;
                }

                var action = selectedActions[i];
                ActionProgressUpdated?.Invoke(i + 1, total, action.ActionDisplayName);
                action.ExecutionStatus = "Выполняется";
                Log($"\n[{i + 1}/{total}] {action.ActionDisplayName} (Цель: '{action.Target}')");

                if (!ActionTypeWhitelist.IsAllowed(action.ActionType))
                {
                    action.ExecutionStatus = "Отклонено";
                    action.ExecutionLog = "Действие отсутствует в белом списке (Whitelist).";
                    Log($"✗ ОШИБКА: {action.ExecutionLog}");
                    continue;
                }

                try
                {
                    var result = _singleActionOverride != null
                        ? await _singleActionOverride(action, backupDir, quarantineDir, snapshot, cancellationToken)
                        : await ExecuteSingleActionAsync(action, backupDir, quarantineDir, snapshot, cancellationToken);
                    action.ExecutionStatus = result.Success ? "Успешно" : "Ошибка";
                    action.ExecutionLog = result.Message;
                    Log(result.Success ? $"✓ УСПЕШНО: {result.Message}" : $"✗ ОШИБКА: {result.Message}");
                }
                catch (OperationCanceledException)
                {
                    action.ExecutionStatus = "Прервано";
                    action.ExecutionLog = "Отменено пользователем.";
                    Log("⚠ Операция отменена пользователем.");
                    break;
                }
                catch (Exception ex)
                {
                    action.ExecutionStatus = "Сбой";
                    action.ExecutionLog = ex.Message;
                    Log($"✗ ИСКЛЮЧЕНИЕ: {ex.Message}");
                }
            }

            Log("\n=== ВЫПОЛНЕНИЕ ПЛАНА ЗАВЕРШЕНО ===");
            return true;
        }

        public async Task<ExecutionResult> ExecuteSingleOfflineActionAsync(
            string actionType,
            string target,
            SystemSnapshot? snapshot = null,
            CancellationToken ct = default)
        {
            if (actionType.Equals("create_restore_point", StringComparison.OrdinalIgnoreCase))
            {
                bool ok = await (_restorePointOverride != null
                    ? _restorePointOverride(ct)
                    : CreateRestorePointAsync(ct));
                return new ExecutionResult(ok, ok
                    ? "Точка восстановления успешно создана."
                    : "Не удалось создать точку восстановления Windows.");
            }

            if (actionType.Equals("export_drivers", StringComparison.OrdinalIgnoreCase))
            {
                string dir = Path.Combine(QuarantineService.BackupsRootDir, DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                await ExportDriversAsync(dir, ct);
                return new ExecutionResult(true, $"Драйверы экспортированы в {dir}");
            }

            if (!ActionTypeWhitelist.IsAllowed(actionType))
                return new ExecutionResult(false, $"Действие '{actionType}' не входит в Whitelist.");

            string ts = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string backupDir = Path.Combine(QuarantineService.BackupsRootDir, ts);
            string quarantineDir = Path.Combine(QuarantineService.QuarantineRootDir, ts);
            var action = new AiAction { ActionType = actionType, Target = target };
            return await ExecuteSingleActionAsync(action, backupDir, quarantineDir, snapshot, ct);
        }

        private async Task<ExecutionResult> ExecuteSingleActionAsync(
            AiAction action,
            string backupDir,
            string quarantineDir,
            SystemSnapshot? snapshot,
            CancellationToken ct)
        {
            return action.ActionType.Trim().ToLowerInvariant() switch
            {
                "quarantine_file" => await QuarantineFileAsync(action.Target, quarantineDir),
                "remove_startup_entry" => await RemoveStartupEntryAsync(action.Target, backupDir, ct),
                "disable_scheduled_task" => await DisableScheduledTaskAsync(action.Target, ct),
                "disable_service" => await DisableServiceAsync(action.Target, ct),
                "clean_hosts_file" => await CleanHostsFileAsync(backupDir),
                "run_adwcleaner_clean" => await RunAdwCleanerCleanAsync(ct),
                "run_defender_quick_scan" => await RunDefenderQuickScanAsync(ct),
                "optimize_disk" => await OptimizeDiskAsync(action.Target, snapshot, ct),
                "clean_temp_files" => await CleanTempFilesAsync(ct),
                "clear_browser_cache" => await ClearBrowserCacheAsync(),
                "reset_network_stack" => await ResetNetworkStackAsync(ct),
                "repair_system_files" => await RepairSystemFilesAsync(ct),
                "set_power_plan" => await SetPowerPlanAsync(action.Target, ct),
                "update_drivers_wu" => await UpdateDriversWuAsync(ct),
                "winget_install_or_upgrade" => await WingetInstallOrUpgradeAsync(action.Target, ct),
                "restart_print_spooler" => await RestartPrintSpoolerAsync(ct),
                _ => new ExecutionResult(false, $"Неизвестный тип действия: {action.ActionType}")
            };
        }

        #region Actions Implementation
        private static async Task<ExecutionResult> QuarantineFileAsync(string targetPath, string quarantineDir)
        {
            return await Task.Run(() =>
            {
                if (string.IsNullOrWhiteSpace(targetPath) || !File.Exists(targetPath))
                    return new ExecutionResult(false, $"Файл не найден: {targetPath}");

                string fullPath = Path.GetFullPath(targetPath);
                string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                if (fullPath.StartsWith(Path.Combine(winDir, "System32"), StringComparison.OrdinalIgnoreCase) ||
                    fullPath.StartsWith(Path.Combine(winDir, "SysWOW64"), StringComparison.OrdinalIgnoreCase))
                {
                    return new ExecutionResult(false, $"БЛОКИРОВКА: Запрещено помещать системные файлы из Windows\\System32 в карантин ({fullPath}).");
                }

                Directory.CreateDirectory(quarantineDir);
                string fileName = Path.GetFileName(fullPath);
                string destPath = Path.Combine(quarantineDir, $"{fileName}_{Guid.NewGuid():N}.quarantine");

                try
                {
                    File.Move(fullPath, destPath);
                    string manifestPath = Path.Combine(quarantineDir, "quarantine_manifest.txt");
                    File.AppendAllText(
                        manifestPath,
                        $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Исходный путь: {fullPath} -> Карантин: {destPath}{Environment.NewLine}",
                        Encoding.UTF8);

                    return new ExecutionResult(true, $"Файл перемещён в карантин: {destPath}");
                }
                catch (Exception ex)
                {
                    return new ExecutionResult(false, $"Не удалось переместить файл в карантин: {ex.Message}");
                }
            });
        }

        private async Task<ExecutionResult> RemoveStartupEntryAsync(string entryName, string backupDir, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(entryName))
                return new ExecutionResult(false, "Имя записи автозагрузки не указано.");

            string cleanName = entryName.Trim();
            Directory.CreateDirectory(backupDir);
            string regPrefix = Path.Combine(backupDir, $"startup_backup_{DateTime.Now:HHmmss}");

            await RunProcessAsync("reg.exe", new[] { "export", @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run", $"{regPrefix}_hkcu.reg", "/y" }, 15000, ct);
            await RunProcessAsync("reg.exe", new[] { "export", @"HKLM\Software\Microsoft\Windows\CurrentVersion\Run", $"{regPrefix}_hklm.reg", "/y" }, 15000, ct);

            return await Task.Run(() =>
            {
                bool removed = false;
                var hives = new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine };
                var subKeys = new[]
                {
                    @"Software\Microsoft\Windows\CurrentVersion\Run",
                    @"Software\Microsoft\Windows\CurrentVersion\RunOnce",
                    @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run"
                };

                var views = Environment.Is64BitOperatingSystem
                    ? new[] { RegistryView.Registry64, RegistryView.Registry32 }
                    : new[] { RegistryView.Default };

                foreach (var hive in hives)
                {
                    foreach (var view in views)
                    {
                        if (hive == RegistryHive.CurrentUser && view == RegistryView.Registry32) continue;
                        foreach (var subKey in subKeys)
                        {
                            try
                            {
                                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                                using var key = baseKey.OpenSubKey(subKey, writable: true);
                                if (key != null && key.GetValue(cleanName) != null)
                                {
                                    key.DeleteValue(cleanName);
                                    removed = true;
                                    Log($"Удалена запись '{cleanName}' из {hive}\\{subKey} ({view})");
                                }
                            }
                            catch { }
                        }
                    }
                }

                // Check both User Startup and CommonStartup folders
                string[] startupFolders =
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup)
                };

                foreach (var folder in startupFolders)
                {
                    if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) continue;
                    try
                    {
                        string fileOnly = Path.GetFileName(cleanName);
                        string targetFile = Path.Combine(folder, fileOnly);
                        if (File.Exists(targetFile))
                        {
                            string backupFile = Path.Combine(backupDir, $"startup_file_{fileOnly}");
                            File.Copy(targetFile, backupFile, overwrite: true);
                            File.Delete(targetFile);
                            removed = true;
                            Log($"Удалён файл автозагрузки: {targetFile}");
                        }
                    }
                    catch { }
                }

                return removed
                    ? new ExecutionResult(true, $"Запись '{cleanName}' удалена из автозагрузки (бэкап в {backupDir}).")
                    : new ExecutionResult(false, $"Запись '{cleanName}' не найдена в автозагрузке.");
            }, ct);
        }

        private async Task<ExecutionResult> DisableScheduledTaskAsync(string taskPathOrName, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(taskPathOrName))
                return new ExecutionResult(false, "Имя задачи планировщика не указано.");

            string clean = taskPathOrName.Trim();
            if (!SafeTaskPathRegex.IsMatch(clean))
                return new ExecutionResult(false, $"БЛОКИРОВКА БЕЗОПАСНОСТИ: Недопустимые символы в имени задачи '{clean}'.");

            var res = await RunProcessAsync("schtasks.exe", new[] { "/Change", "/TN", clean, "/Disable" }, 20000, ct);
            if (res.ExitCode == 0 || res.Output.Contains("SUCCESS", StringComparison.OrdinalIgnoreCase) || res.Output.Contains("УСПЕШНО", StringComparison.OrdinalIgnoreCase))
            {
                return new ExecutionResult(true, $"Задача '{clean}' отключена в планировщике.");
            }

            return new ExecutionResult(false, $"Не удалось отключить задачу '{clean}': {res.Output.Trim()}");
        }

        private async Task<ExecutionResult> DisableServiceAsync(string serviceName, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(serviceName))
                return new ExecutionResult(false, "Имя службы не указано.");

            string clean = serviceName.Trim();
            if (!SafeServiceNameRegex.IsMatch(clean))
                return new ExecutionResult(false, $"БЛОКИРОВКА БЕЗОПАСНОСТИ: Недопустимое имя службы '{clean}'.");

            if (ProtectedServices.Contains(clean))
                return new ExecutionResult(false, $"БЛОКИРОВКА: Служба '{clean}' критически важна для Windows и защищена от отключения.");

            // Native stop via ServiceController first
            await Task.Run(() =>
            {
                try
                {
                    using var sc = new ServiceController(clean);
                    if (sc.Status != ServiceControllerStatus.Stopped && sc.Status != ServiceControllerStatus.StopPending)
                    {
                        sc.Stop();
                        sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10));
                    }
                }
                catch { }
            }, ct);

            var configRes = await RunProcessAsync("sc.exe", new[] { "config", clean, "start=", "disabled" }, 20000, ct);
            if (configRes.ExitCode == 0 || configRes.Output.Contains("SUCCESS", StringComparison.OrdinalIgnoreCase) || configRes.Output.Contains("УСПЕХ", StringComparison.OrdinalIgnoreCase))
                return new ExecutionResult(true, $"Служба '{clean}' остановлена и переведена в режим Disabled.");

            return new ExecutionResult(false, $"Не удалось отключить службу '{clean}': {configRes.Output.Trim()}");
        }

        private static async Task<ExecutionResult> CleanHostsFileAsync(string backupDir)
        {
            return await Task.Run(() =>
            {
                string hostsPath = Path.Combine(Environment.SystemDirectory, @"drivers\etc\hosts");
                if (!File.Exists(hostsPath))
                    return new ExecutionResult(false, "Файл hosts не найден.");

                try
                {
                    Directory.CreateDirectory(backupDir);
                    string backupFile = Path.Combine(backupDir, $"hosts.bak.{DateTime.Now:HHmmss}");
                    File.Copy(hostsPath, backupFile, overwrite: true);

                    string cleanDefault =
@"# Copyright (c) 1993-2009 Microsoft Corp.
# Standard Windows default hosts file restored by LEDOVCOMP PC Doctor v2.0
127.0.0.1       localhost
::1             localhost
";
                    File.WriteAllText(hostsPath, cleanDefault, Encoding.UTF8);
                    return new ExecutionResult(true, $"Файл hosts сброшен до стандарта Windows. Бэкап: {backupFile}");
                }
                catch (Exception ex)
                {
                    return new ExecutionResult(false, $"Ошибка очистки hosts: {ex.Message}");
                }
            });
        }

        private async Task<ExecutionResult> RunAdwCleanerCleanAsync(CancellationToken ct)
        {
            string? adwPath = AdwCleanerHelper.GetExecutablePath();
            if (string.IsNullOrEmpty(adwPath) || !File.Exists(adwPath))
                return new ExecutionResult(false, "Встроенный AdwCleaner недоступен.");

            Log("Запуск встроенного AdwCleaner в режиме сканирования и очистки (/clean /noreboot)...");
            var res = await RunProcessAsync(adwPath, new[] { "/eula", "/clean", "/noreboot" }, 120000, ct, streamOutput: true);
            return new ExecutionResult(res.ExitCode == 0, $"Очистка AdwCleaner завершена (код {res.ExitCode}).");
        }

        private async Task<ExecutionResult> RunDefenderQuickScanAsync(CancellationToken ct)
        {
            string mpCmdPath = @"C:\Program Files\Windows Defender\MpCmdRun.exe";
            if (!File.Exists(mpCmdPath))
            {
                string platformDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Microsoft\Windows Defender\Platform");
                if (Directory.Exists(platformDir))
                {
                    var latest = Directory.EnumerateDirectories(platformDir).OrderByDescending(d => d).FirstOrDefault();
                    if (latest != null)
                    {
                        string candidate = Path.Combine(latest, "MpCmdRun.exe");
                        if (File.Exists(candidate)) mpCmdPath = candidate;
                    }
                }
            }

            if (!File.Exists(mpCmdPath))
                return new ExecutionResult(false, "MpCmdRun.exe не найден в системе.");

            Log("Запуск экспресс-сканирования Microsoft Defender...");
            var res = await RunProcessAsync(mpCmdPath, new[] { "-Scan", "-ScanType", "1" }, 180000, ct, streamOutput: true);
            return new ExecutionResult(res.ExitCode == 0, $"Сканирование Defender завершено (код {res.ExitCode}).");
        }

        private async Task<ExecutionResult> OptimizeDiskAsync(string driveTarget, SystemSnapshot? snapshot, CancellationToken ct)
        {
            char letter = 'C';
            if (!string.IsNullOrWhiteSpace(driveTarget))
            {
                char candidate = char.ToUpperInvariant(driveTarget.Trim()[0]);
                if (candidate >= 'A' && candidate <= 'Z')
                    letter = candidate;
            }

            bool isHddOnly = snapshot != null &&
                             snapshot.Disks.PhysicalDrives.Count > 0 &&
                             snapshot.Disks.PhysicalDrives.All(d => d.MediaType.Equals("HDD", StringComparison.OrdinalIgnoreCase));

            if (isHddOnly)
            {
                Log($"Обнаружен HDD — запуск дефрагментации диска {letter}: ...");
                var defragRes = await RunProcessAsync("defrag.exe", new[] { $"{letter}:", "/U", "/V" }, 120000, ct, streamOutput: true);
                return new ExecutionResult(defragRes.ExitCode == 0, $"Дефрагментация HDD {letter}: завершена.");
            }

            Log($"Запуск TRIM-оптимизации диска {letter}: ...");
            var res = await RunProcessAsync("defrag.exe", new[] { $"{letter}:", "/L", "/U", "/V" }, 90000, ct, streamOutput: true);
            if (res.ExitCode != 0)
            {
                Log($"TRIM не поддерживается для {letter}:, пробуем стандартную оптимизацию...");
                res = await RunProcessAsync("defrag.exe", new[] { $"{letter}:", "/O", "/U" }, 120000, ct, streamOutput: true);
            }

            return new ExecutionResult(res.ExitCode == 0, $"Оптимизация диска {letter}: завершена.");
        }

        private async Task<ExecutionResult> CleanTempFilesAsync(CancellationToken ct)
        {
            long freedBytes = 0;
            await Task.Run(() =>
            {
                freedBytes += SafelyCleanDirectory(Path.GetTempPath());
                freedBytes += SafelyCleanDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"));
            }, ct);

            await RunProcessAsync("powershell.exe", new[] { "-NoProfile", "-Command", "Clear-RecycleBin -Force -ErrorAction SilentlyContinue" }, 20000, ct);

            await RunProcessAsync("net.exe", new[] { "stop", "wuauserv" }, 20000, ct);
            await Task.Run(() =>
            {
                string softDist = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SoftwareDistribution", "Download");
                freedBytes += SafelyCleanDirectory(softDist);
            }, ct);
            await RunProcessAsync("net.exe", new[] { "start", "wuauserv" }, 20000, ct);

            double freedMB = Math.Round(freedBytes / (1024.0 * 1024.0), 1);
            return new ExecutionResult(true, $"Очистка временных файлов завершена. Освобождено ~{freedMB} МБ.");
        }

        private static async Task<ExecutionResult> ClearBrowserCacheAsync()
        {
            return await Task.Run(() =>
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string[] browserRoots =
                {
                    Path.Combine(localAppData, @"Google\Chrome\User Data"),
                    Path.Combine(localAppData, @"Microsoft\Edge\User Data"),
                    Path.Combine(localAppData, @"Yandex\YandexBrowser\User Data")
                };

                long freedBytes = 0;
                foreach (var root in browserRoots)
                {
                    if (!Directory.Exists(root)) continue;
                    try
                    {
                        foreach (var profile in Directory.EnumerateDirectories(root))
                        {
                            string name = Path.GetFileName(profile);
                            if (!name.Equals("Default", StringComparison.OrdinalIgnoreCase) &&
                                !name.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase))
                                continue;

                            freedBytes += SafelyCleanDirectory(Path.Combine(profile, "Cache", "Cache_Data"));
                            freedBytes += SafelyCleanDirectory(Path.Combine(profile, "Code Cache"));
                            freedBytes += SafelyCleanDirectory(Path.Combine(profile, "GPUCache"));
                        }
                    }
                    catch { }
                }

                double freedMB = Math.Round(freedBytes / (1024.0 * 1024.0), 1);
                return new ExecutionResult(true, $"Кэш браузеров (Chrome/Edge/Yandex) очищен без потери паролей. Освобождено ~{freedMB} МБ.");
            });
        }

        private async Task<ExecutionResult> ResetNetworkStackAsync(CancellationToken ct)
        {
            Log("Сброс кэша DNS (ipconfig /flushdns)...");
            await RunProcessAsync("ipconfig.exe", new[] { "/flushdns" }, 15000, ct, streamOutput: true);

            Log("Сброс каталога Winsock (netsh winsock reset)...");
            var r1 = await RunProcessAsync("netsh.exe", new[] { "winsock", "reset" }, 20000, ct, streamOutput: true);

            Log("Сброс стека TCP/IP (netsh int ip reset)...");
            var r2 = await RunProcessAsync("netsh.exe", new[] { "int", "ip", "reset" }, 20000, ct, streamOutput: true);

            return new ExecutionResult(r1.ExitCode == 0 || r2.ExitCode == 0, "Сетевой стек (DNS, Winsock, TCP/IP) сброшен. Рекомендуется перезагрузка.");
        }

        private static long SafelyCleanDirectory(string dirPath)
        {
            if (!Directory.Exists(dirPath)) return 0;
            long freed = 0;
            try
            {
                var di = new DirectoryInfo(dirPath);
                foreach (var file in di.EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    try
                    {
                        long len = file.Length;
                        file.Delete();
                        freed += len;
                    }
                    catch { }
                }

                foreach (var subDir in di.EnumerateDirectories())
                {
                    try { subDir.Delete(recursive: true); } catch { }
                }
            }
            catch { }
            return freed;
        }

        private async Task<ExecutionResult> RepairSystemFilesAsync(CancellationToken ct)
        {
            Log("Запуск DISM /Online /Cleanup-Image /RestoreHealth (может занять несколько минут)...");
            var dismRes = await RunProcessAsync("DISM.exe", new[] { "/Online", "/Cleanup-Image", "/RestoreHealth" }, 360000, ct, streamOutput: true);
            Log($"DISM завершён с кодом {dismRes.ExitCode}");

            Log("Запуск SFC /scannow...");
            var sfcRes = await RunProcessAsync("sfc.exe", new[] { "/scannow" }, 360000, ct, streamOutput: true);
            Log($"SFC завершён с кодом {sfcRes.ExitCode}");

            return new ExecutionResult(dismRes.ExitCode == 0 && sfcRes.ExitCode == 0,
                $"Проверка DISM (код {dismRes.ExitCode}) и SFC (код {sfcRes.ExitCode}) завершена.");
        }

        private async Task<ExecutionResult> SetPowerPlanAsync(string planTarget, CancellationToken ct)
        {
            string guid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
            string planName = "Высокая производительность";

            if (planTarget.Contains("Balanced", StringComparison.OrdinalIgnoreCase) ||
                planTarget.Contains("Сбалансированная", StringComparison.OrdinalIgnoreCase))
            {
                guid = "381b4222-f694-41f0-9685-ff5bb260df2e";
                planName = "Сбалансированная";
            }

            var res = await RunProcessAsync("powercfg.exe", new[] { "/setactive", guid }, 15000, ct);
            return new ExecutionResult(res.ExitCode == 0, $"Схема питания переключена на '{planName}'.");
        }

        private async Task<ExecutionResult> UpdateDriversWuAsync(CancellationToken ct)
        {
            Log("Поиск и установка драйверов через Центр обновления Windows...");
            string script = @"
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$Session = New-Object -ComObject Microsoft.Update.Session
$Searcher = $Session.CreateUpdateSearcher()
$Searcher.ServerSelection = 1
$Result = $Searcher.Search(""IsInstalled=0 and Type='Driver'"")
$Count = $Result.Updates.Count
Write-Output ""Найдено драйверов: $Count""
if ($Count -gt 0) {
    $ToInstall = New-Object -ComObject Microsoft.Update.UpdateColl
    foreach ($u in $Result.Updates) { $ToInstall.Add($u) | Out-Null }
    $Downloader = $Session.CreateUpdateDownloader()
    $Downloader.Updates = $ToInstall
    $Downloader.Download() | Out-Null
    $Installer = $Session.CreateUpdateInstaller()
    $Installer.Updates = $ToInstall
    $InstallRes = $Installer.Install()
    Write-Output ""Установка завершена. Код результата: $($InstallRes.ResultCode), Требуется перезагрузка: $($InstallRes.RebootRequired)""
}
";
            var res = await RunProcessAsync("powershell.exe", new[] { "-NoProfile", "-Command", script }, 180000, ct, streamOutput: true, utf8: true);
            return new ExecutionResult(res.ExitCode == 0, $"Windows Update драйверы: {res.Output.Trim()}");
        }

        private async Task<ExecutionResult> WingetInstallOrUpgradeAsync(string packageId, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(packageId))
                return new ExecutionResult(false, "Package ID не указан.");

            string clean = packageId.Trim();
            if (!SafePackageIdRegex.IsMatch(clean))
                return new ExecutionResult(false, $"БЛОКИРОВКА БЕЗОПАСНОСТИ: Недопустимый Package ID '{clean}'.");

            Log($"Вызов winget upgrade для '{clean}'...");
            var res = await RunProcessAsync(
                "winget.exe",
                new[] { "upgrade", "--id", clean, "--exact", "--silent", "--accept-source-agreements", "--accept-package-agreements" },
                150000, ct, streamOutput: true, utf8: true);

            if (res.ExitCode != 0)
            {
                Log($"Пакет не обновлён (возможно, не установлен). Пробуем winget install '{clean}'...");
                res = await RunProcessAsync(
                    "winget.exe",
                    new[] { "install", "--id", clean, "--exact", "--silent", "--accept-source-agreements", "--accept-package-agreements" },
                    150000, ct, streamOutput: true, utf8: true);
            }

            return new ExecutionResult(res.ExitCode == 0, $"Операция Winget для '{clean}' завершена (код {res.ExitCode}).");
        }

        private async Task<ExecutionResult> RestartPrintSpoolerAsync(CancellationToken ct)
        {
            Log("Остановка службы печати Spooler...");
            await RunProcessAsync("net.exe", new[] { "stop", "spooler" }, 20000, ct);

            await Task.Run(() =>
            {
                string spoolDir = Path.Combine(Environment.SystemDirectory, @"spool\PRINTERS");
                if (Directory.Exists(spoolDir))
                {
                    foreach (var f in Directory.EnumerateFiles(spoolDir))
                    {
                        try { File.Delete(f); } catch { }
                    }
                }
            }, ct);

            Log("Запуск службы печати Spooler...");
            var res = await RunProcessAsync("net.exe", new[] { "start", "spooler" }, 20000, ct);
            return new ExecutionResult(res.ExitCode == 0, "Очередь печати очищена, служба Spooler перезапущена.");
        }
        #endregion

        #region Pre-Execution Backup
        public async Task<bool> CreateRestorePointAsync(CancellationToken ct)
        {
            Log("Создание контрольной точки восстановления системы...");
            string sysDrive = QuarantineService.SystemDriveRoot;

            await RunProcessAsync("sc.exe", new[] { "config", "vss", "start=", "demand" }, 15000, ct);
            await RunProcessAsync("net.exe", new[] { "start", "vss" }, 15000, ct);
            await RunProcessAsync("powershell.exe", new[] { "-NoProfile", "-Command", $"Enable-ComputerRestore -Drive '{sysDrive}' -ErrorAction SilentlyContinue" }, 20000, ct);

            var res = await RunProcessAsync(
                "powershell.exe",
                new[] { "-NoProfile", "-Command", "Checkpoint-Computer -Description 'LEDOVCOMP_Doctor_PreFix' -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop" },
                60000, ct);

            if (res.ExitCode == 0)
            {
                Log("✓ Точка восстановления успешно создана.");
                return true;
            }

            Log($"⚠ Не удалось создать точку восстановления: {res.Output.Trim()}");
            return false;
        }

        private async Task ExportDriversAsync(string backupDir, CancellationToken ct)
        {
            string driverDir = Path.Combine(backupDir, "ExportedDrivers");
            Directory.CreateDirectory(driverDir);
            Log($"Экспорт сторонних драйверов в {driverDir}...");

            var res = await RunProcessAsync("pnputil.exe", new[] { "/export-driver", "*", driverDir }, 150000, ct);
            Log(res.ExitCode == 0 ? "✓ Экспорт драйверов завершён." : $"⚠ Экспорт драйверов завершён с кодом {res.ExitCode}.");
        }
        #endregion

        #region Safe Async Process Runner (Zero Deadlock, Cancellation, ArgumentList)
        private void Log(string message) => LogMessage?.Invoke(message);

        private async Task<(int ExitCode, string Output)> RunProcessAsync(
            string fileName,
            IEnumerable<string> arguments,
            int timeoutMs,
            CancellationToken ct,
            bool streamOutput = false,
            bool utf8 = false)
        {
            try
            {
                var enc = utf8 ? Encoding.UTF8 : Encoding.GetEncoding(866);
                var psi = new ProcessStartInfo(fileName)
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = enc,
                    StandardErrorEncoding = enc
                };

                foreach (var arg in arguments)
                    psi.ArgumentList.Add(arg);

                using var p = new Process { StartInfo = psi };
                var sb = new StringBuilder();
                var syncLock = new object();

                p.OutputDataReceived += (_, e) =>
                {
                    if (e.Data == null) return;
                    lock (syncLock) { sb.AppendLine(e.Data); }
                    if (streamOutput && !string.IsNullOrWhiteSpace(e.Data))
                        Log("  | " + e.Data.Trim());
                };

                p.ErrorDataReceived += (_, e) =>
                {
                    if (e.Data == null) return;
                    lock (syncLock) { sb.AppendLine(e.Data); }
                    if (streamOutput && !string.IsNullOrWhiteSpace(e.Data))
                        Log("  ! " + e.Data.Trim());
                };

                if (!p.Start())
                    return (-1, $"Не удалось запустить {fileName}");

                p.BeginOutputReadLine();
                p.BeginErrorReadLine();

                using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                linkedCts.CancelAfter(timeoutMs);

                try
                {
                    await p.WaitForExitAsync(linkedCts.Token);
                }
                catch (OperationCanceledException)
                {
                    try { p.Kill(entireProcessTree: true); } catch { }
                    if (ct.IsCancellationRequested)
                        throw;
                    return (-2, $"Таймаут ожидания процесса {fileName} ({timeoutMs / 1000} сек).");
                }

                // Wait a moment for async buffers to flush
                p.WaitForExit();
                return (p.ExitCode, sb.ToString());
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                return (-1, ex.Message);
            }
        }
        #endregion

        public record ExecutionResult(bool Success, string Message);
    }
}
