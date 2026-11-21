using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using LedovCompDoctor.App.Models;

namespace LedovCompDoctor.App.Views
{
    public class StartupItemVm
    {
        public bool IsSelected { get; set; }
        public string Name { get; set; } = "";
        public string Location { get; set; } = "";
        public string Command { get; set; } = "";
    }

    public partial class OptimizationView : UserControl
    {
        public event Action? CreateRestorePointRequested;
        public event Action? ComplexBoostRequested;
        public event Action? TweakSysMainRequested;
        public event Action? TweakDiagTrackRequested;
        public event Action? ResetSpoolerRequested;
        public event Action? CleanTempRequested;
        public event Action? CleanBrowserCacheRequested;
        public event Action? RepairSystemFilesRequested;
        public event Action? SetPowerPlanRequested;
        public event Action<ObservableCollection<StartupItemVm>>? RemoveSelectedStartupRequested;

        private readonly ObservableCollection<StartupItemVm> _startupList = new();

        public OptimizationView()
        {
            InitializeComponent();
            GridStartup.ItemsSource = _startupList;
        }

        public void BindSnapshot(SystemSnapshot snapshot)
        {
            Dispatcher.Invoke(() =>
            {
                TxtJunkSizeHeader.Text = $" | Кэш & Мусор: {snapshot.Disks.JunkFilesSizeMB:F0} МБ";
                TxtTempSize.Text = $"{snapshot.Disks.JunkFilesSizeMB:F0} МБ";

                _startupList.Clear();
                foreach (var item in snapshot.Security.StartupItems)
                {
                    _startupList.Add(new StartupItemVm
                    {
                        IsSelected = false,
                        Name = item.ValueName,
                        Location = item.Location,
                        Command = item.Command
                    });
                }
            });
        }

        private void BtnCreateRestorePoint_Click(object sender, RoutedEventArgs e) => CreateRestorePointRequested?.Invoke();
        private void BtnComplexBoost_Click(object sender, RoutedEventArgs e) => ComplexBoostRequested?.Invoke();
        private void BtnTweakSysMain_Click(object sender, RoutedEventArgs e) => TweakSysMainRequested?.Invoke();
        private void BtnTweakDiagTrack_Click(object sender, RoutedEventArgs e) => TweakDiagTrackRequested?.Invoke();
        private void BtnResetSpooler_Click(object sender, RoutedEventArgs e) => ResetSpoolerRequested?.Invoke();
        private void BtnCleanTemp_Click(object sender, RoutedEventArgs e) => CleanTempRequested?.Invoke();
        private void BtnCleanBrowserCache_Click(object sender, RoutedEventArgs e) => CleanBrowserCacheRequested?.Invoke();
        private void BtnRepairSystemFiles_Click(object sender, RoutedEventArgs e) => RepairSystemFilesRequested?.Invoke();
        private void BtnSetPowerPlan_Click(object sender, RoutedEventArgs e) => SetPowerPlanRequested?.Invoke();
        private void BtnRemoveSelectedStartup_Click(object sender, RoutedEventArgs e) => RemoveSelectedStartupRequested?.Invoke(_startupList);
    }
}
