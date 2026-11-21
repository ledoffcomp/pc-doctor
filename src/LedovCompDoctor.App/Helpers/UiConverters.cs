using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace LedovCompDoctor.App.Helpers
{
    public class RiskToBackgroundConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string risk = value?.ToString()?.Trim().ToUpperInvariant() ?? "LOW";
            return risk switch
            {
                "HIGH" => new SolidColorBrush(Color.FromArgb(0x33, 0xEF, 0x44, 0x44)),   // 20% Red
                "MEDIUM" => new SolidColorBrush(Color.FromArgb(0x28, 0xF5, 0x9E, 0x0B)), // 16% Amber
                _ => new SolidColorBrush(Color.FromArgb(0x20, 0x00, 0xD2, 0xFF))        // 12% Cyan
            };
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class RiskToForegroundConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string risk = value?.ToString()?.Trim().ToUpperInvariant() ?? "LOW";
            return risk switch
            {
                "HIGH" => new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44)),     // Coral Red
                "MEDIUM" => new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),   // Amber
                _ => new SolidColorBrush(Color.FromRgb(0x00, 0xD2, 0xFF))           // Electric Cyan
            };
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class StatusToForegroundConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string status = value?.ToString()?.Trim() ?? "";
            if (status.Contains("Успешно", StringComparison.OrdinalIgnoreCase) || status.Contains("OK", StringComparison.OrdinalIgnoreCase))
                return new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)); // Emerald
            if (status.Contains("Ошибка", StringComparison.OrdinalIgnoreCase) || status.Contains("Сбой", StringComparison.OrdinalIgnoreCase))
                return new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44)); // Coral Red
            if (status.Contains("Выполняется", StringComparison.OrdinalIgnoreCase))
                return new SolidColorBrush(Color.FromRgb(0x00, 0xD2, 0xFF)); // Electric Cyan
            if (status.Contains("Отклонено", StringComparison.OrdinalIgnoreCase) || status.Contains("Прервано", StringComparison.OrdinalIgnoreCase))
                return new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)); // Amber
            return new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));     // Slate Secondary
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class BooleanToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool flag = value is bool b && b;
            return flag ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => value is Visibility v && v == Visibility.Visible;
    }
}
