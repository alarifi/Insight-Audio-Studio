namespace AudioStudio.Core.Models
{
    public class SubtitleItem
    {
        public int Index { get; set; }
        public double StartTimeSeconds { get; set; }
        public double EndTimeSeconds { get; set; }
        public string Text { get; set; } = string.Empty;
        
        public string FormatTime(double seconds)
        {
            var ts = System.TimeSpan.FromSeconds(seconds);
            return $"{ts.Hours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2},{ts.Milliseconds:D3}";
        }
    }
}
