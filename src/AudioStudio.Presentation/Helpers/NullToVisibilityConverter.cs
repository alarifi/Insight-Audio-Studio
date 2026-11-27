using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace AudioStudio.Presentation.Helpers
{
    public sealed class NullToVisibilityConverter : IValueConverter
    {
        public bool Inverse { get; set; }

        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            bool isNull = value == null;
            bool visible = Inverse ? isNull : !isNull;
            return visible ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }
}
