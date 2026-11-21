using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LedovCompDoctor.App.Themes
{
    public class SegmentItem
    {
        public Brush Brush { get; set; } = Brushes.Transparent;
    }

    public partial class SegmentedProgressBar : UserControl
    {
        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(nameof(Value), typeof(double), typeof(SegmentedProgressBar),
                new PropertyMetadata(0.0, OnValueChanged));

        public static readonly DependencyProperty TotalSegmentsProperty =
            DependencyProperty.Register(nameof(TotalSegments), typeof(int), typeof(SegmentedProgressBar),
                new PropertyMetadata(12, OnValueChanged));

        private static readonly SolidColorBrush InactiveBrush = new(Color.FromRgb(0x1E, 0x28, 0x36));
        private static readonly SolidColorBrush CyanBrush = new(Color.FromRgb(0x00, 0xD2, 0xFF));
        private static readonly SolidColorBrush AmberBrush = new(Color.FromRgb(0xF5, 0x9E, 0x0B));
        private static readonly SolidColorBrush RedBrush = new(Color.FromRgb(0xEF, 0x44, 0x44));

        static SegmentedProgressBar()
        {
            InactiveBrush.Freeze();
            CyanBrush.Freeze();
            AmberBrush.Freeze();
            RedBrush.Freeze();
        }

        public SegmentedProgressBar()
        {
            InitializeComponent();
            UpdateSegments();
        }

        public double Value
        {
            get => (double)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public int TotalSegments
        {
            get => (int)GetValue(TotalSegmentsProperty);
            set => SetValue(TotalSegmentsProperty, value);
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is SegmentedProgressBar bar)
            {
                bar.UpdateSegments();
            }
        }

        private void UpdateSegments()
        {
            int total = Math.Max(4, Math.Min(30, TotalSegments));
            double percent = Math.Clamp(Value, 0.0, 100.0);
            int activeCount = (int)Math.Round((percent / 100.0) * total);

            SolidColorBrush activeBrush = percent switch
            {
                >= 90.0 => RedBrush,
                >= 71.0 => AmberBrush,
                _ => CyanBrush
            };

            var items = new List<SegmentItem>(total);
            for (int i = 0; i < total; i++)
            {
                items.Add(new SegmentItem
                {
                    Brush = (i < activeCount) ? activeBrush : InactiveBrush
                });
            }

            SegmentsItemsControl.ItemsSource = items;
        }
    }
}
