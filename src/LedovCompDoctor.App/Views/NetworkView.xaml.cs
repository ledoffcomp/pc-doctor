using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using LedovCompDoctor.App.Models;
using LedovCompDoctor.App.Services;

namespace LedovCompDoctor.App.Views
{
    public partial class NetworkView : UserControl
    {
        public event Action? ResetNetworkStackRequested;
        public event Action? ComplexNetTestRequested;
        public event Action<string, string>? SetDnsRequested;
        public event Action? FlushDnsRequested;
        public event Action? RestartSpoolerRequested;

        private readonly NetworkService _networkService = new();

        public NetworkView()
        {
            InitializeComponent();
        }

        public void BindSnapshot(SystemSnapshot snapshot)
        {
            _ = RefreshNetworkDataAsync();
        }

        public async Task RefreshNetworkDataAsync()
        {
            var telemetry = await _networkService.GatherNetworkTelemetryAsync();
            Dispatcher.Invoke(() =>
            {
                TxtAdapterHeader.Text = $" | Адаптер: {telemetry.AdapterName}";
                TxtGatewayIp.Text = telemetry.GatewayIp;
                TxtGatewayPing.Text = telemetry.PingGatewayMs >= 0 ? $"Пинг: {telemetry.PingGatewayMs} мс" : "Шлюз не ответил";

                TxtCloudflarePing.Text = telemetry.PingCloudflareMs >= 0 ? $"Пинг: {telemetry.PingCloudflareMs} мс" : "Таймаут";
                TxtYandexPing.Text = telemetry.PingYandexMs >= 0 ? $"Пинг: {telemetry.PingYandexMs} мс" : "Таймаут";

                TxtMacAddress.Text = telemetry.MacAddress;
                TxtMtu.Text = $"MTU: {telemetry.Mtu}";
                TxtCurrentDns.Text = string.IsNullOrWhiteSpace(telemetry.DnsServers) ? "Получение по DHCP" : telemetry.DnsServers;

                GridPorts.ItemsSource = telemetry.LocalPorts;
                GridLanNodes.ItemsSource = telemetry.LanNodes;
            });
        }

        private void BtnResetNetworkStack_Click(object sender, RoutedEventArgs e) => ResetNetworkStackRequested?.Invoke();
        private void BtnComplexNetTest_Click(object sender, RoutedEventArgs e)
        {
            ComplexNetTestRequested?.Invoke();
            _ = RefreshNetworkDataAsync();
        }
        private void BtnSetCloudflareDns_Click(object sender, RoutedEventArgs e) => SetDnsRequested?.Invoke("1.1.1.1", "1.0.0.1");
        private void BtnSetGoogleDns_Click(object sender, RoutedEventArgs e) => SetDnsRequested?.Invoke("8.8.8.8", "8.8.4.4");
        private void BtnSetQuad9Dns_Click(object sender, RoutedEventArgs e) => SetDnsRequested?.Invoke("9.9.9.9", "149.112.112.112");
        private void BtnFlushDns_Click(object sender, RoutedEventArgs e) => FlushDnsRequested?.Invoke();
        private void BtnRestartSpooler_Click(object sender, RoutedEventArgs e) => RestartSpoolerRequested?.Invoke();
        private void BtnPingCloudflare_Click(object sender, RoutedEventArgs e) => _ = RefreshNetworkDataAsync();
    }
}
