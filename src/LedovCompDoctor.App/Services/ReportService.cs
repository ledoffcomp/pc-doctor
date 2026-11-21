using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using LedovCompDoctor.App.Models;

namespace LedovCompDoctor.App.Services
{
    public class ReportService
    {
        public class ActReportOptions
        {
            public string ClientName { get; set; } = "Частное лицо";
            public string EngineerName { get; set; } = "Инженер LEDOVCOMP";
            public string OrderNumber { get; set; } = $"LC-{DateTime.Now:yyyyMMdd-HHmm}";
            public DateTime VisitDate { get; set; } = DateTime.Now;

            public bool IncludeBeforeAfter { get; set; } = true;
            public bool IncludeThreats { get; set; } = true;
            public bool IncludeSmart { get; set; } = true;
            public bool IncludeCleanedSpace { get; set; } = true;
            public bool IncludeAiRecommendations { get; set; } = true;
            public bool IncludeInvoice { get; set; } = true;
            public decimal TotalPrice { get; set; } = 3500;
        }

        public async Task<string> GenerateClientActHtmlAsync(SystemSnapshot snapshot, ActReportOptions options, string? outputPath = null)
        {
            return await Task.Run(() =>
            {
                outputPath ??= Path.Combine(AppDomain.CurrentDomain.BaseDirectory, $"Report_{Environment.MachineName}_{DateTime.Now:yyyyMMdd_HHmm}.html");

                var sb = new StringBuilder();
                sb.AppendLine("<!DOCTYPE html>");
                sb.AppendLine("<html lang=\"ru\">");
                sb.AppendLine("<head>");
                sb.AppendLine("<meta charset=\"utf-8\"/>");
                sb.AppendLine("<title>LEDOVCOMP — Акт технического обслуживания и аудита</title>");
                sb.AppendLine("<style>");
                sb.AppendLine("body { font-family: 'Segoe UI', -apple-system, BlinkMacSystemFont, sans-serif; background-color: #0F1319; color: #F1F5F9; margin: 0; padding: 24px; }");
                sb.AppendLine(".container { max-width: 900px; margin: 0 auto; background: #171E28; border: 1px solid #263345; border-radius: 8px; padding: 32px; box-shadow: 0 8px 30px rgba(0,0,0,0.5); }");
                sb.AppendLine(".header { display: flex; justify-content: space-between; align-items: center; border-bottom: 2px solid #00D2FF; padding-bottom: 20px; margin-bottom: 24px; }");
                sb.AppendLine(".brand { font-size: 24px; font-weight: 700; color: #00D2FF; letter-spacing: 1px; }");
                sb.AppendLine(".meta { text-align: right; font-size: 13px; color: #94A3B8; font-family: monospace; }");
                sb.AppendLine(".kpi-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(180px, 1fr)); gap: 16px; margin-bottom: 28px; }");
                sb.AppendLine(".kpi-card { background: #121820; border: 1px solid #1B2430; border-radius: 6px; padding: 16px; text-align: center; }");
                sb.AppendLine(".kpi-val { font-size: 26px; font-weight: 700; color: #00D2FF; font-family: monospace; }");
                sb.AppendLine(".kpi-lbl { font-size: 11px; text-transform: uppercase; color: #94A3B8; margin-top: 4px; }");
                sb.AppendLine(".section { margin-bottom: 28px; }");
                sb.AppendLine(".section-title { font-size: 16px; font-weight: 600; color: #00D2FF; margin-bottom: 12px; border-left: 3px solid #00D2FF; padding-left: 10px; }");
                sb.AppendLine("table { width: 100%; border-collapse: collapse; margin-top: 8px; font-size: 13px; }");
                sb.AppendLine("th { background: #121820; color: #94A3B8; text-align: left; padding: 10px; border-bottom: 1px solid #263345; }");
                sb.AppendLine("td { padding: 10px; border-bottom: 1px solid #1B2430; }");
                sb.AppendLine(".alert-box { background: rgba(239, 68, 68, 0.12); border: 1px solid rgba(239, 68, 68, 0.4); border-radius: 6px; padding: 14px; margin-bottom: 20px; color: #EF4444; }");
                sb.AppendLine(".signatures { display: flex; justify-content: space-between; margin-top: 40px; padding-top: 20px; border-top: 1px solid #263345; }");
                sb.AppendLine(".sign-line { width: 220px; border-top: 1px solid #94A3B8; margin-top: 40px; text-align: center; font-size: 12px; color: #94A3B8; }");
                sb.AppendLine("@media print { body { background: #FFF !important; color: #000 !important; } .container { background: #FFF !important; border: none !important; color: #000 !important; } .kpi-card, table, th, td { border-color: #CCC !important; color: #000 !important; } .brand, .section-title, .kpi-val { color: #0088CC !important; } }");
                sb.AppendLine("</style>");
                sb.AppendLine("</head>");
                sb.AppendLine("<body>");
                sb.AppendLine("<div class=\"container\">");

                // Header
                sb.AppendLine("<div class=\"header\">");
                sb.AppendLine("  <div>");
                sb.AppendLine("    <div class=\"brand\">LEDOVCOMP</div>");
                sb.AppendLine("    <div style=\"font-size:12px;color:#94A3B8;margin-top:2px;\">АКТ ВЫПОЛНЕННЫХ РАБОТ И АУДИТА ПК</div>");
                sb.AppendLine("  </div>");
                sb.AppendLine("  <div class=\"meta\">");
                sb.AppendLine($"    <div>Заказ-наряд: <strong>{options.OrderNumber}</strong></div>");
                sb.AppendLine($"    <div>Дата: <strong>{options.VisitDate:dd.MM.yyyy HH:mm}</strong></div>");
                sb.AppendLine($"    <div>Инженер: <strong>{options.EngineerName}</strong></div>");
                sb.AppendLine($"    <div>Клиент: <strong>{options.ClientName}</strong></div>");
                sb.AppendLine("  </div>");
                sb.AppendLine("</div>");

                // KPI 5 cards
                sb.AppendLine("<div class=\"kpi-grid\">");
                sb.AppendLine($"  <div class=\"kpi-card\"><div class=\"kpi-val\">{snapshot.Health.Score}/100</div><div class=\"kpi-lbl\">Индекс здоровья</div></div>");
                sb.AppendLine($"  <div class=\"kpi-card\"><div class=\"kpi-val\">{snapshot.Security.SuspiciousFiles.Count}</div><div class=\"kpi-lbl\">Угроз нейтрализовано</div></div>");
                sb.AppendLine($"  <div class=\"kpi-card\"><div class=\"kpi-val\">{snapshot.Disks.JunkFilesSizeMB / 1024.0:F1} ГБ</div><div class=\"kpi-lbl\">Очищено места</div></div>");
                sb.AppendLine($"  <div class=\"kpi-card\"><div class=\"kpi-val\">{snapshot.Hardware.CpuTemperatureC:F0} °C</div><div class=\"kpi-lbl\">Температура CPU</div></div>");
                sb.AppendLine($"  <div class=\"kpi-card\"><div class=\"kpi-val\">{snapshot.Security.StartupItems.Count}</div><div class=\"kpi-lbl\">Элементов автозагрузки</div></div>");
                sb.AppendLine("</div>");

                // SMART alert if any
                var smartRisk = snapshot.Disks.SmartHealth.Find(s => s.ReallocatedSectors > 0 || s.PendingSectors > 0 || !s.IsHealthy);
                if (smartRisk != null)
                {
                    sb.AppendLine("<div class=\"alert-box\">");
                    sb.AppendLine($"<strong>ВНИМАНИЕ:</strong> Физический накопитель {smartRisk.DiskModel} имеет признаки деградации (Переназначенные сектора: {smartRisk.ReallocatedSectors}, Нестабильные: {smartRisk.PendingSectors}). Рекомендуется срочный бэкап данных и замена диска.");
                    sb.AppendLine("</div>");
                }

                // System specs
                sb.AppendLine("<div class=\"section\">");
                sb.AppendLine("  <div class=\"section-title\">Спецификация аппаратного узла</div>");
                sb.AppendLine("  <table>");
                sb.AppendLine($"    <tr><td><strong>Процессор (CPU):</strong></td><td>{snapshot.Hardware.CpuName} ({snapshot.Hardware.CpuCores} ядер / {snapshot.Hardware.CpuThreads} потоков)</td></tr>");
                sb.AppendLine($"    <tr><td><strong>Оперативная память (RAM):</strong></td><td>{snapshot.Hardware.TotalRamGB:F1} ГБ (Свободно: {snapshot.Hardware.AvailableRamGB:F1} ГБ)</td></tr>");
                sb.AppendLine($"    <tr><td><strong>Операционная система:</strong></td><td>{snapshot.Os.Caption} ({snapshot.Os.Architecture}, Build {snapshot.Os.BuildNumber})</td></tr>");
                sb.AppendLine($"    <tr><td><strong>Материнская плата:</strong></td><td>{snapshot.Hardware.MotherboardManufacturer} {snapshot.Hardware.MotherboardProduct}</td></tr>");
                sb.AppendLine("  </table>");
                sb.AppendLine("</div>");

                // Invoice table
                if (options.IncludeInvoice)
                {
                    sb.AppendLine("<div class=\"section\">");
                    sb.AppendLine("  <div class=\"section-title\">Смета выполненных услуг</div>");
                    sb.AppendLine("  <table>");
                    sb.AppendLine("    <tr><th>Наименование услуги</th><th>Кол-во</th><th>Стоимость</th></tr>");
                    sb.AppendLine("    <tr><td>Комплексная аппаратная и программная диагностика ПК</td><td>1</td><td>1 200 ₽</td></tr>");
                    sb.AppendLine("    <tr><td>Антивирусная зачистка (AdwCleaner/Эвристика) и дезинфекция реестра</td><td>1</td><td>1 500 ₽</td></tr>");
                    sb.AppendLine("    <tr><td>Оптимизация автозапуска, дискового пространства и кэша ОС</td><td>1</td><td>800 ₽</td></tr>");
                    sb.AppendLine($"    <tr><td colspan=\"2\" style=\"text-align:right;\"><strong>ИТОГО К ОПЛАТЕ:</strong></td><td style=\"color:#00D2FF;font-weight:bold;font-size:16px;\">{options.TotalPrice:N0} ₽</td></tr>");
                    sb.AppendLine("  </table>");
                    sb.AppendLine("</div>");
                }

                // Signatures
                sb.AppendLine("<div class=\"signatures\">");
                sb.AppendLine("  <div><div class=\"sign-line\">Подпись инженера</div></div>");
                sb.AppendLine("  <div><div class=\"sign-line\">Подпись заказчика</div></div>");
                sb.AppendLine("</div>");

                sb.AppendLine("</div>"); // container
                sb.AppendLine("</body></html>");

                File.WriteAllText(outputPath, sb.ToString(), Encoding.UTF8);
                return outputPath;
            });
        }
    }
}
