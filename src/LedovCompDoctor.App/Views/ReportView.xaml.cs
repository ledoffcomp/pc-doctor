using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using LedovCompDoctor.App.Models;
using LedovCompDoctor.App.Services;

namespace LedovCompDoctor.App.Views
{
    public partial class ReportView : UserControl
    {
        private readonly ReportService _reportService = new();
        private SystemSnapshot? _snapshot;
        private string? _lastGeneratedPath;

        public ReportView()
        {
            InitializeComponent();
        }

        public void BindSnapshot(SystemSnapshot snapshot)
        {
            _snapshot = snapshot;
            Dispatcher.Invoke(() =>
            {
                TxtPreviewSubtitle.Text = $"Дата: {DateTime.Now:dd.MM.yyyy HH:mm} | Заказ: {TxtOrderNumber.Text}";
                TxtPreviewSpecs.Text = $"{snapshot.Hardware.CpuName}\nRAM: {snapshot.Hardware.TotalRamGB:F1} ГБ\nОС: {snapshot.Os.Caption} (Build {snapshot.Os.BuildNumber})";
                TxtPreviewTotal.Text = $"ИТОГО К ОПЛАТЕ: {TxtTotalPrice.Text} ₽";
            });
        }

        private async void BtnExportHtml_Click(object sender, RoutedEventArgs e)
        {
            if (_snapshot == null)
            {
                MessageBox.Show("Сначала выполните аудит системы на шаге F1.", "Предупреждение", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            decimal.TryParse(TxtTotalPrice.Text, out decimal price);
            var options = new ReportService.ActReportOptions
            {
                ClientName = TxtClientName.Text,
                EngineerName = TxtEngineerName.Text,
                OrderNumber = TxtOrderNumber.Text,
                TotalPrice = price > 0 ? price : 3500,
                IncludeBeforeAfter = ChkBeforeAfter.IsChecked == true,
                IncludeThreats = ChkThreats.IsChecked == true,
                IncludeSmart = ChkSmart.IsChecked == true,
                IncludeCleanedSpace = ChkCleaned.IsChecked == true,
                IncludeInvoice = ChkInvoice.IsChecked == true
            };

            _lastGeneratedPath = await _reportService.GenerateClientActHtmlAsync(_snapshot, options);
            MessageBox.Show($"Акт успешно сохранен:\n{_lastGeneratedPath}", "Отчет сформирован", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnOpenInBrowser_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_lastGeneratedPath) || !File.Exists(_lastGeneratedPath))
            {
                BtnExportHtml_Click(sender, e);
            }

            if (!string.IsNullOrWhiteSpace(_lastGeneratedPath) && File.Exists(_lastGeneratedPath))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = _lastGeneratedPath,
                    UseShellExecute = true
                });
            }
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e) => BtnOpenInBrowser_Click(sender, e);
    }
}
