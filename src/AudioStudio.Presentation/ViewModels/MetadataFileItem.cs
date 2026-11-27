using AudioStudio.Core.Models;
using AudioStudio.Presentation.Helpers;

namespace AudioStudio.Presentation.ViewModels
{
    public class MetadataFileItem : ViewModelBase
    {
        private bool _isSelected;
        private string _status = Translator.GetString("EngineReady", "Ready");

        public string FilePath { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string Extension { get; set; } = string.Empty;
        public string Size { get; set; } = string.Empty;
        public string Duration { get; set; } = string.Empty;
        public string Codec { get; set; } = string.Empty;
        public string Bitrate { get; set; } = string.Empty;
        public string SampleRate { get; set; } = string.Empty;
        public string Channels { get; set; } = string.Empty;
        public string Encoder { get; set; } = string.Empty;
        public string MetadataVersion { get; set; } = string.Empty;
        public bool HasCover { get; set; }
        public bool HasLyrics { get; set; }
        public bool HasChapters { get; set; }
        public AudioMetadataRecord? Record { get; set; }

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }

        public string Status
        {
            get => _status;
            set => SetProperty(ref _status, value);
        }
    }
}
