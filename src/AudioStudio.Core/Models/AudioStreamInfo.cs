namespace AudioStudio.Core.Models
{
    public class AudioStreamInfo
    {
        public string FilePath { get; set; } = string.Empty;
        public string Format { get; set; } = string.Empty;
        public int SampleRate { get; set; }
        public int Channels { get; set; }
        public int Bitrate { get; set; }
        public double DurationSeconds { get; set; }
        public long FileSizeBytes { get; set; }
    }
}
