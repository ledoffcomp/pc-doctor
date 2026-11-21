using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LedovCompDoctor.App.Models;
using LedovCompDoctor.App.Services;

namespace LedovCompDoctor.App.Views
{
    public partial class HardwareDriversView : UserControl
    {
        public event Action? BackupDriversRequested;
        public event Action? UpdateAllDriversRequested;
        public event Action? CpuStressRequested;

        private readonly DriverHardwareService _driverService = new();
        private readonly List<DriverItemInfo> _allDrivers = new();
        private readonly ObservableCollection<DriverItemInfo> _filteredDrivers = new();

        public HardwareDriversView()
        {
            InitializeComponent();
            GridDrivers.ItemsSource = _filteredDrivers;
        }

        public void BindSnapshot(SystemSnapshot snapshot)
        {
            Dispatcher.Invoke(() =>
            {
                TxtCpuModel.Text = snapshot.Hardware.CpuName;
                TxtCpuTemp.Text = snapshot.Hardware.CpuTemperatureC > 0
                    ? $"{snapshot.Hardware.CpuTemperatureC:F0} °C"
                    : "WMI ACPI OK";
                TxtRamTotal.Text = $"{snapshot.Hardware.TotalRamGB:F1} ГБ Всего";
                TxtRamFree.Text = $"Свободно: {snapshot.Hardware.AvailableRamGB:F1} ГБ";

                double usedRamPct = snapshot.Hardware.TotalRamGB > 0
                    ? ((snapshot.Hardware.TotalRamGB - snapshot.Hardware.AvailableRamGB) / snapshot.Hardware.TotalRamGB) * 100.0
                    : 40.0;
                BarRamUsage.Value = usedRamPct;

                if (snapshot.Battery.HasBattery)
                {
                    TxtBatteryStatus.Text = $"АКБ: {snapshot.Battery.ChargePercent}% ({snapshot.Battery.Status})";
                    TxtBatteryWear.Text = snapshot.Battery.WearLevelPercent.HasValue
                        ? $"Износ: {snapshot.Battery.WearLevelPercent.Value:F1}%"
                        : "Износ: Н/Д";
                    BarBattery.Value = snapshot.Battery.ChargePercent;
                }
                else
                {
                    TxtBatteryStatus.Text = "Стационарный ПК / Сеть AC";
                    TxtBatteryWear.Text = "Батарея отсутствует";
                    BarBattery.Value = 100;
                }

                TxtMotherboard.Text = $"{snapshot.Hardware.MotherboardManufacturer} {snapshot.Hardware.MotherboardProduct}";
                TxtBiosVersion.Text = $"BIOS: {snapshot.Hardware.BiosVersion}";

                GridSmart.ItemsSource = snapshot.Disks.SmartHealth;
            });

            _ = LoadDriversAsync();
        }

        private async Task LoadDriversAsync()
        {
            var drivers = await _driverService.ScanDriversAsync();
            Dispatcher.Invoke(() =>
            {
                _allDrivers.Clear();
                _allDrivers.AddRange(drivers);
                ApplyFilter();
            });
        }

        private void ApplyFilter()
        {
            string filter = TxtDriverFilter.Text?.Trim().ToLowerInvariant() ?? "";
            _filteredDrivers.Clear();

            var matches = string.IsNullOrWhiteSpace(filter)
                ? _allDrivers
                : _allDrivers.Where(d => d.DeviceName.ToLowerInvariant().Contains(filter) ||
                                         d.Manufacturer.ToLowerInvariant().Contains(filter) ||
                                         d.Category.ToLowerInvariant().Contains(filter));

            foreach (var item in matches)
            {
                _filteredDrivers.Add(item);
            }
        }

        private void TxtDriverFilter_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();
        private void BtnBackupDrivers_Click(object sender, RoutedEventArgs e) => BackupDriversRequested?.Invoke();
        private void BtnUpdateAllDrivers_Click(object sender, RoutedEventArgs e) => UpdateAllDriversRequested?.Invoke();
        private void BtnCpuStress_Click(object sender, RoutedEventArgs e) => CpuStressRequested?.Invoke();
    }
}
