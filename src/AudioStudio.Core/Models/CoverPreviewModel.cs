namespace AudioStudio.Core.Models
{
    public class CoverPreviewModel
    {
        public string SourcePath { get; set; } = string.Empty;
        public string ProcessedPath { get; set; } = string.Empty;
        public string EmbeddedPreviewPath { get; set; } = string.Empty;
        public int Width { get; set; }
        public int Height { get; set; }
        public string Dpi { get; set; } = string.Empty;
        public string AspectRatio { get; set; } = string.Empty;
    }
}
