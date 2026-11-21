using System;
using System.Collections.Generic;
using System.Linq;
using LedovCompDoctor.App.Models;

namespace LedovCompDoctor.App.Services
{
    /// <summary>
    /// Локальный экспертный движок: формирует готовый план лечения и оптимизации
    /// сразу после сканирования БЕЗ использования облачного ИИ.
    /// </summary>
    public static class LocalAutoFixEngine
    {
        public static AiActionPlan BuildAutoFixPlan(SystemSnapshot s)
        {
            var plan = new AiActionPlan();
            int nextId = 1;

            var summaryParts = new List<string>();
            summaryParts.Add($"Локальный аудит завершён. Индекс здоровья ПК: {s.Health.Score}/100 ({s.Health.Grade}).");

            // 1. Критические аппаратные предупреждения (S.M.A.R.T., перегрев, мало места)
            foreach (var disk in s.Disks.PhysicalDrives.Where(d => d.PredictFailure || !d.HealthStatus.Equals("Healthy", StringComparison.OrdinalIgnoreCase)))
            {
                plan.CriticalAlerts.Add($"ВНИМАНИЕ: Накопитель {disk.Model} сообщает о сбое S.M.A.R.T. ({disk.HealthStatus}) — срочно сделайте резервную копию данных!");
                plan.ClientRecommendations.Add($"Заменить проблемный накопитель {disk.Model} в ближайшее время, предварительно скопировав важные файлы.");
            }

            if (s.Hardware.Cpu.TemperatureCelsius is > 78)
            {
                plan.CriticalAlerts.Add($"Перегрев процессора: {s.Hardware.Cpu.TemperatureCelsius:F1} °C. Требуется чистка системы охлаждения и замена термопасты.");
                plan.ClientRecommendations.Add("Выполнить профилактическую чистку от пыли и заменить термопасту на процессоре.");
            }

            // 2. Анализ синих экранов (BSOD: Minidump + BugCheck / Kernel-Power)
            if (s.BsodDumps.Count > 0 || s.BsodEvents.Count > 0)
            {
                int dumpCount = s.BsodDumps.Count;
                int evtCount = s.BsodEvents.Count;
                summaryParts.Add($"Зафиксированы сбои BSOD (дампов: {dumpCount}, событий сбоя: {evtCount}).");

                var seenCauses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                bool needDriverFix = false;
                bool needSystemRepair = false;

                foreach (var ev in s.BsodEvents.Take(5))
                {
                    string causeText = $"{ev.Timestamp:dd.MM HH:mm} — {ev.BugCheckCode}: {ev.ProbableCause}";
                    if (!string.IsNullOrWhiteSpace(ev.SuspectedDriver))
                        causeText += $" (драйвер: {ev.SuspectedDriver})";

                    if (seenCauses.Add(causeText))
                        plan.CriticalAlerts.Add($"BSOD: {causeText}");

                    if (ev.FixHint == "drivers") needDriverFix = true;
                    if (ev.FixHint == "system") needSystemRepair = true;
                    if (!string.IsNullOrWhiteSpace(ev.Recommendation) && !plan.ClientRecommendations.Contains(ev.Recommendation))
                        plan.ClientRecommendations.Add(ev.Recommendation);
                }

                if (s.BsodEvents.Count == 0 && dumpCount > 0)
                {
                    var latest = s.BsodDumps.First();
                    plan.CriticalAlerts.Add($"Обнаружено {dumpCount} дампов BSOD в C:\\Windows\\Minidump (последний: {latest.FileName} от {latest.Timestamp:dd.MM.yyyy HH:mm}).");
                    needSystemRepair = true;
                    needDriverFix = true;
                }

                // Всегда предлагаем проверку системных файлов при BSOD
                if (needSystemRepair || dumpCount > 0)
                {
                    plan.Actions.Add(new AiAction
                    {
                        Id = nextId++,
                        ActionType = "repair_system_files",
                        Target = "dism_sfc",
                        Risk = "low",
                        Reason = "Проверка и восстановление повреждённых системных файлов Windows (DISM + SFC) для устранения причины синих экранов (BSOD)."
                    });
                }

                if (needDriverFix || s.Devices.ProblemDevices.Count > 0)
                {
                    plan.Actions.Add(new AiAction
                    {
                        Id = nextId++,
                        ActionType = "update_drivers_wu",
                        Target = "all",
                        Risk = "low",
                        Reason = "Поиск и установка актуальных драйверов через Windows Update для устранения конфликтов, вызывающих BSOD."
                    });
                }
            }

            // 3. Вирусы, рекламное ПО и подозрительные файлы
            if (s.Security.SuspiciousFiles.Count > 0)
            {
                summaryParts.Add($"Найдено подозрительных файлов: {s.Security.SuspiciousFiles.Count} шт.");
                foreach (var sf in s.Security.SuspiciousFiles.Take(8))
                {
                    bool isScriptOrTemp = sf.LocationType.Equals("Temp", StringComparison.OrdinalIgnoreCase) ||
                                          sf.FilePath.EndsWith(".vbs", StringComparison.OrdinalIgnoreCase) ||
                                          sf.FilePath.EndsWith(".bat", StringComparison.OrdinalIgnoreCase) ||
                                          sf.FilePath.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase) ||
                                          sf.FilePath.EndsWith(".hta", StringComparison.OrdinalIgnoreCase);

                    plan.Actions.Add(new AiAction
                    {
                        Id = nextId++,
                        ActionType = "quarantine_file",
                        Target = sf.FilePath,
                        Risk = isScriptOrTemp ? "medium" : "high",
                        Reason = $"Перемещение подозрительного неподписанного файла в безопасный карантин ({sf.Reason})."
                    });
                }
            }

            if (s.Security.AdwCleanerExecuted && s.Security.AdwCleanerFindings.Count > 0)
            {
                plan.Actions.Add(new AiAction
                {
                    Id = nextId++,
                    ActionType = "run_adwcleaner_clean",
                    Target = "adwcleaner",
                    Risk = "medium",
                    Reason = $"Очистка рекламного ПО (Adware), обнаруженного AdwCleaner ({s.Security.AdwCleanerFindings.Count} записей)."
                });
            }

            if (s.Security.SuspiciousFiles.Count > 0 || !s.Security.Defender.RealTimeProtectionEnabled || s.Security.HostsEntries.Count > 2)
            {
                plan.Actions.Add(new AiAction
                {
                    Id = nextId++,
                    ActionType = "run_defender_quick_scan",
                    Target = "quick_scan",
                    Risk = "low",
                    Reason = "Быстрое антивирусное сканирование через Microsoft Defender для исключения активных угроз."
                });
            }

            // Проверка файла hosts на подмену
            var nonLocalHosts = s.Security.HostsEntries
                .Where(h => !h.Contains("localhost", StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (nonLocalHosts.Count > 0)
            {
                plan.Actions.Add(new AiAction
                {
                    Id = nextId++,
                    ActionType = "clean_hosts_file",
                    Target = "hosts",
                    Risk = "medium",
                    Reason = $"В файле hosts найдены сторонние перенаправления ({nonLocalHosts.Count} шт.). Сброс до стандарта с сохранением бэкапа."
                });
            }

            // 4. Оптимизация автозагрузки (подозрительные записи)
            var suspiciousStartup = s.Security.StartupItems.Where(i => i.IsSuspicious).ToList();
            foreach (var st in suspiciousStartup.Take(8))
            {
                plan.Actions.Add(new AiAction
                {
                    Id = nextId++,
                    ActionType = "remove_startup_entry",
                    Target = st.Name,
                    Risk = "medium",
                    Reason = $"Удаление подозрительной записи из автозагрузки ({st.Location}): {st.Command}"
                });
            }

            if (s.Security.StartupItems.Count > 12 && suspiciousStartup.Count == 0)
            {
                plan.ClientRecommendations.Add($"В автозагрузке {s.Security.StartupItems.Count} программ — рекомендуется отключить лишние мессенджеры и лаунчеры для ускорения запуска Windows.");
            }

            // 5. Очистка мусорных файлов и кэша браузеров
            if (s.Performance.TempFiles.TotalTempMB >= 50)
            {
                plan.Actions.Add(new AiAction
                {
                    Id = nextId++,
                    ActionType = "clean_temp_files",
                    Target = "all",
                    Risk = "low",
                    Reason = $"Очистка временных файлов, Корзины и кэша Windows Update (накоплено {s.Performance.TempFiles.TotalTempMB:F0} МБ)."
                });
            }

            plan.Actions.Add(new AiAction
            {
                Id = nextId++,
                ActionType = "clear_browser_cache",
                Target = "all",
                Risk = "low",
                Reason = "Безопасная очистка кэша браузеров Chrome / Edge / Yandex без удаления паролей, истории и куки."
            });

            // 6. Оптимизация системного диска (TRIM для SSD / Defrag для HDD)
            var sysVol = s.Disks.Volumes.FirstOrDefault(v => v.IsSystem) ?? s.Disks.Volumes.FirstOrDefault();
            string sysLetter = (sysVol?.DriveLetter ?? "C").TrimEnd(':');
            bool trimDisabled = s.Disks.TrimStatus.Contains("отключ", StringComparison.OrdinalIgnoreCase);
            bool hasSsd = s.Disks.PhysicalDrives.Any(d => d.MediaType.Contains("SSD", StringComparison.OrdinalIgnoreCase) || d.MediaType.Contains("NVMe", StringComparison.OrdinalIgnoreCase));

            plan.Actions.Add(new AiAction
            {
                Id = nextId++,
                ActionType = "optimize_disk",
                Target = sysLetter,
                Risk = "low",
                Reason = hasSsd
                    ? (trimDisabled ? $"Активация и выполнение TRIM на SSD ({sysLetter}:) для восстановления скорости записи." : $"Профилактическая TRIM-оптимизация системного SSD ({sysLetter}:).")
                    : $"Дефрагментация системного HDD ({sysLetter}:) для ускорения чтения файлов."
            });

            // 7. Проблемные устройства / драйверы (если ещё не добавлено от BSOD)
            if (s.Devices.ProblemDevices.Count > 0 && !plan.Actions.Any(a => a.ActionType == "update_drivers_wu"))
            {
                summaryParts.Add($"Обнаружено проблемных устройств (PnP): {s.Devices.ProblemDevices.Count} шт.");
                plan.Actions.Add(new AiAction
                {
                    Id = nextId++,
                    ActionType = "update_drivers_wu",
                    Target = "all",
                    Risk = "low",
                    Reason = $"Поиск и установка драйверов для {s.Devices.ProblemDevices.Count} проблемных устройств через Windows Update."
                });
            }

            // 8. Проблемы с сетью (если нет пинга до DNS при активном IP)
            if (!string.IsNullOrEmpty(s.Performance.Network.Ipv4Address) &&
                s.Performance.Network.PingPublicDnsMs == null &&
                s.Performance.Network.PingCloudflareMs == null)
            {
                plan.Actions.Add(new AiAction
                {
                    Id = nextId++,
                    ActionType = "reset_network_stack",
                    Target = "network",
                    Risk = "low",
                    Reason = "Не получен ответ от публичных DNS (8.8.8.8 / 1.1.1.1). Сброс кэша DNS и Winsock."
                });
            }

            // 9. Рекомендации по батарее и ОЗУ
            if (s.Battery.HasBattery && s.Battery.WearLevelPercent is > 35)
                plan.ClientRecommendations.Add($"Износ аккумулятора ноутбука составляет {s.Battery.WearLevelPercent:F0}% — при слабой автономности стоит заменить батарею.");

            if (s.Hardware.Ram.TotalGigabytes > 0 && s.Hardware.Ram.TotalGigabytes < 8.5)
                plan.ClientRecommendations.Add($"Установлено {s.Hardware.Ram.TotalGigabytes} ГБ ОЗУ — расширение памяти до 16 ГБ заметно ускорит работу системы.");

            if (plan.ClientRecommendations.Count == 0)
                plan.ClientRecommendations.Add("Система в хорошем состоянии. Рекомендуется проводить профилактическую очистку и проверку дисков раз в 6 месяцев.");

            plan.Summary = string.Join(" ", summaryParts) + $" Автоматически подобрано действий: {plan.Actions.Count}.";
            return plan;
        }

        /// <summary>
        /// Расшифровка наиболее частых кодов синего экрана (BugCheck) и подбор причины/решения.
        /// </summary>
        public static (string Cause, string FixHint, string Recommendation) ExplainBugCheck(string codeHex, int eventId, string rawMessage)
        {
            if (eventId == 41)
            {
                return (
                    "Внезапное отключение питания или зависание системы (Kernel-Power 41)",
                    "system",
                    "Проверьте блок питания, кабель питания, перегрев CPU/GPU и стабильность разгона (XMP/DOCP)."
                );
            }

            string upper = codeHex.ToUpperInvariant();
            if (upper.Contains("0X00000116") || upper.Contains("0X116") || upper.Contains("0X00000119") || upper.Contains("VIDEO_TDR"))
                return ("Сбой видеодрайвера или перегрев видеокарты (VIDEO_TDR_FAILURE)", "drivers", "Переустановите драйвер видеокарты с чистой установкой (DDU) и проверьте температуру GPU.");

            if (upper.Contains("0X00000124") || upper.Contains("0X124") || upper.Contains("WHEA"))
                return ("Аппаратная ошибка процессора, питания или перегрев (WHEA_UNCORRECTABLE_ERROR)", "hardware", "Проверьте температуру CPU, сбросьте BIOS/разгон в стандарт и протестируйте питание.");

            if (upper.Contains("0X0000001A") || upper.Contains("0X1A") || upper.Contains("MEMORY_MANAGEMENT"))
                return ("Ошибка оперативной памяти (MEMORY_MANAGEMENT)", "hardware", "Проведите тест ОЗУ (Windows Memory Diagnostic / MemTest86) и протрите контакты модулей RAM.");

            if (upper.Contains("0X000000D1") || upper.Contains("0XD1") || upper.Contains("0X0000000A") || upper.Contains("IRQL"))
                return ("Конфликт драйвера в режиме ядра (IRQL_NOT_LESS_OR_EQUAL / DRIVER_IRQL)", "drivers", "Обновите сетевые, чипсетные и дисковые драйверы; проверьте недавно установленное ПО.");

            if (upper.Contains("0X0000009F") || upper.Contains("0X9F") || upper.Contains("POWER_STATE"))
                return ("Драйвер устройства завис при смене режима питания (DRIVER_POWER_STATE_FAILURE)", "drivers", "Обновите драйверы чипсета, Wi-Fi/LAN и видеокарты; проверьте настройки быстрого запуска Windows.");

            if (upper.Contains("0X000000EF") || upper.Contains("0XEF") || upper.Contains("CRITICAL_PROCESS_DIED"))
                return ("Повреждение системных файлов или сбой системного диска (CRITICAL_PROCESS_DIED)", "system", "Выполните DISM/SFC и проверьте состояние системного диска (S.M.A.R.T. и кабель SATA/M.2).");

            if (upper.Contains("0X0000007A") || upper.Contains("0X7A") || upper.Contains("0X000000F4") || upper.Contains("INACCESSIBLE_BOOT"))
                return ("Ошибка чтения системного диска или контроллера накопителя", "system", "Проверьте S.M.A.R.T. накопителя, шлейф SATA/слот M.2 и запустите проверку диска chkdsk.");

            if (upper.Contains("0X0000003B") || upper.Contains("0X3B") || upper.Contains("0X0000001E") || upper.Contains("0X0000007E"))
                return ("Исключение системного сервиса или драйвера (SYSTEM_SERVICE_EXCEPTION / KMODE)", "drivers", "Обновите драйверы и выполните восстановление системных файлов DISM + SFC.");

            return ("Критический сбой ядра Windows (BugCheck)", "system", "Обновите драйверы устройств и выполните проверку целостности файлов Windows (DISM + SFC).");
        }
    }
}
