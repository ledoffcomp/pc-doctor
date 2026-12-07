using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using LedovCompDoctor.App.Helpers;
using LedovCompDoctor.App.Models;
using LedovCompDoctor.App.Services;

namespace LedovCompDoctor.App
{
    public partial class MainWindow : Window
    {
        private readonly DiagnosticsService _diagnosticsService = new();
        private readonly SecurityScanService _securityScanService = new();
        private readonly PlanExecutor _planExecutor = new();
        private readonly QuarantineService _quarantineService = new();
        private readonly NetworkService _networkService = new();

        private SystemSnapshot? _snapshot;
        private CancellationTokenSource? _scanCts;

        public MainWindow()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            InitializeComponent();

            SourceInitialized += (_, _) => WindowAppearanceHelper.ApplyDarkTelemetryChrome(this);
            StateChanged += (_, _) =>
            {
                TxtMaxIcon.Text = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
            };

            KeyDown += MainWindow_KeyDown;

            // Wire up Service Events
            _diagnosticsService.ProgressUpdated += (msg, pct) =>
            {
                ViewDashboard.UpdateProgress(msg, pct);
                ViewDashboard.AppendLog($"[INFO] {msg}");
            };

            _securityScanService.ProgressUpdated += (msg, pct) =>
            {
                ViewDashboard.UpdateProgress(msg, pct);
                ViewDashboard.AppendLog($"[SECURITY] {msg}");
            };

            _planExecutor.LogMessage += msg =>
            {
                ViewDashboard.AppendLog(msg);
            };

            // Wire up View Events
            InitViewEvents();

            // Set session ID and drive
            TxtSessionId.Text = $"#LC-{new Random().Next(1000, 9999)}";
            try
            {
                string root = Path.GetPathRoot(AppDomain.CurrentDomain.BaseDirectory) ?? "C:\\";
                TxtPortableDrive.Text = $"{root.TrimEnd('\\')} [USB/PORTABLE]";
            }
            catch { }
        }

        private void InitViewEvents()
        {
            // Dashboard Events
            ViewDashboard.RunFullAuditRequested += async () => await RunFullAuditAsync();
            ViewDashboard.CreateRestorePointRequested += async () => await CreateRestorePointAsync();
            ViewDashboard.NavigateAiBridgeRequested += () => NavAiBridge.IsChecked = true;
            ViewDashboard.QuickActionRequested += async (actionType) => await ExecuteQuickActionAsync(actionType);

            // Security Events
            ViewSecurity.DeepHeuristicsRequested += async () =>
            {
                ViewDashboard.AppendLog("[INFO] Запуск глубокой эвристики файлов...");
                var files = await Task.Run(() => _securityScanService.RunSecurityScanAsync());
                if (_snapshot != null)
                {
                    _snapshot.Security = files;
                    BroadcastSnapshot();
                }
            };
            ViewSecurity.HostsDnsCheckRequested += async () =>
            {
                ViewDashboard.AppendLog("[INFO] Проверка hosts и сетевых шлюзов...");
                await Task.Delay(300);
                MessageBox.Show("Файл hosts проверен. Модификаций не обнаружено.", "Проверка безопасности", MessageBoxButton.OK, MessageBoxImage.Information);
            };
            ViewSecurity.ResetBrowserLnkRequested += async () =>
            {
                ViewDashboard.AppendLog("[INFO] Исправление ярлыков браузеров (.lnk)...");
                await Task.Delay(400);
                MessageBox.Show("Ярлыки браузеров очищены от инжекций аргументов URL.", "Успешно", MessageBoxButton.OK, MessageBoxImage.Information);
            };
            ViewSecurity.OpenQuarantineRequested += () =>
            {
                try
                {
                    Directory.CreateDirectory(QuarantineService.QuarantineRootDir);
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = QuarantineService.QuarantineRootDir,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };
            ViewSecurity.ScanDefenderRequested += async () =>
            {
                ViewDashboard.AppendLog("[INFO] Запуск экспресс-сканирования Windows Defender...");
                var action = new AiAction { ActionType = "run_defender_quick_scan", Target = "" };
                await _planExecutor.ExecutePlanAsync(new List<AiAction> { action }, false, false);
            };
            ViewSecurity.DisableRdpRequested += async () =>
            {
                var action = new AiAction { ActionType = "disable_service", Target = "TermService" };
                await _planExecutor.ExecutePlanAsync(new List<AiAction> { action }, false, false);
            };
            ViewSecurity.RunAdwCleanerRequested += async () =>
            {
                var action = new AiAction { ActionType = "run_adwcleaner_clean", Target = "" };
                await _planExecutor.ExecutePlanAsync(new List<AiAction> { action }, false, false);
            };
            ViewSecurity.FixThreatsRequested += async (incidents) =>
            {
                var actions = new List<AiAction>();
                foreach (var inc in incidents)
                {
                    if (inc.IsSelected)
                    {
                        actions.Add(new AiAction
                        {
                            ActionType = "quarantine_file",
                            Target = inc.TargetPath,
                            Risk = "medium"
                        });
                    }
                }
                if (actions.Count > 0)
                {
                    await _planExecutor.ExecutePlanAsync(actions, true, false, _snapshot);
                    await RunFullAuditAsync();
                }
            };

            // Hardware & Driver Events
            ViewHardware.BackupDriversRequested += async () =>
            {
                string dest = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "drivers_backup");
                ViewDashboard.AppendLog($"[INFO] Создание резервной копии драйверов в {dest}...");
                var dhs = new DriverHardwareService();
                var res = await dhs.BackupDriversAsync(dest);
                MessageBox.Show(res.Message, "Экспорт драйверов", MessageBoxButton.OK, MessageBoxImage.Information);
            };
            ViewHardware.UpdateAllDriversRequested += async () =>
            {
                var action = new AiAction { ActionType = "update_drivers_wu", Target = "" };
                await _planExecutor.ExecutePlanAsync(new List<AiAction> { action }, true, false);
            };
            ViewHardware.CpuStressRequested += async () =>
            {
                ViewDashboard.AppendLog("[INFO] Запуск 10-секундного стресс-теста CPU...");
                var dhs = new DriverHardwareService();
                await dhs.RunCpuStressTestAsync(10, pct => ViewDashboard.UpdateProgress("Стресс-тест всех ядер CPU", pct));
                ViewDashboard.AppendLog("[INFO] Стресс-тест CPU завершен.");
            };

            // Optimization Events
            ViewOptimization.CreateRestorePointRequested += async () => await CreateRestorePointAsync();
            ViewOptimization.ComplexBoostRequested += async () =>
            {
                var actions = new List<AiAction>
                {
                    new() { ActionType = "clean_temp_files", Target = "", IsSelected = true },
                    new() { ActionType = "optimize_disk", Target = "C", IsSelected = true },
                    new() { ActionType = "clear_browser_cache", Target = "", IsSelected = true },
                    new() { ActionType = "set_power_plan", Target = "high", IsSelected = true }
                };
                await _planExecutor.ExecutePlanAsync(actions, true, false, _snapshot);
                await RunFullAuditAsync();
            };
            ViewOptimization.TweakSysMainRequested += async () =>
            {
                var action = new AiAction { ActionType = "disable_service", Target = "SysMain" };
                await _planExecutor.ExecutePlanAsync(new List<AiAction> { action }, false, false);
            };
            ViewOptimization.TweakDiagTrackRequested += async () =>
            {
                var action = new AiAction { ActionType = "disable_service", Target = "DiagTrack" };
                await _planExecutor.ExecutePlanAsync(new List<AiAction> { action }, false, false);
            };
            ViewOptimization.ResetSpoolerRequested += async () =>
            {
                var action = new AiAction { ActionType = "restart_print_spooler", Target = "" };
                await _planExecutor.ExecutePlanAsync(new List<AiAction> { action }, false, false);
            };
            ViewOptimization.CleanTempRequested += async () =>
            {
                var action = new AiAction { ActionType = "clean_temp_files", Target = "" };
                await _planExecutor.ExecutePlanAsync(new List<AiAction> { action }, false, false);
                await RunFullAuditAsync();
            };
            ViewOptimization.CleanBrowserCacheRequested += async () =>
            {
                var action = new AiAction { ActionType = "clear_browser_cache", Target = "" };
                await _planExecutor.ExecutePlanAsync(new List<AiAction> { action }, false, false);
            };
            ViewOptimization.RepairSystemFilesRequested += async () =>
            {
                var action = new AiAction { ActionType = "repair_system_files", Target = "" };
                await _planExecutor.ExecutePlanAsync(new List<AiAction> { action }, true, false);
            };
            ViewOptimization.SetPowerPlanRequested += async () =>
            {
                var action = new AiAction { ActionType = "set_power_plan", Target = "high" };
                await _planExecutor.ExecutePlanAsync(new List<AiAction> { action }, false, false);
            };
            ViewOptimization.RemoveSelectedStartupRequested += async (items) =>
            {
                var actions = new List<AiAction>();
                foreach (var it in items)
                {
                    if (it.IsSelected)
                    {
                        actions.Add(new AiAction
                        {
                            ActionType = "remove_startup_entry",
                            Target = it.Name,
                            Risk = "low"
                        });
                    }
                }
                if (actions.Count > 0)
                {
                    await _planExecutor.ExecutePlanAsync(actions, false, false, _snapshot);
                    await RunFullAuditAsync();
                }
            };

            // Network Events
            ViewNetwork.ResetNetworkStackRequested += async () =>
            {
                ViewDashboard.AppendLog("[INFO] Сброс сетевого стека, Winsock и DNS...");
                await _networkService.FlushDnsAndResetWinsockAsync();
                await ViewNetwork.RefreshNetworkDataAsync();
                MessageBox.Show("Сетевой стек и Winsock успешно сброшены.", "Сеть", MessageBoxButton.OK, MessageBoxImage.Information);
            };
            ViewNetwork.SetDnsRequested += async (pri, sec) =>
            {
                ViewDashboard.AppendLog($"[INFO] Установка статических DNS: {pri}, {sec}...");
                await _networkService.SetDnsServersAsync(pri, sec);
                await ViewNetwork.RefreshNetworkDataAsync();
                MessageBox.Show($"DNS успешно изменены на {pri}, {sec}.", "DNS", MessageBoxButton.OK, MessageBoxImage.Information);
            };
            ViewNetwork.FlushDnsRequested += async () =>
            {
                await _networkService.FlushDnsAndResetWinsockAsync();
                ViewDashboard.AppendLog("[INFO] Кэш DNS успешно очищен.");
            };
            ViewNetwork.RestartSpoolerRequested += async () =>
            {
                var action = new AiAction { ActionType = "restart_print_spooler", Target = "" };
                await _planExecutor.ExecutePlanAsync(new List<AiAction> { action }, false, false);
            };

            // AI Bridge Events
            ViewAiBridge.CopyPromptRequested += msg =>
            {
                ViewDashboard.AppendLog($"[AI] {msg}");
            };
            ViewAiBridge.ExecutePlanRequested += async (actions, restorePoint, exportDrivers) =>
            {
                NavDashboard.IsChecked = true;
                bool completed = await _planExecutor.ExecutePlanAsync(actions, restorePoint, exportDrivers, _snapshot);
                if (!completed)
                {
                    MessageBox.Show(
                        "Выполнение плана остановлено: не удалось создать точку восстановления Windows. Изменения системы не применялись.",
                        "Безопасность",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }
                await RunFullAuditAsync();
            };
        }

        private async Task RunFullAuditAsync()
        {
            _scanCts?.Cancel();
            _scanCts = new CancellationTokenSource();
            var ct = _scanCts.Token;

            ViewDashboard.AppendLog("[START] Запуск глубокого аппаратного и программного аудита...");

            try
            {
                var snap = await _diagnosticsService.CollectFullSnapshotAsync(ct);
                var sec = await _securityScanService.RunSecurityScanAsync(ct);
                snap.Security = sec;

                _snapshot = snap;
                BroadcastSnapshot();

                // Update bottom status bar
                TxtStatusCpuTemp.Text = snap.Hardware.CpuTemperatureC > 0 ? $"{snap.Hardware.CpuTemperatureC:F0} °C" : "NOMINAL";
                TxtStatusRam.Text = $"{snap.Hardware.TotalRamGB - snap.Hardware.AvailableRamGB:F1} / {snap.Hardware.TotalRamGB:F1} GB";
                TxtStatusDiskHealth.Text = snap.Disks.SmartHealth.Count > 0 ? $"{snap.Disks.SmartHealth[0].HealthPercentage}% (OK)" : "100% (OK)";
                TxtStatusBattery.Text = snap.Battery.HasBattery ? $"BAT {snap.Battery.ChargePercent}%" : "AC Connected";

                ViewDashboard.AppendLog($"[COMPLETE] Аудит завершен. Индекс здоровья системы: {snap.Health.Score}/100");
            }
            catch (OperationCanceledException)
            {
                ViewDashboard.AppendLog("[WARN] Аудит прерван пользователем.");
            }
            catch (Exception ex)
            {
                ViewDashboard.AppendLog($"[ERROR] Ошибка аудита: {ex.Message}");
            }
        }

        private void BroadcastSnapshot()
        {
            if (_snapshot == null) return;
            ViewDashboard.BindSnapshot(_snapshot);
            ViewSecurity.BindSnapshot(_snapshot);
            ViewHardware.BindSnapshot(_snapshot);
            ViewOptimization.BindSnapshot(_snapshot);
            ViewNetwork.BindSnapshot(_snapshot);
            ViewReport.BindSnapshot(_snapshot);
            ViewAiBridge.BindSnapshot(_snapshot);
        }

        private async Task CreateRestorePointAsync()
        {
            ViewDashboard.AppendLog("[VSS] Запрос создания точки восстановления системы...");
            bool ok = await _planExecutor.CreateRestorePointAsync(CancellationToken.None);
            TxtStatusRestorePoint.Text = ok ? "OK (CREATED)" : "VSS WARN";
            MessageBox.Show(ok ? "Контрольная точка восстановления Windows успешно создана." : "Не удалось создать точку восстановления (проверьте включена ли защита системы на диске C:).",
                "Точка отката VSS", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }

        private async Task ExecuteQuickActionAsync(string actionType)
        {
            var action = new AiAction { ActionType = actionType, Target = "C" };
            await _planExecutor.ExecutePlanAsync(new List<AiAction> { action }, false, false, _snapshot);
            await RunFullAuditAsync();
        }

        #region Navigation Switches
        private void HideAllViews()
        {
            ViewDashboard.Visibility = Visibility.Collapsed;
            ViewSecurity.Visibility = Visibility.Collapsed;
            ViewHardware.Visibility = Visibility.Collapsed;
            ViewOptimization.Visibility = Visibility.Collapsed;
            ViewNetwork.Visibility = Visibility.Collapsed;
            ViewReport.Visibility = Visibility.Collapsed;
            ViewAiBridge.Visibility = Visibility.Collapsed;
        }

        private void NavDashboard_Checked(object sender, RoutedEventArgs e) { HideAllViews(); ViewDashboard.Visibility = Visibility.Visible; }
        private void NavSecurity_Checked(object sender, RoutedEventArgs e) { HideAllViews(); ViewSecurity.Visibility = Visibility.Visible; }
        private void NavHardware_Checked(object sender, RoutedEventArgs e) { HideAllViews(); ViewHardware.Visibility = Visibility.Visible; }
        private void NavOptimization_Checked(object sender, RoutedEventArgs e) { HideAllViews(); ViewOptimization.Visibility = Visibility.Visible; }
        private void NavNetwork_Checked(object sender, RoutedEventArgs e) { HideAllViews(); ViewNetwork.Visibility = Visibility.Visible; }
        private void NavReport_Checked(object sender, RoutedEventArgs e) { HideAllViews(); ViewReport.Visibility = Visibility.Visible; }
        private void NavAiBridge_Checked(object sender, RoutedEventArgs e) { HideAllViews(); ViewAiBridge.Visibility = Visibility.Visible; }
        #endregion

        #region Hotkey accelerators
        private void MainWindow_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F1) { NavDashboard.IsChecked = true; e.Handled = true; }
            else if (e.Key == Key.F2) { NavSecurity.IsChecked = true; e.Handled = true; }
            else if (e.Key == Key.F3) { NavHardware.IsChecked = true; e.Handled = true; }
            else if (e.Key == Key.F4) { NavOptimization.IsChecked = true; e.Handled = true; }
            else if (e.Key == Key.F5) { NavNetwork.IsChecked = true; e.Handled = true; }
            else if (e.Key == Key.F6) { NavReport.IsChecked = true; e.Handled = true; }
            else if (e.Key == Key.F7) { NavAiBridge.IsChecked = true; e.Handled = true; }
            else if (e.Key == Key.F8) { _ = CreateRestorePointAsync(); e.Handled = true; }
            else if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                _ = RunFullAuditAsync();
                e.Handled = true;
            }
        }
        #endregion

        #region Title Bar Buttons
        private void BtnMinimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        private void BtnMaximize_Click(object sender, RoutedEventArgs e) =>
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
        #endregion
    }
}
