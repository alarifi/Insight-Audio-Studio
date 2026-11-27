using System.Collections.Generic;

namespace AudioStudio.Core.Models
{
    public class TranscriptionResult
    {
        public string FullText { get; set; } = string.Empty;
        public List<SubtitleItem> Subtitles { get; set; } = new();
        public string SrtContent { get; set; } = string.Empty;
        public string VttContent { get; set; } = string.Empty;
        public string TxtContent { get; set; } = string.Empty;
        public string JsonContent { get; set; } = string.Empty;
        public string LrcContent { get; set; } = string.Empty;
        public string OutputSrtPath { get; set; } = string.Empty;
        public string OutputVttPath { get; set; } = string.Empty;
        public string OutputTxtPath { get; set; } = string.Empty;
        public string OutputJsonPath { get; set; } = string.Empty;
        public string OutputLrcPath { get; set; } = string.Empty;
        public double ProcessingDurationSeconds { get; set; }
    }
}
