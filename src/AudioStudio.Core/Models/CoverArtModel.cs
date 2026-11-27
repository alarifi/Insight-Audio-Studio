namespace AudioStudio.Core.Models
{
    public class CoverArtModel
    {
        public string AudioPath { get; set; } = string.Empty;
        public string AudioFileName { get; set; } = string.Empty;
        public string AudioFormat { get; set; } = string.Empty;
        public string AudioSize { get; set; } = string.Empty;
        public string Duration { get; set; } = string.Empty;
        public string SampleRate { get; set; } = string.Empty;
        public string Channels { get; set; } = string.Empty;
        public string Bitrate { get; set; } = string.Empty;
        public string Codec { get; set; } = string.Empty;
        public bool HasEmbeddedCover { get; set; }
        public string CoverDimensions { get; set; } = string.Empty;
        public string CoverType { get; set; } = string.Empty;
        public string CoverSize { get; set; } = string.Empty;
    }
}
