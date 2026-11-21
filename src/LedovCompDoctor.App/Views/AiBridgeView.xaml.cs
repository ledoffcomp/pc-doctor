using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using LedovCompDoctor.App.Models;
using LedovCompDoctor.App.Services;

namespace LedovCompDoctor.App.Views
{
    public partial class AiBridgeView : UserControl
    {
        public event Action<string>? CopyPromptRequested;
        public event Action<System.Collections.Generic.List<AiAction>, bool, bool>? ExecutePlanRequested;

        private SystemSnapshot? _snapshot;
        private readonly ObservableCollection<AiAction> _actions = new();

        public AiBridgeView()
        {
            InitializeComponent();
            GridPlanActions.ItemsSource = _actions;
        }

        public void BindSnapshot(SystemSnapshot snapshot)
        {
            _snapshot = snapshot;
            UpdatePromptText();
        }

        private void UpdatePromptText()
        {
            if (_snapshot == null) return;
            var profile = CmbProfile.SelectedIndex switch
            {
                1 => PromptProfile.Gaming,
                2 => PromptProfile.OfficeAccounting,
                _ => PromptProfile.General
            };

            string prompt = PromptBuilder.BuildSystemPrompt(_snapshot, profile);
            TxtPromptContent.Text = prompt;
            TxtPromptSize.Text = $"{prompt.Length} символов";
        }

        private void CmbProfile_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdatePromptText();

        private void BtnCopyPrompt_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtPromptContent.Text)) return;
            try
            {
                Clipboard.SetText(TxtPromptContent.Text);
                CopyPromptRequested?.Invoke("Промпт скопирован в буфер обмена!");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка буфера обмена: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnSavePromptFile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "report_prompt.txt");
                File.WriteAllText(path, TxtPromptContent.Text);
                MessageBox.Show($"Промпт сохранен в:\n{path}", "Файл сохранен", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка сохранения: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnPastePlan_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    TxtGeminiInputJson.Text = Clipboard.GetText();
                }
            }
            catch { }
        }

        private void TxtGeminiInputJson_TextChanged(object sender, TextChangedEventArgs e)
        {
            string raw = TxtGeminiInputJson.Text;
            if (string.IsNullOrWhiteSpace(raw)) return;

            string json = ExtractJson(raw);
            try
            {
                var plan = System.Text.Json.JsonSerializer.Deserialize<AiActionPlan>(json, new System.Text.Json.JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (plan != null)
                {
                    _actions.Clear();
                    foreach (var action in plan.Actions)
                    {
                        // High risk actions disabled by default as per safety rule
                        action.IsSelected = !action.IsHighRisk;
                        _actions.Add(action);
                    }
                }
            }
            catch
            {
                // Incomplete JSON typing, ignore
            }
        }

        private static string ExtractJson(string text)
        {
            var match = Regex.Match(text, @"```(?:json)?\s*([\s\S]*?)\s*```", RegexOptions.IgnoreCase);
            return match.Success ? match.Groups[1].Value : text;
        }

        private void BtnExecutePlan_Click(object sender, RoutedEventArgs e)
        {
            if (_actions.Count == 0)
            {
                MessageBox.Show("План пуст или не валидирован.", "Предупреждение", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var list = new System.Collections.Generic.List<AiAction>(_actions);
            ExecutePlanRequested?.Invoke(list, ChkRestorePoint.IsChecked == true, ChkExportDrivers.IsChecked == true);
        }
    }
}
