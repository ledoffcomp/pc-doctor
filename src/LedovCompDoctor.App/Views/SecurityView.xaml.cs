using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LedovCompDoctor.App.Models;
using Microsoft.Win32;

namespace LedovCompDoctor.App.Views
{
    public class ThreatIncidentItem
    {
        public bool IsSelected { get; set; } = true;
        public string Severity { get; set; } = "ВЫСОКИЙ";
        public string ThreatType { get; set; } = "Неподписанный бинарник";
        public string TargetPath { get; set; } = "";
        public string RecommendedAction { get; set; } = "Карантин";
    }

    public partial class SecurityView : UserControl
    {
        public event Action? DeepHeuristicsRequested;
        public event Action? HostsDnsCheckRequested;
        public event Action? ResetBrowserLnkRequested;
        public event Action? OpenQuarantineRequested;
        public event Action? ScanDefenderRequested;
        public event Action? DisableRdpRequested;
        public event Action? RunAdwCleanerRequested;
        public event Action<ObservableCollection<ThreatIncidentItem>>? FixThreatsRequested;

        private readonly ObservableCollection<ThreatIncidentItem> _incidents = new();

        public SecurityView()
        {
            InitializeComponent();
            GridSecurityIncidents.ItemsSource = _incidents;
        }

        public void BindSnapshot(SystemSnapshot snapshot)
        {
            Dispatcher.Invoke(() =>
            {
                _incidents.Clear();

                foreach (var file in snapshot.Security.SuspiciousFiles)
                {
                    _incidents.Add(new ThreatIncidentItem
                    {
                        Severity = "ВЫСОКИЙ",
                        ThreatType = "Подозрительный бинарник (AppData/Temp)",
                        TargetPath = file.FilePath,
                        RecommendedAction = "Карантин файла"
                    });
                }

                foreach (var task in snapshot.Security.NonMicrosoftTasks)
                {
                    if (task.ActionCommand.Contains("temp", StringComparison.OrdinalIgnoreCase) ||
                        task.ActionCommand.Contains("appdata", StringComparison.OrdinalIgnoreCase))
                    {
                        _incidents.Add(new ThreatIncidentItem
                        {
                            Severity = "СРЕДНИЙ",
                            ThreatType = "Сторонняя задача планировщика",
                            TargetPath = task.TaskPath,
                            RecommendedAction = "Отключение задачи"
                        });
                    }
                }

                foreach (var finding in snapshot.Security.AdwCleanerFindings)
                {
                    _incidents.Add(new ThreatIncidentItem
                    {
                        Severity = "КРИТИЧЕСКИЙ",
                        ThreatType = "Сигнатура AdwCleaner",
                        TargetPath = finding,
                        RecommendedAction = "Лечение AdwCleaner"
                    });
                }

                TxtThreatCountBadge.Text = $"{_incidents.Count} УГРОЗ ОБНАРУЖЕНО";
                TxtThreatCountBadge.Foreground = _incidents.Count > 0
                    ? (Brush)FindResource("StatusCriticalBrush")
                    : (Brush)FindResource("StatusHealthyBrush");

                // Posture updates
                TxtPostureDefender.Text = snapshot.Security.Defender.AntivirusEnabled
                    ? "Активен (Real-Time Protection)"
                    : "Отключен или не обнаружен";
                TxtPostureDefender.Foreground = snapshot.Security.Defender.AntivirusEnabled
                    ? (Brush)FindResource("StatusHealthyBrush")
                    : (Brush)FindResource("StatusCriticalBrush");

                TxtPostureUac.Text = snapshot.Os.UacEnabled ? "Включен (Безопасно)" : "Отключен (Небезопасно)";
                TxtPostureUac.Foreground = snapshot.Os.UacEnabled
                    ? (Brush)FindResource("StatusHealthyBrush")
                    : (Brush)FindResource("StatusCriticalBrush");
            });
        }

        private void BtnDeepHeuristics_Click(object sender, RoutedEventArgs e) => DeepHeuristicsRequested?.Invoke();
        private void BtnHostsDnsCheck_Click(object sender, RoutedEventArgs e) => HostsDnsCheckRequested?.Invoke();
        private void BtnResetBrowserLnk_Click(object sender, RoutedEventArgs e) => ResetBrowserLnkRequested?.Invoke();
        private void BtnOpenQuarantine_Click(object sender, RoutedEventArgs e) => OpenQuarantineRequested?.Invoke();
        private void BtnScanDefender_Click(object sender, RoutedEventArgs e) => ScanDefenderRequested?.Invoke();
        private void BtnDisableRdp_Click(object sender, RoutedEventArgs e) => DisableRdpRequested?.Invoke();
        private void BtnRunAdwCleaner_Click(object sender, RoutedEventArgs e) => RunAdwCleanerRequested?.Invoke();
        private void BtnFixThreats_Click(object sender, RoutedEventArgs e) => FixThreatsRequested?.Invoke(_incidents);

        private void BtnExportJson_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var sfd = new SaveFileDialog
                {
                    Filter = "JSON files (*.json)|*.json",
                    FileName = $"Threats_Export_{DateTime.Now:yyyyMMdd_HHmm}.json"
                };
                if (sfd.ShowDialog() == true)
                {
                    string json = JsonSerializer.Serialize(_incidents, new JsonSerializerOptions { WriteIndented = true });
                    File.WriteAllText(sfd.FileName, json);
                    MessageBox.Show("Журнал угроз успешно экспортирован.", "Экспорт", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка экспорта: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
