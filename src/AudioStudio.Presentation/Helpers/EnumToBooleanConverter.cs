using System;
using System.Globalization;
using System.Windows.Data;

namespace AudioStudio.Presentation.Helpers
{
    /// <summary>
    /// Converts a bound value to a boolean by comparing it with the converter parameter.
    /// Used for RadioButton groups bound to either integer or string properties.
    /// </summary>
    public class EnumToBooleanConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null || parameter == null)
                return false;

            string paramStr = parameter.ToString()!;
            string valueStr = value.ToString()!;
            return valueStr.Equals(paramStr, StringComparison.OrdinalIgnoreCase);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool boolValue && boolValue && parameter != null)
            {
                string paramStr = parameter.ToString()!;
                if ((targetType == typeof(int) || targetType == typeof(int?)) && int.TryParse(paramStr, out int intResult))
                    return intResult;
                return paramStr;
            }
            return Binding.DoNothing;
        }
    }
}
