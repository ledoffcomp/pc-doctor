using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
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

        private SystemSnapshot? _snapshot;
        private readonly ObservableCollection<AiAction> _actionsList = new();
        private readonly ObservableCollection<QuarantineItem> _quarantineItems = new();

        private CancellationTokenSource? _planCts;
        private CancellationTokenSource? _offlineCts;
        private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(3.8) };
        private bool _isOfflineLogTarget;

        public MainWindow()
        {
            InitializeComponent();
            SourceInitialized += (_, _) => WindowAppearanceHelper.ApplyLightOrangeThemeChrome(this);
            StateChanged += (_, _) =>
            {
                TxtMaxIcon.Text = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
            };

            _diagnosticsService.ProgressUpdated += OnDiagnosticsProgressUpdated;
            _securityScanService.ProgressUpdated += OnSecurityProgressUpdated;
            _planExecutor.LogMessage += OnExecutorLogMessage;
            _toastTimer.Tick += (_, _) =>
            {
                _toastTimer.Stop();
                ToastBorder.Visibility = Visibility.Collapsed;
            };

            GridActions.ItemsSource = _actionsList;
            GridQuarantine.ItemsSource = _quarantineItems;
        }

        #region Custom Title Bar Controls
        private void BtnMinimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

        private void BtnMaximize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
        #endregion

        #region Navigation, Animations & Toast Snackbar
        private void NavButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is string tag && int.TryParse(tag, out int pageIdx))
                SwitchPage(pageIdx);
        }

        private void SwitchPage(int index)
        {
            Grid[] pages = { PageScan, PagePlan, PageTools, PageQuarantine };
            for (int i = 0; i < pages.Length; i++)
                pages[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;

            NavScan.IsChecked = index == 0;
            NavPlan.IsChecked = index == 1;
            NavTools.IsChecked = index == 2;
            NavQuarantine.IsChecked = index == 3;

            if (index >= 0 && index < pages.Length)
                AnimatePageEntrance(pages[index]);

            if (index == 3)
                RefreshQuarantineList();
        }

        private static void AnimatePageEntrance(UIElement page)
        {
            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            page.BeginAnimation(OpacityProperty, fade);

            if (page.RenderTransform is TranslateTransform tt)
            {
                var slide = new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(220))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                tt.BeginAnimation(TranslateTransform.YProperty, slide);
            }
        }

        private void SubTab_Click(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is string tag && int.TryParse(tag, out int subIdx))
            {
                SubViewDisks.Visibility = subIdx == 0 ? Visibility.Visible : Visibility.Collapsed;
                SubViewSecurity.Visibility = subIdx == 1 ? Visibility.Visible : Visibility.Collapsed;
                SubViewEvents.Visibility = subIdx == 2 ? Visibility.Visible : Visibility.Collapsed;
                TxtDiagnosticsDetails.Visibility = subIdx == 3 ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void ShowToast(string title, string message, string level = "info")
        {
            Dispatcher.Invoke(() =>
            {
                TxtToastTitle.Text = title;
                TxtToastMessage.Text = message;

                (Color bg, Color border, Color titleFg) = level switch
                {
                    "success" => (Color.FromRgb(236, 253, 245), Color.FromRgb(16, 185, 129), Color.FromRgb(5, 150, 105)),
                    "warning" => (Color.FromRgb(255, 247, 237), Color.FromRgb(249, 115, 22), Color.FromRgb(194, 65, 12)),
                    "error" => (Color.FromRgb(254, 242, 242), Color.FromRgb(239, 68, 68), Color.FromRgb(185, 28, 28)),
                    _ => (Color.FromRgb(255, 255, 255), Color.FromRgb(249, 115, 22), Color.FromRgb(234, 88, 12))
                };

                ToastBorder.Background = new SolidColorBrush(bg);
                ToastBorder.BorderBrush = new SolidColorBrush(border);
                TxtToastTitle.Foreground = new SolidColorBrush(titleFg);
                ToastBorder.Visibility = Visibility.Visible;

                var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180));
                var slide = new DoubleAnimation(26, 0, TimeSpan.FromMilliseconds(200))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                ToastBorder.BeginAnimation(OpacityProperty, fade);
                ToastSlide.BeginAnimation(TranslateTransform.XProperty, slide);

                _toastTimer.Stop();
                _toastTimer.Start();
            });
        }
        #endregion

        #region Step 1: Scan & Auto-Plan Generation
        private async void BtnStartScan_Click(object sender, RoutedEventArgs e)
        {
            BtnStartScan.IsEnabled = false;
            TxtDiagnosticsDetails.Text = "Идёт глубокая диагностика системы и сканирование AdwCleaner...";

            try
            {
                _snapshot = await _diagnosticsService.CollectFullSnapshotAsync();
                _snapshot.Security = await _securityScanService.RunSecurityScanAsync();
                _snapshot.Health = DiagnosticsService.CalculateHealthScore(_snapshot);

                UpdateOverviewCards(_snapshot);
                UpdateStructuredGrids(_snapshot);
                UpdateDiagnosticsDetailsView(_snapshot);

                // Автоматически формируем готовый план лечения сразу после сканирования
                var autoPlan = LocalAutoFixEngine.BuildAutoFixPlan(_snapshot);
                LoadPlanIntoUi(autoPlan);

                TxtScanStatus.Text = $"Диагностика завершена • План исправлений готов ({autoPlan.Actions.Count} действий)";
                TxtScanPercent.Text = "100%";
                ScanProgressBar.Value = 100;
                BadgeStep1Done.Visibility = Visibility.Visible;

                int adwCount = _snapshot.Security.AdwCleanerFindings.Count;
                string adwNote = adwCount > 0 ? $" AdwCleaner нашёл угроз: {adwCount}." : " AdwCleaner: угроз не найдено.";
                TxtFooterStatus.Text = $"Готово. Индекс здоровья: {_snapshot.Health.Score}/100.{adwNote} Откройте «2. Лечение и авто-фикс».";
                ShowToast("Диагностика завершена", $"Индекс здоровья: {_snapshot.Health.Score}/100.{adwNote}", "success");
            }
            catch (Exception ex)
            {
                TxtScanStatus.Text = "Ошибка сканирования: " + ex.Message;
                ShowToast("Ошибка диагностики", ex.Message, "error");
            }
            finally
            {
                BtnStartScan.IsEnabled = true;
            }
        }

        private void OnDiagnosticsProgressUpdated(string message, double percent)
        {
            Dispatcher.Invoke(() =>
            {
                TxtScanStatus.Text = message;
                double totalPct = Math.Round(percent * 0.5, 0);
                ScanProgressBar.Value = totalPct;
                TxtScanPercent.Text = $"{totalPct}%";
            });
        }

        private void OnSecurityProgressUpdated(string message, double percent)
        {
            Dispatcher.Invoke(() =>
            {
                TxtScanStatus.Text = message;
                double totalPct = Math.Round(50 + (percent * 0.5), 0);
                ScanProgressBar.Value = totalPct;
                TxtScanPercent.Text = $"{totalPct}%";
            });
        }

        private void UpdateOverviewCards(SystemSnapshot s)
        {
            TxtHealthScore.Text = s.Health.Score.ToString();
            TxtHealthGrade.Text = s.Health.Grade;
            Color ringColor = s.Health.Score >= 85
                ? Color.FromRgb(16, 185, 129)
                : (s.Health.Score >= 65 ? Color.FromRgb(249, 115, 22) : Color.FromRgb(239, 68, 68));
            HealthScoreBorder.BorderBrush = new SolidColorBrush(ringColor);
            TxtHealthGrade.Foreground = new SolidColorBrush(ringColor);

            CardOsVal.Text = $"{s.Os.OsName} {s.Os.DisplayVersion}".Trim();
            CardCpuVal.Text = s.Hardware.Cpu.Name;
            CardRamVal.Text = $"{s.Hardware.Ram.TotalGigabytes} ГБ ({s.Hardware.Ram.MemoryLoadPercent}%)";
            BarRamLoad.Value = Math.Clamp(s.Hardware.Ram.MemoryLoadPercent, 0, 100);

            if (s.Hardware.Cpu.TemperatureCelsius.HasValue)
            {
                double temp = s.Hardware.Cpu.TemperatureCelsius.Value;
                CardTempVal.Text = $"{temp} °C";
                CardTempVal.Foreground = temp > 75
                    ? new SolidColorBrush(Color.FromRgb(220, 38, 38))
                    : (temp > 60 ? new SolidColorBrush(Color.FromRgb(234, 88, 12)) : new SolidColorBrush(Color.FromRgb(21, 128, 61)));
            }
            else
            {
                CardTempVal.Text = "Недоступен (WMI)";
                CardTempVal.Foreground = new SolidColorBrush(Color.FromRgb(113, 113, 122));
            }

            CardDiskCountVal.Text = $"{s.Disks.PhysicalDrives.Count} шт.";
            bool hasSmartIssue = s.Disks.PhysicalDrives.Any(d => d.PredictFailure || !d.HealthStatus.Equals("Healthy", StringComparison.OrdinalIgnoreCase));
            CardDiskHealthVal.Text = hasSmartIssue ? "СБОЙ S.M.A.R.T." : "Здоров";
            CardDiskHealthVal.Foreground = new SolidColorBrush(hasSmartIssue ? Color.FromRgb(220, 38, 38) : Color.FromRgb(21, 128, 61));

            var sysVol = s.Disks.Volumes.FirstOrDefault(v => v.IsSystem) ?? s.Disks.Volumes.FirstOrDefault();
            if (sysVol != null)
            {
                CardFreeSpaceVal.Text = $"{sysVol.FreeGigabytes} ГБ ({sysVol.FreePercent}%)";
                BarDiskCUsed.Value = Math.Clamp(sysVol.UsedPercent, 0, 100);
            }
            else
            {
                CardFreeSpaceVal.Text = "—";
                BarDiskCUsed.Value = 0;
            }
            CardTrimVal.Text = s.Disks.TrimStatus;

            // AdwCleaner + Security card
            if (s.Security.AdwCleanerExecuted)
            {
                int adwCount = s.Security.AdwCleanerFindings.Count;
                CardAdwCleanerVal.Text = adwCount > 0 ? $"Угроз: {adwCount}" : "Чисто";
                CardAdwCleanerVal.Foreground = new SolidColorBrush(adwCount > 0 ? Color.FromRgb(220, 38, 38) : Color.FromRgb(21, 128, 61));
            }
            else
            {
                CardAdwCleanerVal.Text = "Не запущен";
                CardAdwCleanerVal.Foreground = new SolidColorBrush(Color.FromRgb(113, 113, 122));
            }

            CardSuspiciousFilesVal.Text = $"{s.Security.SuspiciousFiles.Count} шт.";
            CardStartupVal.Text = $"{s.Security.StartupItems.Count} шт.";
            CardDefenderVal.Text = s.Security.Defender.RealTimeProtectionEnabled ? "Активен" : "Отключён";
            CardDefenderVal.Foreground = new SolidColorBrush(s.Security.Defender.RealTimeProtectionEnabled ? Color.FromRgb(21, 128, 61) : Color.FromRgb(234, 88, 12));

            CardTempFilesVal.Text = $"{s.Performance.TempFiles.TotalTempMB:F1} МБ";
            CardDeviceErrorsVal.Text = $"{s.Devices.ProblemDevices.Count} шт.";
            int bsodCount = Math.Max(s.BsodDumps.Count, s.BsodEvents.Count);
            string batPart = s.Battery.HasBattery
                ? (s.Battery.WearLevelPercent.HasValue ? $"износ {s.Battery.WearLevelPercent:F0}%" : $"{s.Battery.ChargePercent}%")
                : "ПК";
            CardBsodBatteryVal.Text = $"BSOD: {bsodCount} | {batPart}";
            CardBsodBatteryVal.Foreground = new SolidColorBrush(bsodCount > 0 ? Color.FromRgb(220, 38, 38) : Color.FromRgb(24, 24, 27));
            string pingStr = s.Performance.Network.PingGatewayMs.HasValue ? $"{s.Performance.Network.PingGatewayMs} мс" : "—";
            CardNetworkVal.Text = $"{s.Performance.Network.Ipv4Address} ({pingStr})";
        }

        private void UpdateStructuredGrids(SystemSnapshot s)
        {
            GridPhysicalDrives.ItemsSource = s.Disks.PhysicalDrives;
            GridDisksVolumes.ItemsSource = s.Disks.Volumes;
            GridStartupItems.ItemsSource = s.Security.StartupItems;
            GridSuspiciousFiles.ItemsSource = s.Security.SuspiciousFiles;
            GridBsodEvents.ItemsSource = s.BsodEvents;
            GridKeyDrivers.ItemsSource = s.Devices.KeyDrivers;
            GridProblemDevices.ItemsSource = s.Devices.ProblemDevices;
        }

        private void UpdateDiagnosticsDetailsView(SystemSnapshot s)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== LEDOVCOMP PC DOCTOR v3.0 — СНИМОК [{DateTime.Now:yyyy-MM-dd HH:mm:ss}] ===");
            sb.AppendLine($"Индекс здоровья: {s.Health.Score}/100 ({s.Health.Grade})");
            foreach (var d in s.Health.Deductions) sb.AppendLine($"  • {d}");
            sb.AppendLine();
            sb.AppendLine($"ПК: {s.Os.ComputerName} | Пользователь: {s.Os.CurrentUser} | Аптайм: {s.Os.Uptime}");
            sb.AppendLine($"Плата: {s.Os.MotherboardManufacturer} {s.Os.MotherboardModel} | BIOS: {s.Os.BiosVersion}");
            sb.AppendLine($"CPU: {s.Hardware.Cpu.Name} ({s.Hardware.Cpu.NumberOfCores}C/{s.Hardware.Cpu.NumberOfLogicalProcessors}T)");
            sb.AppendLine($"RAM: {s.Hardware.Ram.TotalGigabytes} ГБ (Занято {s.Hardware.Ram.MemoryLoadPercent}%)");
            if (s.Battery.HasBattery)
                sb.AppendLine($"Батарея: {s.Battery.ChargePercent}% ({s.Battery.Status}, износ: {s.Battery.WearLevelPercent?.ToString("F1") ?? "—"}%)");
            sb.AppendLine($"AdwCleaner: {(s.Security.AdwCleanerExecuted ? $"выполнен, найдено угроз: {s.Security.AdwCleanerFindings.Count}" : "не запускался")}");
            foreach (var f in s.Security.AdwCleanerFindings)
                sb.AppendLine($"  [ADW] {f}");
            sb.AppendLine($"BSOD-дампы за 30 дней: {s.BsodDumps.Count} | События BugCheck/Kernel-Power: {s.BsodEvents.Count}");
            foreach (var ev in s.BsodEvents)
                sb.AppendLine($"  • [{ev.Timestamp:dd.MM HH:mm}] {ev.BugCheckCode} ({ev.SuspectedDriver}): {ev.ProbableCause}");
            sb.AppendLine();
            sb.AppendLine("--- ТОП ПРОЦЕССОВ ПО CPU ---");
            foreach (var p in s.Performance.TopProcessesCpu)
                sb.AppendLine($"  • {p.Name} (PID {p.Id}): {p.CpuPercent}% CPU, {p.WorkingSetMB} МБ RAM");

            TxtDiagnosticsDetails.Text = sb.ToString();
        }
        #endregion

        #region Step 2: Action Plan & Execution
        private void BtnRebuildPlan_Click(object sender, RoutedEventArgs e)
        {
            if (_snapshot == null)
            {
                ShowToast("Нет снимка", "Сначала выполните диагностику на Шаге 1.", "warning");
                return;
            }
            var plan = LocalAutoFixEngine.BuildAutoFixPlan(_snapshot);
            LoadPlanIntoUi(plan);
            ShowToast("План обновлён", $"Подобрано действий: {plan.Actions.Count}.", "success");
        }

        private void LoadPlanIntoUi(AiActionPlan plan)
        {
            foreach (var old in _actionsList)
                old.PropertyChanged -= OnActionItemPropertyChanged;
            _actionsList.Clear();

            int idCounter = 1;
            foreach (var action in plan.Actions)
            {
                if (action.Id <= 0) action.Id = idCounter++;

                if (!ActionTypeWhitelist.IsAllowed(action.ActionType))
                {
                    action.ExecutionStatus = "Отклонено";
                    action.IsSelected = false;
                }
                else
                {
                    action.IsSelected = !action.IsHighRisk;
                }

                action.PropertyChanged += OnActionItemPropertyChanged;
                _actionsList.Add(action);
            }

            PanelSafetyGate.Visibility = Visibility.Visible;
            TxtDiagnosisSummary.Text = plan.Summary;
            ListCriticalAlerts.ItemsSource = plan.CriticalAlerts;

            TxtPlanCountBadge.Text = _actionsList.Count.ToString();
            BadgePlanCountBorder.Visibility = _actionsList.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            RefreshExecuteButtonState();
        }

        private void OnActionItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AiAction.IsSelected))
                RefreshExecuteButtonState();
        }

        private void RefreshExecuteButtonState()
        {
            BtnExecutePlan.IsEnabled = _actionsList.Any(a => a.IsSelected && ActionTypeWhitelist.IsAllowed(a.ActionType));
        }

        private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var a in _actionsList)
                if (ActionTypeWhitelist.IsAllowed(a.ActionType)) a.IsSelected = true;
            RefreshExecuteButtonState();
        }

        private void BtnDeselectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var a in _actionsList) a.IsSelected = false;
            RefreshExecuteButtonState();
        }

        private async void BtnExecutePlan_Click(object sender, RoutedEventArgs e)
        {
            var selected = _actionsList.Where(a => a.IsSelected).ToList();
            if (selected.Count == 0)
            {
                ShowToast("Ничего не выбрано", "Отметьте хотя бы одно действие.", "warning");
                return;
            }

            var confirm = MessageBox.Show(
                $"Выполнить {selected.Count} выбранных действий?\n\nПеред внесением изменений будет создана точка восстановления (если включена опция).",
                "Подтверждение запуска — LEDOVCOMP",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            BtnExecutePlan.IsEnabled = false;
            BtnCancelPlan.Visibility = Visibility.Visible;
            TxtExecutionLog.Text = "";
            _isOfflineLogTarget = false;

            bool createRestorePoint = ChkCreateRestorePoint.IsChecked ?? true;
            bool exportDrivers = ChkExportDrivers.IsChecked ?? false;

            _planCts?.Dispose();
            _planCts = new CancellationTokenSource();

            try
            {
                await _planExecutor.ExecutePlanAsync(
                    _actionsList.ToList(),
                    createRestorePoint,
                    exportDrivers,
                    _snapshot,
                    _planCts.Token);

                ShowToast("Лечение завершено", "Все выбранные операции выполнены. Проверьте журнал справа.", "success");
                TxtFooterStatus.Text = "Лечение и оптимизация завершены.";
            }
            catch (Exception ex)
            {
                ShowToast("Ошибка выполнения", ex.Message, "error");
            }
            finally
            {
                BtnCancelPlan.Visibility = Visibility.Collapsed;
                RefreshExecuteButtonState();
            }
        }

        private void BtnCancelPlan_Click(object sender, RoutedEventArgs e)
        {
            _planCts?.Cancel();
            ShowToast("Отмена", "Отправлен сигнал остановки текущей операции...", "warning");
        }

        private void OnExecutorLogMessage(string message)
        {
            Dispatcher.Invoke(() =>
            {
                var targetBox = _isOfflineLogTarget ? TxtOfflineLog : TxtExecutionLog;
                targetBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
                targetBox.ScrollToEnd();
            });
        }
        #endregion

        #region Quick Tools
        private async void OfflineTool_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string tag) return;
            var parts = tag.Split('|');
            if (parts.Length != 2) return;

            _isOfflineLogTarget = true;
            _offlineCts?.Dispose();
            _offlineCts = new CancellationTokenSource();
            BtnCancelOffline.Visibility = Visibility.Visible;
            btn.IsEnabled = false;

            try
            {
                TxtOfflineLog.AppendText($"\n=== Запуск операции: {parts[0]} ({parts[1]}) ==={Environment.NewLine}");
                var res = await _planExecutor.ExecuteSingleOfflineActionAsync(parts[0], parts[1], _snapshot, _offlineCts.Token);
                TxtOfflineLog.AppendText((res.Success ? "✓ " : "✗ ") + res.Message + Environment.NewLine);
                TxtOfflineLog.ScrollToEnd();
                ShowToast(res.Success ? "Операция выполнена" : "Ошибка операции", res.Message, res.Success ? "success" : "error");
            }
            catch (OperationCanceledException)
            {
                TxtOfflineLog.AppendText("⚠ Операция прервана пользователем.\n");
                ShowToast("Отменено", "Операция остановлена.", "warning");
            }
            catch (Exception ex)
            {
                ShowToast("Сбой", ex.Message, "error");
            }
            finally
            {
                btn.IsEnabled = true;
                BtnCancelOffline.Visibility = Visibility.Collapsed;
            }
        }

        private void BtnCancelOffline_Click(object sender, RoutedEventArgs e) => _offlineCts?.Cancel();
        #endregion

        #region Quarantine & Rollback Center
        private void RefreshQuarantineList()
        {
            _quarantineItems.Clear();
            foreach (var item in _quarantineService.LoadQuarantineItems())
                _quarantineItems.Add(item);
        }

        private void BtnRefreshQuarantine_Click(object sender, RoutedEventArgs e)
        {
            RefreshQuarantineList();
            ShowToast("Список обновлён", $"Найдено записей в карантине: {_quarantineItems.Count}.", "info");
        }

        private void BtnRestoreSelected_Click(object sender, RoutedEventArgs e)
        {
            if (GridQuarantine.SelectedItem is not QuarantineItem item)
            {
                ShowToast("Файл не выбран", "Выберите строку в таблице карантина.", "warning");
                return;
            }

            var (success, msg) = _quarantineService.RestoreItem(item);
            RefreshQuarantineList();
            ShowToast(success ? "Восстановлено" : "Ошибка восстановления", msg, success ? "success" : "error");
        }

        private void BtnOpenQuarantineDir_Click(object sender, RoutedEventArgs e)
        {
            Directory.CreateDirectory(QuarantineService.QuarantineRootDir);
            Process.Start("explorer.exe", QuarantineService.QuarantineRootDir);
        }

        private void BtnOpenBackupsDir_Click(object sender, RoutedEventArgs e)
        {
            Directory.CreateDirectory(QuarantineService.BackupsRootDir);
            Process.Start("explorer.exe", QuarantineService.BackupsRootDir);
        }
        #endregion
    }
}
