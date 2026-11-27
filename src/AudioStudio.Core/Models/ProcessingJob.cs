using System;
using AudioStudio.Core.Enums;

namespace AudioStudio.Core.Models
{
    public class ProcessingJob
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string InputFilePath { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public double DurationSeconds { get; set; }
        public JobStatus Status { get; set; } = JobStatus.Idle;
        public int ProgressPercentage { get; set; }
        public string StatusMessage { get; set; } = string.Empty;
        
        // Output Paths
        public string CleanVoicePath { get; set; } = string.Empty;
        public string IsolatedMusicPath { get; set; } = string.Empty;
        public string SubtitlesSrtPath { get; set; } = string.Empty;
        public string SubtitlesVttPath { get; set; } = string.Empty;
        public string SubtitlesTxtPath { get; set; } = string.Empty;
        
        // Settings
        public bool EnableVocalSeparation { get; set; } = true;
        public AIModelType SelectedAIModel { get; set; } = AIModelType.WhisperMedium;
        public Language SelectedLanguage { get; set; } = Language.Auto;
        public ProcessingMode Mode { get; set; } = ProcessingMode.Accurate;
        public ProcessingOutputType SelectedOutputType { get; set; } = ProcessingOutputType.VocalsAndSubtitles;
        public bool GenerateSrt { get; set; } = true;
        public bool GenerateVtt { get; set; } = true;
        public bool ExportVocals { get; set; } = true;
        public bool ExportMusic { get; set; } = false;
        
        public Exception? Error { get; set; }
    }
}
