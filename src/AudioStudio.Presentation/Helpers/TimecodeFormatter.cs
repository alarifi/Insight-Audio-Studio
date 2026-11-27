using System;
using System.Globalization;

namespace AudioStudio.Presentation.Helpers
{
    /// <summary>
    /// Formats and validates editable timecodes using the fixed HH:MM:SS:FFF mask.
    /// </summary>
    public static class TimecodeFormatter
    {
        public const string Zero = "00:00:00:000";

        public static string Format(TimeSpan value)
        {
            if (value < TimeSpan.Zero)
                value = TimeSpan.Zero;

            int hours = Math.Min(99, (int)Math.Floor(value.TotalHours));
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0:00}:{1:00}:{2:00}:{3:000}",
                hours,
                value.Minutes,
                value.Seconds,
                value.Milliseconds);
        }

        public static bool TryParse(string? input, out TimeSpan value)
        {
            value = TimeSpan.Zero;
            if (string.IsNullOrWhiteSpace(input) || input.Length != 12)
                return false;

            if (input[2] != ':' || input[5] != ':' || input[8] != ':')
                return false;

            if (!int.TryParse(input.AsSpan(0, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int hours) ||
                !int.TryParse(input.AsSpan(3, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int minutes) ||
                !int.TryParse(input.AsSpan(6, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int seconds) ||
                !int.TryParse(input.AsSpan(9, 3), NumberStyles.None, CultureInfo.InvariantCulture, out int milliseconds))
            {
                return false;
            }

            if (hours > 99 || minutes > 59 || seconds > 59 || milliseconds > 999)
                return false;

            value = TimeSpan.FromHours(hours)
                + TimeSpan.FromMinutes(minutes)
                + TimeSpan.FromSeconds(seconds)
                + TimeSpan.FromMilliseconds(milliseconds);
            return true;
        }
    }
}
