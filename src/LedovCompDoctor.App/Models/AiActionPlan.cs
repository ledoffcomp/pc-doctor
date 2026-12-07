using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace LedovCompDoctor.App.Models
{
    public class AiActionPlan
    {
        [JsonPropertyName("summary")]
        public string Summary { get; set; } = "";

        [JsonPropertyName("critical_alerts")]
        public List<string> CriticalAlerts { get; set; } = new();

        [JsonPropertyName("actions")]
        public List<AiAction> Actions { get; set; } = new();

        [JsonPropertyName("client_recommendations")]
        public List<string> ClientRecommendations { get; set; } = new();
    }

    public class AiAction : INotifyPropertyChanged
    {
        private bool _isSelected;
        private string _executionStatus = "Ожидание";
        private string _executionLog = "";

        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("action_type")]
        public string ActionType { get; set; } = "";

        [JsonPropertyName("target")]
        public string Target { get; set; } = "";

        [JsonPropertyName("risk")]
        public string Risk { get; set; } = "low";

        [JsonPropertyName("reason")]
        public string Reason { get; set; } = "";

        [JsonIgnore]
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    OnPropertyChanged();
                }
            }
        }

        [JsonIgnore]
        public string ExecutionStatus
        {
            get => _executionStatus;
            set
            {
                if (_executionStatus != value)
                {
                    _executionStatus = value;
                    OnPropertyChanged();
                }
            }
        }

        [JsonIgnore]
        public string ExecutionLog
        {
            get => _executionLog;
            set
            {
                if (_executionLog != value)
                {
                    _executionLog = value;
                    OnPropertyChanged();
                }
            }
        }

        [JsonIgnore]
        public ActionRiskLevel EffectiveRiskLevel => ActionRiskPolicy.EvaluateEffectiveRisk(ActionType, Risk);

        [JsonIgnore]
        public bool IsHighRisk => EffectiveRiskLevel == ActionRiskLevel.High;

        [JsonIgnore]
        public string RiskNormalized => EffectiveRiskLevel switch
        {
            ActionRiskLevel.High => "HIGH",
            ActionRiskLevel.Medium => "MEDIUM",
            _ => "LOW"
        };

        [JsonIgnore]
        public string ActionDisplayName => ActionType?.Trim().ToLowerInvariant() switch
        {
            "quarantine_file" => "Карантин файла",
            "remove_startup_entry" => "Удаление из автозагрузки",
            "disable_scheduled_task" => "Отключение задачи",
            "disable_service" => "Отключение службы",
            "clean_hosts_file" => "Очистка hosts",
            "run_adwcleaner_clean" => "Лечение AdwCleaner",
            "run_defender_quick_scan" => "Сканирование Defender",
            "optimize_disk" => "Оптимизация / TRIM диска",
            "clean_temp_files" => "Очистка временных файлов",
            "repair_system_files" => "Восстановление файлов (DISM/SFC)",
            "set_power_plan" => "Схема электропитания",
            "update_drivers_wu" => "Обновление драйверов (WU)",
            "winget_install_or_upgrade" => "Winget установка/обновление",
            "restart_print_spooler" => "Сброс очереди печати",
            "reset_network_stack" => "Сброс сетевого стека (DNS/Winsock)",
            "clear_browser_cache" => "Очистка кэша браузеров",
            _ => ActionType ?? ""
        };

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public static class ActionTypeWhitelist
    {
        public static readonly HashSet<string> AllowedActions = new(StringComparer.OrdinalIgnoreCase)
        {
            "quarantine_file",
            "remove_startup_entry",
            "disable_scheduled_task",
            "disable_service",
            "clean_hosts_file",
            "run_adwcleaner_clean",
            "run_defender_quick_scan",
            "optimize_disk",
            "clean_temp_files",
            "repair_system_files",
            "set_power_plan",
            "update_drivers_wu",
            "winget_install_or_upgrade",
            "restart_print_spooler",
            "reset_network_stack",
            "clear_browser_cache"
        };

        public static bool IsAllowed(string? actionType)
        {
            return !string.IsNullOrWhiteSpace(actionType) && AllowedActions.Contains(actionType.Trim());
        }
    }

    public enum ActionRiskLevel
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    /// <summary>
    /// Локальная политика безопасности: определяет минимальный уровень риска по типу действия,
    /// не позволяя ИИ-модели занизить риск в JSON-ответе.
    /// </summary>
    public static class ActionRiskPolicy
    {
        private static readonly HashSet<string> HighRiskActions = new(StringComparer.OrdinalIgnoreCase)
        {
            "disable_service",
            "quarantine_file",
            "clean_hosts_file",
            "run_adwcleaner_clean",
            "reset_network_stack",
            "repair_system_files",
            "update_drivers_wu"
        };

        private static readonly HashSet<string> MediumRiskActions = new(StringComparer.OrdinalIgnoreCase)
        {
            "remove_startup_entry",
            "disable_scheduled_task",
            "winget_install_or_upgrade",
            "set_power_plan",
            "optimize_disk",
            "restart_print_spooler"
        };

        public static ActionRiskLevel GetMinimumRisk(string? actionType)
        {
            if (!ActionTypeWhitelist.IsAllowed(actionType))
                return ActionRiskLevel.High;

            string normalized = actionType!.Trim();
            if (HighRiskActions.Contains(normalized))
                return ActionRiskLevel.High;
            if (MediumRiskActions.Contains(normalized))
                return ActionRiskLevel.Medium;

            return ActionRiskLevel.Low;
        }

        public static ActionRiskLevel ParseAiRisk(string? risk) =>
            risk?.Trim().ToLowerInvariant() switch
            {
                "high" => ActionRiskLevel.High,
                "medium" => ActionRiskLevel.Medium,
                _ => ActionRiskLevel.Low
            };

        public static ActionRiskLevel EvaluateEffectiveRisk(string? actionType, string? aiRisk)
        {
            var minRisk = GetMinimumRisk(actionType);
            var modelRisk = ParseAiRisk(aiRisk);
            return (ActionRiskLevel)Math.Max((int)minRisk, (int)modelRisk);
        }

        public static bool ShouldSelectByDefault(AiAction action)
        {
            if (action == null) return false;
            return ActionTypeWhitelist.IsAllowed(action.ActionType)
                && EvaluateEffectiveRisk(action.ActionType, action.Risk) != ActionRiskLevel.High;
        }
    }

    public static class AiActionPlanParser
    {
        public static string ExtractJson(string text)
        {
            var match = System.Text.RegularExpressions.Regex.Match(
                text ?? string.Empty,
                @"```(?:json)?\s*([\s\S]*?)\s*```",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return match.Success ? match.Groups[1].Value : (text ?? string.Empty);
        }

        public static bool TryParsePlan(string raw, out AiActionPlan? plan)
        {
            plan = null;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            string json = ExtractJson(raw);
            try
            {
                plan = System.Text.Json.JsonSerializer.Deserialize<AiActionPlan>(
                    json,
                    new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (plan == null)
                    return false;

                foreach (var action in plan.Actions)
                {
                    action.IsSelected = ActionRiskPolicy.ShouldSelectByDefault(action);
                }

                return true;
            }
            catch
            {
                plan = null;
                return false;
            }
        }
    }
}
