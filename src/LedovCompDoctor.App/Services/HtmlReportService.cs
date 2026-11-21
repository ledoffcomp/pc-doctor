using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using LedovCompDoctor.App.Models;

namespace LedovCompDoctor.App.Services
{
    public class HtmlReportService
    {
        public static string GenerateReport(
            SystemSnapshot snapshot,
            AiActionPlan? plan,
            List<AiAction> executedActions,
            string? technicianName = null)
        {
            technicianName ??= "Сервисный инженер LEDOVCOMP";
            string dateStr = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
            string pcName = string.IsNullOrWhiteSpace(snapshot.Os.ComputerName) ? Environment.MachineName : snapshot.Os.ComputerName;

            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"ru\">");
            sb.AppendLine("<head>");
            sb.AppendLine("    <meta charset=\"UTF-8\">");
            sb.AppendLine("    <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
            sb.AppendLine($"    <title>LEDOVCOMP — Отчёт о диагностике ПК {WebUtility.HtmlEncode(pcName)}</title>");
            sb.AppendLine("    <style>");
            sb.AppendLine(@"
        :root {
            --bg-color: #0b111e;
            --card-bg: #151f32;
            --card-border: #233352;
            --primary: #3b82f6;
            --primary-hover: #2563eb;
            --accent: #06b6d4;
            --text-main: #f1f5f9;
            --text-muted: #94a3b8;
            --success: #10b981;
            --warning: #f59e0b;
            --danger: #ef4444;
            --badge-bg: #1e293b;
        }
        * { box-sizing: border-box; margin: 0; padding: 0; font-family: 'Segoe UI', -apple-system, BlinkMacSystemFont, Roboto, sans-serif; }
        body { background-color: var(--bg-color); color: var(--text-main); line-height: 1.6; padding: 30px 15px; }
        .container { max-width: 1050px; margin: 0 auto; }
        .header { background: linear-gradient(135deg, #1e293b 0%, #0f172a 100%); border: 1px solid var(--card-border); border-radius: 16px; padding: 30px; margin-bottom: 24px; box-shadow: 0 10px 25px rgba(0,0,0,0.3); display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 20px; }
        .brand-title { font-size: 26px; font-weight: 800; color: #60a5fa; letter-spacing: 1px; display: flex; align-items: center; gap: 10px; }
        .brand-badge { background: #1e3a8a; color: #93c5fd; font-size: 12px; padding: 4px 10px; border-radius: 20px; font-weight: 600; text-transform: uppercase; }
        .header-meta { font-size: 14px; color: var(--text-muted); text-align: right; }
        .grid-2 { display: grid; grid-template-columns: repeat(auto-fit, minmax(480px, 1fr)); gap: 20px; margin-bottom: 24px; }
        .card { background-color: var(--card-bg); border: 1px solid var(--card-border); border-radius: 14px; padding: 22px; box-shadow: 0 4px 12px rgba(0,0,0,0.15); }
        .card-header { font-size: 18px; font-weight: 700; color: #e2e8f0; margin-bottom: 16px; padding-bottom: 10px; border-bottom: 1px solid var(--card-border); display: flex; align-items: center; gap: 8px; }
        .data-row { display: flex; justify-content: space-between; padding: 7px 0; border-bottom: 1px dashed rgba(255,255,255,0.06); font-size: 14px; }
        .data-label { color: var(--text-muted); }
        .data-value { font-weight: 600; text-align: right; }
        .badge { display: inline-block; padding: 3px 8px; border-radius: 6px; font-size: 12px; font-weight: 600; }
        .badge-success { background: rgba(16, 185, 129, 0.2); color: #34d399; border: 1px solid rgba(16, 185, 129, 0.4); }
        .badge-warning { background: rgba(245, 158, 11, 0.2); color: #fbbf24; border: 1px solid rgba(245, 158, 11, 0.4); }
        .badge-danger { background: rgba(239, 68, 68, 0.2); color: #f87171; border: 1px solid rgba(239, 68, 68, 0.4); }
        .badge-info { background: rgba(59, 130, 246, 0.2); color: #93c5fd; border: 1px solid rgba(59, 130, 246, 0.4); }
        .table-custom { width: 100%; border-collapse: collapse; margin-top: 10px; font-size: 13px; }
        .table-custom th { text-align: left; padding: 10px 12px; background: #1e293b; color: var(--text-muted); font-weight: 600; border-radius: 6px; }
        .table-custom td { padding: 10px 12px; border-bottom: 1px solid rgba(255,255,255,0.06); }
        .alert-box { background: rgba(239, 68, 68, 0.12); border-left: 4px solid var(--danger); padding: 12px 16px; border-radius: 6px; margin-bottom: 12px; font-size: 14px; }
        .summary-box { background: rgba(59, 130, 246, 0.12); border-left: 4px solid var(--primary); padding: 14px 18px; border-radius: 8px; margin-bottom: 20px; font-size: 15px; color: #bfdbfe; }
        .rec-item { display: flex; align-items: flex-start; gap: 10px; margin-bottom: 10px; font-size: 14px; }
        .rec-dot { color: var(--accent); font-size: 18px; line-height: 1; }
        .footer { text-align: center; color: var(--text-muted); font-size: 13px; margin-top: 35px; padding-top: 20px; border-top: 1px solid var(--card-border); }
        @media print { body { background: #fff; color: #111; } .card, .header { border: 1px solid #ccc; box-shadow: none; background: #fff; } .brand-title { color: #000; } }
            ");
            sb.AppendLine("    </style>");
            sb.AppendLine("</head>");
            sb.AppendLine("<body>");
            sb.AppendLine("    <div class=\"container\">");

            // Header
            sb.AppendLine("        <header class=\"header\">");
            sb.AppendLine("            <div>");
            sb.AppendLine("                <div class=\"brand-title\">");
            sb.AppendLine("                    <span>LEDOVCOMP</span>");
            sb.AppendLine("                    <span class=\"brand-badge\">PC Doctor Pro</span>");
            sb.AppendLine("                </div>");
            sb.AppendLine("                <p style=\"color: var(--text-muted); font-size: 14px; margin-top: 4px;\">Отчёт о выездной диагностике, лечении и оптимизации ПК</p>");
            sb.AppendLine("            </div>");
            sb.AppendLine("            <div class=\"header-meta\">");
            sb.AppendLine($"                <div><strong>ПК:</strong> {WebUtility.HtmlEncode(pcName)} ({WebUtility.HtmlEncode(snapshot.Os.CurrentUser)})</div>");
            sb.AppendLine($"                <div><strong>Дата:</strong> {dateStr}</div>");
            sb.AppendLine($"                <div><strong>Инженер:</strong> {WebUtility.HtmlEncode(technicianName)}</div>");
            sb.AppendLine("            </div>");
            sb.AppendLine("        </header>");

            // AI Summary
            if (plan != null && !string.IsNullOrWhiteSpace(plan.Summary))
            {
                sb.AppendLine("        <div class=\"summary-box\">");
                sb.AppendLine($"            <strong>Заключение диагностики:</strong> {WebUtility.HtmlEncode(plan.Summary)}");
                sb.AppendLine("        </div>");
            }

            // Critical alerts if any
            if (plan != null && plan.CriticalAlerts.Count > 0)
            {
                foreach (var alert in plan.CriticalAlerts)
                {
                    sb.AppendLine($"        <div class=\"alert-box\">⚠️ <strong>Критическое предупреждение:</strong> {WebUtility.HtmlEncode(alert)}</div>");
                }
            }

            // Grid: Specs & Storage
            sb.AppendLine("        <div class=\"grid-2\">");

            // Card 1: Configuration
            sb.AppendLine("            <div class=\"card\">");
            sb.AppendLine("                <div class=\"card-header\">💻 Спецификация оборудования</div>");
            sb.AppendLine($"                <div class=\"data-row\"><span class=\"data-label\">ОС:</span><span class=\"data-value\">{WebUtility.HtmlEncode(snapshot.Os.OsName)} {WebUtility.HtmlEncode(snapshot.Os.DisplayVersion)} ({snapshot.Os.Architecture})</span></div>");
            sb.AppendLine($"                <div class=\"data-row\"><span class=\"data-label\">Материнская плата:</span><span class=\"data-value\">{WebUtility.HtmlEncode(snapshot.Os.MotherboardManufacturer)} {WebUtility.HtmlEncode(snapshot.Os.MotherboardModel)}</span></div>");
            sb.AppendLine($"                <div class=\"data-row\"><span class=\"data-label\">Процессор (CPU):</span><span class=\"data-value\">{WebUtility.HtmlEncode(snapshot.Hardware.Cpu.Name)} ({snapshot.Hardware.Cpu.NumberOfCores}C / {snapshot.Hardware.Cpu.NumberOfLogicalProcessors}T)</span></div>");
            string cpuTempStr = snapshot.Hardware.Cpu.TemperatureCelsius.HasValue ? $"{snapshot.Hardware.Cpu.TemperatureCelsius.Value} °C" : "Датчик недоступен";
            sb.AppendLine($"                <div class=\"data-row\"><span class=\"data-label\">Температура CPU:</span><span class=\"data-value\">{cpuTempStr}</span></div>");
            sb.AppendLine($"                <div class=\"data-row\"><span class=\"data-label\">Память (RAM):</span><span class=\"data-value\">{snapshot.Hardware.Ram.TotalGigabytes} ГБ (Загрузка: {snapshot.Hardware.Ram.MemoryLoadPercent}%)</span></div>");
            sb.AppendLine($"                <div class=\"data-row\"><span class=\"data-label\">Время работы:</span><span class=\"data-value\">{WebUtility.HtmlEncode(snapshot.Os.Uptime)}</span></div>");
            sb.AppendLine($"                <div class=\"data-row\"><span class=\"data-label\">Антивирус Defender:</span><span class=\"data-value\"><span class=\"badge {(snapshot.Security.Defender.RealTimeProtectionEnabled ? "badge-success" : "badge-warning")}\">{(snapshot.Security.Defender.RealTimeProtectionEnabled ? "Активен" : "Отключен")}</span></span></div>");
            sb.AppendLine("            </div>");

            // Card 2: Disks & Health
            sb.AppendLine("            <div class=\"card\">");
            sb.AppendLine("                <div class=\"card-header\">💾 Накопители и статус S.M.A.R.T.</div>");
            foreach (var disk in snapshot.Disks.PhysicalDrives)
            {
                string badgeClass = disk.HealthStatus.Equals("Healthy", StringComparison.OrdinalIgnoreCase) && !disk.PredictFailure ? "badge-success" : "badge-danger";
                string healthLabel = disk.PredictFailure ? "СБОЙ S.M.A.R.T." : disk.HealthStatus;
                sb.AppendLine($"                <div class=\"data-row\"><span class=\"data-label\">{WebUtility.HtmlEncode(disk.Model)} ({disk.MediaType}, {disk.SizeGigabytes} ГБ):</span><span class=\"data-value\"><span class=\"badge {badgeClass}\">{healthLabel}</span></span></div>");
            }
            sb.AppendLine($"                <div class=\"data-row\"><span class=\"data-label\">Статус TRIM:</span><span class=\"data-value\" style=\"font-size:12px;\">{WebUtility.HtmlEncode(snapshot.Disks.TrimStatus)}</span></div>");
            sb.AppendLine("                <div style=\"margin-top:12px; font-weight:600; font-size:13px; color:var(--text-muted);\">Разделы:</div>");
            foreach (var vol in snapshot.Disks.Volumes)
            {
                string freeBadge = vol.FreePercent > 15 ? "badge-info" : "badge-danger";
                sb.AppendLine($"                <div class=\"data-row\"><span class=\"data-label\">Диск {vol.DriveLetter}: ({(vol.IsSystem ? "Системный" : vol.VolumeLabel)}):</span><span class=\"data-value\">{vol.FreeGigabytes} ГБ свободно из {vol.TotalGigabytes} ГБ <span class=\"badge {freeBadge}\">{vol.FreePercent}%</span></span></div>");
            }
            sb.AppendLine("            </div>");

            sb.AppendLine("        </div>"); // End grid-2

            // Section: БЫЛО (Найденные проблемы и угрозы)
            sb.AppendLine("        <div class=\"card\" style=\"margin-bottom: 24px;\">");
            sb.AppendLine("            <div class=\"card-header\">🔍 Состояние до лечения («БЫЛО»)</div>");

            sb.AppendLine("            <div style=\"display:grid; grid-template-columns: repeat(auto-fit, minmax(300px, 1fr)); gap: 15px; margin-bottom: 15px;\">");
            sb.AppendLine($"                <div class=\"card\" style=\"background:#101726;\"><strong>Подозрительные файлы:</strong> {snapshot.Security.SuspiciousFiles.Count} шт.</div>");
            sb.AppendLine($"                <div class=\"card\" style=\"background:#101726;\"><strong>Автозагрузка (сторонние):</strong> {snapshot.Security.StartupItems.Count} шт.</div>");
            sb.AppendLine($"                <div class=\"card\" style=\"background:#101726;\"><strong>Временные файлы (кэш):</strong> {snapshot.Performance.TempFiles.TotalTempMB:F1} МБ</div>");
            sb.AppendLine($"                <div class=\"card\" style=\"background:#101726;\"><strong>Ошибки оборудования (PnP):</strong> {snapshot.Devices.ProblemDevices.Count} шт.</div>");
            sb.AppendLine("            </div>");

            if (snapshot.Security.SuspiciousFiles.Count > 0)
            {
                sb.AppendLine("            <div style=\"font-size:14px; font-weight:600; color:#f87171; margin-bottom: 6px;\">Обнаруженные сомнительные файлы:</div>");
                sb.AppendLine("            <ul style=\"margin-left: 20px; font-size: 13px; color: var(--text-muted); margin-bottom: 15px;\">");
                foreach (var f in snapshot.Security.SuspiciousFiles.Take(8))
                {
                    sb.AppendLine($"                <li><code>{WebUtility.HtmlEncode(f.FilePath)}</code> ({f.Reason})</li>");
                }
                sb.AppendLine("            </ul>");
            }

            if (snapshot.Devices.ProblemDevices.Count > 0)
            {
                sb.AppendLine("            <div style=\"font-size:14px; font-weight:600; color:#fbbf24; margin-bottom: 6px;\">Устройства с ошибками драйверов:</div>");
                sb.AppendLine("            <ul style=\"margin-left: 20px; font-size: 13px; color: var(--text-muted); margin-bottom: 15px;\">");
                foreach (var dev in snapshot.Devices.ProblemDevices)
                {
                    sb.AppendLine($"                <li>{WebUtility.HtmlEncode(dev.DeviceName)} — {WebUtility.HtmlEncode(dev.StatusDescription)}</li>");
                }
                sb.AppendLine("            </ul>");
            }

            sb.AppendLine("        </div>");

            // Section: СТАЛО (Выполненные работы)
            sb.AppendLine("        <div class=\"card\" style=\"margin-bottom: 24px;\">");
            sb.AppendLine("            <div class=\"card-header\">⚡ Выполненные работы («СТАЛО»)</div>");
            if (executedActions.Count == 0)
            {
                sb.AppendLine("            <p style=\"color: var(--text-muted); font-size: 14px;\">В этой сессии работы по изменению системы не производились (только диагностика).</p>");
            }
            else
            {
                sb.AppendLine("            <table class=\"table-custom\">");
                sb.AppendLine("                <thead>");
                sb.AppendLine("                    <tr>");
                sb.AppendLine("                        <th style=\"width: 60px;\">Статус</th>");
                sb.AppendLine("                        <th style=\"width: 200px;\">Операция</th>");
                sb.AppendLine("                        <th>Цель / Параметр</th>");
                sb.AppendLine("                        <th>Результат</th>");
                sb.AppendLine("                    </tr>");
                sb.AppendLine("                </thead>");
                sb.AppendLine("                <tbody>");

                foreach (var act in executedActions)
                {
                    string statusBadge = act.ExecutionStatus switch
                    {
                        "Успешно" => "<span class=\"badge badge-success\">Выполнено</span>",
                        "Ошибка" => "<span class=\"badge badge-danger\">Ошибка</span>",
                        "Отклонено" => "<span class=\"badge badge-warning\">Отклонено</span>",
                        _ => $"<span class=\"badge badge-info\">{WebUtility.HtmlEncode(act.ExecutionStatus)}</span>"
                    };

                    sb.AppendLine("                    <tr>");
                    sb.AppendLine($"                        <td>{statusBadge}</td>");
                    sb.AppendLine($"                        <td><strong>{WebUtility.HtmlEncode(act.ActionDisplayName)}</strong></td>");
                    sb.AppendLine($"                        <td><code>{WebUtility.HtmlEncode(act.Target)}</code></td>");
                    sb.AppendLine($"                        <td style=\"color: var(--text-muted); font-size: 12px;\">{WebUtility.HtmlEncode(act.ExecutionLog)}</td>");
                    sb.AppendLine("                    </tr>");
                }

                sb.AppendLine("                </tbody>");
                sb.AppendLine("            </table>");
            }
            sb.AppendLine("        </div>");

            // Section: Рекомендации
            if (plan != null && plan.ClientRecommendations.Count > 0)
            {
                sb.AppendLine("        <div class=\"card\" style=\"margin-bottom: 24px;\">");
                sb.AppendLine("            <div class=\"card-header\">💡 Рекомендации мастера по дальнейшей эксплуатации</div>");
                foreach (var rec in plan.ClientRecommendations)
                {
                    sb.AppendLine("            <div class=\"rec-item\">");
                    sb.AppendLine("                <div class=\"rec-dot\">✔</div>");
                    sb.AppendLine($"                <div>{WebUtility.HtmlEncode(rec)}</div>");
                    sb.AppendLine("            </div>");
                }
                sb.AppendLine("        </div>");
            }

            // Footer
            sb.AppendLine("        <footer class=\"footer\">");
            sb.AppendLine($"            <div><strong>LEDOVCOMP PC Doctor</strong> • Профессиональный инструмент сервисного обслуживания ПК</div>");
            sb.AppendLine("            <div style=\"margin-top: 4px;\">Отчёт сформирован автоматически на основе аппаратного аудита и анализа ИИ</div>");
            sb.AppendLine("        </footer>");

            sb.AppendLine("    </div>");
            sb.AppendLine("</body>");
            sb.AppendLine("</html>");

            string fileName = $"Report_{SanitizeFileName(pcName)}_{DateTime.Now:yyyyMMdd_HHmm}.html";
            string outputDirectory = AppDomain.CurrentDomain.BaseDirectory;
            string fullPath = Path.Combine(outputDirectory, fileName);

            File.WriteAllText(fullPath, sb.ToString(), Encoding.UTF8);
            return fullPath;
        }

        private static string SanitizeFileName(string name)
        {
            var invalids = Path.GetInvalidFileNameChars();
            return string.Concat(name.Select(c => invalids.Contains(c) ? '_' : c));
        }
    }
}
