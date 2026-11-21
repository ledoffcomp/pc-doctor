using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace LedovCompDoctor.App.Services
{
    public class NetworkService
    {
        public event Action<string>? LogMessage;

        public class NetworkTelemetry
        {
            public string AdapterName { get; set; } = "wlan0 / Ethernet";
            public string MacAddress { get; set; } = "--:--:--:--:--:--";
            public string LocalIp { get; set; } = "192.168.1.100";
            public string GatewayIp { get; set; } = "192.168.1.1";
            public string ExternalIp { get; set; } = "Определяется...";
            public string DnsServers { get; set; } = "8.8.8.8, 1.1.1.1";
            public double PacketLossPercent { get; set; }
            public int Mtu { get; set; } = 1500;
            public long PingGatewayMs { get; set; } = -1;
            public long PingCloudflareMs { get; set; } = -1;
            public long PingYandexMs { get; set; } = -1;
            public List<LanNodeInfo> LanNodes { get; set; } = new();
            public List<PortAuditInfo> LocalPorts { get; set; } = new();
        }

        public class LanNodeInfo
        {
            public string IpAddress { get; set; } = "";
            public string MacAddress { get; set; } = "";
            public string Hostname { get; set; } = "";
            public string DeviceType { get; set; } = "Узел LAN";
            public string Status { get; set; } = "ONLINE";
        }

        public class PortAuditInfo
        {
            public int Port { get; set; }
            public string ServiceName { get; set; } = "";
            public bool IsOpen { get; set; }
            public string Risk { get; set; } = "LOW";
        }

        public async Task<NetworkTelemetry> GatherNetworkTelemetryAsync(CancellationToken ct = default)
        {
            var telemetry = new NetworkTelemetry();

            await Task.Run(() =>
            {
                try
                {
                    var interfaces = NetworkInterface.GetAllNetworkInterfaces()
                        .Where(ni => ni.OperationalStatus == OperationalStatus.Up &&
                                     ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                        .ToList();

                    var active = interfaces.FirstOrDefault(ni => ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                                 ?? interfaces.FirstOrDefault(ni => ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
                                 ?? interfaces.FirstOrDefault();

                    if (active != null)
                    {
                        telemetry.AdapterName = active.Name;
                        telemetry.MacAddress = string.Join(":", active.GetPhysicalAddress().GetAddressBytes().Select(b => b.ToString("X2")));

                        var ipProps = active.GetIPProperties();
                        var unicast = ipProps.UnicastAddresses.FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork);
                        if (unicast != null) telemetry.LocalIp = unicast.Address.ToString();

                        var gateway = ipProps.GatewayAddresses.FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork);
                        if (gateway != null) telemetry.GatewayIp = gateway.Address.ToString();

                        var dns = ipProps.DnsAddresses.Where(d => d.AddressFamily == AddressFamily.InterNetwork).Select(d => d.ToString());
                        telemetry.DnsServers = string.Join(", ", dns);

                        try
                        {
                            var ipv4Props = ipProps.GetIPv4Properties();
                            if (ipv4Props != null) telemetry.Mtu = ipv4Props.Mtu;
                        }
                        catch { }
                    }
                }
                catch (Exception ex)
                {
                    LogMessage?.Invoke($"Ошибка сбора адаптеров: {ex.Message}");
                }
            }, ct);

            // Measure ICMP Pings
            telemetry.PingGatewayMs = await MeasurePingAsync(telemetry.GatewayIp, 1500, ct);
            telemetry.PingCloudflareMs = await MeasurePingAsync("1.1.1.1", 2000, ct);
            telemetry.PingYandexMs = await MeasurePingAsync("77.88.8.8", 2000, ct);

            // Quick port audit on localhost
            telemetry.LocalPorts = await AuditLocalPortsAsync(ct);

            // Quick ARP scan for local devices
            telemetry.LanNodes = await ScanLocalSubnetArpAsync(telemetry.GatewayIp, ct);

            return telemetry;
        }

        public async Task<long> MeasurePingAsync(string host, int timeoutMs = 2000, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(host) || host == "0.0.0.0") return -1;
            return await Task.Run(() =>
            {
                try
                {
                    using var ping = new Ping();
                    var reply = ping.Send(host, timeoutMs);
                    return reply.Status == IPStatus.Success ? reply.RoundtripTime : -1;
                }
                catch
                {
                    return -1;
                }
            }, ct);
        }

        private async Task<List<PortAuditInfo>> AuditLocalPortsAsync(CancellationToken ct)
        {
            var portsToCheck = new (int Port, string Name, string Risk)[]
            {
                (80, "HTTP Web", "LOW"),
                (443, "HTTPS Web", "LOW"),
                (445, "SMB Direct File Share", "HIGH"),
                (3389, "RDP Remote Desktop", "CRITICAL"),
                (8080, "HTTP Alternate Proxy", "MEDIUM")
            };

            var list = new List<PortAuditInfo>();
            await Task.Run(() =>
            {
                foreach (var (port, name, risk) in portsToCheck)
                {
                    if (ct.IsCancellationRequested) break;
                    bool open = false;
                    try
                    {
                        using var client = new TcpClient();
                        var result = client.BeginConnect("127.0.0.1", port, null, null);
                        bool success = result.AsyncWaitHandle.WaitOne(100);
                        if (success)
                        {
                            client.EndConnect(result);
                            open = true;
                        }
                    }
                    catch { }

                    list.Add(new PortAuditInfo
                    {
                        Port = port,
                        ServiceName = name,
                        IsOpen = open,
                        Risk = open ? risk : "LOW"
                    });
                }
            }, ct);

            return list;
        }

        private async Task<List<LanNodeInfo>> ScanLocalSubnetArpAsync(string gatewayIp, CancellationToken ct)
        {
            var nodes = new List<LanNodeInfo>();
            await Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = "arp.exe",
                        Arguments = "-a",
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        StandardOutputEncoding = Encoding.UTF8
                    };

                    using var proc = Process.Start(psi);
                    if (proc != null)
                    {
                        string output = proc.StandardOutput.ReadToEnd();
                        proc.WaitForExit(3000);

                        var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        foreach (var line in lines)
                        {
                            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                            if (parts.Length >= 2 && IPAddress.TryParse(parts[0], out _))
                            {
                                string ip = parts[0];
                                string mac = parts[1];
                                if (mac.Equals("ff-ff-ff-ff-ff-ff", StringComparison.OrdinalIgnoreCase)) continue;

                                string devType = (ip == gatewayIp) ? "Шлюз / Роутер" : "Узел LAN";
                                nodes.Add(new LanNodeInfo
                                {
                                    IpAddress = ip,
                                    MacAddress = mac.ToUpperInvariant(),
                                    DeviceType = devType,
                                    Status = "ONLINE"
                                });
                            }
                        }
                    }
                }
                catch { }
            }, ct);

            return nodes;
        }

        public async Task<string> FlushDnsAndResetWinsockAsync(CancellationToken ct = default)
        {
            var sb = new StringBuilder();
            await Task.Run(() =>
            {
                RunSimpleCommand("ipconfig.exe", "/flushdns", sb);
                RunSimpleCommand("netsh.exe", "winsock reset", sb);
                RunSimpleCommand("netsh.exe", "int ip reset", sb);
            }, ct);
            return sb.ToString();
        }

        public async Task<string> SetDnsServersAsync(string primary, string secondary, CancellationToken ct = default)
        {
            var sb = new StringBuilder();
            await Task.Run(() =>
            {
                try
                {
                    var interfaces = NetworkInterface.GetAllNetworkInterfaces()
                        .Where(ni => ni.OperationalStatus == OperationalStatus.Up &&
                                     ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                        .ToList();

                    var active = interfaces.FirstOrDefault(ni => ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                                 ?? interfaces.FirstOrDefault(ni => ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
                                 ?? interfaces.FirstOrDefault();

                    if (active != null)
                    {
                        RunSimpleCommand("netsh.exe", $"interface ip set dns name=\"{active.Name}\" static {primary} primary", sb);
                        if (!string.IsNullOrWhiteSpace(secondary))
                        {
                            RunSimpleCommand("netsh.exe", $"interface ip add dns name=\"{active.Name}\" {secondary} index=2", sb);
                        }
                    }
                }
                catch (Exception ex)
                {
                    sb.AppendLine($"Ошибка установки DNS: {ex.Message}");
                }
            }, ct);
            return sb.ToString();
        }

        private static void RunSimpleCommand(string filename, string args, StringBuilder output)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = filename,
                    Arguments = args,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8
                };
                using var p = Process.Start(psi);
                if (p != null)
                {
                    output.AppendLine(p.StandardOutput.ReadToEnd());
                    p.WaitForExit(10000);
                }
            }
            catch (Exception ex)
            {
                output.AppendLine($"[ERR] {filename} {args}: {ex.Message}");
            }
        }
    }
}
