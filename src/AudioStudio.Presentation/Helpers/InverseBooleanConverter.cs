using System;
using System.Globalization;
using System.Windows.Data;

namespace AudioStudio.Presentation.Helpers
{
    /// <summary>
    /// Converts a boolean value to its inverse (true → false, false → true).
    /// Used to disable controls when a related toggle is enabled (e.g., disable manual gain when AutoGain is on).
    /// </summary>
    public class InverseBooleanConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool boolValue)
                return !boolValue;
            return value;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool boolValue)
                return !boolValue;
            return value;
        }
    }
}
