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
        public bool IsHighRisk => string.Equals(Risk, "high", StringComparison.OrdinalIgnoreCase);

        [JsonIgnore]
        public string RiskNormalized => Risk?.Trim().ToUpperInvariant() switch
        {
            "HIGH" => "HIGH",
            "MEDIUM" => "MEDIUM",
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
}
