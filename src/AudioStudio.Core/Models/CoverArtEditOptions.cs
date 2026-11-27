namespace AudioStudio.Core.Models
{
    public class CoverArtEditOptions
    {
        public bool CropToSquare { get; set; }
        public int RotationDegrees { get; set; }
        public bool FlipHorizontal { get; set; }
        public bool FlipVertical { get; set; }
        public double ZoomFactor { get; set; } = 1.0;
        public string SizePreset { get; set; } = "Original";
        public int CustomWidth { get; set; } = 1500;
        public int CustomHeight { get; set; } = 1500;
        public bool Sharpen { get; set; }
        public bool NoiseReduction { get; set; }
        public bool Contrast { get; set; }
        public bool Brightness { get; set; }
        public bool Saturation { get; set; }
        public bool AutoEnhance { get; set; }
        public bool NormalizeColors { get; set; }
    }
}
