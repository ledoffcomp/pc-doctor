using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using LedovCompDoctor.App.Models;

namespace LedovCompDoctor.App.Services
{
    public class PromptBuilder
    {
        public static string BuildSystemPrompt(SystemSnapshot snapshot, PromptProfile profile = PromptProfile.General)
        {
            return BuildPrompt(snapshot);
        }

        public static string BuildPrompt(SystemSnapshot snapshot)
        {
            var compactSnapshot = CreateCompactData(snapshot);

            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
            };

            string jsonSnapshot = JsonSerializer.Serialize(compactSnapshot, options);

            var sb = new StringBuilder();
            sb.AppendLine("Ты — ведущий эксперт по ремонту, оптимизации и безопасности Windows (LEDOVCOMP PC Doctor).");
            sb.AppendLine("Ниже предоставлен структурированный аппаратный и программный снимок состояния компьютера (System Snapshot).");
            sb.AppendLine();
            sb.AppendLine("ТВОЯ ЗАДАЧА:");
            sb.AppendLine("1. Проанализировать снимок ПК: выявить вирусы, вредоносные скрипты, майнеры, adware, мусорную автозагрузку, износ дисков, перегрев, проблемы с TRIM/дефрагментацией, ошибки драйверов и сбои в журнале событий.");
            sb.AppendLine("2. Сформировать план лечения и оптимизации. План должен содержать ТОЛЬКО разрешённые действия из БЕЛОГО СПИСКА (Whitelist). Любые другие действия строго запрещены!");
            sb.AppendLine("3. Выдать ответ СТРОГО в одном JSON-блоке без каких-либо вводных слов или пояснений вне JSON.");
            sb.AppendLine();
            sb.AppendLine("БЕЛЫЙ СПИСОК РАЗРЕШЁННЫХ ДЕЙСТВИЙ (action_type):");
            sb.AppendLine("• quarantine_file — перемещение вредоносного/подозрительного файла в безопасный карантин C:\\LedovComp_Quarantine (target: полный путь к файлу).");
            sb.AppendLine("• remove_startup_entry — удаление подозрительного или ненужного элемента из автозагрузки (target: имя ключа/записи).");
            sb.AppendLine("• disable_scheduled_task — отключение стороннего подозрительного или телеметрического задания планировщика (target: имя или путь задачи).");
            sb.AppendLine("• disable_service — остановка и перевод службы в Disabled (target: системное имя службы, e.g. 'DiagTrack'). Внимание: не отключать жизненно важные службы Windows!");
            sb.AppendLine("• clean_hosts_file — резервное копирование и сброс файла hosts до чистого стандартного вида Windows (target: 'C:\\Windows\\System32\\drivers\\etc\\hosts').");
            sb.AppendLine("• run_adwcleaner_clean — запуск глубокого лечения через AdwCleaner CLI (target: 'adwcleaner').");
            sb.AppendLine("• run_defender_quick_scan — запуск быстрого антивирусного сканирования через MpCmdRun (target: 'quick_scan').");
            sb.AppendLine("• optimize_disk — вызов команды TRIM для SSD или дефрагментации для HDD (target: буква диска, e.g. 'C').");
            sb.AppendLine("• clean_temp_files — безопасная очистка временных файлов (%TEMP%, Windows\\Temp, Корзина, кэш SoftwareDistribution) (target: 'all').");
            sb.AppendLine("• repair_system_files — проверка и восстановление целостности системных файлов (DISM /RestoreHealth + SFC /scannow) (target: 'dism_sfc').");
            sb.AppendLine("• set_power_plan — переключение схемы питания на 'Высокая производительность' или 'Сбалансированная' (target: 'High Performance' или 'Balanced').");
            sb.AppendLine("• update_drivers_wu — поиск и установка драйверов через службу Windows Update (target: 'all').");
            sb.AppendLine("• winget_install_or_upgrade — тихое обновление или установка программы через Winget (target: точный Package ID, e.g. '7zip.7zip', 'Google.Chrome').");
            sb.AppendLine("• restart_print_spooler — очистка зависшей очереди печати и перезапуск диспетчера очереди печати Spooler (target: 'spooler').");
            sb.AppendLine();
            sb.AppendLine("ГРАДАЦИЯ РИСКА (risk):");
            sb.AppendLine("• low: безопасные профилактические операции (TRIM, очистка TEMP, DISM/SFC, Defender scan).");
            sb.AppendLine("• medium: отключение некритичных служб, удаление сомнительной автозагрузки, карантин подозрительного файла.");
            sb.AppendLine("• high: карантин файлов системных расширений, отключение потенциально нужных пользователю фоновых служб (мастер должен подтвердить вручную).");
            sb.AppendLine();
            sb.AppendLine("ФОРМАТ ОТВЕТА (СТРОГО ОДИН ВАЛИДНЫЙ JSON-ОБЪЕКТ):");
            sb.AppendLine("```json");
            sb.AppendLine("{");
            sb.AppendLine("  \"summary\": \"Краткое резюме состояния ПК для мастера и клиента (2-4 предложения).\",");
            sb.AppendLine("  \"critical_alerts\": [");
            sb.AppendLine("    \"Критическое предупреждение (например, перегрев, износ диска или майнер)\"");
            sb.AppendLine("  ],");
            sb.AppendLine("  \"actions\": [");
            sb.AppendLine("    {");
            sb.AppendLine("      \"id\": 1,");
            sb.AppendLine("      \"action_type\": \"quarantine_file\",");
            sb.AppendLine("      \"target\": \"C:\\\\Users\\\\...\\\\malware.exe\",");
            sb.AppendLine("      \"risk\": \"medium\",");
            sb.AppendLine("      \"reason\": \"Понятное обоснование на русском языке, почему необходимо это действие.\"");
            sb.AppendLine("    }");
            sb.AppendLine("  ],");
            sb.AppendLine("  \"client_recommendations\": [");
            sb.AppendLine("    \"Советы и рекомендации для владельца ПК (профилактическая чистка от пыли, апгрейд памяти, замена HDD на SSD).\"");
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("--- ВХОДНЫЕ ДАННЫЕ ДИАГНОСТИКИ (SYSTEM SNAPSHOT JSON) ---");
            sb.AppendLine(jsonSnapshot);

            return sb.ToString();
        }

        private static object CreateCompactData(SystemSnapshot s)
        {
            return new
            {
                os = new
                {
                    name = s.Os.OsName,
                    version = s.Os.Version,
                    build = s.Os.BuildNumber,
                    display_version = s.Os.DisplayVersion,
                    arch = s.Os.Architecture,
                    uptime_hours = s.Os.UptimeHours,
                    motherboard = $"{s.Os.MotherboardManufacturer} {s.Os.MotherboardModel}".Trim(),
                    bios = s.Os.BiosVersion
                },
                hardware = new
                {
                    cpu = new
                    {
                        model = s.Hardware.Cpu.Name,
                        cores = s.Hardware.Cpu.NumberOfCores,
                        threads = s.Hardware.Cpu.NumberOfLogicalProcessors,
                        load_pct = s.Hardware.Cpu.CurrentLoadPercent,
                        temp_c = s.Hardware.Cpu.TemperatureCelsius
                    },
                    ram = new
                    {
                        total_gb = s.Hardware.Ram.TotalGigabytes,
                        used_gb = s.Hardware.Ram.UsedGigabytes,
                        load_pct = s.Hardware.Ram.MemoryLoadPercent,
                        modules = s.Hardware.Ram.Sticks.Select(st => $"{st.CapacityGB}GB {st.SpeedMHz}MHz ({st.Manufacturer})").ToList()
                    }
                },
                disks = new
                {
                    volumes = s.Disks.Volumes.Select(v => new
                    {
                        letter = v.DriveLetter,
                        label = v.VolumeLabel,
                        fs = v.FileSystem,
                        total_gb = v.TotalGigabytes,
                        free_gb = v.FreeGigabytes,
                        free_pct = v.FreePercent,
                        is_sys = v.IsSystem
                    }).ToList(),
                    physical = s.Disks.PhysicalDrives.Select(p => new
                    {
                        model = p.Model,
                        type = p.MediaType,
                        size_gb = p.SizeGigabytes,
                        health = p.HealthStatus,
                        predict_failure = p.PredictFailure,
                        bus = p.BusType
                    }).ToList(),
                    trim_status = s.Disks.TrimStatus
                },
                security = new
                {
                    defender = new
                    {
                        active = s.Security.Defender.IsActive,
                        rtp = s.Security.Defender.RealTimeProtectionEnabled,
                        av = s.Security.Defender.AntivirusEnabled,
                        signature = s.Security.Defender.SignatureVersion
                    },
                    suspicious_files = s.Security.SuspiciousFiles.Take(15).Select(f => new
                    {
                        path = f.FilePath,
                        size_kb = Math.Round(f.FileSizeBytes / 1024.0, 1),
                        reason = f.Reason
                    }).ToList(),
                    startup_items = s.Security.StartupItems.Take(25).Select(i => new
                    {
                        name = i.Name,
                        command = i.Command,
                        location = i.Location,
                        suspicious = i.IsSuspicious
                    }).ToList(),
                    tasks = s.Security.NonMicrosoftTasks.Take(15).Select(t => new
                    {
                        name = t.Name,
                        author = t.Author,
                        action = t.ActionExecutable
                    }).ToList(),
                    auto_services = s.Security.NonMicrosoftAutoServices.Take(20).Select(svc => new
                    {
                        name = svc.Name,
                        display = svc.DisplayName,
                        path = svc.PathName
                    }).ToList(),
                    hosts = s.Security.HostsEntries.Take(10).ToList(),
                    proxy = s.Security.Proxy.ProxyEnabled ? $"{s.Security.Proxy.ProxyServer} (Auto: {s.Security.Proxy.AutoConfigUrl})" : "Disabled",
                    browser_extensions = s.Security.BrowserExtensions.Take(20).Select(e => $"{e.Browser}: {e.Name} ({e.Version})").ToList(),
                    adwcleaner = s.Security.AdwCleanerFindings.Take(15).ToList()
                },
                devices = new
                {
                    problem_devices = s.Devices.ProblemDevices.Select(d => new
                    {
                        device = d.DeviceName,
                        code = d.ErrorCode,
                        status = d.StatusDescription
                    }).ToList(),
                    key_drivers = s.Devices.KeyDrivers.Select(kd => new
                    {
                        category = kd.Category,
                        name = kd.DeviceName,
                        version = kd.DriverVersion,
                        date = kd.DriverDate
                    }).ToList()
                },
                performance = new
                {
                    top_ram_processes = s.Performance.TopProcessesRam.Take(8).Select(p => $"{p.Name} ({p.WorkingSetMB} MB)").ToList(),
                    power_plan = s.Performance.ActivePowerPlan,
                    temp_files_mb = s.Performance.TempFiles.TotalTempMB,
                    recent_errors = s.Performance.RecentCriticalErrors.Take(15).Select(e => new
                    {
                        log = e.LogName,
                        source = e.Source,
                        event_id = e.EventId,
                        message = e.Message
                    }).ToList(),
                    network = new
                    {
                        ip = s.Performance.Network.Ipv4Address,
                        gateway = s.Performance.Network.DefaultGateway,
                        dns = s.Performance.Network.DnsServers,
                        ping_gw_ms = s.Performance.Network.PingGatewayMs,
                        ping_google_ms = s.Performance.Network.PingPublicDnsMs,
                        ping_cf_ms = s.Performance.Network.PingCloudflareMs
                    }
                }
            };
        }

        public static (int CharCount, int EstimatedTokens, double SizeKB) GetPromptSizeInfo(string promptText)
        {
            if (string.IsNullOrEmpty(promptText))
                return (0, 0, 0);

            int charCount = promptText.Length;
            // Approximate token count: ~3.5 chars per token for Russian/English mix + JSON
            int estimatedTokens = (int)Math.Ceiling(charCount / 3.5);
            double sizeKB = Math.Round(Encoding.UTF8.GetByteCount(promptText) / 1024.0, 1);

            return (charCount, estimatedTokens, sizeKB);
        }
    }
}
