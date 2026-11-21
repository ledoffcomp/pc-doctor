using System;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LedovCompDoctor.App.Models;
using LedovCompDoctor.App.Services;

namespace LedovCompDoctor.App.Views
{
    public partial class DashboardView : UserControl
    {
        public event Action? RunFullAuditRequested;
        public event Action? CreateRestorePointRequested;
        public event Action? NavigateAiBridgeRequested;
        public event Action<string>? QuickActionRequested;

        public DashboardView()
        {
            InitializeComponent();
        }

        public void AppendLog(string message)
        {
            Dispatcher.Invoke(() =>
            {
                TxtLiveTerminalLog.AppendText($"\n{message}");
                ScrollLog.ScrollToEnd();
            });
        }

        public void UpdateProgress(string currentTarget, double percent)
        {
            Dispatcher.Invoke(() =>
            {
                TxtScanCurrentTarget.Text = $" >_ {currentTarget}";
                AuditProgressBar.Value = percent;
            });
        }

        public void BindSnapshot(SystemSnapshot snapshot)
        {
            Dispatcher.Invoke(() =>
            {
                // Health
                TxtHealthScore.Text = snapshot.Health.Score.ToString();
                TxtHealthStatus.Text = snapshot.Health.Score >= 80 ? "НОРМА" : "ТРЕБУЕТ ВНИМАНИЯ";
                BadgeHealthStatus.Background = snapshot.Health.Score >= 80
                    ? (Brush)FindResource("StatusHealthyBgBrush")
                    : (Brush)FindResource("StatusCriticalBgBrush");
                BadgeHealthStatus.BorderBrush = snapshot.Health.Score >= 80
                    ? (Brush)FindResource("StatusHealthyBorderBrush")
                    : (Brush)FindResource("StatusCriticalBorderBrush");
                TxtHealthStatus.Foreground = snapshot.Health.Score >= 80
                    ? (Brush)FindResource("StatusHealthyBrush")
                    : (Brush)FindResource("StatusCriticalBrush");

                TxtHeroTitle.Text = snapshot.Health.Score < 80
                    ? $"Обнаружено проблем: {snapshot.Health.Deductions.Count}"
                    : "Система в стабильном состоянии";

                // KPI 1: Threats
                int threatCount = snapshot.Security.SuspiciousFiles.Count + snapshot.Security.AdwCleanerFindings.Count;
                TxtKpiThreats.Text = $"{threatCount} ОБЪЕКТОВ";
                TxtKpiThreats.Foreground = threatCount > 0 ? (Brush)FindResource("StatusCriticalBrush") : (Brush)FindResource("StatusHealthyBrush");
                BarThreats.Value = Math.Min(100, threatCount * 25);

                // KPI 2: Storage
                TxtKpiStorage.Text = $"Свободно: {snapshot.Disks.SystemDriveFreeGB:F1} ГБ";
                TxtKpiStorageDesc.Text = $"Мусор и кэш: {snapshot.Disks.JunkFilesSizeMB:F0} МБ";
                BarStorage.Value = Math.Min(100, (snapshot.Disks.JunkFilesSizeMB / 1024.0) * 10);

                // KPI 3: Drivers
                int devIssues = snapshot.Devices.ProblemDevices.Count;
                TxtKpiDrivers.Text = devIssues > 0 ? $"СБОЙ ({devIssues})" : "ШТАТНО (0 ОШИБОК)";
                TxtKpiDrivers.Foreground = devIssues > 0 ? (Brush)FindResource("StatusCriticalBrush") : (Brush)FindResource("StatusHealthyBrush");
                BarDrivers.Value = devIssues > 0 ? 90 : 10;

                // KPI 4: Startup
                int startupCount = snapshot.Security.StartupItems.Count;
                TxtKpiStartup.Text = $"{startupCount} ЗАПИСЕЙ";
                BarStartup.Value = Math.Min(100, startupCount * 5);

                // Bottom Passport
                TxtPassportCpu.Text = $"{snapshot.Hardware.CpuName} ({snapshot.Hardware.CpuCores}C / {snapshot.Hardware.CpuThreads}T)";
                TxtPassportRam.Text = $"{snapshot.Hardware.TotalRamGB:F1} ГБ (Свободно {snapshot.Hardware.AvailableRamGB:F1} ГБ)";
                var primDisk = snapshot.Disks.SmartHealth.Count > 0 ? snapshot.Disks.SmartHealth[0] : null;
                TxtPassportDisk.Text = primDisk != null ? $"{primDisk.DiskModel} (Здоровье: {primDisk.HealthPercentage}%)" : "Накопитель определен";
                TxtPassportOs.Text = $"{snapshot.Os.Caption} (Build {snapshot.Os.BuildNumber})";
            });
        }

        private void BtnCreateRestorePoint_Click(object sender, RoutedEventArgs e) => CreateRestorePointRequested?.Invoke();
        private void BtnRunAudit_Click(object sender, RoutedEventArgs e) => RunFullAuditRequested?.Invoke();
        private void BtnNavigateAiBridge_Click(object sender, RoutedEventArgs e) => NavigateAiBridgeRequested?.Invoke();

        private void BtnQuickAction1_Click(object sender, RoutedEventArgs e) => QuickActionRequested?.Invoke("clean_temp_files");
        private void BtnQuickAction2_Click(object sender, RoutedEventArgs e) => QuickActionRequested?.Invoke("optimize_disk");
        private void BtnQuickAction3_Click(object sender, RoutedEventArgs e) => QuickActionRequested?.Invoke("reset_network_stack");
    }
}
