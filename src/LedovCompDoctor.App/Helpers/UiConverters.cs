using System;
using System.Globalization;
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
                "HIGH" => new SolidColorBrush(Color.FromRgb(254, 226, 226)),   // #FEE2E2
                "MEDIUM" => new SolidColorBrush(Color.FromRgb(255, 237, 213)), // #FFEDD5
                _ => new SolidColorBrush(Color.FromRgb(220, 252, 231))         // #DCFCE7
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
                "HIGH" => new SolidColorBrush(Color.FromRgb(185, 28, 28)),     // #B91C1C
                "MEDIUM" => new SolidColorBrush(Color.FromRgb(194, 65, 12)),   // #C2410C
                _ => new SolidColorBrush(Color.FromRgb(21, 128, 61))           // #15803D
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
            if (status.Contains("Успешно", StringComparison.OrdinalIgnoreCase))
                return new SolidColorBrush(Color.FromRgb(21, 128, 61));
            if (status.Contains("Ошибка", StringComparison.OrdinalIgnoreCase) || status.Contains("Сбой", StringComparison.OrdinalIgnoreCase))
                return new SolidColorBrush(Color.FromRgb(220, 38, 38));
            if (status.Contains("Выполняется", StringComparison.OrdinalIgnoreCase))
                return new SolidColorBrush(Color.FromRgb(234, 88, 12));
            if (status.Contains("Отклонено", StringComparison.OrdinalIgnoreCase) || status.Contains("Прервано", StringComparison.OrdinalIgnoreCase))
                return new SolidColorBrush(Color.FromRgb(217, 119, 6));
            return new SolidColorBrush(Color.FromRgb(113, 113, 122));
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}
